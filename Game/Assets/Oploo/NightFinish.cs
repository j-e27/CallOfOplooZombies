using UnityEngine;
using System.Collections.Generic;

// Keep the scanned outlines intact. Change only the finish when the light changes.
internal sealed class NightFinish
{
    readonly List<(Renderer renderer,Material day,Material evening)> finishes=new();
    static Texture2D Plaster()
    {
        const int n=512;
        var pixels=new Color32[n*n];
        var rng=new System.Random(38);
        for(int i=0;i<pixels.Length;i++)
        {
            float u=(i%n)/(float)n,v=(i/n)/(float)n;
            float height=v*3.12f;
            float x=17+4*Mathf.Sin(2*Mathf.PI*u), y=14+4*Mathf.Cos(2*Mathf.PI*u);
            float stain=Mathf.PerlinNoise(x+v*8,y-v*9);
            float cracks=Mathf.PerlinNoise(x*5+v*14,y*4+v*11);
            float grain=(float)rng.NextDouble();
            float wear=.57f+.38f*stain+.15f*cracks+.17f*grain;
            Color paint=new(.81f,.78f,.69f);
            if(height<1.04f) paint=new(.31f,.365f,.331f);
            if(height<.19f || Mathf.Abs(height-1.04f)<.034f || height>2.92f)
                paint=new(.22f,.16f,.12f);
            if(Mathf.Abs(height-1.086f)<.009f || Mathf.Abs(height-.203f)<.007f)
                paint=new(.6f,.46f,.28f);
            float erosion=stain+.32f*cracks+.13f*grain;
            if(erosion<.415f)
                paint=Color.Lerp(paint,new Color(.28f,.213f,.15f),.34f);
            if(height>2.14f) wear*=1-Mathf.SmoothStep(0,.52f,(height-2.14f)*(.45f+stain));
            paint*=wear;
            paint.a=1;
            pixels[i]=paint;
        }
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Smoke stained limewash"};
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        return tex;
    }
    public NightFinish()
    {
        var colours=new Dictionary<string,string>{
            {"Oak","c4b8af"},{"Grass","a7ba89"},{"Hedge","46422F"},{"Leaf","555138"},
            {"Frame","b5aa92"},{"Footway","b3c1d0"},{"Pavers","d3b5aa"},{"Rug","713225"},
            {"Asphalt","91a8c4"},{"Glass","232735"},{"Render","FFFFFF"}};
        foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
        {
            if(!colours.TryGetValue(renderer.name,out string hex) || !renderer.sharedMaterial) continue;
            var day=renderer.sharedMaterial;
            var evening=new Material(day);
            ColorUtility.TryParseHtmlString("#"+hex,out Color tint);
            evening.color=tint;
            if(renderer.name=="Render")
            {
                evening.mainTexture=Plaster();
                evening.mainTextureScale=new Vector2(.51f,2/3.12f);
                // Horizontal faces only sample limewash, keeping skirting off ceilings.
                var mesh=renderer.GetComponent<MeshFilter>().mesh;
                var uv=mesh.uv;
                var normals=mesh.normals;
                for(int i=0;i<uv.Length;i++)
                    if(Mathf.Abs(normals[i].y)>.6f)
                        uv[i].y=.68f+Mathf.Repeat(uv[i].y*.21f,.31f);
                mesh.uv=uv;
            }
            finishes.Add((renderer,day,evening));
        }
    }
    public void Set(bool dusk)
    {
        foreach(var item in finishes)
            item.renderer.sharedMaterial=dusk?item.evening:item.day;
    }
}
