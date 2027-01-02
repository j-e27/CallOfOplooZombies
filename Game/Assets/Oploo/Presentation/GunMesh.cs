using System.Collections.Generic;
using System.IO;
using UnityEngine;

// A weapon as built by tools/weapons/build_weapons.py: one mesh per moving part, named anchors
// and one texture set. Metres, muzzle on +Z, origin on the bore line above the trigger.
internal sealed class GunMesh
{
    internal readonly Dictionary<string,Mesh> parts=new();
    internal readonly Dictionary<string,Vector3> anchors=new();
    internal readonly Material material;
    internal readonly Bounds bounds;

    static readonly Dictionary<string,GunMesh> all=new();
    static Material glass;
    // The glowing charge of the Ray Gun, plain and Pack-a-Punched, then the same for the wind in the Klap v/d molenwiek.
    // WatchView paints all four.
    internal static Material[] charge;
    internal static bool Glows(string part)=>part.StartsWith("charge",System.StringComparison.Ordinal);
    internal static Material Charge(string part,bool packed)=>charge[(part.StartsWith("chargewind",System.StringComparison.Ordinal)?2:0)+(packed?1:0)];
    internal static GunMesh Get(string key)
    {
        if(!all.TryGetValue(key,out var gun) || !gun.material) all[key]=gun=new GunMesh(key);
        return gun;
    }

    // The shared material of everything held in the hands, with one texture set.
    internal static Material Surface(string key)
    {
        var skin=new Material(Resources.Load<Material>("Arms/Gun")){name=key};
        skin.SetTexture("_BaseMap",Resources.Load<Texture2D>("Arms/"+key+"_albedo"));
        skin.SetTexture("_BumpMap",Resources.Load<Texture2D>("Arms/"+key+"_normal"));
        var mask=Resources.Load<Texture2D>("Arms/"+key+"_mask");
        skin.SetTexture("_MetallicGlossMap",mask);
        skin.SetTexture("_OcclusionMap",mask);
        return skin;
    }

    internal readonly Dictionary<Mesh,Vector3[]> outlines=new();
    GunMesh(string key)
    {
        if(!glass)
        {
            glass=new Material(Resources.Load<Material>("Arms/Glass"));
            var tint=glass.color;
            tint.a*=.55f;
            glass.color=tint;
        }
        material=Surface(key);
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Arms/"+key).bytes));
        Vector3 V()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        if(new string(file.ReadChars(4))!="OPW1") throw new InvalidDataException(key);
        for(int n=file.ReadInt32();n>0;n--)
        {
            string name=file.ReadString();
            int count=file.ReadInt32();
            var index=new int[file.ReadInt32()];
            var points=new Vector3[count];
            var normals=new Vector3[count];
            var uv=new Vector2[count];
            for(int i=0;i<count;i++){points[i]=V();normals[i]=V();uv[i]=new(file.ReadSingle(),file.ReadSingle());}
            for(int i=0;i<index.Length;i++) index[i]=file.ReadUInt16();
            var mesh=new Mesh{name=key+" "+name};
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(index,0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if(parts.Count==0) bounds=mesh.bounds;
            else bounds.Encapsulate(mesh.bounds);
            // The menu frames a loose attachment by its real outline.
            if(key=="kit") outlines[mesh]=points;
            mesh.UploadMeshData(true);
            parts[name]=mesh;
        }
        for(int n=file.ReadInt32();n>0;n--)
        {
            string name=file.ReadString();
            anchors[name]=V();
        }
    }

    // The side view of a gun as a grid: one cell per step along the barrel and upwards, true where there is metal.
    internal static bool[,] Side(string key,Bounds bounds,float step,int margin)
    {
        int wide=Mathf.CeilToInt(bounds.size.z/step)+2*margin,high=Mathf.CeilToInt(bounds.size.y/step)+2*margin;
        var grid=new bool[wide,high];
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Arms/"+key).bytes));
        file.ReadChars(4);
        for(int n=file.ReadInt32();n>0;n--)
        {
            string name=file.ReadString();
            int count=file.ReadInt32();
            var index=new int[file.ReadInt32()];
            var at=new Vector2[count];
            for(int i=0;i<count;i++)
            {
                file.ReadSingle();
                float y=file.ReadSingle(),z=file.ReadSingle();
                at[i]=new((z-bounds.min.z)/step+margin,(y-bounds.min.y)/step+margin);
                file.BaseStream.Position+=20;
            }
            for(int i=0;i<index.Length;i++) index[i]=file.ReadUInt16();
            if(name.Contains("shell") || Glows(name)) continue;
            for(int i=0;i<index.Length;i+=3)
            {
                Vector2 a=at[index[i]],b=at[index[i+1]],c=at[index[i+2]];
                float area=(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
                if(Mathf.Abs(area)<1e-5f) continue;
                int x0=Mathf.Max(0,(int)Mathf.Min(a.x,b.x,c.x)),x1=Mathf.Min(wide-1,(int)Mathf.Max(a.x,b.x,c.x));
                int y0=Mathf.Max(0,(int)Mathf.Min(a.y,b.y,c.y)),y1=Mathf.Min(high-1,(int)Mathf.Max(a.y,b.y,c.y));
                for(int x=x0;x<=x1;x++) for(int y=y0;y<=y1;y++)
                {
                    if(grid[x,y]) continue;
                    float px=x+.5f,py=y+.5f;
                    float u=((b.x-px)*(c.y-py)-(b.y-py)*(c.x-px))/area,v=((c.x-px)*(a.y-py)-(c.y-py)*(a.x-px))/area;
                    // A little wide, so that thin parts do not fall between the cells.
                    grid[x,y]=u> -.05f && v> -.05f && u+v<1.05f;
                }
            }
        }
        return grid;
    }

    internal Vector3 At(string anchor,Vector3 otherwise=default)=>anchors.TryGetValue(anchor,out var p)?p:otherwise;

    internal Transform Part(Transform parent,string name)
    {
        var part=new GameObject(name).transform;
        part.SetParent(parent,false);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh=parts[name];
        var skin=part.gameObject.AddComponent<MeshRenderer>();
        skin.sharedMaterial=name=="lens" || name.EndsWith("Glass")?glass:Glows(name)?Charge(name,false):material;
        skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return part;
    }

    // Machines are stored at a quarter of their size, with fronts at -Z.
    internal Transform Machine(Transform parent,string name,Material paint=null,bool shadow=true)
    {
        var part=Part(parent,name);
        part.localScale=Vector3.one*4;
        var skin=part.GetComponent<MeshRenderer>();
        if(paint) skin.sharedMaterial=paint;
        if(shadow && (name is "body" or "paint" or "lever" or "rotor")) skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
        return part;
    }

    // The surface of this model in another colour, for parts that are white underneath.
    internal Material Dyed(Color colour)
    {
        var dyed=new Material(material);
        dyed.SetColor("_BaseColor",colour);
        return dyed;
    }

    // Gold, the last two challenges on each page, and the mastery collection.
    internal static bool Glitters(int id)=>id==3 || id>=34 || id>=4 && (id-4)%6>=4;

    Material[] FinishLayers(int id)
    {
        var baseCoat=Finish(id);
        if(!Glitters(id)) return new[]{baseCoat};
        var shine=new Material(Resources.Load<Shader>("OplooGlint"));
        Color tint=id==3?SaveData.Colours[id]:SaveData.Camos[id-4].light;
        shine.SetColor("_Tint",Color.Lerp(tint,Color.white,.32f));
        shine.SetFloat("_Strength",id>=38?1.35f:id>=34?1f:.72f);
        return new[]{baseCoat,shine};
    }

    Material Finish(int id)
    {
        if(id<4) return Dyed(SaveData.Colours[id]);
        var skin=new Material(material);
        skin.SetTexture("_BaseMap",SaveData.Camos[id-4].Pattern);
        // Keep the authored normal, wear and metal masks aligned to the receiver.
        skin.SetTextureScale("_BaseMap",Vector2.one);
        skin.SetFloat("_Smoothness",id>=34?.93f:.74f);
        return skin;
    }

    // Steel and light of a gun from the Pack-a-Punch. The light is a second pass over the same mesh.
    Material[] plainSkin,packedSkin;
    static Material veins;
    // A wonder weapon only changes the colour of its charge.
    readonly Material[][] unlocks=new Material[4+SaveData.Camos.Length][];
    internal void Dress(Transform model,bool packed,bool wonder,int finish=0)
    {
        plainSkin??=new[]{material};
        if(packed && !wonder && packedSkin==null)
        {
            if(!veins) veins=new Material(Resources.Load<Shader>("OplooPacked"));
            packedSkin=new[]{Dyed(new Color(.45f,.52f,.95f)),veins};
        }
        foreach(Transform part in model)
        {
            if(!parts.ContainsKey(part.name) || !part.TryGetComponent<MeshRenderer>(out var skin)) continue;
            if(Glows(part.name)) skin.sharedMaterial=Charge(part.name,packed);
            else if(!wonder && skin.sharedMaterial!=glass) skin.sharedMaterials=packed?packedSkin:finish==0?plainSkin:
                (unlocks[finish]??=FinishLayers(finish));
        }
    }

    // Every part as a child of a new object. A loose shell stays hidden until a reload shows it.
    internal Transform Build(Transform parent,string label)
    {
        var model=new GameObject(label).transform;
        model.SetParent(parent,false);
        foreach(string name in parts.Keys)
        {
            var part=Part(model,name);
            if(name=="round") part.gameObject.SetActive(false);
        }
        return model;
    }
}
