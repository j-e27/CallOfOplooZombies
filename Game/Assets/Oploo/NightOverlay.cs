using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

// Fixed design coordinates. Cards and labels are recycled as menu states change.
internal sealed class NightOverlay
{
    readonly RectTransform root,art,words;
    readonly Canvas canvas;
    public void Scale(float scale)=>canvas.scaleFactor=scale;
    readonly List<RawImage> images=new();
    readonly List<Text> labels=new();
    readonly Font font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    readonly Texture2D shade,grit;
    readonly Texture2D scratch;
    int cards,lines;

    public NightOverlay(Camera camera)
    {
        root=new GameObject("Nightfall",typeof(RectTransform),typeof(Canvas)).GetComponent<RectTransform>();
        canvas=root.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=camera;
        canvas.planeDistance=.055f;
        art=Layer("Ink");
        words=Layer("Lettering");
        shade=Texture(true);
        grit=Texture(false);
        scratch=new Texture2D(32,96,TextureFormat.RGBA32,false);
        var noise=new System.Random(5);
        for(int y=0;y<96;y++)
        for(int x=0;x<32;x++)
        {
            float width=Mathf.Pow(Mathf.Sin(y*.0329f),.6f)*6;
            float d=Mathf.Abs(x-10-y*.118f-Mathf.Sin(y*.15f));
            scratch.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(width-d+(float)noise.NextDouble()*3)));
        }
        scratch.Apply(false,true);
    }

    RectTransform Layer(string name)
    {
        var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        t.SetParent(root,false);
        t.anchorMin=Vector2.zero;
        t.anchorMax=Vector2.one;
        t.offsetMin=t.offsetMax=Vector2.zero;
        return t;
    }

    static Texture2D Texture(bool vignette)
    {
        const int n=256;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var rng=new System.Random(101);
        var pixels=new Color32[n*n];
        for(int i=0;i<pixels.Length;i++)
        {
            float x=i%n/255f,y=i/n/255f;
            float radius=(x-.5f)*(x-.5f)+(y-.5f)*(y-.5f);
            float dust=(float)rng.NextDouble();
            float a=vignette?Mathf.Clamp01(radius*1.95f-.14f+dust*.054f):
                Mathf.Clamp01(.93f+dust*.08f-(dust<.017f?.18f:0)-Mathf.Max(0,x-.81f)*5.35f);
            pixels[i]=new Color(1,1,1,a);
        }
        tex.SetPixels32(pixels);
        tex.Apply(false,true);
        return tex;
    }

    public void Begin(bool visible)
    {
        root.gameObject.SetActive(visible);
        cards=lines=0;
    }
    public void End()
    {
        for(int i=cards;i<images.Count;i++) images[i].enabled=false;
        for(int i=lines;i<labels.Count;i++) labels[i].enabled=false;
    }

    public void Tally(float x,float y,int round)
    {
        int count=1+(round-1)%5;
        for(int i=0;i<count;i++)
        {
            var mark=Take(images,art,cards++,x+i*13,y+i%2*4,24,55);
            mark.texture=scratch;
            mark.uvRect=new Rect(0,0,1,1);
            mark.color=new Color(.89f,.103f,.061f);
        }
    }

    public void Photo(Texture texture,float x,float y,float w,float h)
    {
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=texture;
        image.uvRect=new Rect(585f/1200,532f/1200,133f/1200,76f/1200);
        image.color=new Color(.94f,.84f,.73f);
    }

    static T Take<T>(List<T> pool,RectTransform layer,int index,float x,float y,float w,float h) where T:Graphic
    {
        if(pool.Count==index)
        {
            var obj=new GameObject(typeof(T).Name,typeof(RectTransform));
            obj.transform.SetParent(layer,false);
            var graphic=obj.AddComponent<T>();
            graphic.raycastTarget=false;
            var r=graphic.rectTransform;
            r.pivot=r.anchorMin=r.anchorMax=new Vector2(0,1);
            pool.Add(graphic);
        }
        var item=pool[index];
        item.enabled=true;
        item.rectTransform.anchoredPosition=new Vector2(x,-y);
        item.rectTransform.sizeDelta=new Vector2(w,h);
        return item;
    }
    public void Panel(float x,float y,float w,float h,Color c,bool rough=false,bool edge=false)
    {
        var image=Take(images,art,cards++,x,y,w,h);
        image.uvRect=new Rect(0,0,1,1);
        image.texture=edge?shade:rough?grit:Texture2D.whiteTexture;
        image.color=c;
    }
    public void Label(float x,float y,float w,float h,string title,int size,Color c,bool centre)
    {
        var text=Take(labels,words,lines++,x,y,w,h);
        text.font=font;
        text.fontSize=size;
        text.fontStyle=FontStyle.Bold;
        text.horizontalOverflow=HorizontalWrapMode.Overflow;
        text.verticalOverflow=VerticalWrapMode.Overflow;
        text.alignment=centre?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        text.color=c;
        text.text=title;
    }
}
