using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class OplooBuild
{
    // One UV unit spans two metres in the survey. Convert Poly Haven GL normals
    // and grayscale roughness (or arm for metals) to the inputs expected by URP Lit.
    // Also the single place that tunes surface texture import settings (aniso, masks).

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
            material.SetTexture("_MetallicGlossMap",maskTex);
            material.SetFloat("_Metallic",metal);
            material.SetFloat("_Smoothness",sheen);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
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
    static void Procedural(string name,float repeat,float relief,float sheen,float metallic,float mottle,float grain,int seed)
    {
        string dir=Folder+"Surfaces/";
        string albedoPath=dir+"proc_"+name+"_Albedo.png",normalPath=dir+"proc_"+name+"_Normal.png";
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

    // ---------- T1.3/WS-1b baked WeatheredMesh atlases under Resources/Atlases ----------

    static void BakeWeatheredAtlases()
    {
        string dir=Folder+"Resources/Atlases/";
        WeatheredMesh.BakeAll(dir);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(string file in Directory.GetFiles(dir,"*.png"))
        {
            string path=file.Replace('\\','/');
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null) continue;
            bool albedo=Path.GetFileName(path).EndsWith("_albedo.png");
            bool dirty=false;
            // Match the runtime textures pixel-for-pixel: uncompressed RGBA32, mipmaps on,
            // albedo sRGB and normal/gloss linear (their channels are URP desktop-packed raw values,
            // so they stay Default type, NOT NormalMap). Readable=false is fine for materials.
            if(importer.textureType!=TextureImporterType.Default){importer.textureType=TextureImporterType.Default;dirty=true;}
            if(importer.sRGBTexture!=albedo){importer.sRGBTexture=albedo;dirty=true;}
            if(!importer.mipmapEnabled){importer.mipmapEnabled=true;dirty=true;}
            if(importer.isReadable){importer.isReadable=false;dirty=true;}
            if(importer.wrapMode!=TextureWrapMode.Clamp){importer.wrapMode=TextureWrapMode.Clamp;dirty=true;}
            if(importer.filterMode!=FilterMode.Bilinear){importer.filterMode=FilterMode.Bilinear;dirty=true;}
            if(importer.anisoLevel!=8){importer.anisoLevel=8;dirty=true;}
            if(importer.maxTextureSize!=2048){importer.maxTextureSize=2048;dirty=true;}
            if(importer.textureCompression!=TextureImporterCompression.Uncompressed){importer.textureCompression=TextureImporterCompression.Uncompressed;dirty=true;}
            if(importer.alphaIsTransparency){importer.alphaIsTransparency=false;dirty=true;}
            if(dirty) importer.SaveAndReimport();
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
        Apply("brick_wall_001",1.75f,.64f,.65f,"Brick/efdacc","House/fff2e4","Sand/ffeedd","Clay/e3c1a8","MillBase/d5bdb4","Rose/eaa497","Plinth/634b45");
        Apply("wood_floor_worn",.75f,.52f,.89f,"Oak/d6c6b3","Deck/d6bead");
        Apply("grey_roof_tiles",.67f,.85f,.86f,"Slate/b6b8bf","MillRoof/c2bcb5");
        Apply("worn_asphalt",.6f,.68f,1,"Asphalt/c5d3ec");
        Apply("rectangular_paving",1,.69f,.87f,"Footway/dce3ef","Drive/eedaca","Parking/dacdc1");
        Apply("square_brick_paving",1,.65f,.92f,"Pavers/ffd7bd","Cycle/f89980");
        Apply("grass_ground",.8f,.72f,.42f,"Grass/b2d994","Leaf/879e4a","Hedge/647f3c");

        // T1.2 new CC0 sets (tools/fetch_surfaces.py).
        Apply("worn_plaster_wall",.85f,.45f,.26f,"Render/f4e3bf","Plaster/ede0cb");
        Apply("worn_mossy_plasterwall",.85f,.5f,.22f,"MillPlaster/c2bca6");
        Apply("granite_tile",1f,.55f,.55f,"Limestone/d4c4a4","Sill/b69c81","Frame/f6edd6","Kerb/ded7c3");
        Apply("brown_planks_05",.8f,.55f,.42f,"Timber/887669","Door/214544","Board/d6d3bd","SlateTrim/303237");
        Apply("bark_brown_02",1.1f,.7f,.22f,"Bark/6b5745");
        Apply("metal_plate",.9f,.55f,.55f,1f,"Graphite/363335","Charcoal/252b34");
        Apply("rusty_metal_02",.8f,.6f,.45f,1f,"Copper/40434c");
        Apply("dirt_floor",.9f,.55f,.22f,"Soil/594738");
        Apply("clay_roof_tiles_02",.67f,.75f,.5f,"Tile/e6d0c2");
        Apply("cobblestone_floor_08",.9f,.7f,.45f,"Cobble/9a938a");
        Apply("denim_fabric_03",1.6f,.4f,.28f,"Coat/238380","Fabric/46828a","Linen/928c7e","Rug/ad4937");
        Apply("brown_leather",1.2f,.5f,.4f,"Couch/245360");

        // T1.4 remaining flat materials: procedural noise albedo + normal + real smoothness.
        Procedural("Brass",1.5f,.25f,.58f,.85f,.12f,.05f,101);
        Procedural("Gold",1.5f,.22f,.62f,.9f,.10f,.04f,102);
        Procedural("Bronze",1.5f,.28f,.5f,.8f,.14f,.06f,103);
        Procedural("MillGreen",1.1f,.35f,.32f,0f,.14f,.06f,104);
        Procedural("MillRed",1.1f,.35f,.30f,0f,.14f,.06f,105);
        Procedural("Ivory",1.3f,.3f,.34f,0f,.06f,.03f,106);
        Procedural("Ink",1.4f,.3f,.30f,0f,.08f,.04f,107);

        // T1.5 glass roughness variation. Water.mat is WS-3's.
        GlassSurface();

        // WS-1b: bake the runtime WeatheredMesh atlases so startup loads instead of generating.
        BakeWeatheredAtlases();
    }
}
