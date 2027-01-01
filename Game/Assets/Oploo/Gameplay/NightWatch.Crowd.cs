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
    // Residual overlap recovery only. The player yields to occupied space.
    const float PlayerPushSpeed=.65f;

    public Vector3 LimitPlayerStep(Vector3 origin,Vector3 step)
    {
        // Sweep to first impact, then keep only tangential motion. Recheck the
        // slide against adjacent walkers so sprinting cannot split a tight pair.
        var position=origin;
        for(int pass=0;pass<3 && step.sqrMagnitude>1e-10f;pass++)
        {
            float length=step.magnitude,free=length;
            Vector3 direction=step/length,normal=Vector3.zero;
            foreach(var walker in active)
            {
                if(walker.breaching || walker.sparrow || walker.Runs || Mathf.Abs(walker.position.y-origin.y)>CrowdFloor) continue;
                var r=position-walker.position;
                r.y=0;
                float along=-Vector3.Dot(r,direction);
                if(along<=0 || along>length+PlayerClearance) continue;
                float chord=PlayerClearance*PlayerClearance-r.sqrMagnitude+along*along;
                if(chord<=0) continue;
                float hit=Mathf.Max(0,along-Mathf.Sqrt(chord));
                if(hit>=free) continue;
                if(Mathf.Abs(walker.position.y-origin.y)>.45f &&
                    Physics.Linecast(position+Vector3.up,walker.position+Vector3.up,1,QueryTriggerInteraction.Ignore)) continue;
                free=hit;
                normal=(r+direction*hit).normalized;
            }
            position+=direction*free;
            if(free>=length) break;
            step=Vector3.ProjectOnPlane(direction*(length-free),normal);
        }
        return position-origin;
    }

    internal bool VerifyBodyBlock()
    {
        var w=new Walker{position=Vector3.forward};
        active.Add(w);
        var stop=LimitPlayerStep(Vector3.zero,Vector3.forward*3);
        var side=LimitPlayerStep(stop,Vector3.right);
        var back=LimitPlayerStep(stop,Vector3.back);
        active.Remove(w);
        var left=new Walker{position=new Vector3(-.32f,0,1)};
        var right=new Walker{position=new Vector3(.32f,0,1)};
        active.Add(left);
        active.Add(right);
        var pos=Vector3.zero;
        for(int i=0;i<120;i++) pos+=LimitPlayerStep(pos,Vector3.forward*(8.4f/60));
        active.Remove(left);
        active.Remove(right);
        // Two neighbours in reach at once should wind up at different times.
        var centre=new Vector3(0,300,0);
        left.position=centre+new Vector3(-.4f,0,.8f);
        right.position=centre+new Vector3(.4f,0,.8f);
        right.slot=1;
        active.Add(left);active.Add(right);
        bool staggered=BeginAttack(left,centre,1,0) && BeginAttack(right,centre,1,0) && right.swing-left.swing>.08f;
        active.Remove(left);active.Remove(right);
        Debug.Log($"Body block staggered={staggered} stop={stop.z:F3} pair={pos.z:F3} lateral={side.x:F3} retreat={back.z:F3}");
        return staggered && pos.z<.51f && Mathf.Abs(stop.z-(1-PlayerClearance))<.001f && side.x>.99f && back.z<-.99f;
    }
    Vector3 pursuitVelocity;
    // Height of the player's feet above the walkers' floor: on a bench, a grave or a car.
    // Zero for anything lower than a jump, so jumping never changes who can hit whom.
    internal float Perch;
    const float PerchHeight=.8f;
    // Walkers lean in and strike higher at a perched player.
    const float PerchReach=.3f,PerchLean=.35f;

    // Walkers only climb the mill stair and gallery, the choir stair and the loft, and the house. On top
    // of anything else the player counts as standing on the ground right below, otherwise
    // the horde would run to the nearest staircase.
    internal static Vector3 Footing(Vector3 p,out float perch)
    {
        const float Ground=.08f;
        float floor=Ground;
        if(p.y>.3f && p.z>15)
        {
            var d=p-ChurchOrigin;
            float x=Vector3.Dot(d,Nave),z=Vector3.Dot(d,Aisle);
            floor=Raised(p.y,5.46f,x<1.1f && x>-3 && Mathf.Abs(z)<2.75f,
                Mathf.Abs(z+1.79f)<.95f,Mathf.InverseLerp(9.26f,1,x));
        }
        else if(p.y>.3f && p.z< -40)
        {
            var d=Quaternion.Inverse(MillRotation)*(p-MillPoint(0,0,0));
            floor=Raised(p.y,5.91f,d.x> -5.1f && d.x< -3.1f && Mathf.Abs(d.z)<2.75f,
                Mathf.Abs(d.z)<1.1f && d.x< -4.8f,Mathf.InverseLerp(-10.83f,-4.9f,d.x));
        }
        else if(p.y>.3f && Upstairs.Inside(p))
            floor=Raised(p.y,Upstairs.Level,!Upstairs.Well(p),p.z>Upstairs.WellSouth,
                Mathf.InverseLerp(Upstairs.Foot.x,Upstairs.Top.x,p.x));
        perch=Mathf.Max(0,p.y-floor);
        if(perch<PerchHeight) perch=0;
        p.y=floor;
        return p;
        static float Raised(float y,float top,bool landing,bool stair,float climb)
        {
            float step=landing && y>top-1?top:stair && climb>0?Mathf.Lerp(Ground,top,climb):Ground;
            if(step<.3f || y<step-.5f) return Ground;
            return y-step<.45f?y:step;
        }
    }
    public float GrabTime {get;private set;}

    // Bias the front ranks toward interception, while leaving direct pursuers
    // and a clear fallback to the shared flow field in cramped rooms.
    Vector3 Steer(Walker w,Vector3 goal,Vector3 target,bool direct,float dt)
    {
        w.probeTime-=dt;
        w.leads-=dt;
        w.bypassTime-=dt;
        Vector3 pos=w.position;
        if(w.bypassTime>0 && (w.bypass-pos).sqrMagnitude>(w.tight?.002f:.06f) && paths.CanPass(pos,w.bypass))
            return w.bypass;
        w.bypassTime=0;
        w.tight=false;
        var forward=(goal-pos).normalized;
        if(forward.sqrMagnitude<.5f) return goal;
        var right=Vector3.Cross(Vector3.up,forward);
        float side=(w.slot&1)==0?1:-1;
        float pressure=0,blocking=0;
        foreach(var other in active)
        {
            if(other==w || !CrowdMobile(other)) continue;
            var gap=other.position-pos;
            if(gap.sqrMagnitude>4.84f) continue;
            float along=Vector3.Dot(gap,forward);
            if(along<-.1f) continue;
            float across=Vector3.Dot(gap,right);
            float weight=Mathf.Clamp01(1-Mathf.Abs(across)/1.08f)*Mathf.Clamp01(1-along/2.2f);
            blocking=Mathf.Max(blocking,weight);
            pressure+=weight*(Mathf.Abs(across)<.09f?side:-Mathf.Sign(across));
        }
        w.steer=Mathf.MoveTowards(w.steer,Mathf.Clamp(pressure,-1,1),dt*4);
        if(w.probeTime<=0 && (blocking>.48f || w.stalled>.18f))
        {
            w.probeTime=.31f+.03f*(w.slot%4);
            float bias=Mathf.Abs(pressure)>.08f?Mathf.Sign(pressure):side;
            for(int i=0;i<4;i++)
            {
                var probe=pos+forward*(i<2?1.18f:.12f)+right*(bias*(i%2==0?1:-1)*1.04f);
                if(!paths.TryBypass(pos,probe,out var via) || CrowdStepBlocked(w,via)) continue;
                w.bypass=via;
                w.bypassTime=.75f;
                w.stalled=0;
                return via;
            }
        }
        float range=Vector3.Distance(pos,goal);
        if(direct && !LureActive && !w.crawler && active.Count>=3 && range<11 && w.slot%ZombieTuning.FlankEvery==1)
        {
            float fan=Mathf.InverseLerp(1.3f,4.2f,range);
            var offset=right*(side*ZombieTuning.FlankWidth)+Vector3.ClampMagnitude(pursuitVelocity*.42f,ZombieTuning.FlankLead);
            var flank=target+offset*fan;
            if(paths.CanPass(pos,flank) && paths.CanPass(flank,target)) goal=flank;
        }
        // Spread direct pursuers over a wider front. Fade the offset at contact and
        // keep the original path through doors, on stairs and when chasing bait.
        else if(direct && !LureActive && !w.Special && !w.sparrow && active.Count>=3 && range>1.5f)
        {
            float drift=.38f*Mathf.Sin(w.age*1.35f+w.slot*2.4f);
            float laneBias=((w.slot*5)%9-4)*.26f;
            var approach=goal+right*((laneBias+drift)*Mathf.InverseLerp(1.5f,5,range));
            if(paths.CanPass(pos,approach) && paths.CanPass(approach,target)) goal=approach;
        }
        if(Mathf.Abs(w.steer)<.03f) return goal;
        var lane=pos+Vector3.ClampMagnitude(goal-pos,1.35f)+right*(w.steer*.82f);
        return paths.CanPass(pos,lane)?lane:goal;
    }

    internal enum Attack { Board, Left, Right, Lunge, Grab, Eat, Thrust, Charge }
    bool BeginAttack(Walker w,Vector3 player,float range,float perch)
    {
        if(w.farmer) return BeginThrust(w,player,range,perch);
        // A low bird darts in from further out than a walker can reach.
        if(perch>0) range-=PerchReach;
        if(range>(w.sparrow?2.5f:1.68f)) return false;
        int choice=(w.slot+w.strikes)%4;
        bool lunge=w.sparrow || w.pig || (w.rise<=0 && !w.crawler && w.runner && perch<=0 && range>1.1f && w.position.y<=.09f && player.y<=.09f);
        if((!lunge && range>=1.17f) || w.pig && range>1.4f || !CrowdRoom(w)) return false;
        var toward=player-w.position;
        toward.y=0;
        if(toward.sqrMagnitude<.001f || Physics.Linecast(w.position+Vector3.up*(w.pig?.6f:perch>0?1+PerchLean:1),player+Vector3.up*(1+perch),1)) return false;
        w.attack=lunge?Attack.Lunge:choice==2 && !w.crawler && !w.weakArm?Attack.Grab:
            choice%2==0?Attack.Left:Attack.Right;
        // Stagger the wind-up of neighbours entering range together. The same
        // .45 contact marker still drives the damage and arm animation.
        float delay=0;
        if(!w.sparrow && !w.pig)
        {
            delay=.016f*((w.slot*5+w.strikes*3)%8);
            foreach(var other in active)
                if(other!=w && other.swing>.75f && (other.position-w.position).sqrMagnitude<3.24f)
                {delay+=.095f;break;}
        }
        w.strikes++;
        w.heading=w.commit=toward.normalized;
        w.bypassTime=w.stalled=w.steer=0;
        w.swing=.84f+delay;
        return true;
    }

    void ResolveAttack(Walker w,Vector3 player,float dt,NightWatch victim)
    {
        float before=w.swing;
        float rate=w.pig?1.45f:w.attack==Attack.Thrust?ForkRate:w.attack==Attack.Grab?.76f:w.attack==Attack.Lunge?.88f:w.attack==Attack.Right?1.09f:1;
        if(!w.Special && !w.sparrow) rate*=w.Rhythm*(.94f+.03f*((w.strikes+w.slot)%5));
        w.swing=Mathf.Max(0,before-dt*rate);
        if(before>.45f && Follows(w)) Follow(w,player,dt);
        else if(w.attack==Attack.Lunge && before>.45f)
        {
            // Pigs drive forward through the wind-up along the committed line.
            float advance=Mathf.Min(before,w.pig?.84f:.64f)-Mathf.Max(w.swing,.45f);
            if(advance>0)
            {
                var dest=w.position+w.commit*(advance*(w.pig?4.1f:w.sparrow?5.2f:2.85f));
                if(!CrowdTouchPlayer(dest,player) && !CrowdStepBlocked(w,dest) && paths.CanPass(w.position,dest))
                {
                    w.travel+=Vector3.Distance(w.position,dest);
                    w.position=dest;
                    w.ClearGate(StreetOpen);
                }
            }
        }
        if(before<=.45f || w.swing>.45f || victim.Hurt>0 || victim.Down || victim.Rules.Health) return;
        var delta=player-w.position;
        float reach=w.farmer?ForkReach:w.attack==Attack.Grab?1.22f:w.sparrow?1.85f:1.32f;
        if(victim.Perch>0) reach+=PerchReach;
        if(delta.sqrMagnitude>reach*reach) return;
        delta.y=0;
        if(Vector3.Dot(delta.normalized,w.commit)<(w.farmer?.86f:w.attack==Attack.Lunge?.76f:.38f)) return;
        float arm=(w.sparrow?SparrowHover:w.pig?.6f:w.crawler?.45f:1)+(victim.Perch>0?PerchLean:0);
        if(Physics.Linecast(w.position+Vector3.up*arm,player+Vector3.up*(victim.EyeHeight*.65f+victim.Perch),1,QueryTriggerInteraction.Ignore)) return;
        victim.StrikePlayer(Strength(w.sparrow?BirdDamage(w):w.farmer?ForkDamage:w.pig?BiteDamage:w.weakArm?35:ZombieSwipe));
        if(w.attack==Attack.Grab && !victim.Finished && !victim.RespawnPending && victim.Hurt<2)
        {
            victim.GrabTime=.48f;
            victim.Notify("Grabbed");
        }
    }

    // Animals, the farmer and crawlers have attacks of their own. Anyone on a stair, in a window or in the bus stays put.
    static bool Follows(Walker w)=>!w.Special && !w.sparrow && !w.crawler &&
        (CrowdMobile(w) || w.plunge<=0 && !w.aboard && Upstairs.On(w.position) && w.position.y>Upstairs.Level-.002f);

    // Keep coming along the line of the swing until the hit lands. Close enough to hit is close enough.
    const float SwingStop=.95f;
    void Follow(Walker w,Vector3 player,float dt)
    {
        var gap=player-w.position;
        gap.y=0;
        if(gap.sqrMagnitude<SwingStop*SwingStop) return;
        float step=w.Speed(Round)*ZombieTuning.SwingPace*dt;
        var dest=w.position+w.commit*step;
        if(CrowdTouchPlayer(dest,player) || CrowdStepBlocked(w,dest) || !paths.CanPass(w.position,dest)) return;
        w.position=dest;
        w.travel+=step;
        // The tick lets the legs come to rest during a swing. Keep them going while he moves.
        w.gait=Mathf.Min(1,w.gait+Mathf.Min(dt*14,step*12));
        w.ClearGate(StreetOpen);
    }

    // Turn angles tried, nearest first, when something is in the way.
    static readonly float[] CrowdTurn={25,50,75};
    readonly Vector3[] crowdPush=new Vector3[MostWalkers+4],crowdHard=new Vector3[MostWalkers+4];

    // Consecutive seeds fan out evenly, so stacked spawns and sandwiched walkers always
    // split along the same bearings on every run.
    static Vector3 CrowdBearing(int seed)
    {
        float a=seed*2.399963f;
        return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
    }

    // Walkers that can be pushed: on the floor, and not committed to an authored vault lane.
    static bool CrowdMobile(Walker w)=>w.entry<0 && w.rise<=0 && !w.breaching && !w.aboard && !w.Runs && w.position.y<=.09f;
    // The second floor of the house is wide enough for the same push. One that is on its way down is left alone,
    // and so is the first in the queue: pushed aside over and over, it would hold up everyone behind it.
    static bool CrowdSettles(Walker w)=>CrowdMobile(w) || w.plunge<=0 && !w.aboard && Upstairs.On(w.position) && w.position.y>Upstairs.Level-.002f && w.rank!=0;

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
            // On a stair the one in front goes first, or two of them hold each other and everyone behind.
            float climb=destination.y-mover.position.y;
            // The same goes for one on the first tread and those that wait on the ground around it.
            if(mover.position.y>.09f && (other.position.y>.09f || climb>0) && Mathf.Abs(climb)>1e-4f &&
                (dy*climb<0 || dy==0 && mover.slot<other.slot)) continue;
            if(mover.leads>0 && other.stuck>0) continue;
            if(mover.rank>=0 && (other.rank>mover.rank || other.rank==mover.rank && other.slot>mover.slot)) continue;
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
                // A turned step on a stair covers less of the slope. Keeping the full drop would
                // sink the walker into the treads, where it blocks the stair for good.
                Vector3 alt=pos+new Vector3(c*flat.x+sn*flat.z,motion.y*c,-sn*flat.x+c*flat.z);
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

    // A walker that has not moved at all for this long asks for another way round. Waiting
    // behind the ring of attackers is normal, so only one without a usable route gets help.
    const float StuckTime=2f,TrappedTime=6f;
    bool Unstick(Walker w,float dt,Vector3 target)
    {
        if(!CrowdMobile(w)){w.stuck=0;return false;}
        bool found=paths.Escape(w.position,out var way,out bool free);
        if(free && w.trapped<TrappedTime)
        {
            w.stuck=StuckTime-.5f;
            if(!found)
            {
                // Still on a route means it only waits its turn. Off it, count towards the nudge.
                w.trapped=paths.Connected(w.position)?0:w.trapped+.5f;
                if(Leads(w,target)) w.leads=.6f;
                return false;
            }
            w.trapped+=.5f;
            w.bypass=way;
            w.bypassTime=1.2f;
            w.tight=true;
            return false;
        }
        // Wedged in something solid or fenced in, where every step counts as blocked: walk it out.
        if(free && !paths.Nearest(w.position,out way) || !free && !found){w.stuck=w.trapped=0;return false;}
        var step=Vector3.MoveTowards(w.position,way,w.Speed(Round)*dt);
        w.travel+=Vector3.Distance(step,w.position);
        w.gait=Mathf.Min(1,w.gait+dt*7);
        w.position=step;
        if((step-way).sqrMagnitude<.0004f) w.stuck=w.trapped=0;
        w.ClearGate(StreetOpen);
        return true;
    }

    // Two that squeeze towards the same narrow spot hold each other for good, so the front one goes first.
    // Near the player everyone just waits for room.
    bool Leads(Walker w,Vector3 target)
    {
        if((w.position-target).sqrMagnitude<6.25f) return false;
        int left=paths.Left(w.position);
        foreach(var other in active)
        {
            if(other==w || other.stuck<=0 || (other.position-w.position).sqrMagnitude>1.7f) continue;
            int theirs=paths.Left(other.position);
            if(theirs<left || theirs==left && other.slot<w.slot) return false;
        }
        return true;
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
            if(!CrowdSettles(a)) continue;
            for(int j=i+1;j<n;j++)
            {
                var b=active[j];
                float dy=b.position.y-a.position.y;
                if(dy>CrowdFloor || dy< -CrowdFloor) continue;
                float dx=b.position.x-a.position.x,dz=b.position.z-a.position.z;
                float d2=dx*dx+dz*dz;
                const float space=.76f;
                if(d2>=space*space) continue;
                // Give moving walkers a soft buffer in the open. Keep the smaller
                // collision radius in queues and during attacks so routes stay usable.
                bool loose=a.swing<=0 && b.swing<=0 && a.stalled<.15f && b.stalled<.15f &&
                    CrowdMobile(a) && CrowdMobile(b) && a.rank<0 && b.rank<0;
                float radius=loose?space:CrowdRadius;
                if(d2>=radius*radius) continue;
                float d=Mathf.Sqrt(d2);
                Vector3 dir=d>1e-4f?new Vector3(dx/d,0,dz/d):CrowdBearing(a.slot+b.slot);
                // A breaching or stair walker holds its lane and gets the whole push.
                float wb=CrowdSettles(b)?1f:0f,share=(radius-d)*(d<CrowdRadius?CrowdStiffness:.10f)/(1f+wb);
                crowdPush[i]-=dir*share;
                if(wb>0f) crowdPush[j]+=dir*share;
            }
        }
        float maxPush=CrowdPushSpeed*dt,maxHard=PlayerPushSpeed*dt;
        for(int i=0;i<n;i++)
        {
            var a=active[i];
            if(!CrowdSettles(a)) continue;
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
