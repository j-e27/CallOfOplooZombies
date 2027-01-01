using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Oploo falls further as the rounds go up. From round five lamps fail and burnt houses catch fire again,
// from round ten roofs cave in and more roots break through, from round fifteen the church tower burns.
// Everything follows from the round, so all players in a room see the same village.
public partial class VillageWalk
{
    // 0 is the village of the first rounds, 3 is as bad as it gets. It moves slowly between whole numbers.
    float fall;
    int fallStage=-1;
    bool dimmed;
    // Pictures and speed tests can ask for a later round: -oplooFall and 0 to 3.
    int? askedStage=AskedStage();
    static int? AskedStage()
    {
        var args=System.Environment.GetCommandLineArgs();
        int at=System.Array.IndexOf(args,"-oplooFall");
        return at>=0 && at+1<args.Length && int.TryParse(args[at+1],out int asked)?Mathf.Clamp(asked,0,3):null;
    }
    internal static int StageOf(int round)=>round>=15?3:round>=10?2:round>=5?1:0;

    void UpdateFall()
    {
        bool playing=mode==Mode.Survive && watch!=null && !watch.Versus;
        if(!playing && fallStage<0) return;
        int want=!playing?0:askedStage??StageOf(watch.Round);
        // A new match, a late arrival or another part of the game: no show, only the result.
        bool live=playing && fallStage>=0 && want>fallStage && matchTime>4;
        // It happens in the dark, when the round has started.
        if(live && watch.State==NightWatch.Phase.Break) want=fallStage;
        if(want!=Mathf.Max(0,fallStage) || fallStage<0)
        {
            fallStage=want;
            watchView.Decay(fallStage,live);
            schoolRoute?.Decline?.Set(fallStage,live);
            if(!live) SetFall(fallStage);
            if(live) watchView.Collapse();
        }
        if(!playing) fallStage=-1;
        if(fall!=want) SetFall(Mathf.MoveTowards(fall,want,(paused?0:Time.deltaTime)/7));
        watchView.DrawDecay(view.transform.position,Time.time,schoolRoute?.Decline);
        if(fall<=0 && !dimmed) return;
        dimmed=fall>0;
        foreach(var lamp in lamps) lamp.intensity=2.9f*aftermath.Dusk*WatchView.LampLife(lamp.transform.position,fall,Time.time);
        schoolRoute?.Dim(aftermath.Dusk,fall,Time.time);
    }
    void SetFall(float value)
    {
        fall=value;
        Shader.SetGlobalFloat("_OplooFall",fall);
        if(baseFogEnd>0) ApplySparrowAtmosphere();
    }
    // The benchmark walks without playing. With -oplooFall it goes through the night of that round.
    System.Collections.IEnumerator LateBenchmark()
    {
        yield return null;
        SetLight(true);
        watchView.Decay(askedStage.Value,false);
        schoolRoute?.Decline?.Set(askedStage.Value,false);
        SetFall(askedStage.Value);
        Debug.Log($"OPLOO benchmark at night, fall={fall}");
        while(true)
        {
            DrawDecayAt(view.transform.position);
            yield return null;
        }
    }
    internal void DrawDecayAt(Vector3 eye)=>watchView.DrawDecay(eye,Time.time,schoolRoute?.Decline);
    internal void AskStage(int asked){askedStage=asked;fallStage=-1;UpdateFall();}
}

public sealed partial class WatchView
{
    // How much light is left in a street lamp. The same lamps die on every machine.
    internal static float LampLife(Vector3 place,float fall,float time)
    {
        if(fall<=0) return 1;
        float number=Mathf.Round(place.x*2)+Mathf.Round(place.z*2)*7.31f;
        float luck=Mathf.Repeat(Mathf.Sin(number*12.9898f+4.1f)*4375.85f,1);
        float dead=fall<1?.3f*fall:fall<2?Mathf.Lerp(.3f,.55f,fall-1):Mathf.Lerp(.55f,.85f,fall-2);
        if(luck<dead) return 0;
        if(luck>dead+.25f) return 1;
        float power=Mathf.PerlinNoise(luck*97,time*6.3f);
        return power<.4f?.06f:power<.52f?.55f:1;
    }

    static Material flameLook;
    Decline decline;
    internal void Decay(int stage,bool live)=>decline?.Set(stage,live);
    internal void DrawDecay(Vector3 eye,float time,Decline district)
    {
        if(decline==null) return;
        // Both parts of the map share the number of real flames.
        decline.Measure(eye);
        district?.Measure(eye);
        decline.Draw(eye,time,district);
        district?.Draw(eye,time,decline);
        if(bank==null || !root.gameObject.activeSelf) return;
        // One sound that sits in the nearest fire.
        if(!burning) burning=Loop(root,"fire_loop",15);
        bool any=decline.Nearest(out var place);
        if(district!=null && district.Nearest(out var other) && (!any || (other-eye).sqrMagnitude<(place-eye).sqrMagnitude)){place=other;any=true;}
        if(any) burning.transform.position=place;
        Run(burning,any?FireLevel*effectsGain:0);
    }
    AudioSource burning;
    // The moment itself: the ground shakes and something heavy comes down in the distance.
    internal void Collapse()
    {
        Tremor=Mathf.Max(Tremor,.7f);
        if(bank==null) return;
        PlayFlat(bank.Pick("explosion"),.42f,.44f,900);
    }

    // What happens to one part of the map: fires, holes and roots that wait for their round.
    internal sealed class Decline
    {
        sealed class Fire
        {
            public Transform node;
            public Light lamp;
            public GameObject flames;
            public Transform glow;
            public float far;
            public int stage;
            public float power,number,away;
            // Seen from everywhere, so it only becomes a card on slow computers.
            public bool landmark;
        }
        const float RiseTime=5,Under=-16;
        readonly List<Fire> fires=new();
        readonly List<(int stage,Transform node,bool rises)> waiting=new();
        int stage;
        float rising=RiseTime;
        int arriving;
        Fire nearest;

        internal Transform Later(int from,Transform parent,string name,bool rises)
        {
            var node=Group(parent,name,Vector3.zero);
            waiting.Add((from,node,rises));
            return node;
        }
        // After everything has been built into the groups.
        internal void Settle()
        {
            foreach(var (_,node,rises) in waiting)
            {
                // Out of reach, but only bullets notice them.
                if(rises) foreach(var leg in node.GetComponentsInChildren<CapsuleCollider>()) Object.Destroy(leg);
                node.gameObject.SetActive(false);
            }
        }

        // Fires in houses that burnt before, spread over the streets.
        internal void Ignite(List<Ruins.Hearth> places,Transform without)
        {
            var free=new List<Ruins.Hearth>();
            foreach(var place in places) if(place.parent!=without) free.Add(place);
            float Order(Ruins.Hearth h)=>Mathf.Repeat(Mathf.Sin(h.p.x*3.17f+h.p.z*1.93f+h.p.y)*437.585f,1);
            free.Sort((a,b)=>Order(a).CompareTo(Order(b)));
            var taken=new List<Vector3>();
            foreach(var (from,roof,most) in new[]{(1,false,6),(1,true,2),(2,true,5),(3,false,5),(3,true,6)})
            {
                int left=most;
                // First one in every stretch of street, so that each step shows from everywhere. Then fill up.
                var here=new List<Vector3>();
                foreach(float room in new[]{38f,24f,0})
                foreach(var place in free)
                {
                    if(left==0) break;
                    if(place.roof!=roof || taken.Exists(p=>(p-place.p).sqrMagnitude<17*17) || here.Exists(p=>(p-place.p).sqrMagnitude<room*room)) continue;
                    taken.Add(place.p);
                    here.Add(place.p);
                    left--;
                    var turn=roof?Quaternion.Euler(0,Order(place)*360,0):Quaternion.LookRotation(place.n);
                    Burn(place.parent,place.p+(roof?Vector3.down*.25f:place.n*.12f),turn,roof?2.4f:.95f,from,roof?3:2);
                }
            }
        }
        internal void Burn(Transform parent,Vector3 p,Quaternion turn,float size,int from,float power,float reach=86)
        {
            var node=Group(parent,"House fire",p);
            node.localRotation=turn;
            node.localScale=Vector3.one*size;
            var look=flameLook;
            if(reach!=86){look=new Material(flameLook);look.SetFloat("_Reach",reach);}
            var volume=Shape(node,"Flame and smoke",new(0,1.85f,0),new(3.2f,4,3.2f),look).gameObject;
            var card=Glow(node);
            foreach(var renderer in node.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }
            var lamp=Group(node,reach>86?"Tower light":"Firelight",new(0,.6f,.3f)).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.shadows=LightShadows.None;
            lamp.color=new Color(1,.43f,.16f);
            lamp.range=reach>86?34:5+3*size;
            card.gameObject.SetActive(false);
            node.gameObject.SetActive(false);
            fires.Add(new Fire{node=node,flames=volume,glow=card,lamp=lamp,stage=from,power=power,number=fires.Count*3.7f,away=reach-6,landmark=reach>86});
        }

        // What is left of a flame on a slow computer: one soft card that turns to the eye.
        const int CardFrames=6;
        static Mesh cardMesh;
        static Material cardLook;
        internal static Transform Glow(Transform node)
        {
            if(!cardMesh)
            {
                cardMesh=new Mesh{name="Fire glow",vertices=new Vector3[]{new(-.5f,-.5f,0),new(.5f,-.5f,0),new(-.5f,.5f,0),new(.5f,.5f,0)},
                    uv=new Vector2[]{new(0,0),new(1,0),new(0,1),new(1,1)},colors=new[]{Color.white,Color.white,Color.white,Color.white},
                    triangles=new[]{0,2,1,1,2,3}};
                const int size=64;
                var soft=new Texture2D(size*CardFrames,size,TextureFormat.RGBA32,false){name="Fire glow",wrapMode=TextureWrapMode.Clamp};
                for(int frame=0;frame<CardFrames;frame++)
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float u=(x+.5f)/size*2-1,v=(y+.5f)/size*2-1;
                    float up=(v+1)*.5f,drift=frame*.9f;
                    // Tongues of fire: ragged and torn upwards, whole and hot at the foot.
                    float tear=Mathf.PerlinNoise(u*2.1f+frame*1.7f,up*2.6f-drift+9)-.5f;
                    float fine=Mathf.PerlinNoise(u*6.3f+31,up*5.5f-drift*2.3f+frame*3.1f)-.5f;
                    float wide=(.78f-.62f*up)*(1+.9f*tear);
                    float body=1-Mathf.Abs(u+tear*up*.7f)/Mathf.Max(.05f,wide);
                    float a=Mathf.Clamp01(body*1.5f+fine*(.5f+1.5f*up)-up*.45f)*Mathf.Clamp01(up*7)*Mathf.Clamp01((1-up)*3)*Mathf.Clamp01((1-Mathf.Abs(u))*5);
                    float heat=Mathf.Clamp01(a*1.3f-up*.55f);
                    soft.SetPixel(frame*size+x,y,new Color(1,.20f+.55f*heat,.03f+.30f*heat*heat,a));
                }
                soft.Apply(false,true);
                cardLook=new Material(Resources.Load<Shader>("OplooSpark")){name="Fire glow"};
                cardLook.SetTexture("_MainTex",soft);
                cardLook.SetColor("_Tint",Color.white);
                cardLook.SetFloat("_Boost",1.5f);
                cardLook.SetFloat("_Frames",CardFrames);
                cardLook.SetFloat("_Frame",0);
            }
            var card=Group(node,"Glow",new(0,.75f,.1f));
            card.localScale=new Vector3(1.6f,2.2f,1);
            card.gameObject.AddComponent<MeshFilter>().sharedMesh=cardMesh;
            card.gameObject.AddComponent<MeshRenderer>().sharedMaterial=cardLook;
            return card;
        }

        internal void Set(int now,bool live)
        {
            arriving=live?now:0;
            rising=live?0:RiseTime;
            stage=now;
            foreach(var (from,node,rises) in waiting)
            {
                node.gameObject.SetActive(from<=stage);
                node.localPosition=live && rises && from==arriving?Vector3.up*Under:Vector3.zero;
            }
        }
        internal bool Nearest(out Vector3 place)
        {
            place=nearest!=null?nearest.node.position:default;
            return nearest!=null;
        }
        internal void Measure(Vector3 eye)
        {
            foreach(var fire in fires) fire.far=(fire.node.position-eye).magnitude;
        }
        int Closer(float far)
        {
            int n=0;
            foreach(var fire in fires) if(fire.stage<=stage && fire.far<far) n++;
            return n;
        }
        internal static void Flicker(float time)
        {
            if(cardLook) cardLook.SetFloat("_Frame",Mathf.Floor(time*11)%CardFrames);
        }
        internal void Draw(Vector3 eye,float time,Decline other)
        {
            if(rising<RiseTime)
            {
                rising=Mathf.Min(RiseTime,rising+Time.deltaTime);
                float t=1-rising/RiseTime;
                foreach(var (from,node,rises) in waiting)
                    if(rises && from==arriving) node.localPosition=Vector3.up*(Under*t*t);
            }
            nearest=null;
            if(stage==0 && fires.TrueForAll(f=>!f.node.gameObject.activeSelf)) return;
            float power=Mathf.Lerp(.5f,1.25f,Shader.GetGlobalFloat("_OplooDusk")),best=float.MaxValue;
            float sight=GraphicsLevel.Current.Plain?.55f:1;
            foreach(var fire in fires)
            {
                float far=fire.far;
                bool on=fire.stage<=stage && far<fire.away*sight;
                if(fire.node.gameObject.activeSelf!=on) fire.node.gameObject.SetActive(on);
                if(!on) continue;
                bool full=Closer(far)+(other?.Closer(far)??0)<GraphicsLevel.Current.Fires || fire.landmark && GraphicsLevel.Current.Fires>=7;
                if(fire.flames.activeSelf!=full){fire.flames.SetActive(full);fire.glow.gameObject.SetActive(!full);}
                if(!full) fire.glow.rotation=Quaternion.LookRotation(new Vector3(fire.glow.position.x-eye.x,0,fire.glow.position.z-eye.z));
                if(fire.power<=0) fire.lamp.enabled=false;
                else fire.lamp.intensity=power*fire.power*(.68f+.63f*Mathf.PerlinNoise(fire.number,time*5.2f));
                if(far<best){best=far;nearest=fire;}
            }
        }
    }

    // Holes in roofs that were still whole, and roots that were still under the ground.
    void LateRuins(Ruins ruins,List<(MeshCollider house,Transform parent,int seed)> whole)
    {
        ruins.late=true;
        var caved=new Dictionary<Transform,Transform>();
        foreach(var (house,parent,seed) in whole)
        {
            if(!caved.TryGetValue(parent,out var group)) caved[parent]=group=decline.Later(2,parent,"Caved roofs",false);
            ruins.OpenRoof(house,group,seed+3,1.75f);
        }
        ruins.Giant(decline.Later(2,lookRoot,"Late root south",true),.8f,.4f,51.3f,new(-15,Dive,-20),new(-11.5f,6,-22),new(-5,11.4f,-27),new(4,12.6f,-33),
            new(12,11.5f,-40),new(18,Rest,-46),new(25,Rest,-50),new(31,Dive,-56));
        ruins.Giant(decline.Later(2,northWindows,"Late root north",true),.75f,.4f,52.7f,new(-12,Dive,139),new(-5,Rest,138),new(3,11,139),new(12,12,133),
            new(20,13.5f,131),new(28,11,129),new(34,Rest,125),new(40,Rest,121),new(47,Dive,117));
        ruins.late=false;
    }
    // The tower burns from the belfry up.
    void BurnTower()
    {
        const float Half=3.72f;
        var turn=Quaternion.LookRotation(NightWatch.Nave);
        for(int i=0;i<4;i++)
        {
            var way=turn*Quaternion.Euler(0,i*90,0);
            decline.Burn(northWindows,NightWatch.SurveyChurch+Vector3.up*24.4f+way*Vector3.forward*(Half+.1f),way,2.3f,3,i==0?26:0,130);
        }
        decline.Burn(northWindows,NightWatch.SurveyChurch+Vector3.up*29.6f+turn*new Vector3(1.6f,0,.8f),turn,2.8f,3,0,130);
        decline.Burn(northWindows,NightWatch.SurveyChurch+Vector3.up*29.6f+turn*new Vector3(-1.4f,0,-1.2f),turn*Quaternion.Euler(0,70,0),2.6f,3,0,130);
    }

    internal sealed partial class Ruins
    {
        internal readonly struct Hearth
        {
            public readonly Transform parent;
            public readonly Vector3 p,n;
            public readonly bool roof;
            public Hearth(Transform parent,Vector3 p,Vector3 n,bool roof){this.parent=parent;this.p=p;this.n=n;this.roof=roof;}
        }
        // Where it has burnt, or where the wind comes in through the roof.
        internal readonly List<Hearth> hearths=new();
        readonly List<(Vector3 p,float reach)> opened=new();
        internal bool late;
        bool Whole(Vector3 p,Vector2 half)
        {
            if(late) foreach(var (q,reach) in opened) if((p-q).magnitude<reach+half.magnitude*1.2f) return false;
            return true;
        }
    }

    internal sealed partial class SchoolRoute
    {
        internal Decline Decline;
        internal void Dim(float dusk,float fall,float time)
        {
            foreach(var (lamp,daytime) in lights)
                lamp.intensity=Mathf.Lerp(daytime,4.2f,dusk)*LampLife(lamp.transform.position,fall,time);
            // The tubes and bulbs share one material, so they fade together.
            float left=fall<1?Mathf.Lerp(1,.7f,fall):fall<2?Mathf.Lerp(.7f,.45f,fall-1):Mathf.Lerp(.45f,.15f,fall-2);
            warm.SetFloat("_Glow",.12f+2.6f*dusk*left);
            white.SetFloat("_Glow",(.65f+1.33f*dusk)*left);
        }
    }
}
