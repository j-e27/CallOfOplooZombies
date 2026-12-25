using System.Collections.Generic;
using UnityEngine;

// The medals you earn against other players, as road signs below the score. The middle stays clear.
public partial class VillageWalk
{
    const float MedalTime=2.8f;
    const int MedalRow=4;
    readonly List<(NightWatch.Medal medal,float at)> medals=new();
    void NoteMedal(NightWatch.Medal medal)
    {
        // A triple kill takes the place of the double kill it grew out of.
        medals.RemoveAll(m=>m.medal==medal || medal<=NightWatch.Medal.Multi && m.medal<=NightWatch.Medal.Multi);
        if(medals.Count==MedalRow) medals.RemoveAt(0);
        medals.Add((medal,Time.unscaledTime));
        watchView.Praise(medal);
    }
    void DrawMedals(float cx,float h)
    {
        const float Cell=138,Size=52;
        float now=Time.unscaledTime;
        medals.RemoveAll(m=>now-m.at>MedalTime);
        // While you are down, the name of your killer is up there.
        float x=cx-(medals.Count-1)*Cell*.5f,y=watch.Out?h*.2f+146:106;
        foreach(var (medal,at) in medals)
        {
            float age=now-at,alpha=Mathf.Clamp01(age/.08f)*Mathf.Clamp01((MedalTime-age)/.4f);
            float size=Size*(1+.5f*Mathf.Pow(1-Mathf.Clamp01(age/.18f),2)),middle=y+Size*.5f;
            var (sign,number)=medal switch {
                NightWatch.Medal.Double=>(NightOverlay.LimitSign,"2"),
                NightWatch.Medal.Triple=>(NightOverlay.LimitSign,"3"),
                NightWatch.Medal.Quad=>(NightOverlay.LimitSign,"4"),
                NightWatch.Medal.Multi=>(NightOverlay.LimitSign,"5+"),
                NightWatch.Medal.Five=>(NightOverlay.StreakSign,"5"),
                NightWatch.Medal.Ten=>(NightOverlay.StreakSign,"10"),
                NightWatch.Medal.Fifteen=>(NightOverlay.StreakSign,"15"),
                NightWatch.Medal.Twenty=>(NightOverlay.StreakSign,"20"),
                NightWatch.Medal.FirstBlood=>(NightOverlay.BloodSign,""),
                NightWatch.Medal.Revenge=>(NightOverlay.TurnSign,""),
                NightWatch.Medal.Spoilsport=>(NightOverlay.StopSign,""),
                _=>(NightOverlay.HelpSign,"")};
            overlay.RoadSign(sign,x,middle,size,alpha);
            if(number!="") Caption(x-40,middle-size*.5f-1,80,size,number,28,Theme.Fade(Theme.Night,alpha),true);
            string name=NightWatch.MedalNames[(int)medal];
            float wide=overlay.Measure(name,16)+34;
            overlay.Smear(x-wide*.5f,y+Size+2,wide,27,Theme.Fade(Theme.Night,.95f*alpha));
            Caption(x-90,y+Size+3,180,24,name,16,Theme.Fade(Theme.Chalk,alpha),true);
            x+=Cell;
        }
    }
}

public sealed partial class WatchView
{
    // A soft chime for help, a brighter one for the rest and the big one for the long streaks.
    internal void Praise(NightWatch.Medal medal)
    {
        if(medal is NightWatch.Medal.Ten or NightWatch.Medal.Fifteen or NightWatch.Medal.Twenty) Flat("mus_perk",.4f);
        else sound.PlayOneShot(bank.Chime,medal==NightWatch.Medal.Assist?.2f:.34f);
    }
}

internal sealed partial class NightOverlay
{
    internal const int LimitSign=0,StreakSign=1,BloodSign=2,TurnSign=3,StopSign=4,HelpSign=5;
    static readonly Texture2D[] roadSigns=new Texture2D[6];
    public void RoadSign(int kind,float cx,float cy,float size,float alpha)
    {
        if(!roadSigns[kind])
        {
            const int n=128;
            var t=roadSigns[kind]=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            t.SetPixels32(SignPaint.Draw(kind,n));
            t.Apply(true,true);
        }
        Stamp(roadSigns[kind],cx-size*.5f,cy-size*.5f,size,size,0,new Color(1,1,1,alpha));
    }
}

// Dutch road signs, painted from distances so the edges are smooth. From -1 to 1, up is positive.
internal static class SignPaint
{
    static readonly Color White=new(.93f,.93f,.9f),Red=new(.76f,.07f,.06f),Blue=new(.06f,.25f,.6f),Yellow=new(1,.72f,.06f),Dark=new(.03f,.04f,.06f);
    internal static Color32[] Draw(int kind,int n)
    {
        var pixels=new Color32[n*n];
        for(int j=0;j<n;j++)
        for(int i=0;i<n;i++)
        {
            float x=(i+.5f)/n*2-1,y=(j+.5f)/n*2-1,r=Mathf.Sqrt(x*x+y*y);
            var c=new Color(Dark.r,Dark.g,Dark.b,0);
            // A shape covers a pixel by how far inside its edge that pixel lies.
            void Coat(Color paint,float inside)
            {
                float a=Mathf.Clamp01(inside*n*.5f+.5f);
                c=new Color(c.r+(paint.r-c.r)*a,c.g+(paint.g-c.g)*a,c.b+(paint.b-c.b)*a,Mathf.Max(c.a,a));
            }
            static float Box(float x,float y,float w,float h,float round)
            {
                float dx=Mathf.Abs(x)-w+round,dy=Mathf.Abs(y)-h+round;
                return round-Mathf.Sqrt(Mathf.Max(dx,0)*Mathf.Max(dx,0)+Mathf.Max(dy,0)*Mathf.Max(dy,0))-Mathf.Min(Mathf.Max(dx,dy),0);
            }
            if(kind==NightOverlay.StreakSign)
            {
                float u=(x+y)*.7071f,v=(x-y)*.7071f;
                Coat(Dark,Box(u,v,.7f,.7f,.1f));Coat(White,Box(u,v,.66f,.66f,.08f));Coat(Yellow,Box(u,v,.54f,.54f,.05f));
            }
            else if(kind==NightOverlay.HelpSign)
            {
                Coat(Dark,Box(x,y,.86f,.86f,.16f));Coat(White,Box(x,y,.81f,.81f,.13f));Coat(Blue,Box(x,y,.73f,.73f,.09f));
                Coat(White,Mathf.Max(Box(x,y,.46f,.145f,.02f),Box(x,y,.145f,.46f,.02f)));
            }
            else
            {
                Coat(Dark,.97f-r);
                bool ring=kind==NightOverlay.LimitSign || kind==NightOverlay.BloodSign;
                Coat(ring?Red:White,.92f-r);
                Coat(ring?White:kind==NightOverlay.TurnSign?Blue:Red,(ring?.7f:.85f)-r);
                if(kind==NightOverlay.StopSign) Coat(White,Box(x,y,.6f,.16f,.02f));
                if(kind==NightOverlay.BloodSign)
                {
                    // A round belly with a tip: the lines from the tip touch the circle.
                    float px=Mathf.Abs(x),low=.32f-Mathf.Sqrt(px*px+(y+.16f)*(y+.16f));
                    float cone=y>0?Mathf.Min((.54f-y)*.457f-px*.889f,y):-1;
                    Coat(Red,Mathf.Max(low,cone));
                }
                if(kind==NightOverlay.TurnSign)
                {
                    // Up on the right, round the top and back down on the left, with an arrowhead.
                    const float Half=.09f;
                    float bend=Half-Mathf.Abs(Mathf.Sqrt(x*x+(y-.14f)*(y-.14f))-.3f);
                    float path=y>.14f?bend:x>0?Mathf.Min(Half-Mathf.Abs(x-.3f),y+.52f):Mathf.Min(Half-Mathf.Abs(x+.3f),y+.16f);
                    float tip=Mathf.Min(-.1f-y,(y+.54f)*.68f-Mathf.Abs(x+.3f)*.73f);
                    Coat(White,Mathf.Max(path,tip));
                }
            }
            pixels[j*n+i]=c;
        }
        return pixels;
    }
}
