using UnityEngine;
using System.Collections.Generic;

// Keep the scanned outlines intact. Change only the finish when the light changes.
internal sealed class NightFinish
{
    readonly List<(Renderer renderer,Material day,Material evening,Color tint,float wet)> finishes=new();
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
    // Two-by-one clay bricks. Each four-cell diagonal alternates the
    // direction of the pair, including across the repeat boundary.
    static Texture2D Klinkers()
    {
        const int n=512, count=20;
        var pixels=new Color32[n*n];
        var random=new System.Random(134);
        var tones=new Color[count,count];
        for(int i=0;i<count;i++)
        for(int j=0;j<count;j++)
        {
            float t=(float)random.NextDouble();
            tones[i,j]=Color.Lerp(new(.414f,.39f,.383f),new(.537f,.488f,.455f),t);
        }
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)*count/n,v=(y+.5f)*count/n;
            int a=(int)u,b=(int)v,k=(a+b)%4;
            if(k==1) a--;
            if(k==3) b--;
            float edge=Mathf.Min(Mathf.Min(u-a,a+(k<2?2:1)-u),Mathf.Min(v-b,b+(k<2?1:2)-v));
            float grit=(float)random.NextDouble();
            var c=tones[(a+count)%count,(b+count)%count];
            c*=edge<.022f+grit*.01f?.59f:edge<.065f?1.12f:1;
            c*=.9f+.2f*grit;
            c.a=1;
            pixels[y*n+x]=c;
        }
        var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Oploo keperverband",anisoLevel=8};
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        return texture;
    }
    public NightFinish()
    {
        var colours=new Dictionary<string,string>{
            {"Oak","c4b8af"},{"Grass","d2c096"},
            {"Frame","7d7467"},{"Footway","b3c1d0"},{"Pavers","d3b5aa"},{"Rug","713225"},
            {"Asphalt","50575f"},{"Glass","232735"},{"Render","FFFFFF"}};
        var street=GameObject.Find("Village street detail/Pavers").GetComponent<Renderer>();
        var road=new Material(street.sharedMaterial){mainTexture=Klinkers(),color=Color.white};
        road.DisableKeyword("_NORMALMAP");
        street.sharedMaterial=road;
        foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
        {
            if(!colours.TryGetValue(renderer.name,out string hex) || !renderer.sharedMaterial) continue;
            var day=renderer.sharedMaterial;
            var evening=new Material(day);
            ColorUtility.TryParseHtmlString("#"+hex,out Color tint);
            float wet=renderer.name switch
            {
                "Asphalt"=>.81f,"Pavers"=>.70f,"Footway"=>.64f,
                _=>day.GetFloat("_Smoothness")
            };
            // Render keeps the baked plaster set (WS-1 SurfaceBake) at dusk; only the tint changes.
            finishes.Add((renderer,day,evening,tint,wet));
        }
    }
    // Give a surface built at runtime the same evening finish as a baked one.
    public void Match(string name,string surface)
    {
        var part=GameObject.Find(name);
        int i=finishes.FindIndex(f=>f.renderer.name==surface);
        if(!part || i<0) return;
        var item=finishes[i];
        item.renderer=part.GetComponent<MeshRenderer>();
        finishes.Add(item);
    }
    // The same for a part that already wears the material of a street, by day or in the evening.
    public void Match(Renderer part)
    {
        int i=finishes.FindIndex(f=>f.day==part.sharedMaterial || f.evening==part.sharedMaterial);
        if(i<0) return;
        var item=finishes[i];
        item.renderer=part;
        finishes.Add(item);
    }
    public void Set(float dusk)
    {
        foreach(var item in finishes)
        {
            if(dusk>0)
            {
                item.evening.color=Color.Lerp(item.day.color,item.tint,dusk);
                item.evening.SetFloat("_Smoothness",Mathf.Lerp(item.day.GetFloat("_Smoothness"),item.wet,dusk));
            }
            var material=dusk>0?item.evening:item.day;
            if(item.renderer.sharedMaterial==material) continue;
            item.renderer.sharedMaterial=material;
            if(Thin.On) Thin.Dress(item.renderer);
        }
    }
}
