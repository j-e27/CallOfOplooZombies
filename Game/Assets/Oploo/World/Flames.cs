using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Street fires for the abandoned convoy on Grotestraat. Rainfall bakes low-poly flame
// wisps into its air mesh (uv1.z == kind 2); those triangles are filtered out of a runtime
// copy of that mesh and replaced by camera-facing additive flame cards and one ember light
// per burning wreck. Positions follow CompactVillage: the far wreck is moved by Shift in
// the compact (survival) street and the mid-street wrecks disappear with their geometry.
public sealed partial class WatchView
{
    // Same wrecks as Editor/StreetWrecks.cs (Car position, yaw, van). The baked fires and
    // this file both sit on the bonnet: local (0, 1.11, 1.75) from the car centre.
    static readonly (Vector3 at,float yaw,bool van)[] Burning={
        (new(-1.6f,.04f,-22.3f),-12,true),
        (new(14,.05f,-32.2f),78,false),
        (new(-1f,.03f,22),17,false),
        (new(9f,.03f,54),-7,true),
        (new(7f,.03f,94),14,false),
        (new(20f,.03f,124),-22,false),
        (new(-31,.04f,-69),-48,false),
        (new(-9f,.04f,-47),-17,false)};

    Transform flameHolder,flameCamera;
    Transform[] wrecks;
    Light[] embers;
    float[] emberPeak;
    Vector3[] flameBase;
    MeshFilter streetProbe,airFilter;
    Mesh streetFull,airFull,airCompact;
    bool flamesReady,flamesPlaced,flamesCompact;

    // Called once from the WatchView constructor, after `root` exists.
    void BuildFlames()
    {
        if(flamesReady) return;
        flamesReady=true;
        HideBakedFlames();
        var probe=GameObject.Find("Village street detail/Amber");
        if(probe!=null)
        {
            streetProbe=probe.GetComponent<MeshFilter>();
            if(streetProbe!=null) streetFull=streetProbe.sharedMesh;
        }
        var camera=Camera.main;
        if(camera!=null) flameCamera=camera.transform;
        flameHolder=new GameObject("Wreck fires").transform;
        if(root!=null) flameHolder.SetParent(root,false);
        else flameHolder.gameObject.SetActive(false);
        var shader=Resources.Load<Shader>("OplooFlame");
        if(shader==null) return;
        var material=new Material(shader){name="Wreck flame"};
        var quads=new[]{QuadMesh("Flame body",0),QuadMesh("Flame core",1),QuadMesh("Flame lick",2)};
        wrecks=new Transform[Burning.Length];
        embers=new Light[Burning.Length];
        emberPeak=new float[Burning.Length];
        flameBase=new Vector3[Burning.Length];
        for(int i=0;i<Burning.Length;i++)
        {
            var (at,yaw,van)=Burning[i];
            var basePos=at+Quaternion.Euler(0,yaw,0)*new Vector3(0,1.11f,1.75f);
            flameBase[i]=basePos;
            float s=van?1.14f:1f;
            var fire=new GameObject("Burning wreck "+i).transform;
            fire.SetParent(flameHolder,false);
            fire.position=basePos;
            wrecks[i]=fire;
            Layer(fire,"Body",quads[0],material,new Vector3(0,1.02f*s,0),new Vector3(1.62f*s,2.2f*s,1));
            Layer(fire,"Core",quads[1],material,new Vector3(0,.6f*s,0),new Vector3(.86f*s,1.42f*s,1));
            Layer(fire,"Lick west",quads[2],material,new Vector3(-.44f*s,.48f*s,0),new Vector3(.72f*s,1.24f*s,1));
            Layer(fire,"Lick east",quads[2],material,new Vector3(.46f*s,.4f*s,0),new Vector3(.66f*s,1.06f*s,1));
            var ember=new GameObject("Wreck ember "+i).AddComponent<Light>();
            ember.transform.SetParent(flameHolder,false);
            ember.transform.position=basePos+Vector3.up*.55f;
            ember.color=new Color(1,.36f,.09f);
            ember.range=van?8.5f:7f;
            ember.intensity=emberPeak[i]=van?3.4f:2.9f;
            ember.shadows=LightShadows.None;
            embers[i]=ember;
        }
    }

    // Called every frame from WatchView.Draw. Allocates nothing.
    public void DrawFlames(float time)
    {
        if(!flamesReady || flameHolder==null) return;
        if(flameHolder.parent==null && root!=null) flameHolder.SetParent(root,false);
        if(!flameHolder.gameObject.activeSelf) flameHolder.gameObject.SetActive(true);
        if(flameCamera==null && Camera.main!=null) flameCamera=Camera.main.transform;
        bool compact=streetProbe!=null && streetProbe.sharedMesh!=streetFull;
        if(airFilter!=null && airFull!=null && airCompact!=null)
        {
            var want=compact?airCompact:airFull;
            if(airFilter.sharedMesh!=want) airFilter.sharedMesh=want;
        }
        if(wrecks==null) return;
        if(!flamesPlaced || compact!=flamesCompact) PlaceFlames(compact);
        Quaternion facing=flameCamera!=null?flameCamera.rotation:(actor!=null?actor.rotation:Quaternion.identity);
        float glow=Mathf.Lerp(.28f,1f,Mathf.Clamp01(Shader.GetGlobalFloat("_OplooDusk")));
        for(int i=0;i<wrecks.Length;i++)
        {
            var fire=wrecks[i];
            if(!fire.gameObject.activeSelf) continue;
            fire.rotation=facing;
            embers[i].intensity=emberPeak[i]*glow*(1f+.13f*Mathf.Sin(time*8.3f+i*1.9f)+.07f*Mathf.Sin(time*19.7f+i*3.1f));
        }
    }

    void PlaceFlames(bool compact)
    {
        flamesPlaced=true;
        flamesCompact=compact;
        for(int i=0;i<wrecks.Length;i++)
        {
            float z=Burning[i].at.z;
            bool hidden=compact && z> -3 && z<107;            // compact street drops this stretch
            bool shifted=compact && z>=107;                   // far wreck travels with CompactVillage.Shift
            var basePos=flameBase[i]+(shifted?CompactVillage.Shift:Vector3.zero);
            wrecks[i].gameObject.SetActive(!hidden);
            wrecks[i].position=basePos;
            embers[i].gameObject.SetActive(!hidden);
            embers[i].transform.position=basePos+Vector3.up*.55f;
        }
    }

    // Rainfall's "Dusk • pooled water and air" mesh holds puddles, smoke, flame wisps,
    // glow sprites and mist in one renderer (uv1 = w, h, kind, seed). Only the flame wisps
    // (kind 2) are removed; the rest of the batch stays. In the compact street the smoke of
    // the removed mid-street wreck goes too, and a second copy covers that variant.
    void HideBakedFlames()
    {
        var air=GameObject.Find("Dusk • pooled water and air");
        if(air==null) return;
        airFilter=air.GetComponent<MeshFilter>();
        if(airFilter==null || airFilter.sharedMesh==null) return;
        var source=airFilter.sharedMesh;
        airFull=StripBakedFire(source,false);
        airCompact=StripBakedFire(source,true);
        airFilter.sharedMesh=airFull;
    }

    static Mesh StripBakedFire(Mesh source,bool compact)
    {
        var copy=Object.Instantiate(source);
        copy.name=source.name+(compact?" (compact, no baked fire)":" (no baked fire)");
        var uv=new List<Vector4>();
        copy.GetUVs(1,uv);
        if(uv.Count!=copy.vertexCount) return copy;
        var vertices=copy.vertices;
        var triangles=copy.triangles;
        var kept=new List<int>(triangles.Length);
        for(int i=0;i<triangles.Length;i+=3)
        {
            float kind=uv[triangles[i]].z;
            bool drop=kind>1.5f && kind<2.5f;
            if(!drop && compact && kind>.5f && kind<1.5f)
            {
                float z=(vertices[triangles[i]].z+vertices[triangles[i+1]].z+vertices[triangles[i+2]].z)/3f;
                drop=z> -3 && z<107;
            }
            if(drop) continue;
            kept.Add(triangles[i]);kept.Add(triangles[i+1]);kept.Add(triangles[i+2]);
        }
        copy.SetTriangles(kept,0);
        copy.bounds=source.bounds;
        return copy;
    }

    static Mesh QuadMesh(string name,int layer)
    {
        var mesh=new Mesh{name=name};
        mesh.SetVertices(new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0)});
        mesh.SetUVs(0,new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(0,1),new Vector2(1,1)});
        var tag=new Vector4(0,layer,0,0);
        mesh.SetUVs(1,new List<Vector4>{tag,tag,tag,tag});
        mesh.SetTriangles(new[]{0,2,1,1,2,3},0);
        mesh.bounds=new Bounds(Vector3.zero,new Vector3(1,1,.01f));
        return mesh;
    }

    static void Layer(Transform parent,string name,Mesh mesh,Material material,Vector3 position,Vector3 size)
    {
        var card=new GameObject(name);
        card.transform.SetParent(parent,false);
        card.transform.localPosition=position;
        card.transform.localScale=size;
        card.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=card.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }
}
