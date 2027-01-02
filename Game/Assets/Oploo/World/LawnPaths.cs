using UnityEngine;

// Mud where people cut across the lawns, and bare ground in front of everything that sells something.
public sealed partial class WatchView
{
    void WearLawns(Transform detail)
    {
        var mud=new HouseMesh();
        void Bare(Vector3 a,Vector3 b,Vector3 c,Vector3 d)=>Lawn.Trampled.AddRange(new[]{a,b,c,a,c,d});
        void Path(float half,float seed,params Vector2[] nodes)
        {
            var points=new System.Collections.Generic.List<Vector3>();
            for(int i=0;i+1<nodes.Length;i++)
            {
                Vector2 a=nodes[i],b=nodes[i+1];
                int steps=Mathf.CeilToInt((b-a).magnitude/.55f);
                for(int k=i==0?0:1;k<=steps;k++)
                {
                    var p=Vector2.Lerp(a,b,k/(float)steps);
                    points.Add(new(p.x,.026f,p.y));
                }
            }
            Vector3 Edge(int i,float side)
            {
                var along=points[Mathf.Min(i+1,points.Count-1)]-points[Mathf.Max(i-1,0)];
                var across=Vector3.Cross(Vector3.up,along.normalized);
                // Narrow at both ends, and never the same width twice.
                float end=Mathf.Clamp01(Mathf.Min(i,points.Count-1-i)*.3f+.15f);
                float width=half*end*(1+.32f*Mathf.Sin(i*1.9f+seed+side*2)+.2f*Mathf.Sin(i*4.3f+seed*3+side));
                return points[i]+across*(side*width+.22f*Mathf.Sin(i*.5f+seed));
            }
            for(int i=0;i+1<points.Count;i++)
            {
                Vector3 a=Edge(i,-1),b=Edge(i,1),c=Edge(i+1,1),d=Edge(i+1,-1);
                mud.Face(a,b,c,d,Vector3.up);
                Bare(a,b,c,d);
            }
        }
        // From one front door to the next, and the short cut to the houses beside the mill gate.
        Path(.36f,1.3f,new(53.3f,-25.4f),new(59.5f,-26.4f),new(65.5f,-24.8f));
        Path(.33f,4.1f,new(46.7f,-45.5f),new(49.5f,-44.3f),new(52.2f,-44.9f));
        Path(.36f,7.7f,new(-56.4f,-22.6f),new(-51,-24.3f),new(-46,-23.3f),new(-40.8f,-21.4f));
        mud.Attach(lookRoot,"Worn paths",WetMud(),false);

        for(int i=0;i<(int)NightWatch.Site.None;i++)
        {
            if(NightWatch.FloorAt((NightWatch.Site)i)>.3f) continue;
            var p=NightWatch.Sites[i];
            p.y=.02f;
            const float reach=1.35f;
            Bare(p+new Vector3(-reach,0,-reach),p+new Vector3(reach,0,-reach),p+new Vector3(reach,0,reach),p+new Vector3(-reach,0,reach));
        }

        // Gaps in the paving of the hall square, where grass showed as hard dark squares.
        var paving=new HouseMesh();
        foreach(var (x0,x1,z0,z1) in new[]{(7.6f,9.05f,158.35f,159.6f),(6.35f,7.85f,151.35f,152.85f),(15.85f,17.1f,163.85f,165.1f)})
            paving.Face(new(x0,.097f,z0),new(x1,.097f,z0),new(x1,.097f,z1),new(x0,.097f,z1),Vector3.up);
        paving.Attach(northWindows,"Hall square repairs",detail.Find("Footway").GetComponent<MeshRenderer>().sharedMaterial,false);
    }
}
