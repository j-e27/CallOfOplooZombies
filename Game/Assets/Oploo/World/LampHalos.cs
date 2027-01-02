using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The glow around the warning lamps of the cordon. One lamp in three blinks, the others burn steadily.
public sealed partial class WatchView
{
    static bool Blinks(int lamp)=>lamp%3==0;

    // One card for each lamp, all in one mesh. OplooHalo turns them to the camera and lets them blink along with the light.
    sealed class LampHalos
    {
        static Material glow;
        readonly List<Vector3> points=new();
        readonly List<Vector2> corners=new(),beats=new();
        readonly List<int> triangles=new();
        public void Add(Vector3 centre,int beat,bool blinks)
        {
            int start=points.Count;
            for(int k=0;k<4;k++)
            {
                points.Add(centre);
                corners.Add(new(k%2*2-1,k/2*2-1));
                beats.Add(new(beat,blinks?1:0));
            }
            triangles.AddRange(new[]{start,start+2,start+1,start+1,start+2,start+3});
        }
        public void Attach(Transform parent)
        {
            if(points.Count==0) return;
            if(!glow) glow=new Material(Resources.Load<Shader>("OplooHalo")){name="Lamp halo"};
            var mesh=new Mesh{name="Lamp halos"};
            mesh.SetVertices(points);
            mesh.SetUVs(0,corners);
            mesh.SetUVs(1,beats);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateBounds();
            var bounds=mesh.bounds;
            bounds.Expand(2);
            mesh.bounds=bounds;
            var node=Group(parent,"Lamp halos",Vector3.zero).gameObject;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var painter=node.AddComponent<MeshRenderer>();
            painter.sharedMaterial=glow;
            painter.shadowCastingMode=ShadowCastingMode.Off;
            painter.receiveShadows=false;
            painter.lightProbeUsage=LightProbeUsage.Off;
            painter.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
    }
}
