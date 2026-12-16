using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class OplooBuild
{
    // One UV unit spans two metres in the survey. Convert Poly Haven GL normals
    // and grayscale roughness to the inputs expected by URP Lit.
    static void FinishSurfaces()
    {
        void Apply(string set,float repeat,float relief,float sheen,params string[] names)
        {
            string prefix=Folder+"Surfaces/"+set+"_";
            string normal=prefix+"nor_gl.jpg",mask=prefix+"Smooth.png";
            var settings=(TextureImporter)AssetImporter.GetAtPath(normal);
            if(settings.textureType!=TextureImporterType.NormalMap)
            {
                settings.textureType=TextureImporterType.NormalMap;
                settings.SaveAndReimport();
            }
            if(!File.Exists(mask) || File.GetLastWriteTimeUtc(prefix+"Rough.jpg")>File.GetLastWriteTimeUtc(mask))
            {
                var image=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                image.LoadImage(File.ReadAllBytes(prefix+"Rough.jpg"));
                var pixels=image.GetPixels32();
                for(int i=0;i<pixels.Length;i++)
                    pixels[i]=new Color32(0,0,0,(byte)(255-pixels[i].r));
                var packed=new Texture2D(image.width,image.height,TextureFormat.RGBA32,false,true);
                packed.SetPixels32(pixels);
                packed.Apply();
                File.WriteAllBytes(mask,packed.EncodeToPNG());
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(packed);
                AssetDatabase.ImportAsset(mask);
            }
            var linear=(TextureImporter)AssetImporter.GetAtPath(mask);
            if(linear.sRGBTexture){linear.sRGBTexture=false;linear.SaveAndReimport();}
            foreach(string pair in names)
            {
                var fields=pair.Split('/');
                var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+fields[0]+".mat");
                ColorUtility.TryParseHtmlString("#"+fields[1],out var tint);
                material.color=tint;
                material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"Diffuse.jpg");
                material.mainTextureScale=Vector2.one*repeat;
                material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                material.SetFloat("_BumpScale",relief);
                material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(mask));
                material.SetFloat("_Smoothness",sheen);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                EditorUtility.SetDirty(material);
            }
        }
        Apply("brick_wall_001",1.75f,.64f,.65f,"Brick/efdacc","House/fff2e4","Sand/ffeedd","Clay/e3c1a8","MillBase/d5bdb4","Rose/eaa497");
        Apply("wood_floor_worn",.75f,.52f,.89f,"Oak/d6c6b3","Deck/d6bead","Timber/887669");
        Apply("grey_roof_tiles",.67f,.85f,.86f,"Slate/b6b8bf","MillRoof/c2bcb5","Tile/f59a77");
        Apply("worn_asphalt",.6f,.68f,1,"Asphalt/c5d3ec");
        Apply("rectangular_paving",1,.69f,.87f,"Footway/dce3ef","Drive/eedaca","Parking/dacdc1");
        Apply("square_brick_paving",1,.65f,.92f,"Pavers/ffd7bd","Cycle/f89980");
        Apply("grass_ground",.8f,.72f,.42f,"Grass/b2d994");
    }
}
