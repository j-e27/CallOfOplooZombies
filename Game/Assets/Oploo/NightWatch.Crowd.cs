using UnityEngine;

// Crowd handling for walkers, kept to cheap planar circle math inside the tick: a
// walker never steps into a neighbour or the player, a blocked step is turned a few
// degrees to slip round the obstruction, and any overlap left over (stacked spawns, a
// player walking into the horde, bodies squeezed at a doorway) is pushed apart a little
// each tick. No rigidbodies, no per-walker colliders, nothing allocated per tick.
public sealed partial class NightWatch
{
    // Centre-to-centre spacing walkers keep from each other.
    public const float CrowdRadius=.56f;
    // A step that would close inside this is blocked; slightly tighter than the spacing
    // so a walker can keep following at CrowdRadius without stuttering.
    const float CrowdBlock=CrowdRadius*.9f;
    // Room a walker needs around it before it commits to a swipe, so the ring of
    // attackers forms with bodies apart instead of arms through chests.
    const float CrowdPersonal=CrowdRadius*.85f;
    // Share of an overlap removed per tick (never overshoots, so bodies glide apart).
    const float CrowdStiffness=.5f;
    // Ceiling on how fast separation slides a walker.
    const float CrowdPushSpeed=2.2f;
    // Bodies only count as touching when they share roughly the same level.
    const float CrowdFloor=1.4f;
    // The player capsule (.32 radius, 1.84 tall) plus a torso: walkers stay off it.
    const float PlayerClearance=.32f+.28f;
    // Fast enough to clear the player's sprint (7 m/s, 8.4 with Stamin-Up) every tick.
    const float PlayerPushSpeed=10f;
    // Turn angles tried, nearest first, when something is in the way.
    static readonly float[] CrowdTurn={25,50,75};
    readonly Vector3[] crowdPush=new Vector3[ActiveCap+4],crowdHard=new Vector3[ActiveCap+4];

    // Consecutive seeds fan out evenly, so stacked spawns and sandwiched walkers always
    // split along the same bearings on every run.
    static Vector3 CrowdBearing(int seed)
    {
        float a=seed*2.399963f;
        return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
    }

    // Walkers that can be pushed: on the floor, and not committed to an authored vault lane.
    static bool CrowdMobile(Walker w)=>!w.breaching && w.position.y<=.09f;

    // True when a step to `destination` would bring this walker inside the comfort
    // spacing of another body. Only a step that closes the gap counts, so a walker that
    // is already close can still move away.
    bool CrowdStepBlocked(Walker mover,Vector3 destination)
    {
        for(int i=0;i<active.Count;i++)
        {
            var other=active[i];
            if(other==mover) continue;
            float dy=other.position.y-mover.position.y;
            if(dy>CrowdFloor || dy< -CrowdFloor) continue;
            float dx=destination.x-other.position.x,dz=destination.z-other.position.z;
            float sq=dx*dx+dz*dz;
            if(sq>=CrowdBlock*CrowdBlock) continue;
            float cx=mover.position.x-other.position.x,cz=mover.position.z-other.position.z;
            if(sq<cx*cx+cz*cz) return true;
        }
        return false;
    }

    // Personal space needed to start a swipe (or a board swing): no neighbour inside it.
    bool CrowdRoom(Walker mover)
    {
        for(int i=0;i<active.Count;i++)
        {
            var other=active[i];
            if(other==mover) continue;
            float dy=other.position.y-mover.position.y;
            if(dy>CrowdFloor || dy< -CrowdFloor) continue;
            float dx=other.position.x-mover.position.x,dz=other.position.z-mover.position.z;
            if(dx*dx+dz*dz<CrowdPersonal*CrowdPersonal) return false;
        }
        return true;
    }

    // True when `point` lies inside the player's capsule plus torso on the same level.
    static bool CrowdTouchPlayer(Vector3 point,Vector3 player)
    {
        float dy=point.y-player.y;
        if(dy>CrowdFloor || dy< -CrowdFloor) return false;
        float dx=point.x-player.x,dz=point.z-player.z;
        if(dx*dx+dz*dz>=PlayerClearance*PlayerClearance) return false;
        // Up a stair / on the gallery: only a body overlap if no floor or rail separates them.
        if(dy>.45f || dy< -.45f)
            return !Physics.Linecast(point+Vector3.up*1.05f,player+Vector3.up*1.05f,1,QueryTriggerInteraction.Ignore);
        return true;
    }

    // Project a step onto the edge of the player capsule so it slides round instead of into it.
    static Vector3 CrowdSlide(Vector3 point,Vector3 player)
    {
        Vector3 r=new Vector3(point.x-player.x,0,point.z-player.z);
        float d=r.magnitude;
        if(d<1e-4f) return point;
        return new Vector3(player.x+r.x/d*PlayerClearance,point.y,player.z+r.z/d*PlayerClearance);
    }

    // One walker's step for this tick, replacing the plain path step. `delta` is the
    // offset to the path aim point, `aimAtPlayer` is true when that aim point is the
    // player itself (the walker is coming in to attack, not rounding a corner past him).
    Vector3 CrowdStep(Walker enemy,Vector3 delta,Vector3 player,float dt,bool aimAtPlayer)
    {
        Vector3 pos=enemy.position;
        Vector3 motion=Vector3.ClampMagnitude(delta,enemy.Speed(Round)*dt);
        Vector3 flat=new Vector3(motion.x,0,motion.z);
        if(flat.sqrMagnitude<1e-10f) return pos+motion;
        Vector3 step=pos+motion;
        if(CrowdTouchPlayer(step,player))
        {
            // Closing on the player: hold at the capsule edge. Rounding him on the way
            // somewhere else: slide along the edge.
            if(aimAtPlayer) return pos;
            step=CrowdSlide(step,player);
            if(step!=pos && !CrowdStepBlocked(enemy,step) && paths.CanPass(pos,step)) return step;
        }
        else if(!CrowdStepBlocked(enemy,step) && paths.CanPass(pos,step)) return step;
        // Something is in the way: try a small turn either way, nearest angle first. The
        // first side alternates by slot so two walkers behind the same body split up.
        int side=(enemy.slot&1)==0?1:-1;
        for(int i=0;i<CrowdTurn.Length;i++)
        {
            for(int s=0;s<2;s++)
            {
                float r=CrowdTurn[i]*(s==0?side:-side)*Mathf.Deg2Rad;
                float c=Mathf.Cos(r),sn=Mathf.Sin(r);
                Vector3 alt=pos+new Vector3(c*flat.x+sn*flat.z,motion.y,-sn*flat.x+c*flat.z);
                if(CrowdTouchPlayer(alt,player))
                {
                    if(aimAtPlayer) continue;
                    alt=CrowdSlide(alt,player);
                }
                if(alt==pos || CrowdStepBlocked(enemy,alt)) continue;
                if(paths.CanPass(pos,alt)) return alt;
            }
        }
        return pos;
    }

    // Separation pass, run once per tick after everyone has moved. Pair overlaps are
    // resolved symmetrically from positions taken before the pass (so the order of the
    // list does not matter), the player capsule is a hard circle, and a walker that is
    // mid-swipe shuffles sideways around the player but never gets backed out of reach.
    void CrowdSettle(float dt,Vector3 player)
    {
        int n=active.Count;
        if(n==0) return;
        if(n>crowdPush.Length) n=crowdPush.Length;
        for(int i=0;i<n;i++){crowdPush[i]=Vector3.zero;crowdHard[i]=Vector3.zero;}
        float radius=CrowdRadius;
        for(int i=0;i<n;i++)
        {
            var a=active[i];
            // The player's capsule pushes every walker on its level, even mid-swipe.
            if(Mathf.Abs(a.position.y-player.y)<.45f && !a.breaching)
            {
                float px=a.position.x-player.x,pz=a.position.z-player.z;
                float pd2=px*px+pz*pz;
                if(pd2<PlayerClearance*PlayerClearance)
                {
                    float pd=Mathf.Sqrt(pd2);
                    Vector3 dir=pd>1e-4f?new Vector3(px/pd,0,pz/pd):CrowdBearing(a.slot);
                    crowdHard[i]=dir*(PlayerClearance-pd);
                }
            }
            if(!CrowdMobile(a)) continue;
            for(int j=i+1;j<n;j++)
            {
                var b=active[j];
                float dy=b.position.y-a.position.y;
                if(dy>CrowdFloor || dy< -CrowdFloor) continue;
                float dx=b.position.x-a.position.x,dz=b.position.z-a.position.z;
                float d2=dx*dx+dz*dz;
                if(d2>=radius*radius) continue;
                float d=Mathf.Sqrt(d2);
                Vector3 dir=d>1e-4f?new Vector3(dx/d,0,dz/d):CrowdBearing(a.slot+b.slot);
                // A breaching or stair walker holds its lane and gets the whole push.
                float wb=CrowdMobile(b)?1f:0f,share=(radius-d)*CrowdStiffness/(1f+wb);
                crowdPush[i]-=dir*share;
                if(wb>0f) crowdPush[j]+=dir*share;
            }
        }
        float maxPush=CrowdPushSpeed*dt,maxHard=PlayerPushSpeed*dt;
        for(int i=0;i<n;i++)
        {
            var a=active[i];
            if(!CrowdMobile(a)) continue;
            Vector3 push=crowdPush[i],hard=crowdHard[i];
            float m=push.magnitude;
            if(m>maxPush) push*=maxPush/m;
            m=hard.magnitude;
            if(m>maxHard) hard*=maxHard/m;
            Vector3 move=push+hard;
            if(move.sqrMagnitude<1e-10f) continue;
            Vector3 from=a.position;
            Vector3 to=new Vector3(from.x+move.x,from.y,from.z+move.z);
            // Keep every ground walker outside the capsule, and a swiper inside hit reach.
            Vector3 after=new Vector3(to.x-player.x,0,to.z-player.z);
            float dist=after.magnitude;
            bool sameLevel=Mathf.Abs(from.y-player.y)<.45f;
            if(dist>1e-4f && sameLevel)
            {
                float limit=a.swing>0?Mathf.Max(new Vector2(from.x-player.x,from.z-player.z).magnitude,PlayerClearance):float.MaxValue;
                if(dist<PlayerClearance || dist>limit)
                {
                    float ring=dist<PlayerClearance?PlayerClearance:limit;
                    to=new Vector3(player.x+after.x/dist*ring,from.y,player.z+after.z/dist*ring);
                }
            }
            if(to!=from && paths.CanPass(from,to)){a.position=to;a.ClearGate(StreetOpen);continue;}
            // Hugging a wall: give up the perpendicular part and slide along it.
            Vector3 alongX=new Vector3(to.x,from.y,from.z),alongZ=new Vector3(from.x,from.y,to.z);
            if(alongX!=from && paths.CanPass(from,alongX)){a.position=alongX;a.ClearGate(StreetOpen);}
            else if(alongZ!=from && paths.CanPass(from,alongZ)){a.position=alongZ;a.ClearGate(StreetOpen);}
        }
    }
}
