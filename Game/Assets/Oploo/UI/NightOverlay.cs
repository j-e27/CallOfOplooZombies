using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Globalization;

// A RawImage with a shape of its own. A round plate stretches one disc texture nine ways. A worn
// plate repeats a sheet of chipped paint at its real size, so wear never stretches with the plate,
// and it can end in a point like a direction sign. Either way it is one quad batch that keeps its
// place in the drawing order.
internal sealed class Plate : RawImage
{
    // The sheet covers 256 units, with its chipped rim in the outer twelve.
    internal const float Sheet=256,Rim=12;
    float radius,tip,wear,skew;
    bool worn;
    // A negative tip points left. The wear picks where on the sheet the plate is cut from.
    public void Shape(float radius,bool worn=false,float tip=0,float wear=0,float skew=0)
    {
        if(this.radius==radius && this.worn==worn && this.tip==tip && this.wear==wear && this.skew==skew && corners==null) return;
        corners=null;
        this.radius=radius;this.worn=worn;this.tip=tip;this.wear=wear;this.skew=skew;
        SetVerticesDirty();
    }
    // Shows a turned piece of the texture: what belongs in each corner, clockwise from the bottom left.
    Vector2[] corners;
    public void Corners(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
    {
        if(corners!=null && corners[0]==a && corners[1]==b && corners[2]==c && corners[3]==d) return;
        corners??=new Vector2[4];
        corners[0]=a;corners[1]=b;corners[2]=c;corners[3]=d;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        if(corners!=null || skew!=0)
        {
            vh.Clear();
            var area=GetPixelAdjustedRect();
            vh.AddVert(new Vector3(area.xMin,area.yMin),color,corners?[0]??Vector2.zero);
            vh.AddVert(new Vector3(area.xMin+skew,area.yMax),color,corners?[1]??Vector2.zero);
            vh.AddVert(new Vector3(area.xMax+skew,area.yMax),color,corners?[2]??Vector2.zero);
            vh.AddVert(new Vector3(area.xMax,area.yMin),color,corners?[3]??Vector2.zero);
            vh.AddTriangle(0,1,2);
            vh.AddTriangle(2,3,0);
            if(corners==null)
            {
                // Screen-space coverage on both diagonal edges, independent of canvas scale.
                float feather=1.3f/Mathf.Max(.01f,canvas.scaleFactor);
                Color32 clear=color;
                clear.a=0;
                for(int side=0;side<2;side++)
                {
                    float edgeX=side==0?area.xMin-feather:area.xMax+feather;
                    int i=4+2*side,lo=side==0?0:3,hi=side==0?1:2;
                    vh.AddVert(new Vector3(edgeX,area.yMin),clear,Vector2.zero);
                    vh.AddVert(new Vector3(edgeX+skew,area.yMax),clear,Vector2.zero);
                    vh.AddTriangle(lo,hi,i);
                    vh.AddTriangle(i,hi,i+1);
                }
            }
            return;
        }
        if(worn){Worn(vh);return;}
        if(radius<=0){base.OnPopulateMesh(vh);return;}
        vh.Clear();
        var r=GetPixelAdjustedRect();
        float c=Mathf.Min(radius,Mathf.Min(r.width,r.height)*.5f);
        Vector4 x=new(r.xMin,r.xMin+c,r.xMax-c,r.xMax),y=new(r.yMin,r.yMin+c,r.yMax-c,r.yMax),t=new(0,.5f,.5f,1);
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
    static readonly List<(float from,float to,float u,float v)> across=new(),down=new();
    static void Cut(List<(float from,float to,float u,float v)> cells,float length,float rim,float start,float stop)
    {
        const float Inner=Sheet-2*Rim;
        cells.Clear();
        cells.Add((0,rim,0,rim/Sheet));
        float at=rim,offset=start*Inner;
        while(at<length-rim-.01f)
        {
            float size=Mathf.Min(Inner-offset,length-rim-at);
            if(at<stop-.01f) size=Mathf.Min(size,stop-at);
            cells.Add((at,at+size,(Rim+offset)/Sheet,(Rim+offset+size)/Sheet));
            at+=size;
            offset=offset+size>=Inner-.01f?0:offset+size;
        }
        cells.Add((length-rim,length,1-rim/Sheet,1));
    }
    void Worn(VertexHelper vh)
    {
        vh.Clear();
        var r=GetPixelAdjustedRect();
        float w=r.width,h=r.height,rim=Mathf.Min(Rim,Mathf.Min(w,h)*.5f),reach=Mathf.Abs(tip);
        Cut(across,w,rim,wear,0);
        // The point sits halfway up, so the plate needs a seam there.
        Cut(down,h,rim,Mathf.Repeat(wear*3.7f,1),reach>0?h*.5f:0);
        float Along(float x,float y)
        {
            float end=w-reach*Mathf.Abs(2*y/h-1);
            x=x>w-rim*.5f?end:x>w-rim-.01f?end-rim:Mathf.Min(x,end-rim);
            return tip<0?r.xMax-x:r.xMin+x;
        }
        foreach(var row in down)
        foreach(var cell in across)
        {
            int k=vh.currentVertCount;
            vh.AddVert(new Vector3(Along(cell.from,row.from),r.yMin+row.from),color,new Vector2(cell.u,row.u));
            vh.AddVert(new Vector3(Along(cell.from,row.to),r.yMin+row.to),color,new Vector2(cell.u,row.v));
            vh.AddVert(new Vector3(Along(cell.to,row.to),r.yMin+row.to),color,new Vector2(cell.v,row.v));
            vh.AddVert(new Vector3(Along(cell.to,row.from),r.yMin+row.from),color,new Vector2(cell.v,row.u));
            vh.AddTriangle(k,k+1,k+2);
            vh.AddTriangle(k+2,k+3,k);
        }
    }
}

// Fixed design coordinates. Cards and labels are recycled as menu states change.
internal sealed partial class NightOverlay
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
    readonly Texture2D scratch,stain,infinity,disc,arc,paint,stripes,brush;
    readonly Texture2D[] teamIcons;
    readonly Texture2D skull,knife;
    readonly Texture2D[] perkIcons;
    int cards,lines,activeCards,activeLines;
    const float FeedTime=NightWatch.AwardLife;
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

    // Three times magnification keeps the surroundings in sight: a wide lens in a thin ring, dim around it.
    readonly Texture2D window=ScopeWindow();
    const float WindowEdge=.86f,WindowDim=.62f;
    static Texture2D ScopeWindow()
    {
        const int n=512;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float dx=(2*x+1f)/n-1,dy=(2*y+1f)/n-1,r=Mathf.Sqrt(dx*dx+dy*dy);
            float inside=Mathf.Clamp01((WindowEdge-r)*n*.5f),outside=Mathf.Clamp01((r-.98f)*n*.5f);
            // The ring catches a little light from above.
            float shine=Mathf.Pow(Mathf.Clamp01(1-Mathf.Abs(r-.93f)/.05f),2)*(.05f+.07f*Mathf.Clamp01(dy/Mathf.Max(r,.01f)));
            var ring=new Color(.02f+shine,.022f+shine,.026f+shine,1);
            var c=Color.Lerp(ring,new Color(0,0,0,.55f*Mathf.Pow(Mathf.Min(1,r/WindowEdge),14)),inside);
            pixels[y*n+x]=Color.Lerp(c,new Color(0,0,0,WindowDim),outside);
        }
        tex.SetPixels(pixels);
        tex.Apply(false,true);
        return tex;
    }

    // `near` runs from 0 to 1 while the eye settles behind the lens.
    public void Scope(float w,float h,bool sniper,float near)
    {
        if(near<1) Panel(0,0,w,h,new Color(0,0,0,.9f*(1-near)));
        if(!sniper){Window(w,h);return;}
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
        // The middle is lit, because black hairs are lost against the night.
        Stroke(x,y,r*.11f,1.3f*hair,0,Ember);
        Stroke(x,y,1.3f*hair,r*.11f,0,Ember);
        Stroke(x,y,3*hair,3*hair,0,new Color(1,.31f,.12f));
    }

    static readonly Color Ember=new(1,.17f,.09f);
    void Window(float w,float h)
    {
        float x=w*.5f,y=h*.5f,d=Mathf.Min(w,h)*.98f,r=d*.5f*WindowEdge;
        Stamp(window,x-d*.5f,y-d*.5f,d,d,0,Color.white);
        var dim=new Color(0,0,0,WindowDim);
        Panel(0,0,x-d*.5f,h,dim);
        Panel(x+d*.5f,0,x-d*.5f,h,dim);
        Panel(x-d*.5f,0,d,y-d*.5f,dim);
        Panel(x-d*.5f,y+d*.5f,d,y-d*.5f,dim);
        // A lit arrow that points at the target, with thin lines leading to it.
        float hair=1.6f/canvas.scaleFactor,arm=r*.055f;
        for(int s=-1;s<=1;s+=2)
        {
            Stroke(x+s*r*.72f,y,r*.5f,hair,0,Color.black);
            Stroke(x+s*arm*.36f,y+arm*.42f,arm*1.2f,5*hair,s*-49,new Color(0,0,0,.5f));
            Stroke(x+s*arm*.36f,y+arm*.42f,arm*1.1f,2.6f*hair,s*-49,Ember);
        }
        Stroke(x,y+r*.72f,hair,r*.5f,0,Color.black);
    }

    // The projected dot stays on the firing axis as the housing moves around it.
    public void ReflexDot(float x,float y,float alpha)
    {
        if(alpha<=.01f) return;
        void Spot(float size,Color c)=>Round(x-size*.5f,y-size*.5f,size,size,size*.5f,c);
        Spot(12,new Color(1,.01f,0,.09f*alpha));
        Spot(7,new Color(1,.01f,0,.26f*alpha));
        Spot(4,new Color(1,.035f,.015f,alpha));
        Spot(2,new Color(1,.42f,.25f,alpha));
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
        const int detail=6;
        scratch=new Texture2D(32*detail,96*detail,TextureFormat.RGBA32,true);
        var noise=new System.Random(5);
        for(int y=0;y<96*detail;y++)
        for(int x=0;x<32*detail;x++)
        {
            float v=(y+.5f)/detail;
            float width=Mathf.Pow(Mathf.Sin(v*Mathf.PI/96),.6f)*6;
            float d=Mathf.Abs((x+.5f)/detail-10-v*.118f-Mathf.Sin(v*.15f));
            float edge=Mathf.PerlinNoise(v*.9f,x*.05f)*2.8f+(float)noise.NextDouble()*.65f;
            scratch.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01((width+edge-d)*2)));
        }
        scratch.filterMode=FilterMode.Trilinear;
        scratch.wrapMode=TextureWrapMode.Clamp;
        scratch.Apply(true,true);
        stain=BloodInk();
        disc=Disc();
        arc=ArcInk();
        infinity=InfinityInk();
        paint=PaintInk();
        stripes=StripeInk();
        brush=BrushInk();
        teamIcons=new[]{TeamInk(MillShape),TeamInk(ChurchShape)};
        skull=TeamInk(SkullShape);
        knife=TeamInk(KnifeShape);
        perkIcons=new Texture2D[PrizeIcon+NightWatch.PrizeNames.Length];
        for(int i=0;i<perkIcons.Length;i++) perkIcons[i]=PerkInk(i);
    }

    public void PerkIcon(int kind,float x,float y,float size,Color tint)
        =>Stamp(perkIcons[kind],x-size*.5f,y-size*.5f,size,size,0,tint);

    internal const int PrizeIcon=12;
    internal const int GrenadeIcon=6,LureIcon=7,FlashIcon=8,SmokeIcon=9,MealIcon=10,TombIcon=11;
    // HUD perk badges: 0 Juggernog, 1 Oploo Oranje, 2 Mule Kick, 3 Double Tap II,
    // 4 Deadshot, 5 Quick Revive. The throwables follow, a little finer.
    internal static Texture2D PerkInk(int kind)
    {
        const int SS=3;
        int S=kind<GrenadeIcon && kind!=1?48:72;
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
    static readonly float[] Lever={-.40f,.97f,.34f,.97f,.82f,.60f,.82f,-.34f,.60f,-.34f,.60f,.50f,.25f,.77f,-.40f,.77f};
    static bool PerkShape(int kind,float u,float v)
    {
        switch(kind)
        {
            case PrizeIcon: // skull
            {
                float x=Mathf.Abs(u);
                bool skull=u*u+(v-.18f)*(v-.18f)<.46f || x<.43f && v>-.76f && v<0;
                bool eye=(x-.29f)*(x-.29f)+(v-.06f)*(v-.06f)<.036f;
                return skull && !eye && !(v<-.46f && Mathf.Abs(x-.15f)<.052f) && !(x<.08f && v<-.16f && v>-.34f);
            }
            case PrizeIcon+1: // two coins
            {
                float front=(u-.25f)*(u-.25f)+(v+.18f)*(v+.18f);
                float back=(u+.29f)*(u+.29f)+(v-.23f)*(v-.23f);
                return front<.34f && (front>.18f || Mathf.Abs(u-.25f)<.08f && Mathf.Abs(v+.18f)<.29f) ||
                    front>.44f && back<.34f && back>.18f;
            }
            case PrizeIcon+2: // radiation trefoil
            {
                float r=u*u+v*v;
                return r<.036f || r>.09f && r<.74f && Mathf.Cos(3*Mathf.Atan2(u,v))>0;
            }
            case PrizeIcon+3: return Round(u+.51f,v) || Round(u,v) || Round(u-.51f,v);
            case PrizeIcon+4: // claw hammer
                return Mathf.Abs(u+v)<.22f && u>-.75f && u<.42f ||
                    Mathf.Abs(u+v-.8f)<.31f && Mathf.Abs(u-v)<.78f;
            case 0:
                return Mathf.Abs(u)<.21f && Mathf.Abs(v)<.78f || Mathf.Abs(v)<.21f && Mathf.Abs(u)<.78f;
            case 1:
                return Runner(u,v);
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
                // A stencil: the body in blocks, the fuse, a square safety lever and the pull ring.
                float bu=Mathf.Abs(u+.12f),bv=Mathf.Abs(v+.31f);
                bool body=Mathf.Pow(bu/.62f,2.4f)+Mathf.Pow(bv/.66f,2.4f)<1 && v<.17f;
                bool groove=Mathf.Abs(bu-.20f)<.05f || Mathf.Abs(v+.12f)<.05f || Mathf.Abs(v+.52f)<.05f;
                bool fuse=bu<.24f && v>.27f && v<.67f;
                float ru=u+.65f,rv=v-.50f,ring=Mathf.Sqrt(ru*ru+rv*rv);
                return body && !groove || fuse || ring>.13f && ring<.31f || InPoly(u,v,Lever);
            }
            case FlashIcon:
            {
                // A canister that bursts into rays.
                bool can=Mathf.Abs(u+.36f)<.27f && v>-.86f && v<.22f && Mathf.Abs(v+.52f)>.05f || Mathf.Abs(u+.36f)<.17f && v>.30f && v<.50f;
                float x=u-.42f,y=v-.38f,r=Mathf.Sqrt(x*x+y*y),ray=Mathf.Abs(Mathf.Repeat(Mathf.Atan2(y,x)/(Mathf.PI*.25f)+.5f,1)-.5f)*Mathf.PI*.25f*r;
                return can || r<.17f || r>.27f && r<.54f && ray<.06f;
            }
            case SmokeIcon:
            {
                // A canister on its side with a cloud rising from its end.
                bool can=Mathf.Abs(v+.62f)<.22f && u>-.92f && u<.06f && Mathf.Abs(u+.62f)>.05f;
                bool Ball(float x,float y,float r)=>(u-x)*(u-x)+(v-y)*(v-y)<r*r;
                return can || Ball(.32f,-.60f,.17f) || Ball(.52f,-.26f,.27f) || Ball(.44f,.26f,.42f) || Ball(-.10f,.40f,.38f) || Ball(-.52f,.26f,.27f);
            }
            case TombIcon:
            {
                // A headstone with a cross cut out, on a mound of earth.
                bool stone=Mathf.Abs(u)<.52f && v>-.68f && v<.34f || u*u+(v-.34f)*(v-.34f)<.52f*.52f;
                bool cross=Mathf.Abs(u)<.09f && v>-.28f && v<.56f || Mathf.Abs(v-.24f)<.09f && Mathf.Abs(u)<.30f;
                bool mound=v<-.68f && u*u/.8f+(v+.90f)*(v+.90f)/.06f<1;
                return stone && !cross || mound;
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
    // Somebody sprinting to the right, leaning into it, with two streaks of speed behind.
    static bool Runner(float u,float v)
    {
        bool Limb(float x0,float y0,float x1,float y1,float r)
        {
            float dx=x1-x0,dy=y1-y0,k=Mathf.Clamp01(((u-x0)*dx+(v-y0)*dy)/(dx*dx+dy*dy));
            float ax=u-x0-dx*k,ay=v-y0-dy*k;
            return ax*ax+ay*ay<r*r;
        }
        return Limb(.40f,.70f,.401f,.70f,.21f) ||                                  // head
            Limb(.22f,.36f,-.08f,-.14f,.16f) ||                                    // body
            Limb(.20f,.34f,-.20f,.40f,.09f) || Limb(-.20f,.40f,-.38f,.14f,.09f) || // back arm
            Limb(.22f,.32f,.48f,.06f,.09f) || Limb(.48f,.06f,.76f,.22f,.09f) ||    // front arm
            Limb(-.08f,-.14f,.30f,-.34f,.11f) || Limb(.30f,-.34f,.20f,-.80f,.11f) || // front leg
            Limb(-.08f,-.14f,-.34f,-.52f,.11f) || Limb(-.34f,-.52f,-.78f,-.56f,.11f) || // back leg
            Limb(-.90f,.34f,-.56f,.34f,.05f) || Limb(-.86f,-.04f,-.48f,-.04f,.05f);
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
            // A little less than a true lemniscate pinches in, so the two ends come out rounder.
            float t=i/(float)N*Mathf.PI*2f,s=Mathf.Sin(t),c=Mathf.Cos(t),d=1f+.4f*s*s;
            pts[i]=new Vector2(57f*c/d,78f*s*c/d);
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
        // Match the live overlay even when a sight is almost touching the near plane.
        if(camera) canvas.planeDistance=camera.nearClipPlane+.0001f;
    }

    public void Begin(bool visible)
    {
        root.gameObject.SetActive(visible);
        activeCards=Mathf.Max(activeCards,cards);
        activeLines=Mathf.Max(activeLines,lines);
        cards=lines=0;
    }
    public void End()
    {
        // Only the tail that disappeared since the last draw needs disabling.
        for(int i=cards;i<activeCards;i++) images[i].enabled=false;
        for(int i=lines;i<activeLines;i++) labels[i].enabled=false;
        activeCards=cards;
        activeLines=lines;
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
        var image=Take(images,art,cards++,x,y,w,h,angle:angle);
        image.texture=texture;
        image.uvRect=new Rect(0,0,1,1);
        image.color=tint;
    }

    // Flat-colour bar rotated about its own centre: reticle ticks and hit-marker arms.
    void Stroke(float cx,float cy,float w,float h,float angle,Color tint)
    {
        var image=Take(images,art,cards++,cx,cy,w,h,new Vector2(.5f,.5f),angle:angle);
        image.texture=Texture2D.whiteTexture;
        image.uvRect=new Rect(0,0,1,1);
        image.color=tint;
    }

    // Per-gun reticle, indexed like NightWatch.Catalogue: gap, arm, thickness, centre dot.
    static readonly float[] ReticleGap={10,11,14,13,14,10,11,11,12,13,15,18,11,12,12,10,11,13,13,13,14,14,18,11,11,14,13,13,13,15,17,10,10,12,12,13,14,16,12};
    static readonly float[] ReticleArm={7,8,5.5f,9,10,7,8.5f,7.5f,8.5f,9,6,11,8,5,5,7.5f,7.5f,9,9,9,6,10,11,7.5f,7,6,9,9,8.5f,10,11,7,6.5f,7.5f,7,9,9.5f,10,8};
    static readonly float[] ReticleWidth={2.2f,2f,3.2f,2f,2.1f,2.1f,2.6f,1.9f,1.9f,1.9f,3.2f,1.5f,1.9f,2.4f,2.4f,2.1f,2f,2f,2f,2f,3.2f,2.1f,1.5f,2f,1.9f,3.2f,2f,2f,1.9f,2.1f,1.5f,2.1f,2f,2f,1.9f,2f,1.8f,2.3f,1.6f};
    static readonly float[] ReticleDot={2f,1.5f,2.6f,1.6f,1.8f,1.9f,2.2f,1.4f,1.5f,1.5f,2.6f,1.3f,1.5f,2.6f,2.6f,1.9f,1.5f,1.6f,1.6f,1.6f,2.6f,1.8f,1.3f,1.5f,1.4f,2.6f,1.6f,1.6f,1.5f,1.8f,1.3f,1.9f,1.8f,1.5f,1.4f,1.6f,1.5f,2.3f,1.4f};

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
        // The Ray Gun has no spread, so a dot says it all. Every other gun has the same four strokes.
        if(NightWatch.Catalogue[gun].Class==NightWatch.WeaponClass.Energy) dot=4;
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

    // Hit confirmation around the crosshair: four strokes that jump outwards and close in. White for a
    // hit, gold with a second stroke for the head, red and heavier for a kill, which also throws a ring of
    // short ticks. `force` is how many hits came in a row, from 0 to 1.
    internal const float HitTime=.26f,KillTime=.48f;
    public void Hitmarker(float cx,float cy,float age,bool head,bool kill,float force=0)
    {
        float life=kill?KillTime:HitTime;
        if(age<0f || age>=life) return;
        float t=age/life;
        float fade=1f-t*t*t;
        float snap=1f-Mathf.Clamp01(age/(kill?.11f:.07f));
        snap*=snap;
        float size=kill?1f:.86f+.24f*force;
        var tint=kill?Theme.Danger:head?new Color(1f,.77f,.18f):Color.white;
        tint.a=fade*(kill?1f:.94f);
        var ink=new Color(0f,0f,0f,tint.a*.68f);
        float radius=(kill?15f:12f)*size+(kill?11f:6f)*snap;
        float length=(kill?12f:9f)*size*(1f+.35f*snap);
        float thick=(kill?3.4f:2.4f)*(1f+.3f*snap);
        for(int i=0;i<4;i++)
        {
            float deg=45f+90f*i;
            float a=deg*Mathf.Deg2Rad;
            float ox=Mathf.Cos(a),oy=Mathf.Sin(a);
            Stroke(cx+ox*radius,cy+oy*radius,length+2.6f,thick+2.6f,-deg,ink);
            Stroke(cx+ox*radius,cy+oy*radius,length,thick,-deg,tint);
            if(head)
            {
                var gold=new Color(1f,.86f,.42f,tint.a);
                float tip=length*.5f,reach=radius+length*.5f+tip*.5f+2.5f;
                Stroke(cx+ox*reach,cy+oy*reach,tip+2.2f,thick*.7f+2.2f,-deg,ink);
                Stroke(cx+ox*reach,cy+oy*reach,tip,thick*.7f,-deg,gold);
            }
        }
        if(!kill) return;
        // The ring opens once and is gone before the strokes are.
        float open=Mathf.Clamp01(age/.24f),seen=(1f-open)*(1f-open);
        if(seen<=.01f) return;
        var ring=Theme.Fade(head?new Color(1f,.86f,.42f):Color.white,seen*.9f);
        float wide=22f+24f*(1f-(1f-open)*(1f-open));
        for(int i=0;i<12;i++)
        {
            float a=i*30f*Mathf.Deg2Rad;
            Stroke(cx+Mathf.Cos(a)*wide,cy+Mathf.Sin(a)*wide,7f*(1f-.5f*open),1.8f,-i*30f,ring);
        }
    }

    public void Tally(float x,float y,int round,float scale=1)
    {
        var red=new Color(.9f,.075f,.035f);
        var ink=new Color(.05f,0,0,.96f);
        if(round>10){Digits(x,y-7,round.ToString(),82,red);return;}
        for(int i=0;i<round;i++)
        {
            int k=i%5;
            bool slash=k==4;
            float left=x+scale*(i/5*112+(slash?90:k*23));
            float top=y+scale*(slash?-4:k%2*6);
            float angle=slash?-37:k%2==0?6:3;
            float length=scale*(slash?124:90-k);
            Stamp(scratch,left+2*scale,top+3*scale,24*scale,length,angle,ink);
            Stamp(scratch,left,top,22*scale,length,angle,red);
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
    static T Take<T>(List<T> pool,RectTransform layer,int index,float x,float y,float w,float h,Vector2? pivot=null,bool customShape=false,Material material=null,float angle=0) where T:Graphic
    {
        if(pool.Count==index)
        {
            var obj=new GameObject(typeof(T).Name,typeof(RectTransform));
            obj.transform.SetParent(layer,false);
            var graphic=obj.AddComponent<T>();
            graphic.raycastTarget=false;
            graphic.rectTransform.anchorMin=graphic.rectTransform.anchorMax=new Vector2(0,1);
            pool.Add(graphic);
        }
        var item=pool[index];
        item.material=material?material:Foreground;
        if(!item.enabled) item.enabled=true;
        // Round, Board and the minimap set their own shape. Resetting first dirties a stable mesh.
        if(!customShape && item is Plate plate) plate.Shape(0);
        var rect=item.rectTransform;
        // Turning it back and forth would build the whole screen again, every frame.
        var turn=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
        if(rect.localRotation!=turn) rect.localRotation=turn;
        if(item is Text) rect.localScale=Vector3.one;
        // Anchors stay at the parent's top-left; only the pivot moves, so x/y always
        // read as the pivot's design-space offset from that corner.
        rect.pivot=pivot??new Vector2(0,1);
        rect.anchoredPosition=new Vector2(x,-y);
        rect.sizeDelta=new Vector2(w,h);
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

    public void Slant(float x,float y,float w,float h,float skew,Color tint)
    {
        var image=Take(images,art,cards++,x,y,w,h,customShape:true);
        image.texture=Texture2D.whiteTexture;
        image.color=tint;
        image.Shape(0,skew:skew);
    }

    // Solid card followed by a smooth fade to the right: left-hand menu panels.
    public void Wash(float x,float y,float w,float h,Color c,float solid,float fade,bool reverse=false)
    {
        // Clamp the left side to the first texel for one uninterrupted gradient.
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=ramp;
        image.uvRect=reverse?new Rect((w-solid)/fade,0,-w/fade,1):new Rect(-solid/fade,0,w/fade,1);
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
    const int ScoreSize=46;
    public float ScoreWidth(int points,bool infinite)=>infinite?ScoreSize*1.68f:Measure(Scored(points),ScoreSize);
    public void HudScore(float right,float top,int points,float pulse,bool infinite=false)
    {
        float pop=Mathf.Clamp01(pulse),grow=1+.34f*pop*pop,cy=top+ScoreSize*.65f;
        var tint=Color.Lerp(Theme.Chalk,Theme.Lamp,pop);
        if(infinite)
        {
            float h=ScoreSize*1.12f*grow;
            Infinite(right-h*1.5f,cy-h*.5f,h,tint);
            return;
        }
        for(int i=1;i>=0;i--)
        {
            var text=Glyph(right+2*i,cy+2*i,620,ScoreSize*1.3f,Scored(points),ScoreSize,i==1?new Color(0,0,0,.88f):tint,TextAnchor.MiddleRight,new Vector2(1,.5f),false);
            text.rectTransform.localScale=new Vector3(grow,grow,1);
        }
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
        float tail=Mathf.Max(46,Measure(reserve.ToString(),34)+4);
        DigitsRight(right,top+24,reserve.ToString(),34,Theme.Chalk);
        Stroke(right-tail-8,top+47,2.5f,30,-18,Theme.Fade(Theme.Haze,.55f));
        DigitsRight(right-tail-20,top,ammo.ToString(),66,body);
    }

    // Earned points jump out of the total and fan out over the free space beside it. The list of
    // the match has no names for its notes, so new ones are found by laying it over the last one.
    struct Spark
    {
        public int value;
        public float at,angle,reach,tilt;
    }
    const float SparkStep=.035f;
    // Ten points are gone in under half a second, so that the big amounts stand out.
    internal static float SparkLife(int value)=>Mathf.Lerp(.45f,1.35f,Mathf.Log(Mathf.Max(10,value)/10f,40));
    readonly List<Spark> sparks=new();
    readonly List<NightWatch.AwardNote> seen=new();
    int sparkCount;
    static int Fresh(List<NightWatch.AwardNote> before,IReadOnlyList<NightWatch.AwardNote> now)
    {
        for(int gone=0;gone<=before.Count;gone++)
        {
            int kept=before.Count-gone;
            if(kept>now.Count) continue;
            bool same=true;
            // A guest hears the time left from the host, which can be a little behind.
            for(int i=0;i<kept && same;i++)
                same=before[gone+i].Award==now[i].Award && now[i].Time<=before[gone+i].Time+.06f;
            if(same) return kept;
        }
        return 0;
    }
    void NoteSparks(NightWatch watch,float now)
    {
        var awards=watch.Awards;
        float last=0;
        for(int i=Fresh(seen,awards);i<awards.Count;i++)
        {
            // Hits of one shot leave right after each other, each on its own way.
            float at=Mathf.Max(now-(FeedTime-awards[i].Time),last+SparkStep);
            last=at;
            float turn=Mathf.Repeat(sparkCount*.618f,1),far=Mathf.Repeat(sparkCount*.381f+.2f,1);
            sparkCount++;
            if(sparks.Count>=40) sparks.RemoveAt(0);
            sparks.Add(new Spark{value=awards[i].Award,at=at,angle=Mathf.Lerp(-14,80,turn)*Mathf.Deg2Rad,
                reach=Mathf.Lerp(46,132,far)+Mathf.Min(40,awards[i].Award*.2f),tilt=(far-.5f)*16});
        }
        seen.Clear();
        for(int i=0;i<awards.Count;i++) seen.Add(awards[i]);
    }
    // `right` and `cy` are where the total begins. Returns how hard the total should jump.
    public float PointBurst(float right,float cy,NightWatch watch,float now)
    {
        NoteSparks(watch,now);
        sparks.RemoveAll(s=>now-s.at>SparkLife(s.value) || s.at-now>2);
        float kick=0;
        foreach(var s in sparks)
        {
            float age=now-s.at;
            if(age<0) continue;
            float t=age/SparkLife(s.value),run=1-Mathf.Pow(1-Mathf.Clamp01(t*1.5f),4);
            float fade=Mathf.Clamp01((1-t)/.38f);
            // Out fast, then hanging and sinking a little.
            float x=right-14-Mathf.Cos(s.angle)*s.reach*run*1.15f,y=cy-Mathf.Sin(s.angle)*s.reach*run+22*t*t;
            int size=s.value>=300?46:s.value>=100?36:s.value>=50?30:24;
            var tint=s.value>=100?new Color(1,.62f,.16f):s.value>=50?Theme.Lamp:Color.Lerp(Theme.Lamp,Theme.Chalk,.5f);
            float pop=age<.07f?Mathf.Lerp(.5f,1.45f,age/.07f):Mathf.Lerp(1.45f,1,Mathf.Clamp01((age-.07f)/.16f));
            tint=Color.Lerp(tint,Color.white,Mathf.Clamp01(1-age/.14f)*.8f);
            string text="+"+Scored(s.value);
            for(int i=1;i>=0;i--)
            {
                var label=Glyph(x+2*i,y+2*i,200,60,text,size,i==1?new Color(0,0,0,.85f*fade):Theme.Fade(tint,fade),TextAnchor.MiddleCenter,new Vector2(.5f,.5f),false);
                label.rectTransform.localScale=new Vector3(pop,pop,1);
                label.rectTransform.localRotation=Quaternion.Euler(0,0,s.tilt*(1-t));
            }
            kick=Mathf.Max(kick,Mathf.Clamp01(1-age/.3f)*(s.value>=100?1:s.value>=50?.75f:.4f));
        }
        return kick;
    }

    // Round-start / intermission banner: blood-red round heading over one quiet line.
    public void Banner(float cx,float top,int round,string sub,float alpha,string title=null)
    {
        float a=Mathf.Clamp01(alpha);
        if(a<=.01f) return;
        Stamp(stain,cx-215,top-22,430,136,0,new Color(.36f,.008f,.016f,.62f*a));
        Glyph(cx-420,top-3,840,90,title ?? "Round "+round,60,Theme.Fade(Color.Lerp(Theme.Danger,Theme.Chalk,.08f),a),TextAnchor.MiddleCenter,new Vector2(0,1),true);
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
    public void HurtArc(float cx,float cy,float bearing,float alpha,float scale=1)
    {
        float Size=206*scale;
        void Ring(float grow,Color tint)
        {
            var image=Take(images,art,cards++,cx,cy,Size+grow,Size+grow,new Vector2(.5f,.5f),angle:-bearing);
            image.texture=arc;
            image.uvRect=new Rect(0,0,1,1);
            image.color=tint;
        }
        Ring(5,new Color(0,0,0,.45f*alpha));
        Ring(0,Theme.Fade(Theme.Danger,alpha));
    }

    public void Round(float x,float y,float w,float h,float radius,Color c)
    {
        if(w<=0 || h<=0) return;
        var image=Take(images,art,cards++,x,y,w,h,customShape:true);
        image.texture=disc;
        image.uvRect=new Rect(0,0,1,1);
        image.color=c;
        image.Shape(radius);
    }

    // Keep chipped paint on directional signs only. Buttons and their highlights share a clean rectangle.
    public void Board(float x,float y,float w,float h,Color c,float tip=0)
    {
        if(w<=0 || h<=0) return;
        var image=Take(images,art,cards++,x,y,w,h,customShape:true);
        image.texture=tip==0?Texture2D.whiteTexture:paint;
        image.uvRect=new Rect(0,0,1,1);
        image.color=c;
        image.Shape(0,tip!=0,tip);
    }
    // The same plate with the painted border of a road sign.
    public void Plaque(float x,float y,float w,float h,Color plate,Color edge,float tip=0)
    {
        const float Edge=1.5f;
        Board(x,y,w,h,edge,tip);
        Board(x+Edge,y+Edge,w-2*Edge,h-2*Edge,plate,tip*(h-2*Edge)/h);
    }
    // The red and white board that closes a road.
    public void Barrier(float x,float y,float w,float h,float alpha=1)
    {
        var image=Take(images,art,cards++,x,y,w,h);
        image.texture=stripes;
        image.uvRect=new Rect(0,0,w/(h*3),1);
        image.color=new Color(1,1,1,alpha);
    }
    // One dry stroke of a wide brush, for lines that come and go.
    public void Smear(float x,float y,float w,float h,Color c)=>Stamp(brush,x,y,w,h,0,c);
    // Blood behind a line that has to be read over a bright sky.
    public void Blood(float cx,float y,float w,float h,float alpha)
    {
        Stamp(brush,cx-w*.5f,y+h*.19f,w*1.04f,h*.64f,0,new Color(.1f,.002f,.005f,.97f*alpha));
        Stamp(stain,cx-w*.5f,y,w,h,0,new Color(.3f,.004f,.01f,alpha));
    }
    // 0 is the windmill, 1 the church.
    public void TeamIcon(int team,float cx,float cy,float size,Color c)
        =>Stamp(teamIcons[team&1],cx-size*.5f,cy-size*.5f,size,size,0,c);

    // What someone was killed with. Guns are outlines of the real models, from
    // tools/weapons/make_icons.py; a gun without one has no width and is written out instead.
    readonly Dictionary<string,Texture2D> killIcons=new();
    Texture2D KillInk(string key)
    {
        if(killIcons.TryGetValue(key,out var icon)) return icon;
        return killIcons[key]=key=="knife"?knife:key=="grenade"?perkIcons[GrenadeIcon]:Resources.Load<Texture2D>("Kills/"+key);
    }
    public float KillIconWidth(string key,float wide,float high)
    {
        var icon=KillInk(key);
        return icon?Mathf.Min(wide,high*icon.width/icon.height):0;
    }
    public void KillIcon(string key,float x,float cy,float w,Color c)
    {
        var icon=KillInk(key);
        float h=w*icon.height/icon.width;
        Stamp(icon,x+1,cy-h*.5f+1,w,h,0,new Color(0,0,0,.7f*c.a));
        Stamp(icon,x,cy-h*.5f,w,h,0,c);
    }
    public void Skull(float cx,float cy,float size,Color c)=>Stamp(skull,cx-size*.5f,cy-size*.5f,size,size,0,c);
    static bool SkullShape(float u,float v)
    {
        float s=Mathf.Abs(u);
        bool head=u*u/.6f+(v-.2f)*(v-.2f)/.52f<1 || s<.4f && v>-.86f && v<-.2f;
        float ex=s-.31f,ey=v-.06f;
        bool eye=ex*ex/.044f+ey*ey/.056f<1;
        bool nose=v<-.2f && v>-.42f && s<(v+.42f)*-.5f+.13f;
        bool teeth=v<-.6f && (s<.035f || Mathf.Abs(s-.21f)<.035f);
        // The shot went in high on the forehead.
        float hx=u-.2f,hy=v-.6f;
        return head && !eye && !nose && !teeth && hx*hx+hy*hy>.014f;
    }
    static readonly float[] Blade={-.1f,-.02f,.72f,.0f,.95f,.2f,.62f,.24f,-.1f,.22f};
    static bool KnifeShape(float u,float v)
        =>InPoly(u,v,Blade) || Mathf.Abs(u+.17f)<.055f && Mathf.Abs(v-.1f)<.25f ||
          u>-.95f && u<-.25f && Mathf.Abs(v-.08f+(u+.25f)*.12f)<.125f;

    static float Bump(int seed)
    {
        uint n=(uint)seed*2654435761u;
        n^=n>>15;n*=2246822519u;n^=n>>13;
        return (n&0xffff)/65535f;
    }
    // Smooth noise along a line that closes on itself after `period` steps.
    static float Wave(float t,int period,int seed)
    {
        int i=Mathf.FloorToInt(t);
        float f=t-i;
        f=f*f*(3-2*f);
        return Mathf.Lerp(Bump(seed+((i%period)+period)%period),Bump(seed+((i+1)%period+period)%period),f);
    }
    // Painted sheet metal. The rim is chipped, the middle carries scratches and thin rust.
    static Texture2D PaintInk()
    {
        const int n=512;
        const float S=Plate.Sheet/n,R=Plate.Rim,Inner=Plate.Sheet-2*R;
        // How far the paint has gone from each side, for every place along it.
        var bite=new float[4,n];
        for(int side=0;side<4;side++)
        for(int i=0;i<n;i++)
        {
            float at=((i+.5f)*S-R)/Inner;
            float rough=.55f*Wave(at*96,96,side*977)+.6f*Wave(at*31,31,side*977+300);
            float chip=Mathf.Clamp01((Wave(at*23,23,side*977+600)-.82f)*6);
            bite[side,i]=.08f+.16f*rough+.35f*chip;
        }
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)*S,v=(y+.5f)*S;
            float left=u-bite[0,y],right=Plate.Sheet-u-bite[1,y],low=v-bite[2,x],high=Plate.Sheet-v-bite[3,x];
            float a=Mathf.Clamp01(Mathf.Min(Mathf.Min(left,right),Mathf.Min(low,high))/S+.5f);
            float edge=Mathf.Min(Mathf.Min(u,Plate.Sheet-u),Mathf.Min(v,Plate.Sheet-v));
            // Dirt gathers along the rim.
            float tone=1-.16f*Mathf.Clamp01(1-edge/7)-.07f*Bump(y*n+x);
            pixels[y*n+x]=new Color(tone,tone,tone,a);
        }
        var random=new System.Random(94);
        float Rand()=>(float)random.NextDouble();
        void Dab(float px,float py,float tone,float alpha)
        {
            int x=Mathf.RoundToInt(px),y=Mathf.RoundToInt(py);
            if(x<0 || y<0 || x>=n || y>=n) return;
            var p=pixels[y*n+x];
            p.r=(byte)(p.r*tone);p.g=(byte)(p.g*tone);p.b=(byte)(p.b*tone);p.a=(byte)(p.a*alpha);
            pixels[y*n+x]=p;
        }
        // Scratches stay clear of the rim, so the sheet still closes on itself.
        for(int i=0;i<9;i++)
        {
            float length=20+Rand()*90,angle=(Rand()-.5f)*1.1f+(Rand()<.3f?1.3f:0);
            float dx=Mathf.Cos(angle),dy=Mathf.Sin(angle),px=40+Rand()*(n-180),py=40+Rand()*(n-180);
            float tone=.62f+Rand()*.24f;
            for(int k=0;k<length;k++)
            {
                if(Rand()<.12f) continue;
                Dab(px+dx*k,py+dy*k,tone,.93f);
            }
        }
        for(int i=0;i<60;i++)
        {
            float px=30+Rand()*(n-60),py=30+Rand()*(n-60),r=.8f+Mathf.Pow(Rand(),4)*4;
            for(int y=-5;y<=5;y++)
            for(int x=-5;x<=5;x++)
                if(x*x+y*y<r*r*(.6f+.6f*Rand())) Dab(px+x,py+y,.62f,.88f);
        }
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        return tex;
    }
    static Texture2D StripeInk()
    {
        const int W=192,H=64;
        var pixels=new Color32[W*H];
        for(int y=0;y<H;y++)
        for(int x=0;x<W;x++)
        {
            // Two pairs of stripes for every three heights of board.
            float t=Mathf.Repeat((x+y*.75f)/(W*.5f),1)*W*.5f,half=W*.25f;
            float red=Mathf.Clamp01(Mathf.Min(t,half-t)+.5f)+Mathf.Clamp01(t-2*half+.5f);
            var c=Color.Lerp(new Color(.93f,.92f,.88f),new Color(.78f,.07f,.045f),red);
            float wide=Wave(x*24f/W,24,41),fine=Bump(y*W+x);
            float bite=1+3*Wave(x*48f/W,48,90)+9*Mathf.Clamp01((wide-.78f)*5);
            float a=Mathf.Clamp01(Mathf.Min(y,H-1-y)-bite+.5f),tone=1-.1f*fine-.2f*Mathf.Clamp01(1-Mathf.Min(y,H-1-y)/12f);
            pixels[y*W+x]=new Color(c.r*tone,c.g*tone,c.b*tone,a);
        }
        var tex=new Texture2D(W,H,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Repeat};
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        return tex;
    }
    static Texture2D BrushInk()
    {
        const int W=512,H=64;
        var pixels=new Color32[W*H];
        for(int y=0;y<H;y++)
        {
            float v=(y+.5f)/H,hair=Wave(y*.5f,64,7),rim=Mathf.Clamp01(Mathf.Min(v,1-v)*9-.35f+.5f*hair);
            // Every hair of the brush starts and lifts at its own place.
            float from=(.004f+.035f*hair)*W,to=(1-.004f-.09f*Wave(y*.4f,64,200))*W;
            for(int x=0;x<W;x++)
            {
                float a=Mathf.Clamp01((x-from)/5)*Mathf.Clamp01((to-x)/7)*rim;
                float dry=Mathf.Clamp01((x/(float)W-.72f)*2.6f)*Wave(x*.06f+y*3,96,500);
                pixels[y*W+x]=new Color(1,1,1,a*(1-dry)*(.93f+.07f*Bump(y*W+x)));
            }
        }
        var tex=new Texture2D(W,H,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        return tex;
    }
    static Texture2D TeamInk(System.Func<float,float,bool> shape)
    {
        const int S=96,SS=3;
        var tex=new Texture2D(S,S,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<S;y++)
        for(int x=0;x<S;x++)
        {
            int hits=0;
            for(int sy=0;sy<SS;sy++)
            for(int sx=0;sx<SS;sx++)
                if(shape((x+(sx+.5f)/SS)/S*2-1,(y+(sy+.5f)/SS)/S*2-1)) hits++;
            tex.SetPixel(x,y,new Color(1,1,1,hits/(float)(SS*SS)));
        }
        tex.Apply(true,true);
        return tex;
    }
    static readonly float[] Cap={-.24f,.12f,-.2f,.34f,0,.46f,.2f,.34f,.24f,.12f};
    static bool MillShape(float u,float v)
    {
        // Four lattice sails with a gap around them, in front of a tapering body.
        float dx=u,dy=v-.27f,cos=.819f,sin=.574f,a=dx*cos+dy*sin,b=dy*cos-dx*sin;
        bool Sail(float along,float side)
            =>Mathf.Abs(along)<.92f && (Mathf.Abs(side)<.045f || Mathf.Abs(along)>.24f && (along>0?side:-side)>0 && Mathf.Abs(side)<.2f);
        bool Near(float along,float side)
            =>Mathf.Abs(along)<1 && ((along>0?side:-side)>-.12f && Mathf.Abs(side)<.27f && Mathf.Abs(along)>.17f || Mathf.Abs(side)<.11f);
        if(Sail(a,b) || Sail(b,-a)) return true;
        if(Near(a,b) || Near(b,-a)) return false;
        return v>-.95f && v<.1f && Mathf.Abs(u)<.25f+(.1f-v)*.19f || InPoly(u,v,Cap);
    }
    static readonly float[] Spire={.06f,.36f,.31f,.99f,.56f,.36f};
    static readonly float[] Nave={-.92f,-.28f,-.7f,.12f,.06f,.12f,.06f,-.28f};
    static bool ChurchShape(float u,float v)
    {
        bool tower=u>.09f && u<.53f && v>-.92f && v<.3f;
        bool light=Mathf.Abs(u-.31f)<.075f && v>-.12f && v<.14f || (u-.31f)*(u-.31f)+(v-.14f)*(v-.14f)<.0056f;
        bool wall=u>-.86f && u<.03f && v>-.92f && v<-.34f;
        bool window=v>-.74f && v<-.5f && (Mathf.Abs(u+.64f)<.065f || Mathf.Abs(u+.2f)<.065f || Mathf.Abs(u+.42f)<.065f);
        return tower && !light || wall && !window || InPoly(u,v,Spire) || InPoly(u,v,Nave);
    }

    // The Dutch place-name sign as it stands at Oploo: a 94 by 34 cm blue plate, a white
    // border on its very edge and open road lettering with capitals 43% of the plate high.
    const float SignCap=.43f,SignEdge=.05f,CapPerEm=.7f;
    static int SignSize(float h)=>Mathf.RoundToInt(h*SignCap/CapPerEm);
    public void Sign(float x,float y,float w,float h,string title)
    {
        float edge=Mathf.Max(2,h*SignEdge);
        Board(x,y,w,h,Theme.Chalk);
        Board(x+edge,y+edge,w-2*edge,h-2*edge,Theme.Sign);
        // The capitals stand slightly high, which leaves room for the tail of the p.
        var text=Glyph(x,y-h*.045f,w,h,title,SignSize(h),Theme.Chalk,TextAnchor.MiddleCenter,new Vector2(0,1),false);
        if(signFont) text.font=signFont;
    }
    // The margins of the real sign, so "Oploo" comes out at its 94:34.
    public float SignWidth(string title,float h)=>Measure(title,SignSize(h),signFont)+h*1.092f;

    // The sign of the village itself has been shot at. It is a rendered picture of a 100 by 40 cm
    // view with the 94 by 34 cm plate in the middle; tools/make_sign.py makes both.
    readonly Texture2D village=Resources.Load<Texture2D>("VillageSign"),leaving=Resources.Load<Texture2D>("VillageSignCrossed");
    public static float VillageWidth(float h)=>h*94/34;
    // Leaving a village, the same sign carries a red diagonal.
    public void Village(float x,float y,float h,bool left=false)
    {
        float cm=h/34;
        Stamp(left?leaving:village,x-3*cm,y-3*cm,100*cm,40*cm,0,Color.white);
    }

    static Material quarantine;
    readonly Texture2D mill=Resources.Load<Texture2D>("MenuMill");
    public void MenuMill(float w,float h)
    {
        if(!quarantine) quarantine=new Material(Resources.Load<Shader>("Quarantine")){renderQueue=3900};
        var image=Take(images,art,cards++,0,0,w,h,material:quarantine);
        image.texture=mill;
        image.color=Color.white;
        // Keep the mill clear of the diagonal even at 4:3.
        float aspect=w/h*mill.height/mill.width;
        float width=Mathf.Min(1.18f,aspect*.84f),height=width/aspect;
        float centre=Mathf.Lerp(.66f,.59f,Mathf.InverseLerp(1080,1422,w));
        image.uvRect=new Rect(.5f-width*centre,.5f-height*.5f,width,height);
    }

    static Texture2D shield;
    public void LevelShield(float x,float y,long rank)
    {
        if(!shield)
        {
            const int w=176,h=200;
            shield=new Texture2D(w,h,TextureFormat.RGBA32,true){name="Level shield",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            for(int j=0;j<h;j++)
            for(int i=0;i<w;i++)
            {
                float u=(i+.5f)/w,v=(j+.5f)/h;
                Color gold=Color.Lerp(new Color32(255,228,185,255),new Color32(184,120,66,255),(u+1-v)*.5f);
                gold.a=Mathf.Clamp01((v-.52f*Mathf.Abs(u-.5f))*h+.5f);
                pixels[j*w+i]=gold;
            }
            shield.SetPixels32(pixels);
            shield.Apply(true,true);
        }
        Stamp(shield,x,y,44,50,0,Color.white);
        Color ink=new Color32(33,25,18,255);
        var label=Glyph(x+3,y+3,38,12,"LEVEL",16,ink,TextAnchor.MiddleCenter,new Vector2(0,1),false);
        if(head) label.font=head;
        label.resizeTextMinSize=7;
        label.resizeTextMaxSize=10;
        var value=Glyph(x+1,y+12,42,27,rank.ToString(),26,ink,TextAnchor.MiddleCenter,new Vector2(0,1),false);
        value.resizeTextMinSize=8;
    }

    public void MenuLabel(float x,float y,float w,float h,string title,int size,Color ink)
    {
        var text=Glyph(x,y,w,h,title,size,ink,TextAnchor.MiddleLeft,new Vector2(0,1),false);
        text.fontStyle=FontStyle.Italic;
    }

    readonly Texture2D title=Resources.Load<Texture2D>("Title");
    public void GameName(float x,float y,float scale=1)
    {
        Stamp(title,x,y,400*scale,205*scale,0,Color.white);
    }

    // A ring of dots that chase each other round, for while something loads.
    public void Spinner(float cx,float cy,float radius,float turn)
    {
        const int Dots=10;
        float size=radius*.42f;
        for(int i=0;i<Dots;i++)
        {
            float angle=i*Mathf.PI*2/Dots,age=Mathf.Repeat(turn-i/(float)Dots,1);
            Round(cx+Mathf.Sin(angle)*radius-size*.5f,cy-Mathf.Cos(angle)*radius-size*.5f,size,size,size*.5f,
                Theme.Fade(Theme.Chalk,1-.85f*age));
        }
    }

    // Keyboard key drawn as a cap; returns its width so text can follow it.
    public float Key(float x,float y,float h,string label,bool lit=false)
    {
        int size=Mathf.RoundToInt(h*.58f);
        float w=Mathf.Max(h,Measure(label,Mathf.Max(16,size))+h*.55f);
        Round(x,y,w,h+2,h*.12f,new Color(.3f,.34f,.4f));
        Round(x,y,w,h-1,h*.12f,lit?Theme.Lamp:Theme.Chalk);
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
