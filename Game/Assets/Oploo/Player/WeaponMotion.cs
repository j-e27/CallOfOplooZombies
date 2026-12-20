using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    readonly Transform[] magazines=new Transform[NightWatch.Catalogue.Length];
    Vector3 magTravel;
    // The exported models merge independent solids by material. Recover whole
    // welded islands once, so a moving magazine leaves no triangles in the gun.
    void SeparateFeed(int gun,Transform skin,Material steel)
    {
        if(gun==2 || gun==6 || gun==11) return;
        var filter=skin.GetComponentInChildren<MeshFilter>(true);
        if(!filter) return;
        var mesh=filter.sharedMesh;
        var vertices=mesh.vertices;
        var parent=new int[vertices.Length];
        int Find(int i)
        {
            while(i!=parent[i]){parent[i]=parent[parent[i]];i=parent[i];}
            return i;
        }
        var weld=new Dictionary<Vector3,int>();
        for(int i=0;i<vertices.Length;i++)
        {
            if(!weld.TryGetValue(vertices[i],out int other)) weld[vertices[i]]=other=i;
            parent[i]=other;
        }
        var tris=mesh.triangles;
        for(int i=0;i<tris.Length;i+=3)
        {
            int a=Find(tris[i]);
            parent[Find(tris[i+1])]=a;
            parent[Find(tris[i+2])]=a;
        }
        var bounds=new Dictionary<int,Bounds>();
        for(int i=0;i<vertices.Length;i++)
        {
            int id=Find(i);
            if(!bounds.TryGetValue(id,out var b)) b=new Bounds(vertices[i],Vector3.zero);
            b.Encapsulate(vertices[i]);
            bounds[id]=b;
        }
        bool pistol=gun==0 || gun==5;
        bool Feed(Bounds b)
        {
            if(NightWatch.Catalogue[gun].Key=="msmc") return b.min.y<-.12f && b.max.z<.03f && b.min.z>-.04f;
            if(pistol) return b.max.y<-.135f && b.size.x>.038f;
            if(gun==4) return b.center.z>.015f && b.min.y<-.059f && b.max.z<.11f;
            if(gun==10) return b.min.z>.055f && b.max.z<.15f && b.min.y<.01f;
            return b.min.z>.03f && b.max.z<.13f && b.min.y<-.11f;
        }
        var mag=Object.Instantiate(mesh);
        var node=magazines[gun]=Group(filter.transform,"Detachable feed",Vector3.zero);
        for(int s=0;s<mesh.subMeshCount;s++)
        {
            var body=new List<int>();var feed=new List<int>();
            foreach(int i in mesh.GetTriangles(s))
                (Feed(bounds[Find(i)])?feed:body).Add(i);
            mesh.SetTriangles(body,s,false);
            mag.SetTriangles(feed,s,false);
        }
        node.gameObject.AddComponent<MeshFilter>().sharedMesh=mag;
        var renderer=node.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials=filter.GetComponent<MeshRenderer>().sharedMaterials;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        if(pistol) Shape(node,"Magazine body",new(0,-.105f,-.024f),new(.021f,.103f,.032f),steel).localRotation=Quaternion.Euler(-13,0,0);
        Debug.Log($"Detachable feed {gun} triangles={mag.triangles.Length/3}");
    }

    void ReloadMotion(NightWatch state,int gun)
    {
        float t=state.Reload>0?1-state.Reload/state.ReloadDuration:0;
        var feed=magazines[gun];
        magTravel=Vector3.zero;
        if(!feed) return;
        float drop=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.4f,t))*
            (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.81f,t)));
        magTravel=new Vector3(-.052f*drop,-.22f,.025f)*drop;
        feed.localPosition=magTravel;
        feed.localRotation=Quaternion.Euler(6*drop,0,-13*drop);
    }

    sealed class Brass
    {
        public Transform part;
        public Vector3 velocity;
        public float life;
        public int bounces;
    }
    readonly Brass[] spent=new Brass[24];
    int nextBrass;
    Material caseMetal,hullRed;
    void Eject(int gun)
    {
        if(gun==6 || !lens) return;
        bool shell=gun==2 || gun==10;
        int slot=nextBrass++%spent.Length;
        var c=spent[slot]??=new Brass();
        if(!c.part)
        {
            c.part=Group(district,"Spent casing",Vector3.zero);
            Shape(c.part,"Body",Vector3.zero,new(.012f,.018f,.012f),caseMetal,PrimitiveType.Cylinder);
            Shape(c.part,"Rim",Vector3.down*.017f,new(.014f,.002f,.014f),caseMetal,PrimitiveType.Cylinder);
        }
        var cam=lens.transform;
        c.part.gameObject.SetActive(true);
        c.part.GetChild(0).GetComponent<Renderer>().sharedMaterial=shell?hullRed:caseMetal;
        c.part.localScale=shell?new(1.6f,1.55f,1.6f):gun==0 || gun==5?new(1,.62f,1):Vector3.one;
        c.part.SetPositionAndRotation(cam.TransformPoint(.095f,-.072f,.32f),cam.rotation*Quaternion.Euler(80,0,0));
        c.velocity=cam.right*(1.35f+.1f*(slot%7))+Vector3.up*(1.15f+.13f*(slot%5))-cam.forward*.43f;
        c.life=5;c.bounces=0;
    }
    void TickBrass(float dt)
    {
        foreach(var c in spent)
        {
            if(c==null || !c.part.gameObject.activeSelf) continue;
            if((c.life-=dt)<=0){c.part.gameObject.SetActive(false);continue;}
            if(c.bounces>=3) continue;
            c.velocity+=Physics.gravity*dt;
            var step=c.velocity*dt;
            c.part.Rotate(730*dt,240*dt,530*dt);
            if(Physics.Raycast(c.part.position,step,out var hit,step.magnitude+.007f,1,QueryTriggerInteraction.Ignore))
            {
                c.part.position=hit.point+hit.normal*.009f;
                c.velocity=Vector3.Reflect(c.velocity,hit.normal)*.36f;
                if(++c.bounces==3) c.part.rotation=Quaternion.Euler(90,nextBrass*43,0);
            }
            else c.part.position+=step;
        }
    }
}
