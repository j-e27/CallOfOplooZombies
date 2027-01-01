using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class OplooBuild
{
    // One UV unit spans two metres in the survey. Convert Poly Haven GL normals
    // and grayscale roughness (or arm for metals) to the inputs expected by URP Lit.
    // Also the single place that tunes surface texture import settings (aniso, masks).

    // How deep the joints look, as a share of one repeat of the texture: one to five centimetres.
    // tools/surface_heights.py makes the height maps from the normal maps.
    static readonly Dictionary<string,float> depths=new(){
        {"village_brick",.013f},{"square_brick_paving",.0095f},{"rectangular_paving",.006f},
        {"cobblestone_floor_08",.0135f},{"clay_roof_tiles_02",.017f},{"grey_roof_tiles",.013f}
    };

    static Material SurfaceMaterial(string name)
    {
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+name+".mat");
        if(!material)
        {
            material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material,Folder+name+".mat");
        }
        return material;
    }

    static TextureImporter SurfaceImporter(string path)
    {
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(importer==null)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            importer=AssetImporter.GetAtPath(path) as TextureImporter;
        }
        return importer;
    }

    // T1.1: anisotropic filtering (8x) and max 2048 for every surface texture.
    static void TuneSurfaceTexture(string path,TextureImporterType? type=null,bool linear=false)
    {
        var importer=SurfaceImporter(path);
        if(importer==null) return;
        bool dirty=false;
        if(importer.anisoLevel!=8){importer.anisoLevel=8;dirty=true;}
        if(importer.maxTextureSize!=2048){importer.maxTextureSize=2048;dirty=true;}
        if(type.HasValue && importer.textureType!=type.Value){importer.textureType=type.Value;dirty=true;}
        if(linear && importer.sRGBTexture){importer.sRGBTexture=false;dirty=true;}
        if(dirty) importer.SaveAndReimport();
    }

    // Pack a URP Lit metallic/gloss map. Non-metal: (0,0,0,255-Rough).
    // Metal: R = arm.B (metal), A = 255 - arm.G (smoothness), G = B = 0.
    static void PackSurfaceMask(string set,bool metal)
    {
        string prefix=Folder+"Surfaces/"+set+"_";
        string source=prefix+(metal ? "arm.jpg" : "Rough.jpg");
        string mask=prefix+(metal ? "Metal.png" : "Smooth.png");
        if(!File.Exists(source)) return;
        if(!File.Exists(mask) || File.GetLastWriteTimeUtc(source)>File.GetLastWriteTimeUtc(mask))
        {
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            image.LoadImage(File.ReadAllBytes(source));
            var src=image.GetPixels32();
            var dst=new Color32[src.Length];
            if(metal)
                for(int i=0;i<src.Length;i++)
                    dst[i]=new Color32(src[i].b,0,0,(byte)(255-src[i].g));
            else
                for(int i=0;i<src.Length;i++)
                    dst[i]=new Color32(0,0,0,(byte)(255-src[i].r));
            var packed=new Texture2D(image.width,image.height,TextureFormat.RGBA32,false,true);
            packed.SetPixels32(dst);
            packed.Apply();
            File.WriteAllBytes(mask,packed.EncodeToPNG());
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(packed);
            AssetDatabase.ImportAsset(mask,ImportAssetOptions.ForceSynchronousImport);
        }
    }

    static void Apply(string set,float repeat,float relief,float sheen,params string[] names) =>
        Apply(set,repeat,relief,sheen,0f,names);

    static void Apply(string set,float repeat,float relief,float sheen,float metal,params string[] names)
    {
        string prefix=Folder+"Surfaces/"+set+"_";
        string diffuse=prefix+"Diffuse.jpg",normal=prefix+"nor_gl.jpg";
        if(!File.Exists(diffuse) || !File.Exists(normal))
        {
            Debug.LogWarning("OPLOO surface set missing: "+set+" (run tools/fetch_surfaces.py)");
            return;
        }
        TuneSurfaceTexture(diffuse);
        TuneSurfaceTexture(normal,TextureImporterType.NormalMap);
        bool metalSet=metal>0;
        PackSurfaceMask(set,metalSet);
        string mask=prefix+(metalSet ? "Metal.png" : "Smooth.png");
        if(!File.Exists(mask)) return;
        TuneSurfaceTexture(mask,linear:true);
        var diffuseTex=AssetDatabase.LoadAssetAtPath<Texture2D>(diffuse);
        var normalTex=AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
        var maskTex=AssetDatabase.LoadAssetAtPath<Texture2D>(mask);
        foreach(string pair in names)
        {
            var fields=pair.Split('/');
            var material=SurfaceMaterial(fields[0]);
            ColorUtility.TryParseHtmlString("#"+fields[1],out var tint);
            material.color=tint;
            material.mainTexture=diffuseTex;
            material.mainTextureScale=Vector2.one*repeat;
            material.mainTextureOffset=Vector2.zero;
            material.SetTexture("_BumpMap",normalTex);
            material.SetFloat("_BumpScale",relief);
            material.EnableKeyword("_NORMALMAP");
            if(depths.TryGetValue(set,out float depth))
            {
                TuneSurfaceTexture(prefix+"Height.jpg",linear:true);
                material.SetTexture("_ParallaxMap",AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"Height.jpg"));
                material.SetFloat("_Parallax",depth);
                material.EnableKeyword("_PARALLAXMAP");
            }
            material.SetTexture("_MetallicGlossMap",maskTex);
            material.SetFloat("_Metallic",metal);
            material.SetFloat("_Smoothness",sheen);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
        }
    }

    // ---------- T1.2b calm plaster: peel-patch contrast flattened into faint staining ----------
    // Poly Haven worn_plaster_wall has large dark peeled blobs that read as camouflage on the
    // interior Render/Plaster walls. Keep its fine grain and ghosted patch outlines but compress
    // the low-frequency field around the tile mean in linear light.

    static void BlurField(float[] data,int w,int h,int radius,int passes)
    {
        radius=Mathf.Max(1,radius);
        int span=radius*2+1;
        var tmp=new float[w*h];
        var prefix=new float[Mathf.Max(w,h)+1];
        for(int p=0;p<passes;p++)
        {
            // horizontal
            for(int y=0;y<h;y++)
            {
                int row=y*w;
                prefix[0]=0f;
                for(int x=0;x<w;x++) prefix[x+1]=prefix[x]+data[row+x];
                float first=data[row],last=data[row+w-1];
                for(int x=0;x<w;x++)
                {
                    int a=x-radius,b=x+radius;
                    int lo=a<0?0:a,hi=b>=w?w-1:b;
                    float sum=prefix[hi+1]-prefix[lo];
                    // edge-clamped extension of the window
                    if(a<0) sum+=(-a)*first;
                    if(b>=w) sum+=(b-(w-1))*last;
                    tmp[row+x]=sum/span;
                }
            }
            // vertical
            for(int x=0;x<w;x++)
            {
                prefix[0]=0f;
                for(int y=0;y<h;y++) prefix[y+1]=prefix[y]+tmp[y*w+x];
                for(int y=0;y<h;y++)
                {
                    int a=y-radius,b=y+radius;
                    int lo=a<0?0:a,hi=b>=h?h-1:b;
                    float sum=prefix[hi+1]-prefix[lo];
                    if(a<0) sum+=(-a)*tmp[x];
                    if(b>=h) sum+=(b-(h-1))*tmp[(h-1)*w+x];
                    data[y*w+x]=sum/span;
                }
            }
        }
    }

    static string CalmAlbedo(string set,float gain)
    {
        string dir=Folder+"Surfaces/";
        string source=dir+set+"_Diffuse.jpg";
        string target=dir+set+"_Calm.png";
        if(!File.Exists(source)) return null;
        if(!File.Exists(target) || File.GetLastWriteTimeUtc(source)>File.GetLastWriteTimeUtc(target))
        {
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            image.LoadImage(File.ReadAllBytes(source));
            int w=image.width,h=image.height,n=w*h;
            var pixels=image.GetPixels32();
            Object.DestroyImmediate(image);
            var lin=new float[n*3];
            var mean=new float[3];
            for(int i=0;i<n;i++)
            {
                float r=Mathf.GammaToLinearSpace(pixels[i].r/255f);
                float g=Mathf.GammaToLinearSpace(pixels[i].g/255f);
                float b=Mathf.GammaToLinearSpace(pixels[i].b/255f);
                lin[i*3]=r;lin[i*3+1]=g;lin[i*3+2]=b;
                mean[0]+=r;mean[1]+=g;mean[2]+=b;
            }
            for(int c=0;c<3;c++) mean[c]/=n;
            var shifted=new float[n*3];
            var channel=new float[n];
            var low=new float[n];
            var detail=new float[n];
            for(int c=0;c<3;c++)
            {
                for(int i=0;i<n;i++) channel[i]=lin[i*3+c];
                System.Array.Copy(channel,low,n);
                BlurField(low,w,h,Mathf.Max(8,w/16),3);
                System.Array.Copy(channel,detail,n);
                BlurField(detail,w,h,2,1);
                for(int i=0;i<n;i++)
                {
                    float field=mean[c]+(low[i]-mean[c])*gain;
                    float grain=channel[i]/Mathf.Max(detail[i],1e-4f);
                    shifted[i*3+c]=Mathf.Clamp01(field*grain);
                }
            }
            var output=new Color32[n];
            for(int i=0;i<n;i++)
                output[i]=new Color32(
                    (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(shifted[i*3])*255f),
                    (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(shifted[i*3+1])*255f),
                    (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(shifted[i*3+2])*255f),255);
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            tex.SetPixels32(output);
            tex.Apply();
            File.WriteAllBytes(target,tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
        }
        return target;
    }

    // Apply() with the calmed albedo swapped in for the diffuse map (normal, mask and tint unchanged).
    static void ApplyCalm(string set,float gain,float repeat,float relief,float sheen,params string[] names)
    {
        Apply(set,repeat,relief,sheen,0f,names);
        string calm=CalmAlbedo(set,gain);
        if(calm==null) return;
        TuneSurfaceTexture(calm);
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(calm);
        if(texture==null) return;
        foreach(string pair in names)
        {
            var material=SurfaceMaterial(pair.Split('/')[0]);
            material.mainTexture=texture;
            material.mainTextureScale=Vector2.one*repeat;
            EditorUtility.SetDirty(material);
        }
    }

    // Apply() with the colourless copy from tools/neutral_surfaces.py, so that the tint is the real colour.
    static void ApplyNeutral(string set,float repeat,float relief,float sheen,params string[] names)
    {
        Apply(set,repeat,relief,sheen,0f,names);
        string neutral=Folder+"Surfaces/"+set+"_Neutral.jpg";
        TuneSurfaceTexture(neutral);
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(neutral);
        if(texture==null) return;
        foreach(string pair in names)
        {
            var material=SurfaceMaterial(pair.Split('/')[0]);
            material.mainTexture=texture;
            EditorUtility.SetDirty(material);
        }
    }

    // ---------- T1.4 procedural noise + grain textures for the remaining flat materials ----------

    static float GrainHash(int x,int y,int seed)
    {
        unchecked
        {
            uint h=(uint)(x*374761393+y*668265263+seed*1442695041);
            h=(h^(h>>13))*1274126177u;
            h^=h>>16;
            return (h&0xFFFFFF)*(1f/16777215f);
        }
    }

    // Periodic bilinear value noise on a freq x freq grid, 256 px period.
    static float PeriodicNoise(int x,int y,int freq,int seed)
    {
        float fx=(float)x*freq/256f,fy=(float)y*freq/256f;
        int ix=(int)fx,iy=(int)fy;
        float tx=fx-ix,ty=fy-iy;
        tx=tx*tx*(3f-2f*tx);ty=ty*ty*(3f-2f*ty);
        int x0=((ix%freq)+freq)%freq,x1=(x0+1)%freq;
        int y0=((iy%freq)+freq)%freq,y1=(y0+1)%freq;
        float a=GrainHash(x0,y0,seed),b=GrainHash(x1,y0,seed);
        float c=GrainHash(x0,y1,seed),d=GrainHash(x1,y1,seed);
        float ab=a+(b-a)*tx,cd=c+(d-c)*tx;
        return ab+(cd-ab)*ty;
    }

    static void WriteTexturePng(string path,Color32[] pixels,int size)
    {
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path,tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    // 256 px tileable greyscale albedo (multiplied by the material tint) + tangent normal map.
    static void Procedural(string name,float repeat,float relief,float sheen,float metallic,float mottle,float grain,int seed,string texture=null)
    {
        string dir=Folder+"Surfaces/";
        texture??=name;
        string albedoPath=dir+"proc_"+texture+"_Albedo.png",normalPath=dir+"proc_"+texture+"_Normal.png";
        const int size=256;
        if(!File.Exists(albedoPath) || !File.Exists(normalPath))
        {
            var albedo=new Color32[size*size];
            var normal=new Color32[size*size];
            var height=new float[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float n=.55f*PeriodicNoise(x,y,4,seed)+.30f*PeriodicNoise(x,y,11,seed+3)+.15f*PeriodicNoise(x,y,29,seed+7);
                float fine=GrainHash(x,y,seed+11)-.5f;
                height[y*size+x]=.6f*n+.4f*PeriodicNoise(x,y,43,seed+13);
                float shade=Mathf.Clamp01(.92f+mottle*(n-.5f)+grain*fine);
                byte v=(byte)Mathf.RoundToInt(shade*255f);
                albedo[y*size+x]=new Color32(v,v,v,255);
            }
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float l=height[y*size+(x+size-1)%size],r=height[y*size+(x+1)%size];
                float d=height[((y+size-1)%size)*size+x],u=height[((y+1)%size)*size+x];
                float nx=(l-r)*relief*3f,ny=(d-u)*relief*3f,nz=1f;
                float len=Mathf.Sqrt(nx*nx+ny*ny+nz*nz);
                normal[y*size+x]=new Color32(
                    (byte)Mathf.RoundToInt((nx/len*.5f+.5f)*255f),
                    (byte)Mathf.RoundToInt((ny/len*.5f+.5f)*255f),
                    (byte)Mathf.RoundToInt((nz/len*.5f+.5f)*255f),255);
            }
            WriteTexturePng(albedoPath,albedo,size);
            WriteTexturePng(normalPath,normal,size);
            AssetDatabase.ImportAsset(albedoPath,ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(normalPath,ImportAssetOptions.ForceSynchronousImport);
        }
        TuneSurfaceTexture(albedoPath);
        TuneSurfaceTexture(normalPath,TextureImporterType.NormalMap);
        var material=SurfaceMaterial(name);
        material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        material.mainTextureScale=Vector2.one*repeat;
        material.mainTextureOffset=Vector2.zero;
        material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        material.SetFloat("_BumpScale",relief);
        material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_MetallicGlossMap",null);
        material.DisableKeyword("_METALLICSPECGLOSSMAP");
        material.SetFloat("_Metallic",metallic);
        material.SetFloat("_Smoothness",sheen);
        EditorUtility.SetDirty(material);
    }

    // ---------- T1.5 glass smudge / rain-streak roughness ----------

    static void GlassSurface()
    {
        string path=Folder+"Surfaces/glass_smudge_Smooth.png";
        if(!File.Exists(path))
        {
            const int size=256;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                // Vertical rain streaks (stretched in V) plus soft smudges and sparse dried drops.
                float streak=.55f*PeriodicNoise(x,y/5,18,61)+.45f*PeriodicNoise(x,y/3,9,67);
                float smudge=.5f*PeriodicNoise(x,y,5,71)+.5f*PeriodicNoise(x,y,13,73);
                float drops=Mathf.Clamp01((PeriodicNoise(x,y,37,79)-.74f)*5f);
                float clean=Mathf.Clamp01(.88f+.16f*(streak-.5f)+.10f*(smudge-.5f)-.34f*drops);
                byte a=(byte)Mathf.Clamp(Mathf.RoundToInt((.55f+.45f*clean)*255f),0,255);
                pixels[y*size+x]=new Color32(0,0,0,a);
            }
            WriteTexturePng(path,pixels,size);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        }
        TuneSurfaceTexture(path,linear:true);
        var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var glass=SurfaceMaterial("Glass");
        glass.SetTexture("_MetallicGlossMap",mask);
        glass.SetFloat("_Metallic",0f);
        glass.SetFloat("_Smoothness",.78f);
        glass.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(glass);
        var window=SurfaceMaterial("WindowGlass");
        window.SetTexture("_MetallicGlossMap",mask);
        window.SetFloat("_Metallic",0f);
        window.SetFloat("_Smoothness",.86f);
        window.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(window);
    }

    // Slow stains over the whole surface hide the repeat. Each figure is their size in metres.
    static void Stain(params (string name,float metres)[] names)
    {
        string path=Folder+"Surfaces/surface_stains.png";
        TuneSurfaceTexture(path,linear:true);
        var stains=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        foreach(var (name,metres) in names)
        {
            var material=SurfaceMaterial(name);
            material.SetTexture("_DetailAlbedoMap",stains);
            // The detail map repeats on top of the tiling of the base map.
            material.SetTextureScale("_DetailAlbedoMap",Vector2.one*(2/metres/material.mainTextureScale.x));
            material.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(material);
        }
    }

    static void FinishSurfaces()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // T1.1: anisotropic filtering for every surface texture and the generated atlas PNGs.
        foreach(string file in Directory.GetFiles(Folder+"Surfaces"))
        {
            string path=file.Replace('\\','/');
            string name=Path.GetFileName(path);
            if(name.EndsWith(".jpg")) TuneSurfaceTexture(path);
            else if(name.EndsWith(".png"))
            {
                bool normal=name.EndsWith("_Normal.png");
                bool mask=name.EndsWith("_Smooth.png") || name.EndsWith("_Metal.png");
                TuneSurfaceTexture(path,normal ? TextureImporterType.NormalMap : (TextureImporterType?)null,mask);
            }
        }
        foreach(string atlas in new[]{"Brickwork","Roofing","Foliage","Paving","Slabs","Grain","Lawn"})
            TuneSurfaceTexture(Folder+atlas+".png");

        // Existing Poly Haven sets.
        // The brick and the stains are drawn by tools/make_brick.py.
        Apply("village_brick",1.6f,.64f,.65f,"Brick/efdacc","House/d6e3ea","Sand/ffeedd","Clay/e3c1a8","MillBase/d5bdb4","Rose/d6e3ea","Plinth/94807a");
        Apply("wood_floor_worn",.75f,.52f,.89f,"Oak/d6c6b3","Deck/d6bead");
        Apply("grey_roof_tiles",.67f,.85f,.86f,"Slate/b6b8bf","MillRoof/c2bcb5");
        ApplyNeutral("worn_asphalt",.6f,.68f,1,"Asphalt/696d74");
        Apply("rectangular_paving",1,.69f,.87f,"Footway/dce3ef","Drive/eedaca","Parking/dacdc1");
        Apply("square_brick_paving",1,.65f,.92f,"Pavers/ffd7bd","Cycle/f89980");
        // Leaf/Hedge are the solid hedge/tree cores: same green as the OplooFoliage* cards
        // (tints solved against grass_ground's mean so core and card albedo match) and a matte
        // sheen so they don't glint like wet leaves next to the cards' low specular.
        Apply("grass_ground",.8f,.72f,.42f,"Grass/ffe8aa");
        Apply("grass_ground",.8f,.72f,.14f,"Leaf/705736");
        Apply("grass_ground",1.5f,.12f,.08f,"Moss/a0b370");
        Apply("grass_ground",1.3f,.23f,.10f,"Hedge/665135");
        // Both wear the leaves of tools/make_leaves.py (their albedo is Foliage.png).
        var leaves=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Foliage_nor.png");
        foreach(var (name,relief) in new[]{("Leaf",1f),("Hedge",.9f)})
        {
            var core=SurfaceMaterial(name);
            core.SetTexture("_BumpMap",leaves);
            core.SetFloat("_BumpScale",relief);
            EditorUtility.SetDirty(core);
        }

        // T1.2 new CC0 sets (tools/fetch_surfaces.py).
        // Render/Plaster: calm albedo so the peeled patches read as worn plaster, not camouflage.
        ApplyCalm("worn_plaster_wall",.22f,.85f,.40f,.26f,"Render/f4e3bf","Plaster/ede0cb");
        Apply("worn_mossy_plasterwall",.85f,.5f,.22f,"MillPlaster/c2bca6");
        ApplyNeutral("worn_plaster_wall",1f,.6f,.4f,"Limestone/a8a08e","Sill/857a6e","Kerb/a39f96");
        Apply("brown_planks_05",.8f,.55f,.42f,"Timber/887669","Board/d6d3bd");
        ApplyNeutral("brown_planks_05",.8f,.55f,.42f,"Door/2a5553","SlateTrim/44464b");
        Apply("bark_brown_02",1.1f,.7f,.22f,"Bark/8f7a66");
        ApplyNeutral("rusty_metal_02",.8f,.6f,.45f,"Copper/5a6066");
        Apply("dirt_floor",.9f,.55f,.22f,"Soil/7a6552");
        Apply("clay_roof_tiles_02",.67f,.75f,.5f,"Tile/e6d0c2");
        Apply("cobblestone_floor_08",.9f,.7f,.45f,"Cobble/9a938a");
        ApplyNeutral("denim_fabric_03",1.6f,.4f,.28f,"Coat/238380","Fabric/46828a","Linen/928c7e","Rug/ad4937");
        ApplyNeutral("brown_leather",1.2f,.5f,.4f,"Couch/245360");

        // T1.4 remaining flat materials: procedural noise albedo + normal + real smoothness.
        Procedural("Brass",1.5f,.25f,.58f,.85f,.12f,.05f,101);
        Procedural("Gold",1.5f,.22f,.62f,.9f,.10f,.04f,102);
        Procedural("Bronze",1.5f,.28f,.5f,.8f,.14f,.06f,103);
        Procedural("MillGreen",1.1f,.35f,.32f,0f,.14f,.06f,104);
        Procedural("MillRed",1.1f,.35f,.30f,0f,.14f,.06f,105);
        Procedural("Ivory",1.3f,.3f,.34f,0f,.06f,.03f,106);
        // Painted window frames share the plain texture of Ivory.
        Procedural("Frame",1.3f,.3f,.42f,0f,.06f,.03f,106,"Ivory");
        Procedural("Ink",1.4f,.3f,.30f,0f,.08f,.04f,107);
        // Painted steel. Real metal has nothing to reflect here and turned black.
        Procedural("Graphite",1.4f,.3f,.42f,0f,.08f,.04f,107,"Ink");
        Procedural("Charcoal",1.4f,.3f,.42f,0f,.08f,.04f,107,"Ink");

        Stain(("Brick",15),("House",13),("Sand",17),("Clay",15),("MillBase",14),("Rose",11),("Plinth",9),
            ("Plaster",9),("Render",11),("MillPlaster",10),("Limestone",7),
            ("Footway",12),("Drive",11),("Parking",13),("Pavers",10),("Cycle",14),("Asphalt",16),("Cobble",10),("Grass",13),
            ("Slate",9),("MillRoof",8),("Tile",8));

        // T1.5 glass roughness variation. Water.mat is WS-3's.
        GlassSurface();
    }
}
