using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class OplooBuild
{
    static readonly Dictionary<string,List<Vector3>> details = new();
    // Authored vertex streams for the merged detail batches. Positions stay in
    // `details`; these run parallel (appended in the same order) so smooth crown
    // normals, mound domes and UV-mapped leaf cards survive the triangle-soup merge.
    static readonly Dictionary<string,List<Vector3>> authoredNormals = new();
    static readonly Dictionary<string,List<Vector2>> authoredUV = new();
    static int foliageCardCount;
    static readonly Vector3 up=Vector3.up;

    struct FoliageSpec
    {
        public int tile;
        public string tint;
        public float wind,speed,ramp,translucency,spec,cutoff;
    }

    // Cards share FoliageCards.png (2x2 atlas, UV origin bottom-left):
    // 0 broadleaf, 1 hedge spray, 2 grass tuft, 3 blossom cluster.
    static readonly Dictionary<string,FoliageSpec> foliageSpecs = new()
    {
        // Tints are darkened/desaturated so card albedo matches the Hedge / Leaf core crowns
        // instead of glowing bright green; low translucency keeps the backlight in check.
        // SurfaceBake solves the core tints (Leaf 97e97b, Hedge 78cf7e) against these same cards.
        {"OplooFoliage",      new FoliageSpec{tile=0,tint="aeb698",wind=.075f,speed=.55f,ramp=9f,  translucency=.28f,spec=.06f,cutoff=.36f}},
        {"OplooFoliageHedge", new FoliageSpec{tile=1,tint="c2c9ac",wind=.034f,speed=.7f, ramp=2.4f,translucency=.16f,spec=.03f,cutoff=.40f}},
        {"OplooFoliageGrass", new FoliageSpec{tile=2,tint="a8b294",wind=.03f, speed=1.15f,ramp=.65f,translucency=.14f,spec=.02f,cutoff=.36f}},
        {"OplooFlowersIvory", new FoliageSpec{tile=3,tint="ddd6c2",wind=.022f,speed=1f,  ramp=.8f, translucency=.16f,spec=.02f,cutoff=.3f}},
        {"OplooFlowersAmber", new FoliageSpec{tile=3,tint="dcb052",wind=.022f,speed=1f,  ramp=.8f, translucency=.16f,spec=.02f,cutoff=.3f}},
        {"OplooFlowersRug",   new FoliageSpec{tile=3,tint="ad584d",wind=.022f,speed=1f,  ramp=.8f, translucency=.16f,spec=.02f,cutoff=.3f}},
    };

    static List<Vector3> Batch(string name)
    {
        if(!details.TryGetValue(name,out var list)) details.Add(name,list=new List<Vector3>());
        return list;
    }

    // Pads the authored normal stream with zero placeholders up to the current
    // vertex count and hands back the list to append into. Zero means "keep the
    // flat normal from RecalculateNormals".
    static List<Vector3> AlignNormals(string mat)
    {
        var verts=Batch(mat);
        if(!authoredNormals.TryGetValue(mat,out var normals)) authoredNormals.Add(mat,normals=new List<Vector3>());
        while(normals.Count<verts.Count) normals.Add(Vector3.zero);
        return normals;
    }

    static List<Vector2> AlignUV(string mat)
    {
        var verts=Batch(mat);
        if(!authoredUV.TryGetValue(mat,out var uvs)) authoredUV.Add(mat,uvs=new List<Vector2>());
        while(uvs.Count<verts.Count) uvs.Add(Vector2.zero);
        return uvs;
    }

    static void ProjectUV(Mesh mesh)
    {
        var v=mesh.vertices;
        var normals=mesh.normals;
        var uv=new Vector2[v.Length];
        for(int i=0;i<v.Length;i++)
        {
            var n=normals[i];
            uv[i]=.5f*(Mathf.Abs(n.y)>.45f ? (Mathf.Abs(n.x)>Mathf.Abs(n.z)
                ? new Vector2(v[i].z,v[i].x) : new Vector2(v[i].x,v[i].z))
                : new Vector2(Mathf.Abs(n.x)>Mathf.Abs(n.z)?v[i].z:v[i].x,v[i].y));
        }
        mesh.uv=uv;
        mesh.RecalculateTangents();
    }

    // Width and height are oriented vectors. Their cross product faces outward.
    static void Panel(string mat,Vector3 centre,Vector3 width,Vector3 height)
    {
        var a=centre-(width+height)*.5f;
        var list=Batch(mat);
        list.Add(a); list.Add(a+width); list.Add(a+width+height);
        list.Add(a); list.Add(a+width+height); list.Add(a+height);
    }

    static void Box(string mat,Vector3 c,Vector3 x,Vector3 y,Vector3 z)
    {
        Panel(mat,c+z/2,x,y); Panel(mat,c-z/2,-x,y);
        Panel(mat,c+x/2,y,z); Panel(mat,c-x/2,-y,z);
        Panel(mat,c+y/2,z,x); Panel(mat,c-y/2,-z,x);
    }

    // Triangle wound so its face normal agrees with `outward`.
    static void Tri(string mat,Vector3 a,Vector3 b,Vector3 c,Vector3 outward)
    {
        if(Vector3.Dot(Vector3.Cross(b-a,c-a),outward)<0) (b,c)=(c,b);
        var list=Batch(mat);
        list.Add(a); list.Add(b); list.Add(c);
    }

    static void Facade(long id,List<Vector3> v,int end)
    {
        bool church=id==1702100000004500;
        bool mill=id==1702100000003679;
        var done=new HashSet<Vector3>();
        for(int i=0;i<end;i+=3)
        {
            var normal=Vector3.Cross(v[i+1]-v[i],v[i+2]-v[i]).normalized;
            if(Mathf.Abs(normal.y)>.01f || normal.sqrMagnitude<.9f) continue;
            var axis=Vector3.Cross(up,normal);
            for(int j=0;j<3;j++)
            {
                var a=v[i+j];
                var b=v[i+(j+1)%3];
                float length=Vector3.Distance(a,b);
                if(a.y>.01f || b.y>.01f || length<2.6f || !done.Add((a+b)*.5f)) continue;
                float high=0,eave=float.MaxValue;
                for(int k=0;k<end;k++)
                    if(Mathf.Abs(Vector3.Dot(v[k]-a,normal))<.025f &&
                       Mathf.Abs(Vector3.Dot(v[k]-(a+b)*.5f,axis))<length*.5f+.01f)
                    {
                        high=Mathf.Max(high,v[k].y);
                        if(v[k].y>.1f) eave=Mathf.Min(eave,v[k].y);
                    }
                if(high<2.5f) continue;
                var origin=(a+b)*.5f;
                Panel("Plinth",origin+normal*.012f+up*.17f,axis*length,up*.34f);
                if(mill || (id==1702100000004396 && normal.x>.86f && origin.x> -3)) continue;
                if(church)
                {
                    if(eave>6 && eave<float.MaxValue && (origin.x>34 || origin.z>148))
                        Tracery(origin,normal,length,eave);
                    else if(eave>2.42f && eave<4.2f)
                    {
                        var c=origin+up*1.72f+normal*.065f;
                        Panel("Sill",c,axis*.96f,up*1.05f);
                        Panel("Glass",c+normal*.018f,axis*.8f,up*.92f);
                        Panel("Limestone",c+normal*.035f,axis*.046f,up*.92f);
                    }
                    continue;
                }
                int bays=Mathf.Max(1,Mathf.FloorToInt(length/2.5f));
                int floors=Mathf.Clamp(Mathf.FloorToInt((high+.1f)/2.95f),1,2);
                for(int row=0;row<floors;row++)
                for(int bay=0;bay<bays;bay++)
                {
                    bool door=row==0 && bay==0 && bays>=2 && Mathf.Abs(normal.x)>.7f;

                    // Leave the portion behind the waterwheel free of openings.
                    var bayCentre=origin+axis*((bay+.5f)*length/bays-length*.5f);
                    if(id==1702100000003912 && Vector3.Distance(bayCentre,new Vector3(33.02f,0,-135.97f))<3.6f)
                        continue;
                    var basePoint=bayCentre+up*(row*2.88f);
                    float height=door?2.23f:1.55f;
                    float width=door?1.04f:1.34f;
                    var c=basePoint+up*(height/2+(door?.025f:.79f));
                    Panel("Frame",c+normal*.035f,axis*width,up*height);
                    Panel(door?"Door":"Glass",c+normal*.05f,axis*(width-.14f),up*(height-.15f));
                    Panel("Frame",c+normal*.065f+up*(height*.22f),axis*width,up*.065f);
                    if(!door) Panel("Frame",c+normal*.066f,axis*.055f,up*height);
                    Box("Sill",c-up*(height*.5f)+normal*.09f,axis*(width+.17f),up*.08f,normal*.2f);
                }
            }
        }
    }

    // Smooth, subdivided crown blob. Large crowns get authored spherical normals
    // (the batch is a triangle soup, so RecalculateNormals alone is faceted).
    static void Crown(Vector3 centre,float radius,string mat)
    {
        var list=Batch(mat);
        bool smooth=radius>=.28f;
        List<Vector3> normals=smooth?AlignNormals(mat):null;
        int lon=radius>=1.4f?16:radius>=.28f?12:8;
        int lat=radius>=1.4f?8:radius>=.28f?6:4;
        Vector3 Dir(int i,int j)
        {
            float angle=i*Mathf.PI*2f/lon+j*.27f;
            float phi=-Mathf.PI*.5f+j*Mathf.PI/lat;
            return new Vector3(Mathf.Cos(angle)*Mathf.Cos(phi),Mathf.Sin(phi)*1.13f,Mathf.Sin(angle)*Mathf.Cos(phi));
        }
        Vector3 Point(int i,int j)
        {
            float angle=i*Mathf.PI*2f/lon+j*.27f;
            float phi=-Mathf.PI*.5f+j*Mathf.PI/lat;
            float variation=radius<.34f?1f
                :1f+.15f*Mathf.Sin(3f*angle+centre.x*1.3f+phi*2.6f)
                 +.07f*Mathf.Sin(5f*angle+centre.z*1.7f-phi*3.4f);
            return centre+Dir(i,j)*radius*variation;
        }
        Vector3 Normal(int i,int j)
        {
            float angle=i*Mathf.PI*2f/lon+j*.27f;
            float phi=-Mathf.PI*.5f+j*Mathf.PI/lat;
            return new Vector3(Mathf.Cos(angle)*Mathf.Cos(phi),Mathf.Sin(phi)/1.13f,Mathf.Sin(angle)*Mathf.Cos(phi)).normalized;
        }
        void Emit(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc)
        {
            list.Add(a); list.Add(b); list.Add(c);
            if(normals!=null){normals.Add(na);normals.Add(nb);normals.Add(nc);}
        }
        for(int i=0;i<lon;i++)
        for(int j=0;j<lat;j++)
        {
            var a=Point(i,j); var b=Point(i,j+1); var c=Point(i+1,j+1); var d=Point(i+1,j);
            var na=smooth?Normal(i,j):Vector3.zero;
            var nb=smooth?Normal(i,j+1):Vector3.zero;
            var nc=smooth?Normal(i+1,j+1):Vector3.zero;
            var nd=smooth?Normal(i+1,j):Vector3.zero;
            if(j>0) Emit(a,b,c,na,nb,nc);
            if(j<lat-1) Emit(a,c,d,na,nc,nd);
        }
    }

    // Low dome (soil mounds, moss patches). Base sits at centre.y.
    static void Mound(string mat,Vector3 centre,float rx,float rz,float h,int lon=10,int lat=3)
    {
        var list=Batch(mat);
        var normals=AlignNormals(mat);
        Vector3 Point(int i,int j)
        {
            float a=i*Mathf.PI*2f/lon;
            float phi=j*Mathf.PI*.5f/lat;
            return centre+new Vector3(Mathf.Cos(a)*rx*Mathf.Cos(phi),Mathf.Sin(phi)*h,Mathf.Sin(a)*rz*Mathf.Cos(phi));
        }
        Vector3 Normal(int i,int j)
        {
            float a=i*Mathf.PI*2f/lon;
            float phi=j*Mathf.PI*.5f/lat;
            return new Vector3(Mathf.Cos(a)*Mathf.Cos(phi)/Mathf.Max(rx,.01f),Mathf.Sin(phi)/Mathf.Max(h,.01f),Mathf.Sin(a)*Mathf.Cos(phi)/Mathf.Max(rz,.01f)).normalized;
        }
        void Emit(Vector3 p0,Vector3 p1,Vector3 p2,Vector3 n0,Vector3 n1,Vector3 n2)
        {
            if(Vector3.Dot(Vector3.Cross(p1-p0,p2-p0),n0+n1+n2)<0){ (p1,p2)=(p2,p1); (n1,n2)=(n2,n1); }
            list.Add(p0); list.Add(p1); list.Add(p2);
            normals.Add(n0); normals.Add(n1); normals.Add(n2);
        }
        for(int i=0;i<lon;i++)
        for(int j=0;j<lat;j++)
        {
            var a=Point(i,j); var b=Point(i,j+1); var c=Point(i+1,j+1); var d=Point(i+1,j);
            var na=Normal(i,j); var nb=Normal(i,j+1); var nc=Normal(i+1,j+1); var nd=Normal(i+1,j);
            if(j>0) Emit(a,b,c,na,nb,nc);
            if(j<lat-1) Emit(a,c,d,na,nc,nd);
        }
    }

    // One alpha-cutout foliage card. `right` and `upAxis` are half-extent vectors.
    // UVs are tile-local 0..1; the material's _MainTex_ST picks the atlas tile.
    static void LeafCard(string mat,Vector3 centre,Vector3 right,Vector3 upAxis,int tile,Vector3 normal)
    {
        _ = tile;
        var list=Batch(mat);
        var uvs=AlignUV(mat);
        var normals=AlignNormals(mat);
        float m=.014f;
        Vector3 a=centre-right-upAxis, b=centre+right-upAxis, c=centre+right+upAxis, d=centre-right+upAxis;
        Vector3 n=normal.sqrMagnitude<.001f?up:normal.normalized;
        list.Add(a); list.Add(b); list.Add(c);
        list.Add(a); list.Add(c); list.Add(d);
        uvs.Add(new Vector2(m,m)); uvs.Add(new Vector2(1f-m,m)); uvs.Add(new Vector2(1f-m,1f-m));
        uvs.Add(new Vector2(m,m)); uvs.Add(new Vector2(1f-m,1f-m)); uvs.Add(new Vector2(m,1f-m));
        for(int i=0;i<6;i++) normals.Add(n);
        foliageCardCount++;
    }

    // 2-3 crossed cards hugging a crown blob, oriented radially outward.
    static void CrownCards(string mat,Vector3 centre,float radius,int seed,int count,int tile)
    {
        var rng=new System.Random(seed*7919+13);
        for(int k=0;k<count;k++)
        {
            float a=(float)rng.NextDouble()*Mathf.PI*2f;
            float elev=((float)rng.NextDouble()-.5f)*1.5f;
            var dir=new Vector3(Mathf.Cos(a)*Mathf.Cos(elev),Mathf.Sin(elev)+.15f,Mathf.Sin(a)*Mathf.Cos(elev)).normalized;
            var pos=centre+dir*(radius*(.1f+.28f*(float)rng.NextDouble()));
            var q=Quaternion.LookRotation(dir)*Quaternion.Euler(0,0,(float)rng.NextDouble()*360f);
            float size=radius*(1.1f+.4f*(float)rng.NextDouble());
            LeafCard(mat,pos,q*Vector3.right*(size*.5f),q*Vector3.up*(size*.5f),tile,(dir+up*.4f).normalized);
        }
    }

    // Row of upright cards along a line (hedge faces, grass strips).
    static void CardRow(string mat,Vector3 a,Vector3 b,float y0,float y1,Vector3 facing,float size,int count,int tile,int seed)
    {
        var rng=new System.Random(seed*3571+7);
        for(int i=0;i<count;i++)
        {
            float t=count==1?.5f:Mathf.Clamp01((i+.5f)/count+(((float)rng.NextDouble()-.5f)*.4f/count));
            var p=Vector3.LerpUnclamped(a,b,t);
            p.y=Mathf.Lerp(y0,y1,(float)rng.NextDouble());
            p+=facing*((float)rng.NextDouble()-.5f)*.2f;
            var q=Quaternion.Euler(0,(float)rng.NextDouble()*360f,((float)rng.NextDouble()-.5f)*18f);
            float s=size*(.75f+.5f*(float)rng.NextDouble());
            LeafCard(mat,p,q*Vector3.right*(s*.5f),q*Vector3.up*(s*.5f),tile,(facing+up*.5f).normalized);
        }
    }

    // Box-ish hedge core + leaf cards on the top and exposed faces.
    static void HedgeBox(Vector3 c,float sx,float sy,float sz,int seed)
    {
        var rng=new System.Random(seed*601+3);
        float top=c.y+sy*.5f, bot=c.y-sy*.5f;
        int n=Mathf.Max(2,Mathf.RoundToInt(Mathf.Max(sx,sz)/.27f));
        for(int i=0;i<n;i++)
        {
            float s=.32f+.2f*(float)rng.NextDouble();
            float along=((i+.5f)/n-.5f)+((float)rng.NextDouble()-.5f)*.3f/n;
            Vector3 p=sx>=sz
                ? new Vector3(c.x+along*sx+((float)rng.NextDouble()-.5f)*.2f, top+.08f, c.z+((float)rng.NextDouble()-.5f)*sz*.55f)
                : new Vector3(c.x+((float)rng.NextDouble()-.5f)*sx*.55f, top+.08f, c.z+along*sz+((float)rng.NextDouble()-.5f)*.2f);
            var q=Quaternion.Euler(58f+(float)rng.NextDouble()*55f,(float)rng.NextDouble()*360f,0f);
            var normal=(up+new Vector3(((float)rng.NextDouble()-.5f)*.6f,0,((float)rng.NextDouble()-.5f)*.6f)).normalized;
            LeafCard("OplooFoliageHedge",p,q*Vector3.right*(s*.5f),q*Vector3.up*(s*.5f),1,normal);
        }
        if(sx>=sz)
        {
            foreach(float side in new[]{-1f,1f})
                CardRow("OplooFoliageHedge",new Vector3(c.x-sx*.5f,0,c.z+side*sz*.5f),new Vector3(c.x+sx*.5f,0,c.z+side*sz*.5f),
                    bot+.18f,top,Vector3.forward*side,.44f,Mathf.Max(2,Mathf.RoundToInt(sx/.3f)),1,seed*17+1);
            foreach(float side in new[]{-1f,1f})
                CardRow("OplooFoliageHedge",new Vector3(c.x+side*sx*.5f,0,c.z-sz*.5f),new Vector3(c.x+side*sx*.5f,0,c.z+sz*.5f),
                    bot+.18f,top,Vector3.right*side,.44f,Mathf.Max(1,Mathf.RoundToInt(sz/.32f)),1,seed*17+2);
        }
        else
        {
            foreach(float side in new[]{-1f,1f})
                CardRow("OplooFoliageHedge",new Vector3(c.x+side*sx*.5f,0,c.z-sz*.5f),new Vector3(c.x+side*sx*.5f,0,c.z+sz*.5f),
                    bot+.18f,top,Vector3.right*side,.44f,Mathf.Max(2,Mathf.RoundToInt(sz/.3f)),1,seed*17+3);
            foreach(float side in new[]{-1f,1f})
                CardRow("OplooFoliageHedge",new Vector3(c.x-sx*.5f,0,c.z+side*sz*.5f),new Vector3(c.x+sx*.5f,0,c.z+side*sz*.5f),
                    bot+.18f,top,Vector3.forward*side,.44f,Mathf.Max(1,Mathf.RoundToInt(sx/.32f)),1,seed*17+4);
        }
    }

    static void Plant(Vector3 p,float h,int seed,Transform plantRoot,bool garden=false)
    {
        if(!garden && p.x>8 && p.x<46 && p.z>-28 && p.z< -13) return;
        if(h<2)
        {
            // Shrubs: smooth blob plus a couple of leaf cards to break the silhouette.
            float r=Mathf.Max(h*.65f,.42f);
            var centre=p+up*h*.46f;
            Crown(centre,r,seed%2==0?"Leaf":"Hedge");
            if(r>=.34f) CrownCards(seed%3==0?"OplooFoliage":"OplooFoliageHedge",centre,r,seed*53+5,2,seed%3==0?0:1);
            return;
        }
        // Keep the mill green and sweep of the sails clear.
        if(Vector3.Distance(p,new Vector3(-42,0,-58))<17f || (p.x>0 && p.x<11 && p.z>154 && p.z<171)) return;
        if(h<6.3f) h=6.3f;
        var trunk = new GameObject("Trunk").AddComponent<CapsuleCollider>();
        trunk.transform.SetParent(plantRoot);
        trunk.transform.position=p+up*h*.3f;
        trunk.height=h*.6f;
        trunk.radius=.16f;
        Octagon("Bark",p,.174f,.097f,h*.7f);
        Octagon("Bark",p,.225f,.174f,h*.045f); // root flare
        var mainCentre=p+up*h*.84f;
        bool broad=seed%3==0;
        string cardMat=broad?"OplooFoliage":"OplooFoliageHedge";
        int cardTile=broad?0:1;
        Crown(mainCentre,h*.233f,broad?"Leaf":"Hedge");
        CrownCards(cardMat,mainCentre,h*.233f,seed*31+7,3,cardTile);
        for(int j=0;j<6;j++)
        {
            float a=seed+j*2.4f;
            var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var tip=p+h*(radial*(.198f-.012f*j)+up*(.568f+.048f*j));
            Beam("Bark",p+up*h*(.345f+.036f*j),tip,Vector3.Cross(up,radial),.11f,.11f);
            float r=h*(.154f+.018f*(j%3));
            Crown(tip,r,j%3==1?"Leaf":"Hedge");
            CrownCards(cardMat,tip,r,seed*97+j*13,2,cardTile);
        }
    }

    static void Sails()
    {
        var x=Vector3.right;
        var hub=new Vector3(-37.45f,12,-58);
        Box("Timber",hub-x*1.2f,x*3,up*.65f,Vector3.forward*.65f);
        for(int i=0;i<4;i++)
        {
            var radial=Quaternion.AngleAxis(30+i*90,x)*up;
            var cross=Vector3.Cross(x,radial);
            Box("Door",hub+radial*5.45f,radial*11,cross*.24f,x*.24f);
            Box("Frame",hub+radial*6.4f+cross*1.32f,radial*8.9f,cross*.075f,x*.07f);
            for(int k=0;k<20;k++)
                Box("Timber",hub+radial*(2+.45f*k)+cross*.66f,radial*.07f,cross*1.42f,x*.07f);
        }
    }

    // Creates (or refreshes) one alpha-cutout foliage material asset using OplooFoliage.shader.
    static void TuneFoliageTexture()
    {
        string path=Folder+"FoliageCards.png";
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(importer==null) return;
        if(importer.anisoLevel==8 && importer.maxTextureSize==512 && importer.alphaIsTransparency
            && importer.mipmapEnabled && importer.wrapMode==TextureWrapMode.Clamp) return;
        importer.anisoLevel=8;
        importer.maxTextureSize=512;
        importer.alphaIsTransparency=true;
        importer.mipmapEnabled=true;
        importer.wrapMode=TextureWrapMode.Clamp;
        importer.SaveAndReimport();
    }

    static Material FoliageMaterial(string key,FoliageSpec spec)
    {
        string path=Folder+key+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader=Shader.Find("Oploo/Village foliage");
        if(!mat)
        {
            if(!shader) throw new System.Exception("Missing shader Oploo/Village foliage");
            mat=new Material(shader);
            AssetDatabase.CreateAsset(mat,path);
        }
        else if(shader && mat.shader!=shader) mat.shader=shader;
        mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"FoliageCards.png");
        mat.mainTextureScale=new Vector2(.5f,.5f);
        mat.mainTextureOffset=new Vector2((spec.tile&1)*.5f,(spec.tile>>1)*.5f);
        ColorUtility.TryParseHtmlString("#"+spec.tint,out var tint);
        mat.SetColor("_BaseColor",tint);
        mat.SetFloat("_Cutoff",spec.cutoff);
        mat.SetFloat("_WindStrength",spec.wind);
        mat.SetFloat("_WindSpeed",spec.speed);
        mat.SetFloat("_WindRamp",spec.ramp);
        mat.SetFloat("_Translucency",spec.translucency);
        mat.SetFloat("_Specular",spec.spec);
        mat.SetFloat("_Ambient",.8f);
        mat.enableInstancing=true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void DressVillage()
    {
        foliageCardCount=0;
        using var r=new BinaryReader(File.OpenRead("../Build/Streets.bin"));
        int n=r.ReadInt32();
        for(int i=0;i<n;i++)
        {
            var list=Batch(r.ReadString());
            int size=r.ReadInt32();
            for(int j=0;j<size;j++) list.Add(new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
        }
        var plantRoot=new GameObject("Planting • approximate").transform;
        int count=r.ReadInt32();
        for(int i=0;i<count;i++) Plant(new Vector3(r.ReadSingle(),0,r.ReadSingle()),r.ReadSingle(),i,plantRoot);
        HouseAndGarden();
        MillGreen();
        StreetWrecks();
        ChurchDetail();
        Hall();

        // Church spire anchored to the surveyed high roof, with a metal cross.
        var tip=new Vector3(29.9f,32.75f,143.02f);
        Box("Door",tip+up*.76f,Vector3.right*.13f,up*1.9f,Vector3.forward*.13f);
        Box("Door",tip+up*1.16f,Vector3.right*.14f,up*.13f,Vector3.forward*1.08f);
        // Wooden wheel on the stream-facing side of the watermill.
        var wheel=new Vector3(33.02f,1.98f,-135.97f);
        var axle=new Vector3(.72f,0,.694f).normalized;
        var watermill=new GameObject("Watermolen • wheel and rail").transform;
        Barrier(watermill,"Wheel",wheel,new(3.55f,3.55f,1.06f),Quaternion.LookRotation(axle));
        Box("Timber",wheel+axle*.45f,up*.28f,Vector3.Cross(axle,up)*.28f,axle*2.7f);
        for(int i=0;i<24;i++)
        {
            var r1=Quaternion.AngleAxis(15*i,axle)*up;
            var t1=Vector3.Cross(axle,r1);
            Box("Timber",wheel+1.79f*r1,r1*.26f,t1*.08f,axle*1.1f);
            foreach(float side in new[]{-.5f,.5f})
            {
                var c=wheel+side*axle;
                Box("Door",c+r1*1.72f,r1*.15f,t1*.47f,axle*.11f);
                if(i%3==0) Box("Timber",c+r1*.87f,r1*1.75f,t1*.115f,axle*.1f);
            }
        }
        var along=Vector3.Cross(axle,up);
        // Millrace retaining beams and footbridge handrail.
        for(int i=0;i<2;i++)
        {
            var c=wheel-up*1.88f+axle*(i==0?-1.07f:.85f);
            Box("Timber",c,along*5.7f,up*.43f,-axle*.25f);
            for(int j=-2;j<=2;j++)
                Block("Timber",c+along*j,new(.31f,.8f,.31f));
        }
        var rail=new Vector3(31.3f,.21f,-137.3f);
        Barrier(watermill,"Handrail",rail+up*.44f,new(4.85f,1.2f,.15f),Quaternion.LookRotation(along));
        Box("Timber",rail+up*.97f,axle*4.85f,up*.12f,along*.14f);
        for(int j=-2;j<=2;j++) Block("Timber",rail+axle*(1.15f*j)+up*.5f,new(.13f,1.05f,.13f));
        var palette=new Dictionary<string,string>{
            {"Slate","464550"},{"Brass","d4bb7d"},{"Bronze","906747"},{"Rose","ac745f"},{"Graphite","363335"},{"Pane","526271"},{"Linen","928c7e"},{"Ink","1e2025"},{"Gold","e8c67d"},{"Ivory","eee9d9"},{"Board","d6d3bd"},{"MillBase","815344"},{"MillGreen","225539"},{"MillRoof","4a4941"},
            {"MillRed","9b3429"},{"SlateTrim","303237"},{"Copper","40434c"},{"Limestone","d4c4a4"},
            {"Amber","ffbd55"},{"Rug","ad4937"},{"Couch","245360"},{"Fabric","46828a"},
            {"Render","f4e3bf"},{"Oak","bd8451"},{"WindowGlass","86aec1"},
            {"Frame","f6edd6"},{"Glass","385667"},{"Door","214544"},{"Plinth","634b45"},{"Sill","b69c81"},
            {"Leaf","97e97b"},{"Hedge","78cf7e"},{"Timber","684736"},{"Pavers","a07b69"},{"Footway","aea79b"},
            {"Parking","827978"},{"Cycle","b45243"},{"Asphalt","63666c"},{"Kerb","ded7c3"},{"Drive","afa495"},
            {"Deck","966944"},{"Soil","594738"},{"Grass","849755"},{"Water","457575"},
            // WS-1 surfaces these new stones after DressVillage (Bark/Cobble/Cobble+Plaster are WS-1 sets).
            {"Bark","5a4636"},{"Cobble","8d8779"},{"Moss","4c5a34"},{"Plaster","e6dcc6"}
        };
        // Create the new stone/timber materials up front so FinishSurfaces (WS-1)
        // can texture them even where a batch happens to be empty this run.
        foreach(string extra in new[]{"Bark","Cobble","Moss","Plaster"}) Paint(extra,palette[extra]);
        TuneFoliageTexture();
        foreach(var pair in foliageSpecs) FoliageMaterial(pair.Key,pair.Value);
        var root=new GameObject("Village street detail").transform;
        int totalTriangles=0,cardTriangles=0;
        foreach(var pair in details)
        {
            string key=pair.Key;
            string path=Folder+key+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                mesh=new Mesh{name=key};
                AssetDatabase.CreateAsset(mesh,path);
            }
            mesh.Clear();
            mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(pair.Value);
            mesh.SetTriangles(Enumerable.Range(0,pair.Value.Count).ToArray(),0);
            bool card=foliageSpecs.ContainsKey(key);
            if(card && authoredUV.TryGetValue(key,out var uvs) && uvs.Count==pair.Value.Count
                && authoredNormals.TryGetValue(key,out var cardNormals) && cardNormals.Count==pair.Value.Count)
            {
                mesh.SetUVs(0,uvs);
                mesh.SetNormals(cardNormals);
            }
            else
            {
                mesh.RecalculateNormals();
                if(authoredNormals.TryGetValue(key,out var crownNormals))
                {
                    var normals=mesh.normals;
                    int limit=Mathf.Min(crownNormals.Count,normals.Length);
                    for(int i=0;i<limit;i++)
                        if(crownNormals[i].sqrMagnitude>.25f) normals[i]=crownNormals[i];
                    mesh.normals=normals;
                }
                ProjectUV(mesh);
            }
            EditorUtility.SetDirty(mesh);
            var go=new GameObject(key);
            go.transform.SetParent(root);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            Material material;
            if(card)
            {
                material=FoliageMaterial(key,foliageSpecs[key]);
            }
            else
            {
                material=Paint(key,palette[key]);
                if(key=="Glass" || key=="Water") material.SetFloat("_Smoothness",.68f);
            }
            var renderer=go.AddComponent<MeshRenderer>();
            if(key=="WindowGlass")
            {
                var colour=material.color;
                colour.a=.19f;
                material.color=colour;
                material.SetFloat("_Surface",1);
                material.SetFloat("_ZWrite",0);
                material.SetFloat("_Smoothness",.82f);
                material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                material.SetOverrideTag("RenderType","Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue=(int)RenderQueue.Transparent;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            renderer.sharedMaterial=material;
            int tris=pair.Value.Count/3;
            totalTriangles+=tris;
            if(card) cardTriangles+=tris;
        }
        void Texture(string pattern,params string[] names)
        {
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+pattern+".png");
            foreach(string name in names)
            {
                var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+name+".mat");
                mat.mainTexture=tex;
                EditorUtility.SetDirty(mat);
            }
        }
        Texture("Brickwork","Plinth");
        Texture("Roofing","Copper");
        FinishSurfaces();
        Texture("Foliage","Leaf","Hedge");
        Debug.Log($"Street detail baked: {count} plant candidates, {details.Count} mesh batches, {totalTriangles} triangles ({cardTriangles} foliage card triangles, {foliageCardCount} cards)");
    }
}
