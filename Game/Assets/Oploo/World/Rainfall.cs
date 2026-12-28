using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal sealed class Rainfall
{
    readonly List<Light> lamps=new();
    public Rainfall(Transform parent, Camera camera)
    {
        // The global grade Volume lives in Grade.cs (WS-2); only the camera flag stays here.
        var data=camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing=true;
        data.requiresDepthTexture=true;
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
        // Water collecting on the low side of the Grotestraat gully.
        Quad(new(5.58f,.036f,-34.53f),.6f,.29f,0,.71f);
        Quad(new(6.41f,.036f,-34.97f),.32f,.21f,0,.56f);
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
        for(int i=0;i<5;i++)
        {
            var tilt=(Vector3.up+Vector3.right*(i%2==0?.09f:-.27f)).normalized;
            var p=new Vector3(4.76f+3*i,-.165f,9+26*i)+tilt*4.6f;
            Quad(p,1.57f,1.57f,3,.87f);
            Pool(p,new Color(.42f,.69f,1),12,6);
        }
        Pool(new(35.4f,2.4f,-16),new Color(1,.55f,.21f),6,4);
        for(int j=1;j<16;j++) Quad(Cable(j)-Vector3.up*.07f,.29f,.29f,3,.33f);
        // Keep the drizzle inside the open street and garden. Each quad wraps
        // vertically in the vertex shader, so it cannot follow a player indoors.
        for(int i=0;i<2400;i++)
        {
            bool garden=i<840;
            float z=garden?-26.5f+Rand()*12:-39+Rand()*47;
            float x=garden?29.4f+Rand()*14:-2.7f+.085f*(z+22)+Rand()*8.8f;
            Quad(new(x,0,z),.004f+Rand()*.005f,.065f+Rand()*.075f,1,Rand());
        }
        // Open ground around the village landmarks. Keep streaks out of interiors.
        foreach(var centre in new[]{new Vector3(63,0,45),new Vector3(28,0,-134),new Vector3(-41,0,-58)})
            for(int i=0;i<1100;i++)
            {
                var drop=centre+new Vector3(Rand()*28-14,0,Rand()*24-12);
                if(!Aftermath.Indoor(drop+Vector3.up) && !WatchView.Indoors(drop+Vector3.up))
                    Quad(drop,.005f,.08f+Rand()*.07f,1,Rand());
            }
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
        dusk*=Shader.GetGlobalFloat("_OplooGrid");
        for(int i=0;i<5;i++)
            lamps[i].intensity=dusk*Mathf.Lerp(6,1.4f,Mathf.SmoothStep(0,1,
                Mathf.InverseLerp(.69f,.82f,Mathf.PerlinNoise(i+3.74f,time*4))));
        lamps[5].intensity=4*dusk;
    }
}
