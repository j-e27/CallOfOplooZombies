using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    // Attach surveyed details to the same district roots as the houses.
    void LandmarkDetails(Transform detail,Transform north,Mesh unit,Material enamel,Material glass)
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
    }
}
