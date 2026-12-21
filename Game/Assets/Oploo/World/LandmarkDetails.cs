using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    // Attach surveyed details to the same district roots as the houses.
    void LandmarkDetails(Transform detail,Transform south,Transform north,Mesh unit,Material enamel,Material glass)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var up=Vector3.up;
        var hall=new Vector3(.94f,0,162.88f);
        var front=new Vector3(.982f,0,-.19f).normalized;
        var along=Vector3.Cross(up,front);
        var bays=new List<(Vector3,Vector3,float,float,int)>();
        var sills=new HouseMesh();
        for(int i=-3;i<=3;i++)
        {
            if(i==0) continue;
            var centre=hall+front*.43f+along*(2.05f*i);
            bays.Add((centre+up*1.59f,front,1.44f,1.84f,2));
            sills.Profile(centre+up*.615f,front,1.62f,.096f,(0,0),(0,.22f),(.014f,.244f));
        }
        BuildWindowBatch(Group(north,"Hall windows",Vector3.zero),bays,unit,enamel,glass);
        sills.Attach(north,"Hall stone aprons",Surface("Sill"));

        var louvers=new HouseMesh();
        var coping=new HouseMesh();
        for(int face=0;face<4;face++)
        {
            var n=Quaternion.AngleAxis(90*face,up)*-NightWatch.Nave;
            var right=Vector3.Cross(up,n);
            var wall=NightWatch.SurveyChurch+n*3.36f;
            foreach(float side in new[]{-1f,1f})
            {
                var basePoint=wall+right*(side*.91f);
                for(int row=0;row<12;row++)
                {
                    var p=basePoint+up*(13.9f+row*.27f);
                    var lip=n*.185f-up*.095f;
                    var half=right*.49f;
                    louvers.Quad(p-half,p-half+lip,p+half+lip,p+half);
                    louvers.Profile(p+lip,n,1,.038f,(0,-.012f),(0,.016f));
                }
                foreach(float y in new[]{7.08f,13.65f})
                    coping.Profile(basePoint+up*y,n,1.48f,.135f,(0,-.04f),(0,.22f),(.018f,.245f));
            }
        }
        louvers.Attach(north,"Belfry oak louvers",Surface("Timber"));
        coping.Attach(north,"Belfry drip ledges",Surface("Limestone"));

        var iron=new HouseMesh();
        var boards=new HouseMesh();
        // The sealed leaf is on the local east face, away from the playable entrance.
        var mill=GameObject.Find("De Korenbloem • stairs and gallery").transform;
        var gate=mill.TransformPoint(4.13f,0,0);
        for(int i=-4;i<=4;i++)
            boards.Profile(gate+mill.forward*(i*.16f)+up*1.1f,mill.right,.155f,2.1f,(0,0),(0,.024f),(.006f,.03f));
        foreach(float side in new[]{-1f,1f})
        {
            foreach(float y in new[]{.38f,1.82f})
                iron.Profile(gate+up*y+mill.forward*(side*.51f),mill.right,.44f,.064f,(0,.03f),(0,.059f),(.009f,.065f));
            iron.Profile(gate+up*1.06f+mill.forward*(side*.14f),mill.right,.052f,.22f,(0,.03f),(0,.088f));
        }
        boards.Attach(south,"Mill board and batten doors",Surface("MillGreen"));
        iron.Attach(south,"Mill strap hinges",Surface("Graphite"));
        var hub=new HouseMesh();
        var bolts=new HouseMesh();
        var axle=new Vector3(.72f,0,.694f).normalized;
        var wheel=new Vector3(33.02f,1.98f,-135.97f);
        for(int i=0;i<24;i++)
        {
            var radial=Quaternion.AngleAxis(15*i,axle)*up;
            var tangent=Vector3.Cross(axle,radial);
            var p=wheel-axle*.563f;
            var a=p+radial*.38f;
            var b=p+Quaternion.AngleAxis(15,axle)*radial*.38f;
            hub.Quad(a,a-radial*.18f,b-radial*.18f,b);
            bolts.Profile(p+radial*1.72f,-axle,.064f,.064f,(0,-.012f),(0,.024f),(.009f,.036f));
            if(i%3==0)
            {
                bolts.Profile(a-radial*.068f,-axle,.056f,.056f,(0,0),(0,.042f));
                var end=p+radial*1.62f;
                hub.Quad(a-tangent*.026f,a+tangent*.026f,end+tangent*.026f,end-tangent*.026f);
            }
        }
        hub.Attach(south,"Wheel iron braces",Surface("Graphite"));
        bolts.Attach(south,"Wheel coach bolts",Surface("Bronze"));
    }
}
