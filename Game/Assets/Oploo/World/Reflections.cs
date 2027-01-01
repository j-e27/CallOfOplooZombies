using UnityEngine;
using UnityEngine.Rendering;

// Pictures of the surroundings for everything that shines: one of the village above the roofs, and one in
// each room, so that a floor or a pan indoors no longer mirrors the open sky. They are taken again when it
// gets dark or light, one room at a time.
internal sealed class Reflections
{
    const float Step=.25f;
    static readonly Vector3 surveyNave=new(29.9f,0,143.02f);
    readonly ReflectionProbe[] probes;
    readonly float[] seen;
    readonly Transform church;
    Cubemap daySky,nightSky;

    internal Reflections(Transform owner)
    {
        var root=new GameObject("Reflections").transform;
        root.SetParent(owner.parent,false);
        church=new GameObject("Church").transform;
        church.SetParent(root,false);
        ReflectionProbe Probe(string name,Transform parent,Vector3 at,Vector3 low,Vector3 high,bool room)
        {
            var node=new GameObject(name);
            node.transform.SetParent(parent,false);
            node.transform.localPosition=at;
            var probe=node.AddComponent<ReflectionProbe>();
            probe.mode=ReflectionProbeMode.Realtime;
            probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution=128;
            probe.hdr=true;
            probe.nearClipPlane=.1f;
            probe.farClipPlane=room?60:260;
            probe.shadowDistance=room?30:60;
            probe.center=(low+high)*.5f-at;
            probe.size=high-low;
            probe.boxProjection=room;
            probe.blendDistance=room?.35f:0;
            probe.importance=room?2:1;
            return probe;
        }
        Vector3 nave=NightWatch.Nave;
        ReflectionProbe Bay(int i)
        {
            var middle=nave*(4+i*12.6f);
            var half=new Vector3(6.4f,0,6.4f);
            return Probe("Nave "+(i+1),church,middle+Vector3.up*2.6f,middle-half,middle+half+Vector3.up*9.5f,true);
        }
        probes=new[]
        {
            Probe("Village",root,new(4,13,-34),new(-250,-5,-250),new(250,60,250),false),
            Probe("Living room",root,new(14.2f,1.75f,-20.6f),new(9.2f,-.1f,-27.5f),new(19.3f,3.65f,-14.9f),true),
            Probe("Kitchen",root,new(23.4f,1.8f,-19.4f),new(19.3f,-.1f,-22.3f),new(27.45f,3.65f,-13.55f),true),
            Probe("Mill",root,new(-42.35f,1.55f,-58.1f),new(-46.3f,-.1f,-62.1f),new(-38.4f,2.7f,-54.1f),true),
            Bay(0),Bay(1),Bay(2)
        };
        seen=new float[probes.Length];
        System.Array.Fill(seen,-1);
    }

    // What shines without a picture of its surroundings mirrors this. Unity's own is a clear blue sky, which
    // turned guns and roofs blue on the levels without pictures.
    void ShowSky(bool night)
    {
        var sky=night?nightSky??=Paint(true):daySky??=Paint(false);
        if(RenderSettings.customReflectionTexture==sky) return;
        RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture=sky;
    }
    // The same colours as OplooSunset.hlsl over dark ground.
    static Cubemap Paint(bool night)
    {
        const int Size=32;
        var map=new Cubemap(Size,TextureFormat.RGBAHalf,true){name=night?"Night sky":"Day sky"};
        var sun=new Vector2(.611f,-.729f).normalized;
        for(int face=0;face<6;face++)
        {
            var colours=new Color[Size*Size];
            for(int y=0;y<Size;y++)
            for(int x=0;x<Size;x++)
            {
                float u=(x+.5f)/Size*2-1,v=(y+.5f)/Size*2-1;
                var ray=(face switch
                {
                    0=>new Vector3(1,-v,-u),1=>new Vector3(-1,-v,u),2=>new Vector3(u,1,v),
                    3=>new Vector3(u,-1,-v),4=>new Vector3(u,-v,1),_=>new Vector3(-u,-v,-1)
                }).normalized;
                float h=Mathf.Clamp01(ray.y);
                var flat=new Vector2(ray.x,ray.z);
                float side=Mathf.Clamp01(.5f+.5f*Vector2.Dot(flat,sun)/Mathf.Max(.05f,flat.magnitude));
                float Step(float a,float b,float at)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,at));
                Color sky,ground;
                if(night)
                {
                    sky=Color.Lerp(new(.055f,.050f,.043f),new(.012f,.012f,.014f),Step(.05f,.7f,h));
                    sky+=new Color(.20f,.043f,.004f)*Mathf.Exp(-h*8.5f);
                    ground=new(.014f,.012f,.011f);
                }
                else
                {
                    sky=Color.Lerp(Color.Lerp(new(.27f,.030f,.030f),new(.80f,.125f,.035f),side),
                        Color.Lerp(new(.085f,.010f,.012f),new(.25f,.018f,.014f),side),Step(.10f,.45f,h));
                    sky=Color.Lerp(sky,new(.020f,.009f,.010f),Step(.36f,.92f,h));
                    ground=new(.075f,.045f,.032f);
                }
                var c=Color.Lerp(ground,sky,Step(-.06f,.08f,ray.y));
                c.a=1;
                colours[y*Size+x]=c;
            }
            map.SetPixels(colours,(CubemapFace)face);
        }
        map.Apply(true,true);
        return map;
    }

    // Takes one new picture at most in each frame.
    internal void Tick(float dusk,bool shortMap)
    {
        ShowSky(dusk>.5f);
        bool on=GraphicsLevel.Current.Reflections && !GraphicsLevel.Without("probes");
        if(probes[0].enabled!=on)
        {
            foreach(var probe in probes) probe.enabled=on;
            System.Array.Fill(seen,-1);
        }
        if(!on) return;
        var place=shortMap?NightWatch.ChurchOrigin:surveyNave;
        if(church.localPosition!=place)
        {
            church.localPosition=place;
            System.Array.Fill(seen,-1);
        }
        for(int i=0;i<probes.Length;i++)
        {
            // Halfway the fade as well as at its end.
            bool settled=dusk==0 || dusk==1;
            if(seen[i]>=0 && (settled?seen[i]==dusk:Mathf.Abs(seen[i]-dusk)<Step)) continue;
            seen[i]=dusk;
            probes[i].RenderProbe();
            break;
        }
    }
}
