using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    readonly List<Light> signals=new();
    static void FloodSurface(Transform parent,string name,Vector2[] outline,float height,Material material)
    {
        var surface=Group(parent,name,Vector3.zero).gameObject;
        surface.AddComponent<MeshFilter>().sharedMesh=VillageBoundary.Surface(outline,height);
        surface.AddComponent<MeshRenderer>().sharedMaterial=material;
    }
    void Cordons(Material concrete,Material metal,Material amber,Material sack,Material water)
    {
        var anchor=Group(root,"Oploo • evacuation perimeter",Vector3.zero);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mesh=cube.GetComponent<MeshFilter>().sharedMesh;
        cube.SetActive(false);
        Object.Destroy(cube);
        var batches=new Dictionary<Material,List<CombineInstance>>();
        void Part(Material mat,Vector3 centre,Vector3 size,Quaternion rotation)
        {
            if(!batches.TryGetValue(mat,out var parts)) batches[mat]=parts=new();
            parts.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(centre,rotation,size)});
        }
        // Reuse the sculpted sacks and their local UVs throughout the flood wall.
        var bags=new[]{BagMesh(0),BagMesh(1),BagMesh(2)};
        var burlap=Resources.Load<Shader>("OplooBurlap");
        if(burlap!=null)
        {
            sack.shader=burlap;
            sack.SetFloat("_Wet",.8f);
            sack.SetTexture("_Clouds",LookClouds());
        }
        var floodBags=new List<CombineInstance>();
        batches[sack]=floodBags;
        float nextSignal=0;
        void Fence(float x,float z,float endX,float endZ,bool flood=false)
        {
            Vector3 a=new(x,0,z),v=new Vector3(endX,0,endZ)-a;
            var q=Quaternion.LookRotation(Vector3.Cross(v,Vector3.up));
            int count=Mathf.CeilToInt(v.magnitude/3.6f);
            float w=v.magnitude/count;
            var wall=Group(anchor,"Cordon",a+v*.5f);
            wall.rotation=q;
            wall.gameObject.layer=3;
            var block=wall.gameObject.AddComponent<BoxCollider>();
            block.size=new(v.magnitude+.06f,4,.46f);
            block.center=Vector3.up*2;
            for(int i=0;i<count;i++)
            {
                var p=a+v*((i+.5f)/count);
                void Piece(Material m,float dx,float h,float width,float height,float depth,float tilt=0)
                    =>Part(m,p+q*new Vector3(dx,h,0),new(width,height,depth),q*Quaternion.Euler(0,0,tilt));
                if(flood)
                {
                    int row=Mathf.Max(1,Mathf.RoundToInt(w/.6f));
                    for(int k=0;k<4;k++)
                    for(int j=0;j<row;j++)
                    {
                        float phase=i*7+j*3+k;
                        var at=p+q*new Vector3(((j+.5f)/row-.5f)*w+(k%2)*.14f,.115f+.2f*k,.035f*Mathf.Sin(phase));
                        var turn=q*Quaternion.Euler(4*Mathf.Sin(phase),8*Mathf.Cos(phase),2*Mathf.Sin(3*phase));
                        floodBags.Add(new CombineInstance{mesh=bags[(i+j+k)%3],
                            transform=Matrix4x4.TRS(at,turn,new Vector3(w/(row*.585f),1,1.35f-.09f*k))});
                    }
                }
                else
                {
                    Piece(concrete,0,.24f,w-.035f,.43f,.51f);
                    Piece(concrete,0,.66f,w-.045f,.51f,.28f);
                    Piece(metal,-w*.5f,1.3f,.09f,2.6f,.09f);
                    bool damaged=Mathf.Sin(p.x*3.47f+p.z*1.35f)>.7f;
                    if(damaged)
                    {
                        float angle=Mathf.Atan2(.31f,w*.5f)*Mathf.Rad2Deg;
                        for(int s=-1;s<=1;s+=2)
                            Piece(metal,s*w*.25f,2.305f,Mathf.Sqrt(w*w*.25f+.0961f),.055f,.065f,s*angle);
                    }
                    else Piece(metal,0,2.46f,w,.055f,.065f);
                    Piece(metal,-w*.5f,2.59f,.14f,.065f,.14f);
                    Piece(metal,-w*.5f,1.01f,.16f,.12f,.16f);
                    float diagonal=Mathf.Sqrt(w*w+1.5f*1.5f);
                    Piece(metal,0,1.69f,diagonal,.044f,.054f,(i%2==0?1:-1)*Mathf.Atan2(1.5f,w)*Mathf.Rad2Deg);
                    foreach(float end in new[]{-1f,1f})
                        Piece(concrete,end*(w*.5f-.18f),.66f,.075f,.075f,.31f);
                    for(int j=1;j<=6;j++) Piece(metal,0,.91f+j*.225f,w,.018f,.018f);
                    for(int j=1;j<14;j++)
                    {
                        float bend=damaged?1-Mathf.Abs(j-7)/7f:0;
                        Piece(metal,(j/14f-.5f)*w,1.69f-.155f*bend,.018f,1.55f-.31f*bend,.018f,bend*8);
                    }
                    for(int j=-1;j<=1;j++) Piece(amber,j*.35f,.64f,.135f,.39f,.294f,-29);
                }
                nextSignal-=w;
                if(nextSignal>0) continue;
                nextSignal+=14;

                float high=flood?1.32f:2.68f;
                Piece(metal,0,high*.5f,.126f,high,.126f);
                Piece(amber,0,high,.19f,.22f,.19f);
                var beacon=Group(anchor,"Warning",p+Vector3.up*high).gameObject.AddComponent<Light>();
                beacon.range=5;
                beacon.color=new Color(1,.17f,.028f);
                beacon.shadows=LightShadows.None;
                signals.Add(beacon);
            }
        }
        void Trace(Vector2[] outline,bool flood)
        {
            for(int i=1;i<outline.Length;i++)
            {
                var a=outline[i-1];var b=outline[i];
                Fence(a.x,a.y,b.x,b.y,flood);
            }
        }
        Trace(VillageBoundary.Bank,true);
        Trace(VillageBoundary.Street,false);
        Fence(-3,-37.4f,-1,-37.4f);
        Fence(3,-37.4f,4,-37.4f);
        Fence(-3,-12.6f,-1,-12.6f);
        Fence(3,-12.6f,7,-12.6f);
        water.shader=Resources.Load<Shader>("OplooFlood");
        water.SetTexture("_Clouds",RenderSettings.skybox.GetTexture("_Clouds"));
        var outside=new List<Vector2>(VillageBoundary.Bank);
        outside.AddRange(new Vector2[]{new(6,-40),new(8,-53),new(51,-57),
            new(51,-113),new(-79,-113),new(-79,-38),new(-12,-38)});
        FloodSurface(anchor,"Floodplain",outside.ToArray(),.29f,water);
        foreach(var pair in batches)
        {
            var t=Group(anchor,pair.Key.name,Vector3.zero);
            var result=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            result.CombineMeshes(pair.Value.ToArray());
            if(pair.Key==sack) foreach(var bag in bags) Object.Destroy(bag);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=result;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
        }
    }
}
