using UnityEngine;

// One more blow and you are down: blood creeps in from the sides, the colours drain away and both
// beat with your heart. The middle stays clear, because that is where you aim.
public partial class VillageWalk
{
    // A swipe leaves 50 of 100 health, so that already shows clearly. With Juggernog only the last blows do.
    const float DangerFrom=80,DangerFull=40;
    float danger;
    static float DangerAt(int health)=>Mathf.Clamp01((DangerFrom-health)/(DangerFrom-DangerFull));
    float DangerNow()=>mode==Mode.Survive && watch!=null && !watch.Out && !watch.Finished?
        watch.Health>=watch.MaxHealth?0:DangerAt(watch.Health):0;
    // In quickly, out slowly, so that you feel your health come back.
    void TrackDanger(float dt)
    {
        float target=DangerNow();
        danger=Mathf.MoveTowards(danger,target,dt*(target>danger?6:1.4f));
    }
    // One blow from going down, and nearly down.
    bool DangerViews()
    {
        bool ok=VerifyDanger();
        foreach(var (health,file) in new[]{(50,"LowHealth.png"),(15,"NearlyDown.png")})
        {
            watch.PreviewHealth(health);
            danger=DangerNow();
            LateUpdate();
            ok &= Capture(file,1600,900);
        }
        watch.PreviewHealth(watch.MaxHealth);
        danger=0;
        LateUpdate();
        Debug.Log($"Low health passed={ok}");
        return ok;
    }
    static bool VerifyDanger()
        =>DangerAt(NightWatch.PlayerHealth)==0 && DangerAt(NightWatch.FieldKitHealth-3*NightWatch.ZombieSwipe)==0 &&
          DangerAt(NightWatch.PlayerHealth-NightWatch.ZombieSwipe)>.6f && DangerAt(1)==1 &&
          NightOverlay.SparkLife(10)<.5f && NightOverlay.SparkLife(50)>1.5f*NightOverlay.SparkLife(10) &&
          NightOverlay.SparkLife(100)>NightOverlay.SparkLife(50) && NightOverlay.SparkLife(400)>NightOverlay.SparkLife(100);
}

internal sealed partial class NightOverlay
{
    readonly Texture2D gore=Gore();
    // `beat` is the heart, 0 to 1. The blood starts beyond the screen and closes in.
    public void Blood(float w,float h,float danger,float beat)
    {
        if(danger<=.01f) return;
        float near=Mathf.SmoothStep(0,1,danger),grow=.34f*(1-near)-.018f*beat*near+.02f;
        Panel(0,0,w,h,new Color(.42f,.008f,.004f,near*(.35f+.35f*beat)),false,true);
        Stamp(gore,-w*grow*.5f,-h*grow*.5f,w*(1+grow),h*(1+grow),0,new Color(1,1,1,near*(.82f+.18f*beat)));
    }
    static Texture2D Gore()
    {
        var tex=new Texture2D(GoreWide,GoreHigh,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(GoreInk());
        tex.Apply(false,true);
        return tex;
    }
    const int GoreWide=512,GoreHigh=288;
    static float Cloud(float x,float y,int seed)
    {
        int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(y);
        float u=x-i,v=y-j;
        u=u*u*(3-2*u);v=v*v*(3-2*v);
        float At(int a,int b)=>Bump(seed+a+b*977);
        return Mathf.Lerp(Mathf.Lerp(At(i,j),At(i+1,j),u),Mathf.Lerp(At(i,j+1),At(i+1,j+1),u),v);
    }
    // Ragged clots along the sides, veins that reach inward and loose drops.
    internal static Color32[] GoreInk()
    {
        var wet=new float[GoreWide*GoreHigh];
        const float Unit=2f/GoreHigh,Aspect=(float)GoreWide/GoreHigh;
        // How far from the sides, in half screen heights. Corners count as closer.
        float Depth(float x,float y)
        {
            float a=Aspect-Mathf.Abs(x),b=1-Mathf.Abs(y);
            return a<=0 || b<=0?0:a*b/Mathf.Sqrt(a*a+b*b);
        }
        for(int j=0;j<GoreHigh;j++)
        for(int i=0;i<GoreWide;i++)
        {
            float x=(i+.5f)*Unit-Aspect,y=(j+.5f)*Unit-1,d=Depth(x,y);
            if(d>.5f) continue;
            float bendX=x+.22f*Cloud(x*4+9,y*4+9,311),bendY=y+.22f*Cloud(x*4+9,y*4+9,733);
            float rough=.5f*Cloud(bendX*6+20,bendY*6+20,1201)+.3f*Cloud(bendX*14+40,bendY*14+40,1907)+.2f*Cloud(bendX*31+80,bendY*31+80,2503);
            float clot=Mathf.Clamp01((.54f*rough*rough-d)*22);
            float line=1-Mathf.Abs(2*Cloud(bendX*7+30,bendY*7+30,3301)-1);
            float vein=Mathf.Clamp01((line-.93f)*16)*Mathf.Clamp01((.36f-d)*5)*.6f;
            float film=Mathf.Pow(Mathf.Clamp01(1-d/.3f),3)*.8f;
            wet[j*GoreWide+i]=Mathf.Max(film,Mathf.Max(vein,clot*(.86f+.14f*rough)));
        }
        var random=new System.Random(71);
        float Rand()=>(float)random.NextDouble();
        for(int n=0;n<900;n++)
        {
            float x=(Rand()*2-1)*Aspect,y=Rand()*2-1,d=Depth(x,y),size=Mathf.Lerp(.005f,.03f,Mathf.Pow(Rand(),5)),dark=.75f+.25f*Rand();
            if(Rand()*.34f<d) continue;
            int reach=Mathf.CeilToInt(size/Unit)+1,ci=(int)((x+Aspect)/Unit),cj=(int)((y+1)/Unit);
            for(int j=Mathf.Max(0,cj-reach);j<=Mathf.Min(GoreHigh-1,cj+reach);j++)
            for(int i=Mathf.Max(0,ci-reach);i<=Mathf.Min(GoreWide-1,ci+reach);i++)
            {
                float a=(i+.5f)*Unit-Aspect-x,b=(j+.5f)*Unit-1-y;
                float drop=Mathf.Clamp01((size-Mathf.Sqrt(a*a+b*b))/Unit+.5f)*dark;
                wet[j*GoreWide+i]=Mathf.Max(wet[j*GoreWide+i],drop);
            }
        }
        var pixels=new Color32[wet.Length];
        // Thin blood is brighter. Thick blood must still read as red in a dark room.
        for(int p=0;p<wet.Length;p++)
            pixels[p]=new Color(Mathf.Lerp(.7f,.37f,wet[p]),.008f,.004f,wet[p]*.97f);
        return pixels;
    }
}
