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
    readonly Texture2D scratch,stain,skull;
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
        scratch.wrapMode=TextureWrapMode.Clamp;
        scratch.Apply(false,true);
        stain=BloodInk();
        skull=new Texture2D(96,96,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<96;y++)
        for(int x=0;x<96;x++)
        {
            float u=Mathf.Abs(x-47.5f),v=y-53;
            bool bone=u*u+v*v<40*40 || u<31 && y>24 && y<50 || u<21 && y>5 && y<33;
            bool socket=(u-17)*(u-17)+(v+5-u*.27f)*(v+5-u*.27f)<119;
            bool nose=y>24 && y<39 && u<(39-y)*.47f;
            bool teeth=y<16 && (u<1.6f || Mathf.Abs(u-10)<1.6f);
            skull.SetPixel(x,y,bone && !socket && !nose && !teeth?Color.white:Color.clear);
        }
        skull.Apply(true,true);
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

    // A single irregular wash and scattered droplets, shared by both counters.
    static Texture2D BloodInk()
    {
        const int n=256;
        var pixels=new Color32[n*n];
        var random=new System.Random(38);
        float Rand()=>(float)random.NextDouble();
        for(int i=0;i<165;i++)
        {
            bool core=i<30;
            int cx=(int)(128+(Rand()-.5f)*(core?100:230));
            int cy=(int)(125+(Rand()-.5f)*(core?42:230)-(cx-128)*.29f);
            int r=core?12+(int)(Rand()*34):2+(int)(Mathf.Pow(Rand(),5)*11);
            for(int y=Mathf.Max(0,cy-r);y<Mathf.Min(n,cy+r);y++)
            for(int x=Mathf.Max(0,cx-r);x<Mathf.Min(n,cx+r);x++)
            {
                float d=Mathf.Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy))/r;
                float a=Mathf.Clamp01((1-d)*6+Rand()*.36f-.25f)*(.66f+.34f*Rand());
                int p=y*n+x;
                if(a*255>pixels[p].a) pixels[p]=new Color(1,1,1,a);
            }
        }
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        return tex;
    }

    void Stamp(Texture texture,float x,float y,float w,float h,float angle,Color tint)
    {
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=texture;
        image.uvRect=new Rect(0,0,1,1);
        image.color=tint;
        image.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
    }

    public void Kills(float x,float y,int count,int points,Color tint)
    {
        Stamp(skull,x,y+2,29,29,0,tint);
        Label(x+37,y,510,34,$"{count}     /     {points} points",22,tint,false);
    }

    public void Tally(float x,float y,int round)
    {
        var red=new Color(.79f,.045f,.03f);
        if(round>10){Digits(x,y-7,round.ToString(),82,red);return;}
        for(int i=0;i<round;i++)
        {
            int k=i%5;
            bool slash=k==4;
            float left=x+i/5*105+(slash?84:k*21);
            float top=y+(slash?-4:k%2*6);
            float angle=slash?-37:k%2==0?6:3;
            float length=slash?120:88-k;
            Stamp(scratch,left+1,top+2,21,length,angle,new Color(.06f,0,0,.95f));
            Stamp(scratch,left,top,19,length,angle,red);
        }
    }

    public void Splash(float x,float y,float w,float h,float opacity)
        =>Stamp(stain,x,y,w,h,0,new Color(.39f,.005f,.016f,opacity));

    public void Digits(float x,float y,string value,int size,Color tint)
    {
        for(int i=1;i>=0;i--)
        {
            Label(x+i,y+2*i,500,size*1.3f,value,size,i==1?new Color(0,0,0,.94f):tint,false);
            labels[lines-1].rectTransform.localScale=new Vector3(.69f,1,1);
        }
    }

    public void Threat(float x,float y,float angle)
    {
        for(int i=-1;i<=1;i+=2)
            Stamp(Texture2D.whiteTexture,x,y,18,3,angle+i*44,new Color(1,.92f,.83f,.83f));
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
        item.rectTransform.localRotation=Quaternion.identity;
        item.rectTransform.localScale=Vector3.one;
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
