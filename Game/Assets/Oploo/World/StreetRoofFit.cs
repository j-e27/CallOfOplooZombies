using System.Collections.Generic;
using UnityEngine;

// The generator uses the ridge height to decide the storey count. Near a
// gable edge the wall can end below the head of a standard upper window.
internal sealed class StreetRoofFit
{
    readonly List<(Vector3 centre,Vector3 normal,float scale)> changes=new();

    internal int Omitted {get; private set;}
    internal int Shortened => changes.Count-Omitted;

    internal float Fit(Vector3 centre,Vector3 normal,float width,float height)
    {
        if(centre.y<3 || !StreetWindows.CrossStreet(centre,normal)) return height;
        var sill=centre-Vector3.up*(height/2);
        var edge=Vector3.Cross(Vector3.up,normal)*(width/2+.025f);
        bool Wall(Vector3 p) => Physics.Raycast(p+normal*.2f,-normal,out var hit,.24f) &&
            Vector3.Dot(hit.normal,normal)>.98f;
        float fitted=height;
        while(fitted>.7f)
        {
            var top=sill+Vector3.up*(fitted+.065f);
            if(Wall(top-edge) && Wall(top+edge) && Wall(top)) break;
            fitted-=.15f;
        }
        if(fitted<=.7f)
        {
            fitted=0;
            Omitted++;
        }
        if(fitted<height) changes.Add((centre,normal,fitted/height));
        return fitted;
    }

    // Frame, Glass and Sill are triangle soups made of independent six-vertex
    // panels. Apply the same adjustment to the baked fallback in both maps.
    internal int Apply(Vector3[] vertices,int[] triangles,int count)
    {
        if(count%6!=0 || changes.Count==0) return count;
        int kept=0;
        for(int i=0;i<count;i+=6)
        {
            var mid=(vertices[triangles[i]]+vertices[triangles[i+2]])*.5f;
            bool omit=false;
            if(mid.y>3) foreach(var (centre,n,scale) in changes)
            {
                var delta=mid-centre;
                if(Mathf.Abs(delta.y)>.83f || Mathf.Abs(Vector3.Dot(delta,n))>.21f ||
                    Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,n)))>.77f) continue;
                omit=scale==0;
                float bottom=centre.y-StreetWindows.Height/2;
                if(!omit && mid.y>bottom+.05f)
                    for(int j=0;j<6;j++)
                    {
                        int k=triangles[i+j];
                        vertices[k].y=bottom+(vertices[k].y-bottom)*scale;
                    }
                break;
            }
            if(!omit) for(int j=0;j<6;j++) triangles[kept++]=triangles[i+j];
        }
        return kept;
    }
}
