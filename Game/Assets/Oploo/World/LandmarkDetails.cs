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
    }
}
