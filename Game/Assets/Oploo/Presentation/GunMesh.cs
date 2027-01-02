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

    static Texture2D diamond;
    internal static Texture2D DiamondPattern
    {
        get
        {
            if(diamond) return diamond;
            // Stagger the stones. Each has a table, eight crown facets and a silver setting.
            const int size=1024,step=32;
            var pixels=new Color32[size*size];
            Color ice=new Color32(178,233,255,255),violet=new Color32(202,189,255,255);
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                int row=y/step,u=(x+(row%2)*step/2)%size,col=u/step;
                float a=(u%step+.5f)*2/step-1,b=(y%step+.5f)*2/step-1;
                float radius=Mathf.Max(Mathf.Max(Mathf.Abs(a),Mathf.Abs(b)),.7071f*(Mathf.Abs(a)+Mathf.Abs(b)));
                int face=Mathf.FloorToInt(Mathf.Atan2(b,a)*4/Mathf.PI+8.5f)%8;
                int seed=(col*73+row*97+row*col*17)&255;
                float sparkle=((seed+face*107)&255)/255f;
                Color stone=Color.Lerp(ice,violet,((seed+face*53)&255)/255f);
                Color c=radius>.95f?new Color(.14f,.22f,.33f):
                    radius>.85f?Color.white:radius<.41f?Color.Lerp(ice,Color.white,seed/255f):
                    sparkle>.72f?Color.white:stone*(.36f+sparkle*.85f);
                c.a=1;
                pixels[y*size+x]=c;
            }
            diamond=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Diamond",filterMode=FilterMode.Trilinear,anisoLevel=4};
            diamond.SetPixels32(pixels);
            diamond.Apply(true,true);
            return diamond;
        }
    }

    Material[] FinishLayers(int id)
    {
        var baseCoat=Finish(id);
        var rear=At("rear",Vector3.up);
        var front=At("front",rear);
        var sights=new Vector4(rear.y,rear.z,front.y,front.z);
        if(id>=4 && !Glitters(id)) return new[]{baseCoat};
        if(id is 1 or 2 or 3 or SaveData.Diamond)
        {
            var polish=new Material(Resources.Load<Shader>("OplooJewels"));
            polish.SetTexture("_BumpMap",material.GetTexture("_BumpMap"));
            polish.SetTexture("_Mask",material.GetTexture("_OcclusionMap"));
            polish.SetFloat("_Diamond",id==SaveData.Diamond?1:0);
            polish.SetFloat("_Gold",id==3?1:0);
            polish.SetVector("_Sights",sights);
            var grip=At("grip",Vector3.down);
            float slope=Mathf.Tan(At("gripangle").y*1000*Mathf.Deg2Rad);
            polish.SetVector("_Grip",new Vector4(grip.y,grip.z,slope,At("gripsize").y+.007f));
            polish.SetFloat("_Butt",bounds.min.z+.008f);
            polish.SetColor("_Metal",id switch{
                1=>new Color(.94f,.52f,.33f),
                2=>new Color(.23f,.47f,.92f),
                _=>new Color(1f,.685f,.145f)
            });
            float muzzle=At("muzzle",Vector3.forward).z;
            polish.SetFloat("_Barrel",muzzle-Mathf.Clamp(muzzle*.24f,.012f,.106f));
            polish.SetFloat("_Rail",At("optic",Vector3.up).y+.003f);
            return new[]{baseCoat,polish};
        }
        var shine=new Material(Resources.Load<Shader>("OplooGlint"));
        var pattern=SaveData.Camos[id-4];
        shine.SetTexture("_Pattern",pattern.Pattern);
        shine.SetFloat("_Style",pattern.style);
        shine.SetVector("_Sights",sights);
        Color tint=pattern.light;
        shine.SetColor("_Tint",Color.Lerp(tint,Color.white,.32f));
        shine.SetFloat("_Strength",id>=38?1.35f:id>=34?1f:.72f);
        return new[]{baseCoat,shine};
    }

    Material Finish(int id)
    {
        if(id is 1 or 2 or 3 or SaveData.Diamond)
        {
            // A tint over black steel disappears in shadow. Replace the albedo only,
            // retaining the model's normal, occlusion and metallic maps.
            var coat=Dyed(id==SaveData.Diamond?new Color(.76f,.83f,.95f):SaveData.Colours[id]);
            coat.SetTexture("_BaseMap",Texture2D.whiteTexture);
            coat.SetFloat("_Smoothness",.88f);
            return coat;
        }
        if(id==0) return material;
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
    readonly Material[][] unlocks=new Material[SaveData.Diamond+1][];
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
            else if(!wonder && skin.sharedMaterial!=glass)
            {
                bool control=part.name is "handle" or "bolt" or "trigger" or "hammer" or "round";
                int coat=finish;
                if(control) coat=finish==SaveData.Diamond?3:0;
                skin.sharedMaterials=packed?packedSkin:coat==0?plainSkin:(unlocks[coat]??=FinishLayers(coat));
            }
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
