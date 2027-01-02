using UnityEngine;

// The choir loft: the broken organ against the tower wall, the rope of the bell, and a rail with a gap,
// so that nobody is trapped up there. It is a way down only.
public sealed partial class WatchView
{
    void BuildLoft(Material brass)
    {
        const float Floor=5.46f,Rail=6.535f,South=-.975f,North=2.575f,Gap0=.55f,Gap1=1.85f;
        var frame=Group(root,"Choir loft",NightWatch.ChurchPoint(0,0,0));
        frame.localRotation=Quaternion.LookRotation(NightWatch.Aisle);
        HouseMesh oak=new(),pipe=new(),rope=new(),dark=new();
        var random=new System.Random(907);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        Vector3 along=Vector3.right,up=Vector3.up,across=Vector3.forward;

        // The old rail was one board with one box around it.
        var middle=NightWatch.ChurchPoint(1,5.99f,.8f);
        foreach(var box in Object.FindObjectsByType<BoxCollider>())
        {
            if((box.transform.position-middle).sqrMagnitude>.01f) continue;
            void Part(BoxCollider part,float from,float to)
            {
                part.center=new(0,0,(from+to)*.5f-.8f);
                part.size=new(.11f,1.09f,to-from);
            }
            Part(box,South,Gap0);
            var other=new GameObject("Oak").AddComponent<BoxCollider>();
            other.transform.SetParent(box.transform.parent,false);
            other.transform.SetPositionAndRotation(box.transform.position,box.transform.rotation);
            Part(other,Gap1,North);
            break;
        }
        foreach(var (from,to) in new[]{(South,Gap0),(Gap1,North)})
        {
            float mid=(from+to)*.5f,wide=to-from;
            oak.Box(new(1,Rail-.05f,mid),along*.13f,up*.1f,across*wide);
            oak.Box(new(1,Floor+.07f,mid),along*.09f,up*.12f,across*wide);
            foreach(float end in new[]{from+.05f,to-.05f}) oak.Box(new(1,(Floor+Rail)*.5f,end),along*.1f,up*(Rail-Floor),across*.1f);
            int count=Mathf.Max(1,Mathf.RoundToInt(wide/.15f));
            for(int i=1;i<count;i++) oak.Tube(new(1,Floor+.12f,from+wide*i/count),new(1,Rail-.1f,from+wide*i/count),.026f,.026f,7);
        }
        // What is left of the piece that broke out: splinters on both sides, and balusters on the floor below.
        foreach(var (z,way) in new[]{(Gap0,1f),(Gap1,-1f)})
            for(int i=0;i<3;i++)
            {
                float y=i==0?Rail-.05f:i==1?Floor+.08f:Floor+Range(.3f,.8f);
                var to=new Vector3(Range(.04f,.16f),Range(-.12f,.04f),way*Range(.14f,.34f));
                oak.Tube(new(1,y,z-way*.04f),new Vector3(1,y,z)+to,.03f,.004f,5);
            }
        for(int i=0;i<7;i++)
        {
            var p=new Vector3(Range(1.5f,2.6f),.11f,Range(.5f,2));
            var turn=Quaternion.Euler(0,Range(0,180),0);
            oak.Tube(p-turn*along*Range(.18f,.45f),p+turn*along*.4f,.026f,.024f,6);
        }

        // Organ. Flat against the brick, so that the loft stays as wide as it was.
        const float Wall=-1.99f;
        oak.Box(new(Wall+.09f,Floor+.55f,.1f),along*.18f,up*1.1f,across*3.5f);
        oak.Box(new(Wall+.1f,Floor+1.13f,.1f),along*.22f,up*.07f,across*3.62f);
        foreach(float s in new[]{-1f,1f}) oak.Box(new(Wall+.08f,Floor+1.9f,.1f+s*1.7f),along*.16f,up*1.5f,across*.1f);
        for(int i=0;i<4;i++) dark.Box(new(Wall+.185f,Floor+.58f,-1.18f+i*.855f),along*.012f,up*.74f,across*.62f);
        for(int i=0;i<17;i++)
        {
            float t=(i-8)/8f,z=.1f+t*1.52f;
            float high=1.05f+.95f*Mathf.Abs(t)+.06f*(i%2),r=.062f+.02f*Mathf.Abs(t);
            // Some were taken and some have slumped against their neighbours.
            if(i is 3 or 9 or 10 or 14) continue;
            float lean=i is 4 or 8 or 11?(i==11?-.34f:.3f):Range(-.015f,.015f);
            var foot=new Vector3(Wall+.13f,Floor+1.17f,z);
            var way=new Vector3(0,1,lean).normalized;
            pipe.Tube(foot,foot+way*.16f,.016f,r,9);
            pipe.Tube(foot+way*.16f,foot+way*high,r,r,9);
            dark.Box(foot+way*.21f+along*(r*.97f),along*.012f,way*.035f,across*r);
        }
        // Two pipes lie on the floor beside it.
        pipe.Tube(new(-1.66f,Floor+.07f,1.0f),new(-1.5f,Floor+.07f,1.75f),.065f,.065f,9);
        pipe.Tube(new(-1.7f,Floor+.07f,-1.3f),new(-1.62f,Floor+.07f,-.45f),.058f,.058f,9);

        // The rope: from the bell down to a knot at chest height, with a loose end.
        var hang=new Vector3(-.8f,7.5f,-.35f);
        rope.Tube(new(-.8f,7.62f,-.1f),hang,.017f,.017f,6);
        rope.Tube(hang,new(-.8f,6.45f,-.35f),.017f,.017f,6);
        rope.Tube(new(-.8f,6.95f,-.35f),new(-.8f,6.5f,-.35f),.032f,.032f,8);
        rope.Tube(new(-.8f,6.45f,-.35f),new(-.8f,6.36f,-.35f),.04f,.03f,8);
        rope.Tube(new(-.8f,6.36f,-.35f),new(-.78f,5.95f,-.33f),.015f,.011f,6);

        oak.Attach(frame,"Loft oak",VillageSurface("Oak"));
        dark.Attach(frame,"Organ mouths",VillageSurface("Ink"),false);
        pipe.Attach(frame,"Organ pipes",Tint(brass,new Color(.46f,.45f,.42f)));
        rope.Attach(frame,"Bell rope",Tint(VillageSurface("Ivory"),new Color(.56f,.45f,.29f)));
    }
}
