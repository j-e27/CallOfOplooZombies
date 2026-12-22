using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Globalization;

// Fixed design coordinates. Cards and labels are recycled as menu states change.
internal sealed class NightOverlay
{
    readonly RectTransform root,art,words;
    readonly Canvas canvas;
    public void Scale(float scale)=>canvas.scaleFactor=scale;
    readonly List<RawImage> images=new();
    readonly List<Text> labels=new();
    internal static Font Body => Resources.Load<Font>("Barlow-SemiBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    readonly Font font=Body,head=Resources.Load<Font>("BarlowCondensed-Bold");
    readonly Texture2D shade,grit,ramp;
    readonly Texture2D scratch,stain,skull,infinity;
    readonly Texture2D[] perkIcons;
    int cards,lines;
    const float FeedTime=NightWatch.AwardLife;
    const int FeedRows=5;
    const float FeedRowStep=34;
    static string Scored(int value)=>value.ToString("N0",CultureInfo.InvariantCulture);

    // Transparent centre shows the same camera and recoil used by the shot.
    readonly Texture2D lens=ScopeLens();
    static Texture2D ScopeLens()
    {
        const int n=512;
        var lens=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float dx=(2*x+1f)/n-1,dy=(2*y+1f)/n-1;
            float r=Mathf.Sqrt(dx*dx+dy*dy);
            pixels[y*n+x]=r>.96f?Color.black:r>.95f?new Color(.14f,.15f,.15f):
                r>.92f?new Color(.025f,.03f,.035f):new Color(0,0,0,.68f*Mathf.Pow(r/.92f,12));
        }
        lens.SetPixels32(pixels);
        lens.Apply(false,true);
        return lens;
    }

    public void Scope(float w,float h)
    {
        float x=w*.5f,y=h*.5f,d=Mathf.Min(w,h),r=d*.46f;
        Stamp(lens,x-d*.5f,y-d*.5f,d,d,0,Color.white);
        if(w>d)
        {
            Panel(0,0,x-d*.5f+1,h,Color.black);
            Panel(x+d*.5f-1,0,x-d*.5f+1,h,Color.black);
        }
        if(h>d)
        {
            Panel(0,0,w,y-d*.5f+1,Color.black);
            Panel(0,y+d*.5f-1,w,y-d*.5f+1,Color.black);
        }
        float hair=1.4f/canvas.scaleFactor;
        Stroke(x,y,2*r,hair,0,Color.black);
        Stroke(x,y,hair,2*r,0,Color.black);
        for(int s=-1;s<=1;s+=2)
        {
            Stroke(x+s*r*.69f,y,r*.64f,4*hair,0,Color.black);
            if(s>0) Stroke(x,y+r*.69f,4*hair,r*.64f,0,Color.black);
            for(int i=1;i<=5;i++)
            {
                float offset=s*i*r*.06f,tick=r*(i%2==0?.04f:.023f);
                Stroke(x+offset,y,hair,tick,0,Color.black);
                Stroke(x,y+offset,tick,hair,0,Color.black);
            }
        }
        Stroke(x,y,3*hair,3*hair,0,new Color(1,.31f,.12f));
    }

    public NightOverlay()
    {
        root=new GameObject("Nightfall",typeof(RectTransform),typeof(Canvas)).GetComponent<RectTransform>();
        canvas=root.GetComponent<Canvas>();
        // Present at display resolution, after scene scaling, bloom and colour grading.
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect=true;
        canvas.sortingOrder=200;
        canvas.planeDistance=.055f;
        art=Layer("Ink");
        words=Layer("Lettering");
        shade=Texture(true);
        grit=Texture(false);
        ramp=new Texture2D(64,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        for(int x=0;x<64;x++)
        {
            float t=1-x/63f;
            ramp.SetPixel(x,0,new Color(1,1,1,.93f*t*t*(3-2*t)));
        }
        ramp.Apply(false,true);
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
        infinity=InfinityInk();
        perkIcons=new Texture2D[6];
        for(int i=0;i<perkIcons.Length;i++) perkIcons[i]=PerkInk(i);
    }

    public void PerkIcon(int kind,float x,float y,float size,Color tint)
        =>Stamp(perkIcons[kind],x,y,size,size,0,tint);

    // HUD perk badges: 0 Juggernog, 1 Oploo Oranje, 2 Mule Kick, 3 Double Tap II,
    // 4 Deadshot, 5 Quick Revive.
    static Texture2D PerkInk(int kind)
    {
        const int S=48,SS=3;
        var tex=new Texture2D(S,S,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<S;y++)
        for(int x=0;x<S;x++)
        {
            int hits=0;
            for(int sy=0;sy<SS;sy++)
            for(int sx=0;sx<SS;sx++)
            {
                float u=(x+(sx+.5f)/SS)/S*2-1,v=(y+(sy+.5f)/SS)/S*2-1;
                if(PerkShape(kind,u,v)) hits++;
            }
            tex.SetPixel(x,y,new Color(1,1,1,hits/(float)(SS*SS)));
        }
        tex.Apply(true,true);
        return tex;
    }
    static readonly float[] Bolt={.20f,.90f,.62f,.90f,.36f,.22f,.62f,.22f,-.18f,-.90f,.02f,-.16f,-.28f,-.16f};
    static bool PerkShape(int kind,float u,float v)
    {
        switch(kind)
        {
            case 0:
                return Mathf.Abs(u)<.21f && Mathf.Abs(v)<.78f || Mathf.Abs(v)<.21f && Mathf.Abs(u)<.78f;
            case 1:
                return InPoly(u,v,Bolt);
            case 2:
                return Round(u+.54f,v) || Round(u,v) || Round(u-.54f,v);
            case 3:
                return Bar(u+.28f,v) || Bar(u-.28f,v);
            case 4:
            {
                float r=Mathf.Sqrt(u*u+v*v);
                return r>.50f && r<.63f || (Mathf.Abs(u)<.07f || Mathf.Abs(v)<.07f) && r<.96f;
            }
            default:
            {
                float r=Mathf.Sqrt(u*u+v*v);
                return r>.56f && r<.70f || Mathf.Abs(u)<.14f && Mathf.Abs(v)<.40f || Mathf.Abs(v)<.14f && Mathf.Abs(u)<.40f;
            }
        }
    }
    static bool Bar(float u,float v)
        =>Mathf.Abs(u)<.16f && Mathf.Abs(v)<.62f || Mathf.Abs(v)>.68f && Mathf.Abs(v)<.80f && Mathf.Abs(u)<.36f;
    static bool Round(float u,float v)
    {
        bool body=Mathf.Abs(u)<.15f && v>-.70f && v<.34f;
        bool tip=v>=.34f && v<.86f && Mathf.Abs(u)<(.86f-v)*.29f;
        return body || tip;
    }
    static bool InPoly(float x,float y,float[] p)
    {
        bool inside=false;
        for(int i=0,j=p.Length-2;i<p.Length;j=i,i+=2)
        {
            float xi=p[i],yi=p[i+1],xj=p[j],yj=p[j+1];
            if((yi>y)!=(yj>y) && x<(xj-xi)*(y-yi)/(yj-yi)+xi) inside=!inside;
        }
        return inside;
    }

    static Texture2D InfinityInk()
    {
        const int W=96,H=64,N=240;
        var tex=new Texture2D(W,H,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var pts=new Vector2[N];
        for(int i=0;i<N;i++)
        {
            float t=i/(float)N*Mathf.PI*2f,s=Mathf.Sin(t),c=Mathf.Cos(t),d=1f+s*s;
            pts[i]=new Vector2(31f*c/d,-13f*s*c/d);
        }
        for(int y=0;y<H;y++)
        for(int x=0;x<W;x++)
        {
            var p=new Vector2(x-W*.5f+.5f,y-H*.5f+.5f);
            float best=1e9f;
            for(int i=0;i<N;i++)
            {
                Vector2 q=pts[i],e=pts[(i+1)%N]-q;
                float k=Mathf.Clamp01(Vector2.Dot(p-q,e)/Mathf.Max(.0001f,e.sqrMagnitude));
                float dist=(p-(q+e*k)).sqrMagnitude;
                if(dist<best) best=dist;
            }
            tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01((4.1f-Mathf.Sqrt(best))/1.2f)));
        }
        tex.Apply(true,true);
        return tex;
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

    // Camera.Render only includes camera-space canvases in offscreen test captures.
    public void CaptureCamera(Camera camera)
    {
        canvas.renderMode=camera?RenderMode.ScreenSpaceCamera:RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera=camera;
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

    // Flat-colour bar rotated about its own centre: reticle ticks and hit-marker arms.
    void Stroke(float cx,float cy,float w,float h,float angle,Color tint)
    {
        var image=Take(images,art,cards++,cx,cy,w,h,new Vector2(.5f,.5f));
        image.texture=Texture2D.whiteTexture;
        image.uvRect=new Rect(0,0,1,1);
        image.color=tint;
        image.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
    }

    // Per-gun reticle, indexed like NightWatch.Catalogue: gap, arm, thickness, centre dot, ring.
    static readonly float[] ReticleGap={10,11,14,13,14,10,11,11,12,13,15,18,11};
    static readonly float[] ReticleArm={7,8,5.5f,9,10,7,8.5f,7.5f,8.5f,9,6,11,8};
    static readonly float[] ReticleWidth={2.2f,2f,3.2f,2f,2.1f,2.1f,2.6f,1.9f,1.9f,1.9f,3.2f,1.5f,1.9f};
    static readonly float[] ReticleDot={2f,1.5f,2.6f,1.6f,1.8f,1.9f,2.2f,1.4f,1.5f,1.5f,2.6f,1.3f,1.5f};
    static readonly bool[] ReticleRing={false,false,true,false,false,false,false,false,false,false,true,false,false};

    // Reticle: the gun's own sight picture. `bloom` opens the gap as the gun is fired and
    // `aim` gathers it tight toward the sights; `flash` warms the colour on a hit / kill.
    // Every stroke gets a dark under-stroke so it stays legible on the night grade.
    public void Reticle(float cx,float cy,int gun,float aim,float bloom,float alpha,float flash)
    {
        if(alpha<=.01f) return;
        gun=Mathf.Clamp(gun,0,ReticleGap.Length-1);
        float ads=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(aim));
        float gap=Mathf.Max(3f,bloom);
        float arm=ReticleArm[gun]*Mathf.Lerp(1f,.85f,ads);
        float thick=ReticleWidth[gun]*Mathf.Lerp(1f,.85f,ads);
        float dot=ReticleDot[gun];
        float heat=Mathf.Clamp01(flash);
        var line=Color.Lerp(new Color(1,1,1,alpha),new Color(1f,.42f,.22f,alpha),heat);
        var ink=new Color(0f,0f,0f,alpha*.58f);
        if(ReticleRing[gun])
        {
            float radius=gap+arm*.45f;
            const int Segments=12;
            for(int i=0;i<Segments;i++)
            {
                float deg=i*(360f/Segments);
                float a=deg*Mathf.Deg2Rad;
                float px=cx+Mathf.Cos(a)*radius,py=cy+Mathf.Sin(a)*radius;
                float rot=-(deg+90f);
                Stroke(px,py,arm*.62f+2.2f,thick+2.2f,rot,ink);
                Stroke(px,py,arm*.62f,thick,rot,line);
            }
        }
        else
        {
            float d=gap+arm*.5f;
            Stroke(cx-d,cy,arm+2.4f,thick+2.4f,0f,ink);
            Stroke(cx+d,cy,arm+2.4f,thick+2.4f,0f,ink);
            Stroke(cx,cy-d,thick+2.4f,arm+2.4f,0f,ink);
            Stroke(cx,cy+d,thick+2.4f,arm+2.4f,0f,ink);
            Stroke(cx-d,cy,arm,thick,0f,line);
            Stroke(cx+d,cy,arm,thick,0f,line);
            Stroke(cx,cy-d,thick,arm,0f,line);
            Stroke(cx,cy+d,thick,arm,0f,line);
        }
        Stroke(cx,cy,dot+2.2f,dot+2.2f,0f,ink);
        Stroke(cx,cy,dot,dot,0f,line);
    }

    // Hit confirmation at the crosshair centre. Body hit: white ticks. Kill: red ticks,
    // wider, longer-lived and snapping outward. Headshot adds gold tips beyond each tick.
    public void Hitmarker(float cx,float cy,float age,bool head,bool kill)
    {
        float life=kill?.40f:.22f;
        if(age<0f || age>=life) return;
        float t=age/life;
        float fade=1f-t*t;
        float snap=kill?1f+.4f*(1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(age/.06f))):1f;
        var tint=kill?new Color(1f,.12f,.07f,1f):new Color(1f,1f,1f,1f);
        tint.a=fade*(kill?.98f:.88f);
        var ink=new Color(0f,0f,0f,tint.a*.6f);
        float radius=(kill?13.5f:10.5f)*snap;
        float length=(kill?9f:6.5f)*snap;
        float thick=kill?3f:2f;
        for(int i=0;i<4;i++)
        {
            float deg=45f+90f*i;
            float a=deg*Mathf.Deg2Rad;
            float px=cx+Mathf.Cos(a)*radius,py=cy+Mathf.Sin(a)*radius;
            float rot=-deg;
            Stroke(px,py,length+2.4f,thick+2.4f,rot,ink);
            Stroke(px,py,length,thick,rot,tint);
            if(head)
            {
                var gold=new Color(1f,.88f,.5f,tint.a*.95f);
                float tip=length*.52f;
                float reach=radius+length*.5f+tip*.5f;
                Stroke(cx+Mathf.Cos(a)*reach,cy+Mathf.Sin(a)*reach,tip+2f,thick*.55f+2f,rot,ink);
                Stroke(cx+Mathf.Cos(a)*reach,cy+Mathf.Sin(a)*reach,tip,thick*.55f,rot,gold);
            }
        }
    }

    // Kills / points tally on the pause and defeat pages: skull, count, then score.
    public void Kills(float x,float y,int count,int points,Color tint)
    {
        Stamp(skull,x,y+1,31,31,0,tint);
        Glyph(x+42,y,76,34,count.ToString(),23,tint,TextAnchor.MiddleRight,new Vector2(0,1),true);
        Glyph(x+124,y,22,34,"/",23,new Color(1,.69f,.32f,.85f),TextAnchor.MiddleCenter,new Vector2(0,1),true);
        Glyph(x+150,y,360,34,Scored(points)+" points",23,tint,TextAnchor.MiddleLeft,new Vector2(0,1),true);
    }

    public void Tally(float x,float y,int round)
    {
        var red=new Color(.9f,.075f,.035f);
        var ink=new Color(.05f,0,0,.96f);
        if(round>10){Digits(x,y-7,round.ToString(),82,red);return;}
        for(int i=0;i<round;i++)
        {
            int k=i%5;
            bool slash=k==4;
            float left=x+i/5*112+(slash?90:k*23);
            float top=y+(slash?-4:k%2*6);
            float angle=slash?-37:k%2==0?6:3;
            float length=slash?124:90-k;
            Stamp(scratch,left+2,top+3,24,length,angle,ink);
            Stamp(scratch,left,top,22,length,angle,red);
        }
    }

    public void Splash(float x,float y,float w,float h,float opacity)
        =>Stamp(stain,x,y,w,h,0,new Color(.39f,.005f,.016f,opacity));

    public void Digits(float x,float y,string value,int size,Color tint)
    {
        for(int i=1;i>=0;i--)
            Glyph(x+i,y+2*i,500,size*1.3f,value,size,i==1?new Color(0,0,0,.94f):tint,TextAnchor.MiddleLeft,new Vector2(0,1),false);
    }

    // Right-anchored condensed numerals; the right edge stays put as digits change.
    public void DigitsRight(float right,float y,string value,int size,Color tint)
    {
        Glyph(right+2,y+2,620,size*1.3f,value,size,new Color(0,0,0,.88f*tint.a),TextAnchor.MiddleRight,new Vector2(1,1),false);
        Glyph(right,y,620,size*1.3f,value,size,tint,TextAnchor.MiddleRight,new Vector2(1,1),false);
    }

    public void Threat(float x,float y,float angle)=>Threat(x,y,angle,new Color(1,.92f,.83f,.83f));
    public void Threat(float x,float y,float angle,Color tint)
    {
        for(int i=-1;i<=1;i+=2)
            Stamp(Texture2D.whiteTexture,x,y,18,3,angle+i*44,tint);
    }

    public void Photo(Texture texture,float x,float y,float w,float h)
    {
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=texture;
        image.uvRect=new Rect(585f/1200,532f/1200,133f/1200,76f/1200);
        image.color=new Color(.94f,.84f,.73f);
    }

    // Draw above late transparent effects such as glowing eyes and fire.
    static Material lettering;
    internal static Material Foreground {
        get {
            if(!lettering) lettering=new Material(Graphic.defaultGraphicMaterial){renderQueue=3900};
            return lettering;
        }
    }
    static T Take<T>(List<T> pool,RectTransform layer,int index,float x,float y,float w,float h,Vector2? pivot=null) where T:Graphic
    {
        if(pool.Count==index)
        {
            var obj=new GameObject(typeof(T).Name,typeof(RectTransform));
            obj.transform.SetParent(layer,false);
            var graphic=obj.AddComponent<T>();
            graphic.raycastTarget=false;
            graphic.material=Foreground;
            pool.Add(graphic);
        }
        var item=pool[index];
        item.enabled=true;
        item.rectTransform.localRotation=Quaternion.identity;
        item.rectTransform.localScale=Vector3.one;
        // Anchors stay at the parent's top-left; only the pivot moves, so x/y always
        // read as the pivot's design-space offset from that corner.
        item.rectTransform.anchorMin=item.rectTransform.anchorMax=new Vector2(0,1);
        item.rectTransform.pivot=pivot??new Vector2(0,1);
        item.rectTransform.anchoredPosition=new Vector2(x,-y);
        item.rectTransform.sizeDelta=new Vector2(w,h);
        return item;
    }

    // Rough ink cards sit on a soft dark bleed so they stay readable over bright scenes.
    public void Panel(float x,float y,float w,float h,Color c,bool rough=false,bool edge=false)
    {
        if(rough)
        {
            var back=Take(images,art,cards++,x-3,y-3,w+6,h+6);
            back.uvRect=new Rect(0,0,1,1);
            back.texture=Texture2D.whiteTexture;
            back.color=new Color(0,0,0,.42f*c.a);
        }
        var image=Take(images,art,cards++,x,y,w,h);
        image.uvRect=new Rect(0,0,1,1);
        image.texture=edge?shade:rough?grit:Texture2D.whiteTexture;
        image.color=c;
    }

    // Solid card followed by a smooth fade to the right: left-hand menu panels.
    public void Wash(float x,float y,float w,float h,Color c,float solid,float fade)
    {
        // Clamp the left side to the first texel for one uninterrupted gradient.
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=ramp;
        image.uvRect=new Rect(-solid/fade,0,w/fade,1);
        image.color=c;
    }

    public void Frame(float x,float y,float w,float h,float thickness,Color c)
    {
        Panel(x,y,w,thickness,c);
        Panel(x,y+h-thickness,w,thickness,c);
        Panel(x,y,thickness,h,c);
        Panel(x+w-thickness,y,thickness,h,c);
    }

    public void Label(float x,float y,float w,float h,string title,int size,Color c,bool centre)
        =>Glyph(x,y,w,h,title,size,c,centre?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft,new Vector2(0,1),true);

    // Right-aligned label ending at `right`.
    public void Right(float right,float y,float h,string title,int size,Color c)
        =>Glyph(right,y,640,h,title,size,c,TextAnchor.MiddleRight,new Vector2(1,1),true);

    Text Glyph(float x,float y,float w,float h,string title,int size,Color c,TextAnchor align,Vector2 pivot,bool shadow)
    {
        if(shadow && c.a>.02f)
        {
            float shadeAlpha=Mathf.Clamp01(c.a)*(size>=24?.86f:.58f);
            float offset=1f/canvas.scaleFactor;
            var back=Take(labels,words,lines++,x+offset,y+offset,w,h,pivot);
            Style(back,title,size,new Color(0,0,0,shadeAlpha*.8f),align);
        }
        var text=Take(labels,words,lines++,x,y,w,h,pivot);
        Style(text,title,size,c,align);
        return text;
    }
    void Style(Text text,string title,int size,Color c,TextAnchor align)
    {
        text.font=size>=26 && head ? head : font;
        text.fontSize=Mathf.Max(16,size);
        text.fontStyle=FontStyle.Normal;
        text.resizeTextForBestFit=true;
        text.resizeTextMinSize=12;
        text.resizeTextMaxSize=text.fontSize;
        text.horizontalOverflow=HorizontalWrapMode.Wrap;
        text.verticalOverflow=VerticalWrapMode.Overflow;
        text.alignment=align;
        text.color=c;
        text.text=title;
    }

    // Score block: small caps label over the cyan counter, right aligned at `right`.
    public void HudScore(float right,float top,int points,float pulse,bool infinite=false)
    {
        var cyan=new Color(.51f,.88f,1);
        Right(right,top,16,"POINTS",13,new Color(.62f,.78f,.84f,.78f));
        float pop=Mathf.Clamp01(pulse);
        int size=Mathf.RoundToInt(44+13*pop*pop);
        var tint=Color.Lerp(cyan,Color.white,pop*.85f);
        if(infinite)
        {
            float h=size*1.12f,w=h*1.5f;
            Stamp(infinity,right-w*.5f,top+22+22f,w,h,0,tint);
        }
        else DigitsRight(right,top+22-(size-44)*.5f,Scored(points),size,tint);
    }

    // Ammunition block: magazine large, reserve smaller, sharing the right edge.
    public void HudAmmo(float right,float top,int ammo,int reserve,bool warn)
    {
        Right(right,top,16,"AMMO",13,new Color(.88f,.84f,.78f,.78f));
        var body=warn?new Color(1,.69f,.32f):Color.white;
        var faint=new Color(body.r,body.g,body.b,.76f);
        DigitsRight(right,top+35,"/"+reserve.ToString(),27,faint);
        DigitsRight(right-74,top+14,ammo.ToString(),48,body);
    }

    // Keep individual recent hits and fold overflow into the oldest visible slot.
    public void FeedStack(float right,float top,NightWatch watch)
    {
        var awards=watch.Awards;
        for(int i=awards.Count-1,row=0;i>=0 && row<FeedRows;i--,row++)
        {
            var note=awards[i];
            int value=note.Award;
            if(row==FeedRows-1)
                for(int j=0;j<i;j++) value+=awards[j].Award;
            float age=FeedTime-note.Time;
            float fade=Mathf.Clamp01(note.Time/.18f)*(1-row*.11f);
            float enter=Mathf.Clamp01(1-age/.12f);
            float y=top-row*FeedRowStep+enter*5;
            int size=row==0?30:24;
            var tint=row==0?new Color(1,.79f,.36f,fade):new Color(1,.91f,.72f,fade);
            DigitsRight(right+enter*8,y,"+"+Scored(value),size,tint);
        }
    }

    // Dynamic crosshair: one style per weapon class (Pistol, Smg, Rifle, Lmg,
    // Shotgun, Sniper) with a gap/arm scale driven by the weapon's current spread
    // in degrees plus a short firing bloom. Ink backing keeps it readable over
    // bright scenes, matching the HUD's existing look.
    public void Crosshair(float cx,float cy,float spreadDeg,int weaponClass,Color colour,float bloom)
    {
        if(colour.a<=.01f) return;
        float gap=Mathf.Clamp(7f+spreadDeg*5.2f+bloom*30f,6f,74f);
        float ink=Mathf.Clamp01(colour.a)*.88f;
        void Bar(float x,float y,float w,float h)
        {
            Panel(x-1.3f,y-1.3f,w+2.6f,h+2.6f,new Color(.046f,.039f,.034f,ink));
            Panel(x,y,w,h,colour);
        }
        switch(weaponClass)
        {
            case 0: // Pistol: four short ticks
            {
                const float len=7,th=1.6f;
                Bar(cx-gap-len,cy-th*.5f,len,th);
                Bar(cx+gap,cy-th*.5f,len,th);
                Bar(cx-th*.5f,cy-gap-len,th,len);
                Bar(cx-th*.5f,cy+gap,th,len);
                break;
            }
            case 1: // SMG: four tight ticks + centre dot
            {
                const float len=5,th=1.8f;
                Bar(cx-gap-len,cy-th*.5f,len,th);
                Bar(cx+gap,cy-th*.5f,len,th);
                Bar(cx-th*.5f,cy-gap-len,th,len);
                Bar(cx-th*.5f,cy+gap,th,len);
                Bar(cx-1,cy-1,2,2);
                break;
            }
            case 2: // Rifle: crisp four ticks, longer arms
            {
                const float len=9,th=1.4f;
                Bar(cx-gap-len,cy-th*.5f,len,th);
                Bar(cx+gap,cy-th*.5f,len,th);
                Bar(cx-th*.5f,cy-gap-len,th,len);
                Bar(cx-th*.5f,cy+gap,th,len);
                break;
            }
            case 3: // LMG: heavy double ticks
            {
                const float len=11,th=1.8f;
                for(int s=-1;s<=1;s+=2)
                {
                    float off=s*3f;
                    Bar(cx-gap-len,cy+off-th*.5f,len,th);
                    Bar(cx+gap,cy+off-th*.5f,len,th);
                    Bar(cx+off-th*.5f,cy-gap-len,th,len);
                    Bar(cx+off-th*.5f,cy+gap,th,len);
                }
                break;
            }
            case 4: // Shotgun: four open corner brackets around the spread
            {
                const float arm=6,th=1.8f;
                for(int sx=-1;sx<=1;sx+=2)
                for(int sy=-1;sy<=1;sy+=2)
                {
                    float x=sx<0?cx-gap-arm:cx+gap;
                    float y=sy<0?cy-gap-arm:cy+gap;
                    Bar(x,sy<0?y+arm-th*.5f:y,arm,th);
                    Bar(sx<0?x+arm-th*.5f:x,y,th,arm);
                }
                break;
            }
            default: // Sniper: long thin cross + centre pip
            {
                const float len=13,th=1.1f;
                Bar(cx-gap-len,cy-th*.5f,len,th);
                Bar(cx+gap,cy-th*.5f,len,th);
                Bar(cx-th*.5f,cy-gap-len,th,len);
                Bar(cx-th*.5f,cy+gap,th,len);
                Bar(cx-1f,cy-1f,2f,2f);
                break;
            }
        }
    }

    // Round-start / intermission banner: red round heading over a gold sub-line.
    public void Banner(float cx,float top,int round,string sub,float alpha,string title=null)
    {
        float a=Mathf.Clamp01(alpha);
        if(a<=.01f) return;
        Stamp(stain,cx-190,top-12,380,118,0,new Color(.44f,.012f,.02f,.62f*a));
        Glyph(cx-420,top,840,76,title ?? "ROUND "+round,60,new Color(.98f,.17f,.08f,a),TextAnchor.MiddleCenter,new Vector2(0,1),true);
        Panel(cx-64,top+72,128,2,new Color(1,.69f,.32f,.7f*a));
        Glyph(cx-300,top+80,600,28,sub,17,new Color(1,.74f,.36f,a),TextAnchor.MiddleCenter,new Vector2(0,1),true);
    }
}
