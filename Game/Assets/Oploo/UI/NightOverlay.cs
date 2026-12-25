using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Globalization;

// A RawImage that can round its corners. One disc texture is stretched nine ways, so a
// plate of any size costs one quad batch and keeps its place in the drawing order.
internal sealed class Plate : RawImage
{
    float radius;
    public float Radius
    {
        set { if(radius==value) return; radius=value; SetVerticesDirty(); }
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        if(radius<=0){base.OnPopulateMesh(vh);return;}
        vh.Clear();
        var r=GetPixelAdjustedRect();
        float c=Mathf.Min(radius,Mathf.Min(r.width,r.height)*.5f);
        float[] x={r.xMin,r.xMin+c,r.xMax-c,r.xMax},y={r.yMin,r.yMin+c,r.yMax-c,r.yMax},t={0,.5f,.5f,1};
        for(int j=0;j<4;j++)
        for(int i=0;i<4;i++) vh.AddVert(new Vector3(x[i],y[j]),color,new Vector2(t[i],t[j]));
        for(int j=0;j<3;j++)
        for(int i=0;i<3;i++)
        {
            int k=j*4+i;
            vh.AddTriangle(k,k+4,k+5);
            vh.AddTriangle(k+5,k+1,k);
        }
    }
}

// Fixed design coordinates. Cards and labels are recycled as menu states change.
internal sealed class NightOverlay
{
    readonly RectTransform root,art,words;
    readonly Canvas canvas;
    public void Scale(float scale)=>canvas.scaleFactor=scale;
    // Stays up while the next scene loads.
    public void Keep()=>UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
    readonly List<Plate> images=new();
    readonly List<Text> labels=new();
    internal static Font Body => Resources.Load<Font>("Barlow-SemiBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    internal static Font Head => Resources.Load<Font>("BarlowCondensed-Bold");
    internal static Font Lettering => Resources.Load<Font>("SignLettering");
    readonly Font font=Body,head=Head,signFont=Lettering;
    readonly Texture2D shade,grit,ramp;
    readonly Texture2D scratch,stain,infinity,disc,arc;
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
        disc=Disc();
        arc=ArcInk();
        infinity=InfinityInk();
        perkIcons=new Texture2D[11];
        for(int i=0;i<perkIcons.Length;i++) perkIcons[i]=PerkInk(i);
    }

    public void PerkIcon(int kind,float x,float y,float size,Color tint)
        =>Stamp(perkIcons[kind],x-size*.5f,y-size*.5f,size,size,0,tint);

    internal const int GrenadeIcon=6,LureIcon=7,FlashIcon=8,SmokeIcon=9,MealIcon=10;
    // HUD perk badges: 0 Juggernog, 1 Oploo Oranje, 2 Mule Kick, 3 Double Tap II,
    // 4 Deadshot, 5 Quick Revive. The throwables follow, a little finer.
    static Texture2D PerkInk(int kind)
    {
        const int SS=3;
        int S=kind<GrenadeIcon?48:72;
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
    static readonly float[] Lever={.12f,.80f,.42f,.76f,.70f,.40f,.80f,-.12f,.64f,-.14f,.54f,.30f,.34f,.54f,.12f,.58f};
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
            case GrenadeIcon:
            {
                // Ribbed body, cap, safety lever and pull ring.
                float bu=(u+.06f)/.56f,bv=(v+.33f)/.62f;
                bool body=bu*bu+bv*bv<1 && v<.2f && Mathf.Abs(u+.06f)>.035f && Mathf.Abs(v+.33f)>.035f;
                bool cap=Mathf.Abs(u+.06f)<.25f && v>.27f && v<.62f;
                float ru=u+.56f,rv=v-.62f,ring=Mathf.Sqrt(ru*ru+rv*rv);
                return body || cap || ring>.16f && ring<.29f || InPoly(u,v,Lever);
            }
            case FlashIcon:
            {
                // A canister that bursts into rays.
                bool can=Mathf.Abs(u+.36f)<.27f && v>-.86f && v<.22f && Mathf.Abs(v+.52f)>.05f || Mathf.Abs(u+.36f)<.17f && v>.30f && v<.50f;
                float x=u-.40f,y=v-.34f,r=Mathf.Sqrt(x*x+y*y),ray=Mathf.Abs(Mathf.Repeat(Mathf.Atan2(y,x)/(Mathf.PI*.25f)+.5f,1)-.5f)*Mathf.PI*.25f*r;
                return can || r<.17f || r>.26f && r<.58f && ray<.055f;
            }
            case SmokeIcon:
            {
                // A canister under its own cloud.
                bool can=Mathf.Abs(u)<.27f && v>-.90f && v<-.12f && Mathf.Abs(v+.62f)>.05f;
                bool Ball(float x,float y,float r)=>(u-x)*(u-x)+(v-y)*(v-y)<r*r;
                return can || v>-.02f && (Ball(-.52f,.24f,.30f) || Ball(-.12f,.50f,.40f) || Ball(.36f,.40f,.34f) || Ball(.62f,.18f,.24f)) || v>-.02f && v<.2f && Mathf.Abs(u)<.6f;
            }
            case MealIcon:
            {
                // Three pieces of chicken on a stick.
                float a=(u+v)*.7071f,b=(u-v)*.7071f;
                float piece=Mathf.Abs(Mathf.Repeat(a+.70f,.46f)-.23f);
                return Mathf.Abs(b)<.055f && a>-1.05f && a<1 || a>-.70f && a<.68f && piece<.18f && Mathf.Abs(b)<.31f;
            }
            case LureIcon:
            {
                // A paper bag with a folded top and a seed on the front, and more seeds beside it.
                float side=.44f+.05f*Mathf.Cos(v*2.4f);
                bool bag=v>-.72f && v<.46f && Mathf.Abs(u+.14f)<side;
                bool fold=v>.54f && v<.80f && Mathf.Abs(u+.14f)<.40f;
                return bag && !Kernel(u+.14f,v+.14f,.5f,.36f) || Kernel(u+.14f,v+.14f,.5f,.22f) || fold ||
                    Kernel(u-.62f,v+.58f,-.9f,.21f) || Kernel(u-.78f,v+.20f,.35f,.19f) || Kernel(u-.56f,v-.12f,-.3f,.17f);
            }
            default:
            {
                float r=Mathf.Sqrt(u*u+v*v);
                return r>.56f && r<.70f || Mathf.Abs(u)<.14f && Mathf.Abs(v)<.40f || Mathf.Abs(v)<.14f && Mathf.Abs(u)<.40f;
            }
        }
    }
    // A sunflower seed: round at one end and pointed at the other.
    static bool Kernel(float u,float v,float turn,float size)
    {
        float c=Mathf.Cos(turn),s=Mathf.Sin(turn),x=(c*u+s*v)/size,y=(c*v-s*u)/size;
        return y>-1 && y<1 && Mathf.Abs(x)<.62f*Mathf.Sqrt(1-y*y)*(1-.42f*y);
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

    // Two full loops with a heavier outside, like a pen would draw them.
    static Texture2D InfinityInk()
    {
        const int W=144,H=96,N=160;
        var tex=new Texture2D(W,H,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var pts=new Vector2[N];
        for(int i=0;i<N;i++)
        {
            float t=i/(float)N*Mathf.PI*2f,s=Mathf.Sin(t),c=Mathf.Cos(t),d=1f+s*s;
            pts[i]=new Vector2(57f*c/d,96f*s*c/d);
        }
        // Every quarter is the same, so only one needs measuring.
        for(int y=0;y<H/2;y++)
        for(int x=0;x<W/2;x++)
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
            float half=Mathf.Lerp(6.2f,9.6f,Mathf.Abs(p.x)/57);
            var ink=new Color(1,1,1,Mathf.Clamp01((half-Mathf.Sqrt(best))/1.4f));
            tex.SetPixel(x,y,ink);
            tex.SetPixel(W-1-x,y,ink);
            tex.SetPixel(x,H-1-y,ink);
            tex.SetPixel(W-1-x,H-1-y,ink);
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
    static readonly float[] ReticleGap={10,11,14,13,14,10,11,11,12,13,15,18,11,12,12,10,11,13,13,13,14,14,18,11,11,14,13,13,13,15,17,10,10,12,12,13,14};
    static readonly float[] ReticleArm={7,8,5.5f,9,10,7,8.5f,7.5f,8.5f,9,6,11,8,5,5,7.5f,7.5f,9,9,9,6,10,11,7.5f,7,6,9,9,8.5f,10,11,7,6.5f,7.5f,7,9,9.5f};
    static readonly float[] ReticleWidth={2.2f,2f,3.2f,2f,2.1f,2.1f,2.6f,1.9f,1.9f,1.9f,3.2f,1.5f,1.9f,2.4f,2.4f,2.1f,2f,2f,2f,2f,3.2f,2.1f,1.5f,2f,1.9f,3.2f,2f,2f,1.9f,2.1f,1.5f,2.1f,2f,2f,1.9f,2f,1.8f};
    static readonly float[] ReticleDot={2f,1.5f,2.6f,1.6f,1.8f,1.9f,2.2f,1.4f,1.5f,1.5f,2.6f,1.3f,1.5f,2.6f,2.6f,1.9f,1.5f,1.6f,1.6f,1.6f,2.6f,1.8f,1.3f,1.5f,1.4f,2.6f,1.6f,1.6f,1.5f,1.8f,1.3f,1.9f,1.8f,1.5f,1.4f,1.6f,1.5f};
    static readonly bool[] ReticleRing={false,false,true,false,false,false,false,false,false,false,true,false,false,true,true,false,false,false,false,false,true,false,false,false,false,true,false,false,false,false,false,false,false,false,false,false,false};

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
        var line=Color.Lerp(Theme.Fade(Color.white,alpha),Theme.Fade(Theme.Danger,alpha),heat);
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
        var tint=kill?Theme.Danger:Color.white;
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

    public void Threat(float x,float y,float angle)=>Threat(x,y,angle,Theme.Fade(Theme.Chalk,.8f));
    public void Threat(float x,float y,float angle,Color tint)
    {
        for(int i=-1;i<=1;i+=2)
            Stamp(Texture2D.whiteTexture,x,y,18,3,angle+i*44,tint);
    }

    // Fills the frame and trims whatever sticks out, so the picture keeps its proportions.
    public void Photo(Texture texture,float x,float y,float w,float h)
    {
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=texture;
        float shape=texture?w/h*texture.height/texture.width:1;
        float across=Mathf.Min(1,shape),down=Mathf.Min(1,1/shape);
        image.uvRect=new Rect((1-across)*.5f,(1-down)*.5f,across,down);
        image.color=Color.white;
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
        if(item is Plate plate) plate.Radius=0;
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

    // Running text: wraps inside its box and starts at the top.
    public void Paragraph(float x,float y,float w,float h,string body,int size,Color c)
        =>Glyph(x,y,w,h,body,size,c,TextAnchor.UpperLeft,new Vector2(0,1),true);

    Text Glyph(float x,float y,float w,float h,string title,int size,Color c,TextAnchor align,Vector2 pivot,bool shadow)
    {
        if(shadow && c.a>.02f)
        {
            // Dark lettering sits on a light plate and needs no shadow.
            float shadeAlpha=Mathf.Clamp01(c.a)*(c.grayscale<.3f?0:size>=24?.86f:.58f);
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

    // Endless money, wherever a number of points would stand.
    public void Infinite(float x,float y,float h,Color tint)
    {
        Stamp(infinity,x+h*.04f,y+h*.06f,h*1.5f,h,0,new Color(0,0,0,.8f));
        Stamp(infinity,x,y,h*1.5f,h,0,tint);
    }

    // Points: right aligned at `right`, swelling for a moment when they change.
    public void HudScore(float right,float top,int points,float pulse,bool infinite=false)
    {
        float pop=Mathf.Clamp01(pulse);
        int size=Mathf.RoundToInt(46+9*pop*pop);
        var tint=Color.Lerp(Theme.Chalk,Theme.Lamp,pop);
        if(infinite)
        {
            float h=size*1.12f;
            Infinite(right-h*1.5f,top,h,tint);
        }
        else DigitsRight(right,top-(size-46)*.5f,Scored(points),size,tint);
    }

    // The magazine is the number you glance at; the reserve hangs off its right side.
    // Without reloads there is only one supply, so it is shown as one number.
    public void HudAmmo(float right,float top,int ammo,int reserve,Color body,bool noReloads=false,bool endless=false)
    {
        if(noReloads)
        {
            if(endless) Infinite(right-78,top+16,52,body);
            else DigitsRight(right,top,(ammo+reserve).ToString(),66,body);
            return;
        }
        if(endless)
        {
            Infinite(right-45,top+32,30,Theme.Fade(Theme.Haze,.95f));
            Stroke(right-59,top+47,2.5f,30,-18,Theme.Fade(Theme.Haze,.55f));
            DigitsRight(right-71,top,ammo.ToString(),66,body);
            return;
        }
        float tail=Mathf.Max(46,Measure(reserve.ToString(),30)+4);
        DigitsRight(right,top+28,reserve.ToString(),30,Theme.Fade(Theme.Haze,.95f));
        Stroke(right-tail-8,top+47,2.5f,30,-18,Theme.Fade(Theme.Haze,.55f));
        DigitsRight(right-tail-20,top,ammo.ToString(),66,body);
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
            var tint=Theme.Fade(row==0?Theme.Lamp:Color.Lerp(Theme.Lamp,Theme.Chalk,.55f),fade);
            DigitsRight(right+enter*8,y,"+"+Scored(value),size,tint);
        }
    }

    // Round-start / intermission banner: blood-red round heading over one quiet line.
    public void Banner(float cx,float top,int round,string sub,float alpha,string title=null)
    {
        float a=Mathf.Clamp01(alpha);
        if(a<=.01f) return;
        Stamp(stain,cx-215,top-22,430,136,0,new Color(.36f,.008f,.016f,.62f*a));
        Glyph(cx-420,top-3,840,90,title ?? "Round "+round,72,Theme.Fade(Color.Lerp(Theme.Danger,Theme.Chalk,.08f),a),TextAnchor.MiddleCenter,new Vector2(0,1),true);
        if(!string.IsNullOrEmpty(sub))
            Glyph(cx-300,top+84,600,30,sub,20,Theme.Fade(Theme.Chalk,a),TextAnchor.MiddleCenter,new Vector2(0,1),true);
    }

    static Texture2D Disc()
    {
        const int n=64;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float dx=x-31.5f,dy=y-31.5f;
            tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(32-Mathf.Sqrt(dx*dx+dy*dy))));
        }
        tex.Apply(true,true);
        return tex;
    }

    // Sixty degrees of a ring, thickest in the middle, pointing up.
    static Texture2D ArcInk()
    {
        const int n=256;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float dx=x-127.5f,dy=y-127.5f,r=Mathf.Sqrt(dx*dx+dy*dy);
            float off=Mathf.Abs(Mathf.Atan2(dx,dy)*Mathf.Rad2Deg)/30;
            float half=off<1?6*Mathf.Sqrt(1-off*off):-1;
            pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(half-Mathf.Abs(r-115)+.5f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false,true);
        return tex;
    }

    // Where a hit came from: 0 is ahead, 90 is right.
    public void HurtArc(float cx,float cy,float bearing,float alpha)
    {
        const float Size=206;
        void Ring(float grow,Color tint)
        {
            var image=Take(images,art,cards++,cx,cy,Size+grow,Size+grow,new Vector2(.5f,.5f));
            image.texture=arc;
            image.uvRect=new Rect(0,0,1,1);
            image.color=tint;
            image.rectTransform.localRotation=Quaternion.Euler(0,0,-bearing);
        }
        Ring(5,new Color(0,0,0,.45f*alpha));
        Ring(0,Theme.Fade(Theme.Danger,alpha));
    }

    public void Round(float x,float y,float w,float h,float radius,Color c)
    {
        if(w<=0 || h<=0) return;
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=disc;
        image.uvRect=new Rect(0,0,1,1);
        image.color=c;
        image.Radius=radius;
    }

    // The Dutch place-name sign as it stands at Oploo: a 94 by 34 cm blue plate, a white
    // border on its very edge and open road lettering with capitals 43% of the plate high.
    const float SignCap=.43f,SignEdge=.05f,CapPerEm=.7f;
    static int SignSize(float h)=>Mathf.RoundToInt(h*SignCap/CapPerEm);
    public void Sign(float x,float y,float w,float h,string title)
    {
        float edge=Mathf.Max(2,h*SignEdge),radius=h*.075f;
        Round(x-2,y-1,w+4,h+5,radius+2,new Color(0,0,0,.5f));
        Round(x,y,w,h,radius,Theme.Chalk);
        Round(x+edge,y+edge,w-2*edge,h-2*edge,Mathf.Max(1,radius-edge*.6f),Theme.Sign);
        // The capitals stand slightly high, which leaves room for the tail of the p.
        var text=Glyph(x,y-h*.045f,w,h,title,SignSize(h),Theme.Chalk,TextAnchor.MiddleCenter,new Vector2(0,1),false);
        if(signFont) text.font=signFont;
    }
    // The margins of the real sign, so "Oploo" comes out at its 94:34.
    public float SignWidth(string title,float h)=>Measure(title,SignSize(h),signFont)+h*1.092f;

    // The name of the game on the sign you pass when you enter the village.
    public void GameName(float x,float y)
    {
        Label(x+2,y,300,48,"Call of",40,Theme.Chalk,false);
        Sign(x,y+52,SignWidth("Oploo",128),128,"Oploo");
        Label(x-2,y+178,500,128,"Zombies",104,Theme.Danger,false);
    }

    // Leaving a village, the same sign carries a red diagonal.
    public void SignStrike(float x,float y,float w,float h)
    {
        float edge=Mathf.Max(2,h*SignEdge),iw=w-2*edge-2,ih=h-2*edge-2;
        float angle=Mathf.Atan2(ih,iw)*Mathf.Rad2Deg,thick=h*.085f;
        Stroke(x+w*.5f,y+h*.5f,Mathf.Sqrt(iw*iw+ih*ih)-thick*1.4f,thick,angle,new Color(.86f,.09f,.07f));
    }

    // Keyboard key drawn as a cap; returns its width so text can follow it.
    public float Key(float x,float y,float h,string label,bool lit=false)
    {
        int size=Mathf.RoundToInt(h*.58f);
        float w=Mathf.Max(h,Measure(label,Mathf.Max(16,size))+h*.55f);
        Round(x,y,w,h+2,h*.2f,new Color(.3f,.34f,.4f));
        Round(x,y,w,h-1,h*.2f,lit?Theme.Lamp:Theme.Chalk);
        Glyph(x,y-1,w,h-1,label,size,Theme.SignInk,TextAnchor.MiddleCenter,new Vector2(0,1),false);
        return w;
    }
    public float KeyWidth(string label,float h)=>Mathf.Max(h,Measure(label,Mathf.Max(16,Mathf.RoundToInt(h*.58f)))+h*.55f);

    // Small arrow as painted on direction signs.
    public void Arrow(float x,float cy,float size,Color c,bool left=false)
    {
        float way=left?-1:1,t=size*.17f;
        Stroke(x+way*size*.2f,cy-size*.2f,size*.64f,t,-45*way,c);
        Stroke(x+way*size*.2f,cy+size*.2f,size*.64f,t,45*way,c);
    }

    Text ruler;
    readonly Dictionary<(string,int,Font),float> widths=new();
    public float Measure(string title,int size,Font face=null)
    {
        if(string.IsNullOrEmpty(title)) return 0;
        if(widths.TryGetValue((title,size,face),out float width)) return width;
        if(widths.Count>400) widths.Clear();
        if(!ruler)
        {
            ruler=new GameObject("Ruler",typeof(RectTransform)).AddComponent<Text>();
            ruler.transform.SetParent(root,false);
            ruler.raycastTarget=false;
            ruler.enabled=false;
        }
        ruler.font=face?face:size>=26 && head?head:font;
        ruler.fontSize=Mathf.Max(16,size);
        ruler.horizontalOverflow=HorizontalWrapMode.Overflow;
        ruler.text=title;
        return widths[(title,size,face)]=ruler.preferredWidth;
    }
}
