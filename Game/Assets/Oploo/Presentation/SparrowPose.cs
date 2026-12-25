using UnityEngine;

// The movements of a hell mus as one turn per joint. Every joint of the model rests unturned, in
// flight with the wings stretched out, so no turn at all is a gliding bird.
internal sealed class SparrowPose
{
    // Joints in the order of tools/characters/build_sparrow.py. Wings and legs have three each, left first.
    internal const int Body=0,Neck=1,Head=2,Beak=3,Tail=4,Wing=5,Leg=11,Count=17;

    internal struct State
    {
        // One wingbeat is 1 long; the wings go down from .25 to .75.
        public float beat;
        // All from 0 to 1: how hard it flaps, how far it folds up for a dive, stands on its feet,
        // reaches out with its claws, screams, pecks at the ground, and hangs dead.
        public float flap,tuck,stand,claws,scream,peck,limp;
        // Nose up or down against the direction of the body, and the bend of a turn, in degrees.
        public float pitch,bend;
        public float time;
    }
    internal readonly Quaternion[] turn=new Quaternion[Count];

    internal void Solve(in State s)
    {
        float up=Mathf.Sin(2*Mathf.PI*s.beat),rise=Mathf.Cos(2*Mathf.PI*s.beat);
        // The hand follows a little behind the arm, and folds in on the way up.
        float late=Mathf.Cos(2*Mathf.PI*(s.beat-.09f)),fold=Mathf.Max(0,late);
        float open=(1-s.tuck)*(1-s.stand)*(1-s.limp),flap=s.flap*open,still=(1-s.flap)*open;
        float breath=Mathf.Sin(s.time*4.2f),shiver=Mathf.Sin(s.time*31);
        for(int k=0;k<2;k++)
        {
            float side=k==0?-1:1;
            int w=Wing+3*k;
            // x tips the front edge down, y sweeps the wing back, z lifts it.
            Vector3 arm=new Vector3(-16*rise,4+6*fold,12+44*up)*flap+new Vector3(-3,10,7+2*breath)*still+
                new Vector3(4,40,-10+1.5f*shiver)*s.tuck+new Vector3(12,64,-22)*s.stand+new Vector3(10,30,34)*s.limp;
            Vector3 fore=new Vector3(-6*rise,-30*fold,-20*late)*flap+new Vector3(0,-14,-3)*still+
                new Vector3(0,-12,4)*s.tuck+new Vector3(0,8,4)*s.stand+new Vector3(0,-34,14)*s.limp;
            Vector3 hand=new Vector3(-10*rise,52*fold,-30*late)*flap+new Vector3(0,22,-3+3*breath)*still+
                new Vector3(0,34,2)*s.tuck+new Vector3(0,12,2)*s.stand+new Vector3(0,40,20)*s.limp;
            // The inner wing of a turn is drawn in.
            arm.y+=Mathf.Max(0,s.bend*side)*.35f*open;
            turn[w]=Mirror(arm,side);
            turn[w+1]=Mirror(fore,side);
            turn[w+2]=Mirror(hand,side);

            // Legs: trailing in flight, straight down on the ground, thrown forward in a strike.
            float air=Mathf.Max(0,1-s.stand-s.claws)*(1-s.limp);
            int l=Leg+3*k;
            float kick=6*Mathf.Sin(s.time*9+k*2.4f)*s.claws;
            turn[l]=Mirror(new Vector3(58*air-62*s.claws+kick-s.pitch*s.stand+20*s.limp,0,14*s.claws),side);
            turn[l+1]=Mirror(new Vector3(26*air+24*s.claws+54*s.limp,0,0),side);
            turn[l+2]=Mirror(new Vector3(34*air-58*s.claws+48*s.limp,0,0),side);
        }
        // The head stays level while the body tips and beats under it.
        float look=-s.pitch*.55f*(1-s.peck);
        turn[Body]=Quaternion.identity;
        turn[Neck]=Quaternion.Euler(look*.5f-3*up*flap+34*s.peck+16*s.limp,s.bend*.35f,0);
        turn[Head]=Quaternion.Euler(look*.5f-2*up*flap+24*s.peck-10*s.scream+22*s.limp,s.bend*.45f,-s.bend*.25f+28*s.limp);
        float beak=-12+30*s.scream+(s.peck>.1f?16*Mathf.Max(0,Mathf.Sin(s.peck*Mathf.PI)):0)+10*s.limp+2*breath;
        turn[Beak]=Quaternion.Euler(beak,0,0);
        turn[Tail]=Quaternion.Euler(-7*rise*flap+14*s.claws-10*s.stand+4*s.tuck-18*s.limp,-s.bend*.4f,s.bend*.5f);
    }

    static Quaternion Mirror(Vector3 a,float side)=>Quaternion.Euler(a.x,a.y*side,a.z*side);

    // Pecking: down in a flash, a moment in the seeds, up again to swallow and look about.
    internal static float Peck(float time,int slot)
    {
        float t=time*(1.5f+.17f*(slot%4))+slot*.37f;
        // Now and then it only looks round.
        if(Mathf.Sin(Mathf.Floor(t)*2.3f+slot)>.72f) return 0;
        t-=Mathf.Floor(t);
        return t<.16f?Mathf.SmoothStep(0,1,t/.16f):t<.42f?1-.22f*Mathf.Sin((t-.16f)/.26f*Mathf.PI*2)*Mathf.Sin((t-.16f)/.26f*Mathf.PI):Mathf.SmoothStep(1,0,(t-.42f)/.2f);
    }
}
