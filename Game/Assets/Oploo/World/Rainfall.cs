using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal sealed class Rainfall
{
    // The three burning wrecks. Aftermath hangs its embers, sparks and its own firelight on the
    // same spots.
    public static readonly Vector3[] Fires=
    {
        new(-1.94f,1.11f,-20.56f),new(15.7f,1.1f,-31.85f),new(8.76f,1.08f,55.76f)
    };
    readonly List<Light> lamps=new();
    public Rainfall(Transform parent, Camera camera)
    {
        // The global grade Volume lives in Grade.cs (WS-2); only the camera flag stays here.
        var data=camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing=true;
        // A single invalid HDR pixel can otherwise spread through the bloom pyramid.
        data.stopNaN=true;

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
            // Only Grade's shadow pool enables shadows on the few lamps nearest the player.
            l.shadows=LightShadows.None;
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
        // Height mist: graveyard and church yard in both worlds (survey coordinates and the
        // compact village after CompactVillage.Shift -11,0,-110), plus the mill pond bank by the
        // water mill. All outdoors: see the indoor boxes mirrored in Aftermath.Indoor().
        for(int i=0;i<6;i++)
            Quad(new(67+Rand()*17,.5f+Rand()*.45f,144+Rand()*22),5.5f+Rand()*2.5f,1.1f+Rand()*.6f,4,Rand());
        for(int i=0;i<6;i++)
            Quad(new(56+Rand()*17.5f,.5f+Rand()*.45f,33.5f+Rand()*22),5.5f+Rand()*2.5f,1.1f+Rand()*.6f,4,Rand());
        for(int j=0;j<6;j++)
        {
            float a=-4+(j%3)*8.5f, side=j%2==0?1:-1;
            var origin=j<3?NightWatch.ChurchOrigin:new Vector3(29.9f,0,143.02f);
            var p=origin+NightWatch.Nave*a+NightWatch.Aisle*(side*(6.7f+Rand()*2.1f));
            Quad(new(p.x,.55f+Rand()*.3f,p.z),6+Rand()*2,1.2f+Rand()*.5f,4,Rand());
        }
        for(int i=0;i<6;i++)
            Quad(new(19+Rand()*25,.45f+Rand()*.3f,-146+Rand()*22),6+Rand()*2,1.0f+Rand()*.5f,4,Rand());
        foreach(var p in Fires)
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
        mesh.bounds=new Bounds(new(26,6,30),new(150,30,300));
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
        float glow=0;
        for(int i=0;i<3;i++)
        {
            float flicker=dusk*(5.7f+2.55f*Mathf.PerlinNoise(i+7.82f,time*7)+.8f*Mathf.Sin(21*time+i));
            lamps[i].intensity=flicker;
            glow+=flicker;
        }
        // Shared with OplooAir so the smoke plume and flame flicker with the pooled fire light.
        Shader.SetGlobalFloat("_OplooFire",Mathf.Clamp01(glow/24f));
        for(int i=3;i<8;i++)
            lamps[i].intensity=dusk*(Mathf.PerlinNoise(i+.74f,time*4)>.73f?.65f:6);
        lamps[8].intensity=4*dusk;
    }
}
