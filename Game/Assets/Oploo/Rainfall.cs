using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal sealed class Rainfall
{
    readonly List<Light> lamps=new();
    readonly Volume volume;
    public Rainfall(Transform parent, Camera camera)
    {
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        volume=parent.gameObject.AddComponent<Volume>();
        volume.isGlobal=true;
        var bloom=volume.profile.Add<Bloom>();
        bloom.intensity.Override(.24f);
        bloom.threshold.Override(1.02f);
        bloom.scatter.Override(.59f);
        volume.profile.Add<Vignette>().intensity.Override(.21f);
        var grade=volume.profile.Add<ColorAdjustments>();
        grade.contrast.Override(7);
        grade.saturation.Override(-9);

        var verts=new List<Vector3>();
        var uvs=new List<Vector2>();
        var sizes=new List<Vector4>();
        var indices=new List<int>();
        var random=new System.Random(481);
        float Rand()=>(float)random.NextDouble();
        void Quad(Vector3 p,float w,float h,int type,float seed)
        {
            int k=verts.Count;
            for(int j=0;j<4;j++)
            {
                verts.Add(p);
                uvs.Add(new(j%2*2-1,j/2*2-1));
                sizes.Add(new(w,h,type,seed));
            }
            indices.AddRange(new[]{k,k+1,k+2,k+1,k+2,k+3});
        }
        void Pool(Vector3 p,Color colour,float range,float power)
        {
            var l=new GameObject("Dusk • spill").AddComponent<Light>();
            l.transform.SetParent(parent,false);
            l.transform.position=p;
            l.range=range;
            l.color=colour;
            l.intensity=power;
            lamps.Add(l);
        }
        for(int i=0;i<38;i++)
        {
            float z=-36+Rand()*75;
            Quad(new(-1.5f+.09f*(z+22)+Rand()*5,.037f,z),.38f+Rand(),.48f+Rand()*1.7f,0,Rand());
        }
        Quad(new(29.8f,.12f,-19.8f),1.24f,.56f,0,.4f);
        Quad(new(36.8f,.131f,-18.45f),1.3f,.5f,0,.2f);
        Quad(new(39.1f,.132f,-24.4f),.68f,1.3f,0,.6f);
        for(int i=0;i<12;i++)
            Quad(new(2+i*1.1f,.58f,-41+16*i),8,1.5f,4,Rand());
        Quad(new(38,.61f,-22),6,.95f,4,.34f);
        foreach(var p in new[]{new Vector3(-1.94f,1.11f,-20.56f),new Vector3(15.7f,1.1f,-31.85f),
            new Vector3(8.76f,1.08f,55.76f)})
        {
            for(int i=0;i<11;i++) Quad(p+Vector3.up*1.13f,1.04f,1.34f,1,i/11f);
            Quad(p+Vector3.up*.71f,2,2,3,.1f);
            for(int i=0;i<7;i++)
            {
                float h=.37f+.54f*Rand();
                Quad(p+new Vector3(Rand()*1.29f-.64f,h-.11f,Rand()*.72f-.36f),.38f,h,2,Rand());
            }
            Pool(p+Vector3.up*.9f,new Color(1,.26f,.045f),9,7);
        }
        for(int i=0;i<5;i++)
        {
            var tilt=(Vector3.up+Vector3.right*(i%2==0?.09f:-.27f)).normalized;
            var p=new Vector3(4.76f+3*i,-.165f,9+26*i)+tilt*4.6f;
            Quad(p,1.57f,1.57f,3,.87f);
            Pool(p,new Color(.42f,.69f,1),12,6);
        }
        Pool(new(35.4f,2.4f,-16),new Color(1,.55f,.21f),6,4);
        for(int j=1;j<16;j++) Quad(Cable(j)-Vector3.up*.07f,.29f,.29f,3,.33f);
        var obj=new GameObject("Dusk • pooled water and air");
        obj.transform.SetParent(parent,false);
        var mesh=obj.AddComponent<MeshFilter>().mesh;
        mesh.SetVertices(verts);
        mesh.SetUVs(0,uvs);
        mesh.SetUVs(1,sizes);
        mesh.SetTriangles(indices,0);
        mesh.bounds=new Bounds(new(16,6,40),new(100,30,200));
        var mat=new Material(Resources.Load<Shader>("OplooAir"));
        mat.SetTexture("_Clouds",RenderSettings.skybox.GetTexture("_Clouds"));
        var renderer=obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=mat;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
    }
    public static Vector3 Cable(int i)
    {
        float t=i/16f;
        return new(27.5f+t*14.5f,3.15f-.74f*Mathf.Sin(t*Mathf.PI),-15.56f-.44f*t);
    }
    public void Animate(float time,float dusk)
    {
        volume.weight=dusk;
        for(int i=0;i<3;i++)
            lamps[i].intensity=dusk*(5.7f+2.55f*Mathf.PerlinNoise(i+7.82f,time*7)+.8f*Mathf.Sin(21*time+i));
        for(int i=3;i<8;i++)
            lamps[i].intensity=dusk*(Mathf.PerlinNoise(i+.74f,time*4)>.73f?.65f:6);
        lamps[8].intensity=4*dusk;
    }
}
