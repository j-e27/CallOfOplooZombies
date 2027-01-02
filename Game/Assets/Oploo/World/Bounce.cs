using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// Sunlight that bounces off streets and walls into the shade. The sun hardly moves, so this is worked out
// once per village: in the first seconds of a match rays go out from a grid of points, a few hundred points
// per frame, through the colliders and not through the graphics card. OplooBounce.shader then lights the
// finished picture with the result in one go. URP can follow this light as well, but that makes the game
// lose some graphics cards.
internal sealed class Bounce
{
    // The closed-off village, in metres, and the distance between two points of the grid.
    static readonly Vector3 low=new(-64,.5f,-82),step=new(2,1.7f,2);
    const int Wide=76,High=6,Deep=78,Rays=32,Batch=192;
    // Halfway between the sun of the day (18 degrees high) and that of the night (8).
    static readonly Vector3 sun=Quaternion.Euler(15,-40,0)*Vector3.back;
    // How much light comes back from the ground, walls and roofs.
    static readonly Vector3 street=new(.27f,.23f,.19f),brick=new(.34f,.21f,.15f),tiles=new(.19f,.11f,.09f);

    readonly GameObject volume;
    readonly MeshRenderer painter;
    readonly Material material;
    readonly Texture3D light,lean;
    readonly Color[] lights=new Color[Wide*High*Deep],leans=new Color[Wide*High*Deep];
    readonly Vector3[] ways=new Vector3[Rays];
    int next=-1,wait;
    float shown;
    double spent;

    internal Bounce(Transform parent)
    {
        for(int i=0;i<Rays;i++)
        {
            // Evenly spread over all directions.
            float y=1-(i+.5f)*2/Rays,around=i*2.39996f,r=Mathf.Sqrt(1-y*y);
            ways[i]=new(Mathf.Cos(around)*r,y,Mathf.Sin(around)*r);
        }
        Texture3D Grid(string name)=>new(Wide,High,Deep,TextureFormat.RGBAHalf,false){name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
        light=Grid("Bounced light");
        lean=Grid("Where bounced light comes from");
        material=new Material(Resources.Load<Shader>("OplooBounce")){name="Bounced light"};
        material.SetTexture("_Light",light);
        material.SetTexture("_Lean",lean);
        var size=new Vector3(Wide*step.x,High*step.y,Deep*step.z);
        // Values lie in the middle of a cell.
        material.SetVector("_Corner",low-step*.5f);
        material.SetVector("_Size",size);
        // One triangle over the whole screen. The shader works out where in the village every pixel lies.
        var mesh=new Mesh{name="Screen"};
        mesh.vertices=new Vector3[]{new(-1,-1),new(-1,3),new(3,-1)};
        mesh.triangles=new[]{0,1,2};
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*2000);
        volume=new GameObject("Bounced light");
        volume.transform.SetParent(parent,false);
        volume.AddComponent<MeshFilter>().sharedMesh=mesh;
        painter=volume.AddComponent<MeshRenderer>();
        painter.sharedMaterial=material;
        painter.shadowCastingMode=ShadowCastingMode.Off;
        painter.receiveShadows=false;
        painter.lightProbeUsage=LightProbeUsage.Off;
        painter.reflectionProbeUsage=ReflectionProbeUsage.Off;
        volume.SetActive(false);
        Restart();
        // Only for the eyes of the player: reflections and small pictures have no depth to go by.
        RenderPipelineManager.beginCameraRendering+=Before;
    }
    Camera eye;
    void Before(ScriptableRenderContext context,Camera camera)
    {
        if(!painter){RenderPipelineManager.beginCameraRendering-=Before;return;}
        painter.enabled=camera==eye;
    }

    // The village has changed shape.
    internal void Restart(){next=0;wait=5;shown=0;spent=0;}

    internal void Draw(Camera lens)
    {
        eye=lens;
        bool on=GraphicsLevel.Bounces;
        if(on && next>=0 && wait--<=0) Gather();
        if(on && next<0 && shown<1)
        {
            shown=Mathf.MoveTowards(shown,1,Time.deltaTime*.5f);
            material.SetFloat("_Strength",shown*1.5f);
        }
        on&=shown>0;
        if(volume.activeSelf!=on) volume.SetActive(on);
    }

    void Gather()
    {
        double begun=Time.realtimeSinceStartupAsDouble;
        int points=Mathf.Min(Batch,lights.Length-next),count=points*Rays;
        var look=new QueryParameters(1,false,QueryTriggerInteraction.Ignore,true);
        using var rays=new NativeArray<RaycastCommand>(count,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
        using var hits=new NativeArray<RaycastHit>(count,Allocator.TempJob);
        var write=rays;
        for(int i=0;i<points;i++)
        {
            int n=next+i;
            var at=low+new Vector3(n%Wide*step.x,n/Wide%High*step.y,n/(Wide*High)*step.z);
            for(int k=0;k<Rays;k++) write[i*Rays+k]=new RaycastCommand(at,ways[k],look,24);
        }
        RaycastCommand.ScheduleBatch(rays,hits,128,1).Complete();
        // From everything that was hit back to the sun.
        using var back=new NativeArray<RaycastHit>(count,Allocator.TempJob);
        for(int i=0;i<count;i++)
        {
            var hit=hits[i];
            var normal=Toward(hit.normal,ways[i%Rays]);
            bool faces=Vector3.Dot(normal,sun)>.02f;
            write[i]=new RaycastCommand(hit.point+normal*.05f,sun,look,faces?90:0);
        }
        RaycastCommand.ScheduleBatch(rays,back,128,1).Complete();
        for(int i=0;i<points;i++)
        {
            var sum=Vector3.zero;
            var from=Vector3.zero;
            for(int k=0;k<Rays;k++)
            {
                int n=i*Rays+k;
                // A ray that meets nothing leaves everything at zero, also the direction of the surface.
                var hit=hits[n];
                if(hit.normal.sqrMagnitude<.5f || back[n].normal.sqrMagnitude>.5f) continue;
                var normal=Toward(hit.normal,ways[k]);
                float falls=Vector3.Dot(normal,sun);
                if(falls<=.02f) continue;
                var colour=(normal.y<.35f?brick:hit.point.y>2.2f?tiles:street)*falls;
                sum+=colour;
                from+=ways[k]*(.2126f*colour.x+.7152f*colour.y+.0722f*colour.z);
            }
            lights[next+i]=new Color(sum.x/Rays,sum.y/Rays,sum.z/Rays);
            from*=2f/Rays;
            leans[next+i]=new Color(from.x,from.y,from.z);
        }
        next+=points;
        spent+=Time.realtimeSinceStartupAsDouble-begun;
        if(next<lights.Length) return;
        next=-1;
        light.SetPixels(lights);light.Apply(false);
        lean.SetPixels(leans);lean.Apply(false);
        int warm=0;
        float most=0;
        foreach(var c in lights){if(c.r>.004f) warm++;most=Mathf.Max(most,c.r);}
        Debug.Log($"Bounced light points={lights.Length} reached={warm} most={most:F3} work={spent*1000:F0} ms in {Mathf.CeilToInt((float)lights.Length/Batch)} frames");
    }
    static Vector3 Toward(Vector3 normal,Vector3 way)=>Vector3.Dot(normal,way)>0?-normal:normal;
}
