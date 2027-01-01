using UnityEngine;

// Where the living climb over something, or out of the ground. Everything follows from the position, `vault`
// and `gateLift`, which guests receive as well, so nothing extra goes over the network.
public sealed partial class NightWatch
{
    internal struct Climb
    {
        public bool on;
        public Vector3 root,way; // the ground below the body, and the direction across
        public float along;      // metres past the middle of the edge, negative before it
        public float high,step;  // the edge and the floor behind it, above the ground in front
        public float below;      // how far the body still hangs under the floor outside a gallery
    }
    public sealed partial class Walker
    {
        // Filled in just before drawing.
        internal Climb climb;
        // 0 deep under the ground, 1 on its feet.
        internal float Emerged=>gateLift<0?Mathf.Clamp01(1+gateLift/Buried)*Mathf.SmoothStep(0,1,age/.65f):
            age<.65f?Mathf.SmoothStep(0,1,age/.65f):1;
    }
    internal const float Buried=1.65f,RiseTime=2.65f;
    // Metres per second across a fence or a sill. A sprinter throws itself over.
    internal const float ClimbPace=1.05f,ClimbRush=1.9f;
    // The half door and the warning board behind it, from 9.09 to 9.45, are crossed as one.
    const float PorchX=9.27f;
    const float HurdleX=31.5f,SillX=27.36f,GardenLane=-21;
    // The edge of the gallery where a climber ends up, seen from the middle of the railing.
    const float RailEnd=.58f,RailStart=-.5f;

    internal Climb ClimbOf(Walker w)
    {
        var c=default(Climb);
        if(w.sparrow || w.pig) return c;
        var p=w.position;
        if(w.gateLift<0 && p.y>5)
        {
            // Up along the outside of the mill, and over the railing.
            float side=Vector3.Dot(p-MillPoint(0,0,0),MillRotation*Vector3.forward)>0?-1:1;
            c.way=MillRotation*Vector3.forward*side;
            float t=w.Emerged;
            c.along=Mathf.Lerp(RailStart,RailEnd,Mathf.InverseLerp(.3f,1,t));
            c.below=1.5f*(1-Mathf.SmoothStep(0,1,t/.45f));
            c.root=p+c.way*(c.along-RailEnd);
            c.high=1.05f;
            c.on=true;
            return c;
        }
        if(w.vault<.005f || w.gateLift<0) return c;
        const float ground=.08f;
        void Over(Vector3 edge,Vector3 way,float top,float step=0)
        {
            c.on=true;
            c.way=Vector3.Dot(way,w.Flat)<0?-way:way;
            c.along=Vector3.Dot(p-edge,c.way);
            c.root=new Vector3(p.x,ground,p.z);
            c.high=top-ground;
            c.step=step;
        }
        if(!StreetOpen)
        {
            if(Mathf.Abs(p.z-Sites[0].z)<.85f && Mathf.Abs(p.x-PorchX)<1.15f){Over(new Vector3(PorchX,0,p.z),Vector3.right,.955f);return c;}
            if(Mathf.Abs(p.x-Sites[1].x)<1.17f && Mathf.Abs(p.z-Sites[1].z)<1.15f){Over(Sites[1],Vector3.forward,1.02f);return c;}
        }
        if(Mathf.Abs(p.z-GardenLane)<.06f && p.x>26 && p.x<33)
        {
            bool hurdle=p.x>29.45f;
            Over(new Vector3(hurdle?HurdleX:SillX,0,GardenLane),Vector3.left,hurdle?.935f:.98f);
            return c;
        }
        for(int i=0;i<Windows.Length;i++)
        {
            var b=Windows[i];
            var d=p-b.point;
            if(!Outside(i) || d.sqrMagnitude>1.8f || Mathf.Abs(Vector3.Dot(d,Vector3.Cross(Vector3.up,b.normal)))>.06f) continue;
            // The middle of the wall lies .18 m outside the anchor.
            Over(b.point-b.normal*.18f,b.normal,.735f);
            return c;
        }
        var seat=bus.Now.Local(p);
        float out_=Mathf.Abs(seat.x)-Shuttle.HalfWidth;
        if(out_> -.6f && out_<LeapReach+.1f && Mathf.Abs(seat.z)<Shuttle.HalfLength)
        {
            // Through the open doors is a step, not a climb.
            if(bus.DoorsOpen && seat.x>0 && Mathf.Abs(seat.z)<Shuttle.DoorHalf) return c;
            var edge=bus.Now.World(new Vector3(Mathf.Sign(seat.x)*(Shuttle.HalfWidth-.05f),0,seat.z));
            var way=bus.Now.Turn(Vector3.right);
            bool inward=Vector3.Dot(w.Flat,way)*seat.x<0;
            Over(edge,way,.95f,inward?Shuttle.Floor-ground:0);
            // On the way out the floor of the bus is the high side.
            if(!inward) c.root.y=Mathf.Lerp(Shuttle.Floor,ground,Mathf.InverseLerp(-.35f,.2f,c.along));
        }
        return c;
    }
}
