using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    static readonly Vector3 Hall=new(.94f,0,162.88f),HallFront=new Vector3(.982f,0,-.19f).normalized;

    // The bays of the hall were baked as doors. Their handles and middle posts would stick out through the windows.
    internal static int StripHall(string batch,Vector3[] points,int[] indices,int count)
    {
        if(batch is not ("Brass" or "Ink")) return count;
        var along=Vector3.Cross(Vector3.up,HallFront);
        bool Old(Vector3 point)
        {
            var p=point-Hall;
            float x=Vector3.Dot(p,along),z=Vector3.Dot(p,HallFront);
            int bay=Mathf.RoundToInt(x/2.05f);
            // The real door keeps its handle.
            return bay!=0 && Mathf.Abs(bay)<=3 && Mathf.Abs(x-bay*2.05f)<.17f && z>.48f && z<.58f && p.y>0 && p.y<2.62f;
        }
        int kept=0;
        for(int i=0;i<count;i+=3)
        {
            if(Old(points[indices[i]]) && Old(points[indices[i+1]]) && Old(points[indices[i+2]])) continue;
            for(int j=0;j<3;j++) indices[kept+j]=indices[i+j];
            kept+=3;
        }
        return kept;
    }

    // Attach surveyed details to the same district roots as the houses.
    void LandmarkDetails(Transform detail,Transform north,Mesh unit,Material enamel,Material glass)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var up=Vector3.up;
        Vector3 hall=Hall,front=HallFront;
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
        // All six look into the same hall.
        BuildWindowBatch(Group(north,"Hall windows",Vector3.zero),bays,unit,enamel,glass,false,
            w=>new(.74f,7.4f+Vector3.Dot(w.Item1-hall,along),1.55f,14.8f));
        sills.Attach(north,"Hall stone aprons",Surface("Sill"));
    }
}
