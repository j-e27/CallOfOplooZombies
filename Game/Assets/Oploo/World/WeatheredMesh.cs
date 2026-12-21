using UnityEngine;
using System.Collections.Generic;

// A shared, mottled paint and fabric atlas. Each surface samples one padded 256 px tile
// of a 1024 px atlas (4 x 4 tiles, 8 px inset padding replicated from the tile edge).
// Finish() also builds a matching tangent normal map and per-tile smoothness map from
// the same height field, so cloth stays matte and metal/skin keep their sheen.
public sealed class WeatheredMesh
{
    const int Size=1024,Tile=256,Inset=8,Inner=Tile-Inset*2;

    sealed class TileArt
    {
        public byte[] shade;    // 256*256, 128 = neutral 1.0 multiplier
        public byte[] gloss;    // 256*256, smoothness factor 0..1
        public Color32[] normal;// 256*256, desktop URP pack: R=255, G=ny, B=128, A=nx
        public byte metal;      // _MetallicGlossMap R channel
    }

    static readonly Dictionary<int,TileArt> artCache=new();
    static readonly Dictionary<string,Texture2D[]> atlasCache=new();

    static float Hash01(int x,int y,int seed)
    {
        unchecked
        {
            uint h=(uint)(x*374761393+y*668265263+seed*1442695041);
            h=(h^(h>>13))*1274126177u;
            h^=h>>16;
            return (h&0xFFFFFF)*(1f/16777215f);
        }
    }

    // Smooth bilinear value noise for the few per-pixel face/blood lookups in the colour pass.
    static float SmoothNoise(float x,float y,int seed)
    {
        int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
        float fx=x-ix,fy=y-iy;
        fx=fx*fx*(3f-2f*fx);fy=fy*fy*(3f-2f*fy);
        float a=Hash01(ix,iy,seed),b=Hash01(ix+1,iy,seed),c=Hash01(ix,iy+1,seed),d=Hash01(ix+1,iy+1,seed);
        float ab=a+(b-a)*fx,cd=c+(d-c)*fx;
        return ab+(cd-ab)*fy;
    }

    // Periodic bilinear value noise on a grid x grid lattice over the 256 px tile.
    static float SampleGrid(float[] grid,int cells,int x,int y)
    {
        int px=x*cells,py=y*cells;
        int ix=px>>8,iy=py>>8;
        float tx=(px&255)*(1f/256f),ty=(py&255)*(1f/256f);
        int x0=ix%cells,x1=(x0+1)%cells,y0=(iy%cells)*cells,y1=((iy+1)%cells)*cells;
        float a=grid[y0+x0],b=grid[y0+x1],c=grid[y1+x0],d=grid[y1+x1];
        float ab=a+(b-a)*tx,cd=c+(d-c)*tx;
        return ab+(cd-ab)*ty;
    }

    static int TileKind(int tile,int villager,bool metalAtlas)
    {
        if(villager>=0)
        {
            if(tile==15 || tile==0 || tile==1) return 2;               // skin / face
            if(tile==5 || tile==7 || tile==8 || tile==14) return 1;     // cloth
            if(tile==11 || tile==12 || tile==13) return 3;              // blood / grime
            if(tile==6 || tile==9 || tile==10) return 4;                // leather, belt, metal buttons
            return 5;                                                    // teeth, mouth, sockets
        }
        if(metalAtlas)
        {
            if(tile==0 || tile==1 || tile==3) return 0;                 // blued steel / worn metal
            if(tile==2) return 3;                                        // rust
            return 4;                                                    // wood / other
        }
        return 4;                                                        // debris
    }

    static TileArt BuildTile(int tile,int villager,bool metalAtlas)
    {
        var rng=new System.Random(77+tile*977+(villager+1)*131);
        int seed=rng.Next(1,1<<20);
        var tone8=new float[64];
        for(int i=0;i<tone8.Length;i++) tone8[i]=(float)rng.NextDouble();
        var tone16=new float[256];
        for(int i=0;i<tone16.Length;i++) tone16[i]=(float)rng.NextDouble();
        var sin=new float[256];
        for(int i=0;i<256;i++) sin[i]=Mathf.Sin(i*Mathf.PI*2f/8f);

        int kind=TileKind(tile,villager,metalAtlas);
        var art=new TileArt{
            shade=new byte[Tile*Tile],
            gloss=new byte[Tile*Tile],
            normal=new Color32[Tile*Tile],
            metal=(byte)(metalAtlas && (tile==0 || tile==1 || tile==3) ? 200 : 0)
        };
        var height=new float[Inner*Inner];
        for(int y=0;y<Tile;y++)
        for(int x=0;x<Tile;x++)
        {
            // Sampling coordinates clamp into the padded inset so the border replicates the edge.
            int ix=x<Inset?Inset:x>Tile-Inset-1?Tile-Inset-1:x;
            int iy=y<Inset?Inset:y>Tile-Inset-1?Tile-Inset-1:y;
            int lx=ix-Inset,ly=iy-Inset; // 0..239 tile-local
            float drift=SampleGrid(tone8,8,ix,iy)*2f-1f;
            float mid=SampleGrid(tone16,16,ix,iy)*2f-1f;
            float grain=Hash01(ix,iy,seed)-.5f;
            float shadeF,heightF,glossF;
            switch(kind)
            {
                case 0: // brushed / patinated metal
                {
                    float streak=Hash01(0,iy>>1,seed+3)*.55f+Hash01(0,iy>>2,seed+4)*.45f;
                    float patina=Hash01(ix>>4,iy>>3,seed+5);
                    shadeF=1f+.09f*drift+.10f*(patina-.5f)+.12f*(streak-.5f);
                    heightF=.5f+.40f*(streak-.5f)+.15f*(patina-.5f)+.06f*grain;
                    glossF=.88f-.14f*streak+.05f*grain;
                    break;
                }
                case 1: // cloth weave with creases
                {
                    float weave=sin[ix&255]*sin[iy&255];
                    int ci=((iy+(int)(drift*10f)+1024)>>2)&255;
                    float crease=Hash01(0,ci,seed+7)*2f-1f;
                    shadeF=1f+.10f*drift+.06f*mid+.08f*weave+.05f*crease;
                    heightF=.5f+.28f*weave+.16f*crease+.08f*grain;
                    glossF=.40f+.08f*weave+.06f*grain;
                    break;
                }
                case 2: // skin: pores and broad mottling
                {
                    float pore=Hash01(ix>>1,iy>>1,seed+2)*2f-1f;
                    float poreBig=Hash01(ix>>3,iy>>3,seed+6)*2f-1f;
                    shadeF=1f+.09f*drift+.06f*mid+.05f*poreBig+.03f*pore;
                    heightF=.5f+.22f*poreBig+.14f*pore+.15f*mid;
                    glossF=.60f+.10f*poreBig+.05f*pore;
                    break;
                }
                case 3: // blood / grime: mottled, slightly wet
                {
                    float mott=Hash01(ix>>2,iy>>2,seed+8)*2f-1f;
                    shadeF=1f+.12f*drift+.12f*mott+.05f*grain;
                    heightF=.5f+.22f*mott+.15f*grain+.15f*mid;
                    glossF=.72f+.16f*mott;
                    break;
                }
                case 4: // leather, wood grain, debris
                {
                    int gy=((iy+(int)(drift*8f)+1024)>>1)&255;
                    float grainLine=Hash01(ix>>4,gy,seed+9)*2f-1f;
                    shadeF=1f+.13f*drift+.07f*mid+.07f*grainLine;
                    heightF=.5f+.30f*grainLine+.10f*mid+.12f*grain;
                    glossF=.38f+.08f*grain;
                    break;
                }
                default: // plain (teeth, sockets, mouth interior)
                {
                    shadeF=1f+.07f*drift+.04f*mid+.02f*grain;
                    heightF=.5f+.20f*mid+.10f*grain;
                    glossF=.55f+.05f*grain;
                    break;
                }
            }
            if(villager>=0)
            {
                float u=lx*(1f/Inner),v=ly*(1f/Inner);
                if(kind==1)
                {
                    // Dirt gradient at the hem (tile-local V) and edge darkening on folds/silhouettes.
                    float hem=Mathf.Clamp01(1f-v*2.2f);
                    float dirt=hem*hem*(.26f+.20f*(mid*.5f+.5f));
                    float edge=Mathf.Clamp01((Mathf.Abs(u-.5f)-.39f)*10f);
                    shadeF*=1f-dirt-.15f*edge;
                    glossF-=.10f*dirt;
                }
                else if(kind==3 || kind==4)
                {
                    float hem=Mathf.Clamp01(1f-v*3.2f);
                    shadeF*=1f-.14f*hem*hem;
                }
                // Per-villager garment traits. Tile roles: 5 coat/shirt, 7 trousers/apron, 14 trim.
                if(tile==5 && villager==1 && (ix%52<8 || iy%48<8)) shadeF*=.48f;   // ragged stripes
                if(tile==5 && villager==0 && iy>128 && iy<148) shadeF*=1.45f;        // pale shirt band
                if(tile==5 && villager==2 && (ix%74<4 || iy%82<4)) shadeF*=1.24f;    // bright stitching
                if(tile==5 || tile==7 || tile==8)
                {
                    float stain=Mathf.Clamp01((-.40f-(mid*.7f+drift*.5f))*3.5f);
                    shadeF*=1f-.55f*stain;                                             // dried stains, soft edges
                }
                if(tile==7 && iy<76) shadeF*=.82f;                                   // mud at the trouser hem
            }
            height[ly*Inner+lx]=heightF;
            art.shade[y*Tile+x]=(byte)Mathf.Clamp(Mathf.RoundToInt(shadeF*128f),0,255);
            art.gloss[y*Tile+x]=(byte)Mathf.Clamp(Mathf.RoundToInt(glossF*255f),0,255);
        }
        // Tangent-space normal map from the height field (clamped at the padded edge).
        const float relief=2.1f;
        for(int y=0;y<Tile;y++)
        for(int x=0;x<Tile;x++)
        {
            int ix=x<Inset?Inset:x>Tile-Inset-1?Tile-Inset-1:x;
            int iy=y<Inset?Inset:y>Tile-Inset-1?Tile-Inset-1:y;
            int lx=ix-Inset,ly=iy-Inset;
            float l=height[ly*Inner+Mathf.Max(lx-1,0)],r=height[ly*Inner+Mathf.Min(lx+1,Inner-1)];
            float d=height[Mathf.Max(ly-1,0)*Inner+lx],u=height[Mathf.Min(ly+1,Inner-1)*Inner+lx];
            float nx=(l-r)*relief,ny=(d-u)*relief,nz=1f;
            float inv=1f/Mathf.Sqrt(nx*nx+ny*ny+nz*nz);
            nx*=inv;ny*=inv;nz*=inv;
            // Desktop URP unpacks normals as (a*r, g): keep R=255 so A carries X directly.
            art.normal[y*Tile+x]=new Color32(255,
                (byte)Mathf.Clamp(Mathf.RoundToInt((ny*.5f+.5f)*255f),0,255),128,
                (byte)Mathf.Clamp(Mathf.RoundToInt((nx*.5f+.5f)*255f),0,255));
        }
        return art;
    }

    static TileArt GetTile(int tile,int villager,bool metalAtlas)
    {
        // Structure only depends on the villager for the coat tile's per-style traits;
        // every other tile shares its micro-structure across the three outfits.
        int variant=villager>=0 ? (tile==5 ? villager : 0) : -1;
        int key=(tile+1)*16+(variant+1)+(metalAtlas?1000:0);
        if(artCache.TryGetValue(key,out var art)) return art;
        art=BuildTile(tile,variant,metalAtlas);
        artCache[key]=art;
        return art;
    }

    static string Key(string[] colours,float wear,int villager)=>
        (villager+100)+":"+Mathf.RoundToInt(wear*1000)+":"+string.Join(",",colours);

    // ':' is illegal in Windows file names; colours are hex so the substitution stays one-to-one.
    static string AtlasName(string[] colours,float wear,int villager)=>
        Key(colours,wear,villager).Replace(':','_');

    sealed class AtlasPixels
    {
        public Color32[] albedo,normal,gloss;
        public int tiles;
    }

    static AtlasPixels BuildPixels(string[] colours,float wear,int villager)
    {
        var pixels=new Color32[Size*Size];
        var normalPixels=new Color32[Size*Size];
        var glossPixels=new Color32[Size*Size];
        for(int i=0;i<pixels.Length;i++)
        {
            pixels[i]=new Color32(150,150,150,255);
            normalPixels[i]=new Color32(255,128,128,128);
            glossPixels[i]=new Color32(0,0,0,128);
        }
        bool metalAtlas=villager<0 && colours.Length<=8;
        int count=Mathf.Min(colours.Length,16);
        for(int tile=0;tile<count;tile++)
        {
            ColorUtility.TryParseHtmlString("#"+colours[tile],out Color tint);
            var art=GetTile(tile,villager,metalAtlas);
            int ax=tile%4*Tile,ay=tile/4*Tile;
            for(int y=0;y<Tile;y++)
            for(int x=0;x<Tile;x++)
            {
                int local=y*Tile+x;
                int ex=x<Inset?Inset:x>Tile-Inset-1?Tile-Inset-1:x;
                int ey=y<Inset?Inset:y>Tile-Inset-1?Tile-Inset-1:y;
                float s=art.shade[local]*(1f/128f);
                Color c=tint*s;
                if(villager>=0)
                {
                    if(tile==5 && villager==0 && ey>128 && ey<148)
                        c=Color.Lerp(c,new Color(.84f,.78f,.56f),.5f);
                    if(tile==15)
                    {
                        // Planar face map: head UVs cover 128 + x*112, 128 + (y-7.26)*86 px in this tile.
                        float u=(ex-128)/112f,v=(ey-128)/86f+7.26f;
                        float spot=Mathf.Abs(u)-.325f;
                        float socket=spot*spot*14f+(v-7.26f)*(v-7.26f)*28f;
                        float mouth=u*u*6f+(v-6.64f)*(v-6.64f)*49f;
                        float hollow=(Mathf.Abs(u)-.48f)*4f;
                        float bruise=Mathf.Clamp01(1.25f-socket*.6f)+Mathf.Clamp01(1f-mouth)
                            +.6f*Mathf.Clamp01(1f-hollow*hollow-12f*(v-6.78f)*(v-6.78f));
                        c=Color.Lerp(c,new Color(.12f,.09f,.1f),Mathf.Clamp01(bruise)*.88f);
                        float scar=SmoothNoise(ex*.05f+villager*9.3f,ey*.04f,991)*.62f
                            +SmoothNoise(ex*.11f+villager*9.3f,ey*.085f,992)*.38f;
                        float drip=SmoothNoise(ex*.09f+villager*3.1f,ey*.06f,993);
                        float dripAmount=v<6.65f ? Mathf.Clamp01((.10f+.22f*drip-Mathf.Abs(u))*12f)*.62f : 0f;
                        float amount=Mathf.Clamp01((.36f-scar)*5f)*.55f+dripAmount;
                        if(amount>.01f)
                            c=Color.Lerp(c,new Color(.25f,.043f,.037f),Mathf.Clamp01(amount));
                        if(v>7.72f+.22f*Hash01(ex>>2,ey>>2,995) && villager==2) c*=.36f;
                    }
                }
                c=Color.Lerp(tint,c,wear);
                c.a=1f;
                int idx=(ay+y)*Size+ax+x;
                pixels[idx]=c;
                normalPixels[idx]=art.normal[local];
                glossPixels[idx]=new Color32(art.metal,0,0,art.gloss[local]);
            }
        }
        return new AtlasPixels{albedo=pixels,normal=normalPixels,gloss=glossPixels,tiles=count};
    }

    // WS-1b: editor-side bake, called from SurfaceBake.FinishSurfaces during Generate.
    // Builds the exact pixels the runtime fallback would and writes them to
    // Resources/Atlases/<name>_{albedo,normal,gloss}.png; Finish() loads them via Resources.Load.
    public static void BakeAll(string folder)
    {
        string dir=folder.Replace('\\','/');
        if(!dir.EndsWith("/")) dir+="/";
        System.IO.Directory.CreateDirectory(dir);
        // Keep in sync with Aftermath's debris palette and Hollow.Wardrobe's three outfits.
        Bake(new[]{"685040","48382C","856348","624536","372F2B","4D4338","766349","7B7162","AE9F80","8A7B61","FFE5A1"},1f,-1,dir);
        string[] coats={"575243","514E46","474B45"};
        string[] trousers={"34312B","3B342B","2F302A"};
        string[] trims={"6A6048","786C55","5F5A47"};
        string[] skins={"8F9585","8C8A7E","869184"};
        for(int i=0;i<3;i++)
            Bake(new[]{
                "8A8F7F","6C5F62","211C1A","130E0F","B4A67F",coats[i],"2A2724",trousers[i],
                "55503F","211B18","74653F","47211B","6B6759","332B24",trims[i],skins[i]},1f,i,dir);
    }

    static void Bake(string[] colours,float wear,int villager,string dir)
    {
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var art=BuildPixels(colours,wear,villager);
        string name=AtlasName(colours,wear,villager);
        WritePng(dir+name+"_albedo.png",art.albedo,false);
        WritePng(dir+name+"_normal.png",art.normal,true);
        WritePng(dir+name+"_gloss.png",art.gloss,true);
        watch.Stop();
        Debug.Log($"OPLOO atlas baked name={name} tiles={art.tiles} villager={villager} ms={watch.Elapsed.TotalMilliseconds:F1}");
    }

    static void WritePng(string path,Color32[] pixels,bool linear)
    {
        var tex=new Texture2D(Size,Size,TextureFormat.RGBA32,false,linear);
        tex.SetPixels32(pixels);
        tex.Apply(false,false);
        System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    internal static Material Finish(Material source,string[] colours,float smooth,float wear=1,int villager=-1)
    {
        string name=AtlasName(colours,wear,villager);
        if(!atlasCache.TryGetValue(name,out var baked))
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            int count=Mathf.Min(colours.Length,16);
            // Baked PNGs from Resources/Atlases (generate with OplooBuild.Generate) load in ~0 ms.
            var albedo=Resources.Load<Texture2D>("Atlases/"+name+"_albedo");
            var normalTex=Resources.Load<Texture2D>("Atlases/"+name+"_normal");
            var glossTex=Resources.Load<Texture2D>("Atlases/"+name+"_gloss");
            string origin="baked";
            if(!albedo || !normalTex || !glossTex)
            {
                // Missing or not yet importable (first run): rebuild the identical art at runtime.
                origin="runtime";
                var art=BuildPixels(colours,wear,villager);
                albedo=new Texture2D(Size,Size,TextureFormat.RGBA32,true){name="Oploo patina",wrapMode=TextureWrapMode.Clamp,anisoLevel=8};
                albedo.SetPixels32(art.albedo);
                albedo.Apply(true,true);
                normalTex=new Texture2D(Size,Size,TextureFormat.RGBA32,true,true){name="Oploo patina normal",wrapMode=TextureWrapMode.Clamp,anisoLevel=8};
                normalTex.SetPixels32(art.normal);
                normalTex.Apply(true,true);
                glossTex=new Texture2D(Size,Size,TextureFormat.RGBA32,true,true){name="Oploo patina gloss",wrapMode=TextureWrapMode.Clamp,anisoLevel=8};
                glossTex.SetPixels32(art.gloss);
                glossTex.Apply(true,true);
            }
            watch.Stop();
            Debug.Log($"OPLOO atlas ms={watch.Elapsed.TotalMilliseconds:F1} tiles={count} villager={villager} source={origin}");
            baked=new[]{albedo,normalTex,glossTex};
            atlasCache[name]=baked;
        }
        var mat=new Material(source){color=Color.white,mainTexture=baked[0]};
        mat.mainTextureScale=Vector2.one;
        mat.mainTextureOffset=Vector2.zero;
        mat.SetTexture("_BumpMap",baked[1]);
        mat.SetFloat("_BumpScale",.85f);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetTexture("_MetallicGlossMap",baked[2]);
        mat.SetFloat("_Smoothness",smooth);
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        return mat;
    }

    readonly List<Vector3> vertices=new();
    readonly List<Vector2> uv=new();
    readonly List<BoneWeight> weights=new();
    readonly List<int> surface=new(),light=new();
    public int bone;
    public Vector3 pivot;
    public Quaternion rotation=Quaternion.identity;
    public float roundness=1;

    // Each row describes height, horizontal radius, depth and forward offset.
    public void Loft(int tile,Vector3 centre,int sides,params Vector4[] rows)
    {
        var tris=tile<0?light:surface;
        tile=Mathf.Max(tile,0);
        for(int j=0;j<rows.Length;j++)
        {
            Vector4 row=rows[j];
            for(int k=0;k<sides;k++)
            {
                float a=k*2*Mathf.PI/sides;
                float Bend(float v)=>roundness==1?v:Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),roundness);
                Vector3 p=new(row.y*Bend(Mathf.Sin(a)),row.x,row.w+row.z*Bend(Mathf.Cos(a)));
                vertices.Add(pivot+rotation*(centre+p));
                weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});
                uv.Add(new Vector2(tile%4+.05f+.9f*Mathf.Abs(1-2f*k/sides),tile/4+.05f+.9f*j/(rows.Length-1))*.25f);
                if(j==0) continue;
                int v=vertices.Count-1, n=k==sides-1?v-k:v+1;
                tris.Add(v-sides);tris.Add(n-sides);tris.Add(v);
                tris.Add(v);tris.Add(n-sides);tris.Add(n);
            }
        }
    }

    public void Oval(int tile,Vector3 c,float x,float y,float z,float roll=0,int sides=10)
    {
        var saved=rotation;
        var origin=pivot;
        pivot+=rotation*c;
        rotation*=Quaternion.Euler(0,0,roll);
        Loft(tile,Vector3.zero,sides,new(-y,0,0,0),new(-y*.68f,x*.76f,z*.76f,0),
            new(0,x,z,0),new(y*.68f,x*.76f,z*.76f,0),new(y,0,0,0));
        pivot=origin;
        rotation=saved;
    }

    public void Eye(Vector3 centre,float sign,float scale=1)
    {
        int start=vertices.Count;
        for(int i=0;i<4;i++)
        {
            Vector2 corner=new(i%2,i/2);
            var p=corner-Vector2.one*.5f;
            vertices.Add(pivot+centre+scale*new Vector3(p.x*.122f,p.y*.099f+p.x*.013f*sign,0));
            weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});
            uv.Add(corner);
        }
        light.AddRange(new[]{start,start+1,start+2,start+2,start+1,start+3});
    }

    // The source is in decimetres. Bind the lower face progressively to the next joint (jaw).
    public void Head(TextAsset data,int style)
    {
        using var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(data.bytes));
        int offset=vertices.Count,count=reader.ReadInt32();
        for(int i=0;i<count;i++)
        {
            float x=reader.ReadSingle(),y=reader.ReadSingle(),z=reader.ReadSingle();
            float cheek=Mathf.Clamp01(1-10*(y-6.87f)*(y-6.87f))*Mathf.Clamp01((Mathf.Abs(x)-.24f)*4);
            var p=new Vector3(x*(.119f-.005f*style)-.014f*cheek*Mathf.Sign(x),
                (y-7.26f)*.109f,(z-.54f)*.113f-.009f*cheek);
            if(style==2)
            {
                // Shape the brow, sockets and open lips directly in the existing
                // surface, keeping the atlas markings attached through jaw motion.
                float Ridge(float centre,float radius)
                {
                    float d=(p.y-centre)/radius;
                    return Mathf.Max(0,1-d*d);
                }
                float side=Mathf.Abs(p.x);
                float orbit=Mathf.Clamp01(1-Mathf.Pow((side-.036f)/.03f,2));
                float lips=Mathf.Clamp01(1-Mathf.Pow(side/.034f,2));
                float depth=orbit*(.006f*Ridge(.018f,.012f)-.012f*Ridge(0,.016f))
                    -.023f*lips*Ridge(-.076f,.016f);
                p.z+=depth*Mathf.InverseLerp(.054f,.09f,p.z);
            }
            vertices.Add(pivot+p);
            float lower=Mathf.InverseLerp(6.65f,6.615f,y)*Mathf.InverseLerp(.25f,1.21f,z);
            weights.Add(new BoneWeight{boneIndex0=bone,weight0=1-lower,boneIndex1=bone+1,weight1=lower});
            // Face tile is the last tile of the 1024 atlas: start 896 px, centre 896 px, 112 x 86 px spans.
            uv.Add(new Vector2(896+x*112,896+(y-7.26f)*86)/1024);
        }
        while(reader.BaseStream.Position<reader.BaseStream.Length)
            surface.Add(offset+reader.ReadUInt16());
    }

    public Mesh FinishMesh(string name,Matrix4x4[] bind=null)
    {
        var mesh=new Mesh{name=name,subMeshCount=2};
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(surface,0);
        mesh.SetTriangles(light,1);
        if(bind!=null){mesh.bindposes=bind;mesh.boneWeights=weights.ToArray();}
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
