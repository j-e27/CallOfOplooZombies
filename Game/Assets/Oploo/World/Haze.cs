using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Light you can see in the damp night air: a glow around the lamps, cones below the street lamps,
// the low sun between the trees and coloured beams from the church windows, with dust drifting through.
internal sealed class Haze
{
    // How far the sun is followed through the air, and how close a lamp must be to be drawn.
    const float Reach=38,Near=65;
    const int Specks=900;

    sealed class Lamp
    {
        internal Light light;
        internal GameObject volume;
        internal Material material;
        // Share of the light that stays in the air, and metres it reaches.
        internal float air,range;
        internal Vector3 lastPosition;
        internal Color lastGlow;
        internal bool placed;
    }
    readonly Transform root,church;
    readonly Material sun,beams,dust;
    readonly GameObject sunVolume,beamVolume,dustVolume;
    readonly MeshFilter dustFilter;
    readonly Mesh few=Dots(Specks/2),many=Dots(Specks);
    readonly Mesh cube;
    readonly List<GameObject> banks=new();
    readonly List<Lamp> lamps=new();
    readonly Vector4[] near=new Vector4[4],lit=new Vector4[4];
    bool found;

    // `north` moves along when the village is shortened.
    internal Haze(Transform parent,Transform north)
    {
        root=new GameObject("Light in the air").transform;
        root.SetParent(parent,false);
        cube=Box(Vector3.one*-.5f,Vector3.one*.5f);
        var mist=Air(3);
        void Bank(Transform frame,Vector3 centre,float width,float depth)
        {
            var volume=Volume("Ground mist",frame,cube,mist);
            volume.transform.localPosition=centre;
            volume.transform.localScale=new(width,2.35f,depth);
            volume.SetActive(true);
            banks.Add(volume);
        }
        for(int i=0;i<5;i++) Bank(root,new(2+i*1.1f,.5f,-40+15*i),10,22);
        Bank(root,new(38,.5f,-22),11,9);
        Bank(north,new(74,.55f,155),26,29);
        Bank(north,new(28,.55f,151),22,8);
        Bank(north,new(31,.55f,135),21,8);
        Bank(root,new(30,.55f,-135),32,24);
        sun=Air(1);
        sun.SetVector("_Lamp",new(0,0,0,Reach));
        sunVolume=Volume("Sun in the air",root,cube,sun);
        sunVolume.transform.localScale=Vector3.one*(Reach*2);

        church=new GameObject("Church beams").transform;
        church.SetParent(north,false);
        church.localPosition=NightWatch.SurveyChurch;
        church.localRotation=Quaternion.LookRotation(NightWatch.Aisle);
        Vector3 low=new(3.3f,.1f,-5.05f),high=new(33,9.1f,5.05f);
        beams=Air(2);
        beams.SetVector("_Low",low);
        beams.SetVector("_High",high);
        beamVolume=Volume("Window beams",church,Box(low,high),beams);

        dust=new Material(Resources.Load<Shader>("OplooDust")){name="Dust"};
        dustVolume=Volume("Dust",root,many,dust);
        dustFilter=dustVolume.GetComponent<MeshFilter>();
    }

    static Material Air(float kind)
    {
        var air=new Material(Resources.Load<Shader>("OplooHaze")){name="Haze"};
        air.SetFloat("_Kind",kind);
        air.SetTexture("_Clouds",RenderSettings.skybox.GetTexture("_Clouds"));
        return air;
    }
    static GameObject Volume(string name,Transform parent,Mesh mesh,Material material)
    {
        var node=new GameObject(name);
        node.transform.SetParent(parent,false);
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        var painter=node.AddComponent<MeshRenderer>();
        painter.sharedMaterial=material;
        painter.shadowCastingMode=ShadowCastingMode.Off;
        painter.receiveShadows=false;
        painter.lightProbeUsage=LightProbeUsage.Off;
        painter.reflectionProbeUsage=ReflectionProbeUsage.Off;
        node.SetActive(false);
        return node;
    }
    static Mesh Box(Vector3 low,Vector3 high)
    {
        var corners=new Vector3[8];
        for(int i=0;i<8;i++) corners[i]=new((i&1)==0?low.x:high.x,(i&2)==0?low.y:high.y,(i&4)==0?low.z:high.z);
        var mesh=new Mesh{name="Air"};
        mesh.vertices=corners;
        mesh.triangles=new[]{0,2,1,1,2,3, 4,5,6,5,7,6, 0,1,4,1,5,4, 2,6,3,3,6,7, 0,4,2,2,4,6, 1,3,5,3,7,5};
        mesh.RecalculateBounds();
        return mesh;
    }
    static Mesh Dots(int count)
    {
        var random=new System.Random(77);
        var points=new Vector3[count*4];
        var corners=new Vector2[points.Length];
        var indices=new int[count*6];
        for(int i=0;i<count;i++)
        {
            var seed=new Vector3((float)random.NextDouble(),(float)random.NextDouble(),(float)random.NextDouble());
            for(int j=0;j<4;j++)
            {
                points[i*4+j]=seed;
                corners[i*4+j]=new(j%2*2-1,j/2*2-1);
            }
            int k=i*4,at=i*6;
            indices[at]=k;indices[at+1]=k+1;indices[at+2]=k+2;
            indices[at+3]=k+1;indices[at+4]=k+2;indices[at+5]=k+3;
        }
        var mesh=new Mesh{name="Dust"};
        mesh.vertices=points;
        mesh.uv=corners;
        mesh.triangles=indices;
        // The shader places the specks around the camera.
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*2000);
        return mesh;
    }

    // Lamps that have a visible bulb, tube or flame. Other lights only fill a room.
    void Find()
    {
        found=true;
        foreach(var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            var (air,range,edge)=light.name switch
            {
                // Street lamps along the mill road shine down. The first mill lamps hang indoors.
                "Mill lamp"=>light.range>9?(.011f,7f,.52f):(.0035f,3f,-2f),
                "Warm lamp"=>(.010f,3f,.28f),
                "Porch light"=>(.007f,3f,-2f),
                "Dusk • spill"=>(.005f,5f,-2f),
                "Stall lamp"=>(.0025f,2.4f,-2f),
                "Serving light"=>(.0035f,3f,-2f),
                "Firelight"=>(.004f,4f,-2f),
                // Candles beside the altar. The other lights in the nave have no flame.
                "Votive"=>light.range<7?(.004f,2.4f,-2f):(0f,0f,0f),
                _=>(0f,0f,0f)
            };
            if(air==0) continue;
            var lamp=new Lamp{light=light,air=air,range=Mathf.Min(range,light.range),material=Air(0)};
            lamp.material.SetVector("_Cone",new(0,-1,0,edge));
            lamp.volume=Volume("Lamp haze",root,cube,lamp.material);
            lamp.volume.transform.localScale=Vector3.one*(lamp.range*2);
            lamps.Add(lamp);
        }
    }

    bool sleeping;
    internal void Draw(Vector3 eye)
    {
        if(!found) Find();
        var level=GraphicsLevel.Current;
        if(!level.Beams && !level.Dust)
        {
            if(sleeping && banks[0].activeSelf!=level.Plain) return;
            sunVolume.SetActive(false);
            beamVolume.SetActive(false);
            dustVolume.SetActive(false);
            foreach(var lamp in lamps) lamp.volume.SetActive(false);
            // The shader leaves the mist out as well, but only after work for every pixel behind it.
            foreach(var bank in banks) bank.SetActive(!level.Plain);
            sleeping=true;
            return;
        }
        if(sleeping) foreach(var bank in banks) bank.SetActive(true);
        sleeping=false;
        float dusk=Shader.GetGlobalFloat("_OplooDusk");
        bool specks=level.Dust;
        var dots=level.SunSteps<5?few:many;
        if(dustFilter.sharedMesh!=dots) dustFilter.sharedMesh=dots;
        sunVolume.SetActive(level.Beams && level.Shadows>0);
        sunVolume.transform.position=eye;
        sun.SetColor("_Glow",Color.white*Mathf.Lerp(.0055f,.0075f,dusk));

        // Metres in the church, straight up from the floor.
        var inside=church.InverseTransformPoint(eye);
        float outside=Mathf.Max(Mathf.Abs(inside.x-18)-24,Mathf.Abs(inside.z)-14);
        float beamFade=Mathf.SmoothStep(1,0,Mathf.InverseLerp(6,22,outside));
        var pour=Color.Lerp(new(1.5f,1.5f,1.5f),new(.85f,.55f,.42f),dusk);
        beamVolume.SetActive(level.Beams && beamFade>0);
        beams.SetColor("_Glow",pour*beamFade);

        System.Array.Clear(near,0,near.Length);
        System.Array.Clear(lit,0,lit.Length);
        float worst=0;
        int slot=0,used=0;
        foreach(var lamp in lamps)
        {
            float intensity=lamp.light && lamp.light.isActiveAndEnabled?lamp.light.intensity:0;
            bool on=intensity>.05f;
            var at=on?lamp.light.transform.position:default;
            float far=on?(at-eye).sqrMagnitude:0;
            on&=far<Near*Near;
            bool draw=on && level.Beams;
            if(lamp.volume.activeSelf!=draw) lamp.volume.SetActive(draw);
            if(!on || (!draw && far>150)) continue;
            Color glow=lamp.light.color.linear*intensity;
            if(draw)
            {
                // Fixed lamps usually keep both values for the entire round.
                if(!lamp.placed || !lamp.lastPosition.Equals(at))
                {
                    lamp.volume.transform.position=at;
                    lamp.material.SetVector("_Lamp",new(at.x,at.y,at.z,lamp.range));
                    lamp.lastPosition=at;
                }
                if(!lamp.placed || !lamp.lastGlow.Equals(glow))
                {
                    lamp.material.SetColor("_Glow",glow*lamp.air);
                    lamp.lastGlow=glow;
                }
                lamp.placed=true;
            }
            if(!specks || far>150) continue;
            // Keep the four nearest lamps for the dust.
            if(used<4) slot=used++;
            else
            {
                slot=-1;
                worst=far;
                for(int i=0;i<4;i++)
                    if(lit[i].w>worst){worst=lit[i].w;slot=i;}
                if(slot<0) continue;
            }
            near[slot]=new(at.x,at.y,at.z,lamp.range);
            lit[slot]=new(glow.r*.12f,glow.g*.12f,glow.b*.12f,far);
        }
        dustVolume.SetActive(specks);
        if(!specks) return;
        Shader.SetGlobalVectorArray("_DustLamps",near);
        Shader.SetGlobalVectorArray("_DustLights",lit);
        Shader.SetGlobalMatrix("_DustChurch",church.worldToLocalMatrix);
        Shader.SetGlobalVector("_DustBeams",(Vector4)(pour*(.5f*beamFade)));
    }
}
