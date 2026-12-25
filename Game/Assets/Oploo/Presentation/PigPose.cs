using UnityEngine;

// The movements of a hell pig as one turn per joint, plus where its rump hangs. The hooves are put
// in place first and the legs reach for them, so a hoof that stands does not slide. Model space:
// snout towards +z, standing on y=0. Every joint of the model rests unturned.
internal sealed class PigPose
{
    // Joints in the order of tools/characters/build_pig.py. Legs have three each, left first.
    internal const int Rump=0,Chest=1,Neck=2,Head=3,Jaw=4,Tail=5,Fore=6,Hind=12,Ear=18,Count=20;

    internal struct State
    {
        // Strides made, and how much of it is walking (0 stands still) and galloping.
        public float stride,gait,gallop;
        // All from 0 to 1: scrapes the ground, bites (wind up and snap), eats, dazed, out of breath, dead.
        public float scrape,wind,snap,eat,daze,pant,limp;
        // The bend of a turn in degrees, and a jerk from a bullet between -1 and 1.
        public float bend,flinch;
        public float time;
    }
    readonly Vector3[] at;
    internal readonly Quaternion[] turn=new Quaternion[Count];
    // Place of the rump joint.
    internal Vector3 hips;
    // Metres covered by one stride.
    internal const float TrotStride=1.05f,GallopStride=2.1f;
    // Scrapes a second.
    internal const float PawRate=2.9f;

    internal PigPose(Vector3[] joints){at=joints;}

    static float Ease(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static float Wave(float turns)=>Mathf.Sin(turns*2*Mathf.PI);
    // Turns a point in the plane of the legs, nose down for a positive angle.
    static Vector3 Tip(Vector3 v,float angle)
    {
        float c=Mathf.Cos(angle*Mathf.Deg2Rad),s=Mathf.Sin(angle*Mathf.Deg2Rad);
        return new Vector3(v.x,v.y*c-v.z*s,v.y*s+v.z*c);
    }

    internal void Solve(in State s)
    {
        float alive=1-s.limp,run=s.gallop*s.gait*alive,trot=(1-s.gallop)*s.gait*alive;
        float breath=Wave(s.time*(.42f+.9f*s.pant)),heave=Mathf.Lerp(.35f,1,s.pant)*alive;
        float paw=s.time*PawRate;

        // ---- trunk
        float gather=Wave(s.stride+.16f);
        float pitch=9*gather*run+1.2f*Wave(s.stride*2)*trot+7*s.scrape-9*s.wind+6*s.snap+5*s.eat+3*s.pant;
        float arch=-13*gather*run+4*s.scrape+4*s.wind+6*s.eat+1.6f*breath*heave;
        var drop=new Vector3(0,.030f*Wave(s.stride*2+.1f)*trot+.050f*Wave(s.stride+.42f)*run-.030f*run-.012f*trot
            -.045f*s.scrape-.02f*s.wind-.015f*s.pant+.004f*breath*heave,-.10f*s.wind+.13f*s.snap-.06f*s.scrape);
        hips=at[Rump]+drop;
        float bend=s.bend*alive,sway=(4*Wave(s.time*1.3f)*s.daze+2.2f*Wave(s.stride)*trot);
        turn[Rump]=Quaternion.Euler(pitch,-bend*.25f,sway);
        turn[Chest]=Quaternion.Euler(arch,bend*.5f+6*s.flinch,-sway*.8f);

        // ---- head: stays level while the body rocks, low for a charge and for food
        float level=-(pitch+arch)*.75f*alive;
        float look=(5*Wave(s.time*.23f)+3*Wave(s.time*.61f))*(1-s.gait)*(1-s.scrape)*(1-s.eat)*alive;
        float shake=Wave(s.time*3.1f)*s.daze;
        float dig=Wave(s.time*1.9f);
        float neck=level*.5f+3*Wave(s.stride*2+.2f)*trot+12*run+20*s.scrape+34*s.eat+16*s.pant-14*s.wind+4*s.snap+12*s.limp;
        float head=level*.5f+8*run+12*s.scrape+(24+5*dig)*s.eat+4*s.pant+14*s.wind-26*s.snap-8*s.limp+3*breath*heave;
        turn[Neck]=Quaternion.Euler(neck,bend*.45f+look+16*shake+10*s.flinch,6*shake);
        turn[Head]=Quaternion.Euler(head,bend*.45f+look+20*shake+14*s.flinch+7*Wave(s.time*.8f)*s.eat,12*shake+10*s.flinch);
        float chew=Mathf.Max(0,Wave(s.time*3.4f));
        turn[Jaw]=Quaternion.Euler(2+2*breath*heave+8*run+7*s.scrape*Mathf.Max(0,Wave(s.time*2))+30*s.wind*(1-s.snap)+16*chew*s.eat+
            (12+5*breath)*s.pant+10*Mathf.Abs(shake)+16*s.limp,0,5*Wave(s.time*1.7f)*s.eat);

        // ---- tail and ears follow late
        turn[Tail]=Quaternion.Euler(-30*run-12*s.scrape+30*s.limp,14*Wave(s.time*1.7f)*alive*(1-run),10*Wave(s.stride*2)*s.gait*alive);
        for(int k=0;k<2;k++)
        {
            float side=k==0?-1:1;
            float flap=(16*Wave(s.stride-.12f)*run+8*Wave(s.stride*2-.15f)*trot);
            float flick=Mathf.Pow(Mathf.Max(0,Wave(s.time*.37f+k*.45f)),24)*18*(1-s.gait)*alive;
            turn[Ear+k]=Quaternion.Euler(-26*run+12*s.scrape-10*s.wind+18*shake*side,side*(24*run+flick),side*(flap+flick+22*Mathf.Abs(shake)-14*s.limp));
        }

        // ---- legs
        float chestAngle=pitch+arch;
        var chestAt=hips+Tip(at[Chest]-at[Rump],pitch);
        for(int leg=0;leg<4;leg++)
        {
            bool front=leg<2;
            int j=(front?Fore:Hind)+3*(leg%2);
            float side=leg%2==0?-1:1;
            float over=front?chestAngle:pitch;
            var hip=front?chestAt+Tip(at[j]-at[Chest],chestAngle):hips+Tip(at[j]-at[Rump],pitch);
            // Trot: opposite corners together. Gallop: the hind pair pushes off, the front pair lands.
            float offset=Mathf.Lerp((leg==0 || leg==3)?0:.5f,front?.46f+.09f*(leg%2):.10f*(leg%2),s.gallop);
            float phase=Mathf.Repeat(s.stride+offset,1);
            float sweep=Mathf.Lerp(.32f,.42f,s.gallop),stands=sweep/Mathf.Lerp(TrotStride,GallopStride,s.gallop);
            float t=Mathf.Clamp01((phase-stands)/(1-stands)),air=phase>stands?Mathf.Sin(Mathf.PI*Mathf.Pow(t,.75f)):0;
            float step=phase<stands?.5f-phase/stands:Mathf.SmoothStep(-.5f,.5f,t);
            float move=s.gait*alive;
            var foot=at[j+2];
            foot.z+=(sweep*step+(front?.02f:-.02f)*s.gallop)*move;
            foot.y+=Mathf.Lerp(.075f,.13f,s.gallop)*air*move;
            float curl=Mathf.Lerp(48,70,s.gallop)*Mathf.Sin(Mathf.PI*Mathf.Pow(t,.6f))*(phase>stands?1:0)*move;

            // One front hoof rakes the ground, the other one stands braced.
            if(front && s.scrape>0)
            {
                float p=Mathf.Repeat(paw,1);
                bool rakes=leg==(Mathf.Repeat(Mathf.Floor(paw/2),2)<1?0:1);
                float back=p<.45f?p/.45f:1-Ease(.45f,1,p),high=p<.45f?0:Mathf.Sin(Mathf.PI*(p-.45f)/.55f);
                foot.z+=s.scrape*(rakes?Mathf.Lerp(.15f,-.13f,back):.07f);
                foot.y+=s.scrape*(rakes?.10f*high:0);
                curl+=s.scrape*(rakes?55*high:0);
            }
            foot.z+=(front?.09f:-.03f)*s.eat+(front?.06f:-.05f)*s.pant+(front?.12f*s.snap:-.02f*s.wind);
            foot.y+=front?.05f*s.wind*(leg%2):0;
            // Dead: the legs stretch out and stay a little bent.
            foot+=new Vector3(0,.045f+(leg%2)*.02f,front?.13f:-.10f)*s.limp;
            curl+=26*s.limp;

            Vector3 one=at[j+1]-at[j],two=at[j+2]-at[j+1],to=foot-hip;
            float a=new Vector2(one.y,one.z).magnitude,b=new Vector2(two.y,two.z).magnitude;
            float reach=Mathf.Clamp(new Vector2(to.y,to.z).magnitude,Mathf.Abs(a-b)+.02f,(a+b)*.999f);
            // A front knee bends forward, a hock backward.
            float corner=Mathf.Acos(Mathf.Clamp((a*a+reach*reach-b*b)/(2*a*reach),-1,1))*(front?1:-1);
            float line=Mathf.Atan2(to.z,-to.y);
            float upper=line+corner;
            var knee=hip+new Vector3(0,-Mathf.Cos(upper)*a,Mathf.Sin(upper)*a);
            var end=hip+new Vector3(0,-Mathf.Cos(line)*reach,Mathf.Sin(line)*reach);
            float lower=Mathf.Atan2(end.z-knee.z,knee.y-end.y);
            // From the angle of the bone in the model to the angle that it needs.
            float first=(Mathf.Atan2(one.z,-one.y)-upper)*Mathf.Rad2Deg,second=(Mathf.Atan2(two.z,-two.y)-lower)*Mathf.Rad2Deg;
            float spread=side*(3*s.scrape+4*s.pant+5*s.daze);
            turn[j]=Quaternion.Euler(first-over,0,spread);
            turn[j+1]=Quaternion.Euler(second-first,0,-spread);
            turn[j+2]=Quaternion.Euler(curl-second,0,0);
        }
    }
}
