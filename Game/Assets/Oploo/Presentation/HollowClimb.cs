using UnityEngine;

// Hands and feet that take hold of something: over a fence or a sill, and out of the ground.
// Both are tables of moments. Feet and hands are given in the frame of the edge, not of the body,
// so they stay where they were put while the body moves on.
internal sealed partial class HollowAnim
{
    // One moment: when, hips (forward, up, lean), feet (forward, up) of the leading and the other leg, and hands
    // (forward, up, turn of the wrist, hold) of the leading and the other arm.
    const int When=0,HipZ=1,HipY=2,Lean=3,FootZ=4,FootY=5,HandZ=8,HandY=9,Wrist=10,Grasp=11,Columns=16;

    // By the distance past the middle of a fence of Fence metres. Leans on it, hangs over it on the belly, and
    // drops one leg after the other on the far side.
    const float Fence=.9f;
    static readonly float[] over={
        -.78f,-.78f, .88f,10, -.58f,  0,-.86f,.03f,  -.12f,1.10f,-60, 0,  -.12f,1.10f,-60, 0,
        -.56f,-.60f, .86f,32, -.52f,  0,-.68f,   0,  -.03f, .98f,-76, 1,  -.03f, .98f,-76, 1,
        -.36f,-.44f, .90f,56, -.66f,.46f,-.58f,  0,  -.02f, .97f,-82, 1,  -.02f, .97f,-82, 1,
        -.16f,-.20f,1.02f,74, -.10f,1.00f,-.60f,.12f, -.01f, .97f,-86, 1,  -.01f, .97f,-86, 1,
         .04f, .00f,1.08f,76,  .26f,.92f,-.58f,.68f,  .02f, .97f,-90, 1,   .01f, .97f,-90, 1,
         .24f, .20f,1.02f,60,  .42f,.40f,-.02f,1.00f, .05f, .98f,-94,.7f,  .01f, .97f,-94, 1,
         .44f, .41f, .82f,46,  .44f,  0, .42f,.80f,   .14f, .86f,-80, 0,   .02f, .98f,-94,.6f,
         .64f, .62f, .74f,32,  .46f,  0, .58f,.26f,   .24f, .76f,-60, 0,   .12f, .88f,-80, 0,
         .86f, .86f, .88f, 8,  .50f,.03f,.92f,  0,    .30f, .70f,-40, 0,   .30f, .70f,-40, 0};

    // By how far it has come: a hand bursts through, both hands find the edge, the trunk is pushed up,
    // one knee follows, and it stands.
    static readonly float[] outOf={
          0, -.03f,-1.30f, 2,  -.02f,-2.1f,-.06f,-2.1f,  .10f,-.34f,-176,1,   .06f,-.62f,-176,1,
        .09f,-.03f,-1.12f, 2,  -.02f,-1.9f,-.06f,-1.9f,  .13f, .30f,-172,1,   .06f,-.36f,-176,1,
        .18f,-.03f,-1.00f, 4,  -.02f,-1.8f,-.06f,-1.8f,  .30f, .22f,-120,1,   .10f, .22f,-172,1,
        .25f,-.03f, -.90f, 7,  -.02f,-1.7f,-.06f,-1.7f,  .36f, .08f, -88,1,   .20f, .30f,-140,1,
        .33f,-.03f, -.76f,11,  -.01f,-1.6f,-.07f,-1.6f,  .36f, .08f, -88,1,   .38f, .08f, -88,1,
        .48f,-.07f, -.44f,27,   0,   -1.2f,-.10f,-1.3f,  .36f, .08f, -88,1,   .38f, .08f, -88,1,
        .62f,-.09f, -.10f,45,   .02f,-.66f,-.14f,-.9f,   .36f, .08f, -86,1,   .38f, .08f, -86,1,
        .75f,-.07f,  .22f,58,   .18f, .06f,-.20f,-.5f,   .36f, .08f, -82,1,   .38f, .08f, -82,1,
        .86f, .00f,  .46f,54,   .22f, 0,   -.26f,-.06f,  .34f, .10f, -66,.5f, .38f, .08f, -78,1,
        .94f, .05f,  .70f,32,   .22f, 0,   -.14f, .09f,  .30f, .40f, -40,0,   .32f, .30f, -50,.2f,
          1,  .00f,  .90f, 6,   .16f, 0,   -.14f, 0,     .25f, .60f, -20,0,   .25f, .60f, -20,0};

    readonly float[] now=new float[Columns],wide=new float[2];
    float climbing,climbOffset;
    Vector3 climbWay;
    bool climbs;

    // A smooth line through the moments. It stops at the first and the last.
    static void Read(float[] table,float t,float[] into)
    {
        int rows=table.Length/Columns,b=1;
        while(b<rows-1 && table[b*Columns]<t) b++;
        int a=b-1,before=Mathf.Max(0,a-1),after=Mathf.Min(rows-1,b+1);
        float from=table[a*Columns],span=table[b*Columns]-from,u=Mathf.Clamp01((t-from)/span),u2=u*u,u3=u2*u;
        for(int c=1;c<Columns;c++)
        {
            float At(int row)=>table[row*Columns+c];
            float Slope(int lo,int hi)=>hi==lo?0:(At(hi)-At(lo))/(table[hi*Columns]-table[lo*Columns])*span;
            float p=At(a),q=At(b);
            // What stands still keeps standing still.
            float m=p==q?0:At(before)==p?0:Slope(before,b),n=p==q?0:At(after)==q?0:Slope(a,after);
            into[c]=p*(2*u3-3*u2+1)+m*(u3-2*u2+u)+q*(3*u2-2*u3)+n*(u3-u2);
        }
    }

    // Works out the moment, and where the body stands. The gait goes on below it with what `climbing` leaves over.
    void Prepare(NightWatch.Walker e,float dt,bool alive,ref Vector3 origin,ref Quaternion face)
    {
        var c=e.climb;
        float emerged=e.Emerged;
        bool rising=!c.on && emerged<1;
        if(!alive)
        {
            // Hangs where it was shot. The ragdoll takes over from there.
            if(climbing>0) origin.y+=climbOffset;
            return;
        }
        float wanted=0;
        if(rising)
        {
            Read(outOf,emerged,now);
            wide[0]=wide[1]=0;
            climbWay=e.Flat;
            climbing=wanted=1-Ease(.9f,1,emerged);
            climbOffset=-Mathf.Min(0,e.gateLift);
        }
        else if(c.on)
        {
            if(climbing<=0 || climbWay==Vector3.zero) climbWay=c.way;
            // Who turns round halfway still comes down on the side it was going to.
            // Out of sight below a gallery there is nothing to blend from.
            if(c.below>0) climbing=1;
            float along=Vector3.Dot(climbWay,c.way)<0?-c.along:c.along;
            Read(over,along,now);
            wanted=along> -.74f && along<.84f?1:0;
            climbOffset=c.root.y-origin.y;
            origin=new Vector3(c.root.x,origin.y,c.root.z);
            // The table is for one height. Lower things are crossed lower, with the same legs.
            float higher=c.high-Fence,crest=1-Ease(.16f,.6f,Mathf.Abs(along+.06f)),landed=c.step*Ease(.05f,.4f,along);
            float drop=1-Ease(-.1f,.2f,along);
            // Before a low sill the standing leg stays stretched out behind, or its knee would be in the wall.
            now[FootZ+2]+=1.8f*Mathf.Min(0,higher+.05f)*(1-Ease(-.05f,.4f,along));
            now[HipZ]-=along;now[HipY]+=higher*crest+landed*(1-crest)-c.below;
            for(int i=0;i<2;i++)
            {
                now[FootZ+2*i]-=along;
                float y=now[FootY+2*i];
                // A leg goes over sideways, with the knee out.
                wide[i]=i==0?Ease(.1f,.7f,y):Ease(.1f,.75f,y);
                now[FootY+2*i]=y+higher*Mathf.Clamp01(y/Fence)+landed*(1-Mathf.Clamp01(y/Fence))-c.below*drop;
                now[HandZ+4*i]-=along;now[HandY+4*i]+=higher;
            }
        }
        if(!rising) climbing=Mathf.MoveTowards(climbing,wanted,dt*6);
        // Afterwards the height difference fades with the pose.
        origin.y+=c.on || rising?climbOffset:climbOffset*Mathf.SmoothStep(0,1,climbing);
        climbs=climbing>0;
        if(!climbs){climbWay=Vector3.zero;return;}
        if(!rising) face=Quaternion.Slerp(face,Quaternion.LookRotation(climbWay),Mathf.SmoothStep(0,1,climbing));
    }

    // Hips and feet, before the joints are turned.
    void ClimbHips(float weight,float scale)
    {
        if(weight<=0) return;
        pose.hips=Vector3.Lerp(pose.hips,new Vector3(0,(now[HipY]/scale-look.ankle)/look.leg,now[HipZ]/scale/look.leg),weight);
    }

    void ClimbTrunk(Quaternion face,float weight,float side,float age,int slot)
    {
        if(weight<=0) return;
        float lean=now[Lean],strain=Mathf.Sin(age*8.3f+slot)*Mathf.Clamp01(lean/40);
        // Rolls towards the leg that goes first.
        float roll=-side*lean*.16f+2*strain;
        j[Pelvis].rotation=Quaternion.Slerp(j[Pelvis].rotation,face*Quaternion.Euler(lean*.55f,-side*lean*.14f,roll),weight);
        PlaceHips(Vector3.zero);
        for(int k=Waist;k<=Chest;k++)
            j[k].localRotation=Quaternion.Slerp(j[k].localRotation,Quaternion.Euler(lean*.17f,side*lean*.05f,-roll*.3f),weight);
        Aim(Neck,face,lean*.55f,0,roll*.5f,weight);
        Aim(Head,face,lean*.28f+5*strain,side*4*strain,roll*.6f,weight);
    }

    void ClimbArm(int i,Quaternion face,float weight,float side,float age,int slot,float scale)
    {
        int k=i*2-1==side?0:4;
        weight*=Mathf.Clamp01(now[Grasp+k]);
        if(weight<=0) return;
        float s=i*2-1,y=now[HandY+k],wrist=now[Wrist+k];
        // An arm in the air claws about. A hand that holds on does not move.
        float free=Mathf.InverseLerp(-100,-170,wrist),claw=Mathf.Sin(age*12+i*2.6f+slot);
        var palm=new Vector3(s*Mathf.Lerp(.25f,.15f,free)*scale,y+.05f*claw*free,now[HandZ+k]+.05f*Mathf.Cos(age*9+i)*free);
        Hold(i,body.position+face*palm,face*Quaternion.Euler(wrist+16*claw*free,s*10,0),face,weight,free<.5f);
    }

    void ClimbLeg(int i,Quaternion face,float weight,float side)
    {
        if(weight<=0) return;
        int lead=i*2-1==side?0:1;
        float s=i*2-1,y=now[FootY+2*lead],apart=wide[lead],size=body.size;
        Joint thigh=j[Thigh+i*Side],calf=j[Calf+i*Side],foot=j[Foot+i*Side],toes=j[Ball+i*Side];
        // Toes hang down in the air and lie flat on the ground.
        float hang=Mathf.Clamp(Mathf.Abs(y)*(lead==0?60:120),0,lead==0?24:Mathf.Lerp(58,22,apart));
        var goal=body.position+face*new Vector3(s*(.12f+(lead==0?.40f:.20f)*apart)*size,y+(look.ankle+.0016f*hang)*size,now[FootZ+2*lead]);
        var a=thigh.position;
        float upper=look.local[Calf+i*Side].magnitude*size,lower=look.local[Foot+i*Side].magnitude*size;
        var line=goal-a;
        // The table knows legs of 82 cm. A longer one trails further behind, or its bent knee would sink into the fence.
        float longer=lead==1?Mathf.Lerp(1,Mathf.Max(1,(upper+lower)/.82f),y*6):1;
        float reach=Mathf.Clamp(line.magnitude*longer,.3f*size,(upper+lower)*.998f);
        line.Normalize();
        // The knee points ahead, or outwards while the leg still trails behind.
        float turned=apart*Mathf.Clamp01(-1.4f*Vector3.Dot(line,face*Vector3.forward));
        var pole=face*new Vector3(s*(.12f+turned),.2f*turned,1-.5f*turned);
        pole=(pole-line*Vector3.Dot(pole,line)).normalized;
        float along=(upper*upper-lower*lower+reach*reach)/(2*reach);
        var knee=a+line*along+pole*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
        Quaternion Limb(Vector3 bone)=>Quaternion.LookRotation(pole-bone*Vector3.Dot(pole,bone),-bone);
        var shin=(a+line*reach-knee).normalized;
        thigh.rotation=Quaternion.Slerp(thigh.rotation,Limb((knee-a).normalized),weight);
        calf.rotation=Quaternion.Slerp(calf.rotation,Limb(shin),weight);
        foot.rotation=Quaternion.Slerp(foot.rotation,face*Quaternion.Euler(hang,s*(8+30*apart),0),weight);
        toes.localRotation=Quaternion.Slerp(toes.localRotation,Quaternion.identity,weight);
    }
}
