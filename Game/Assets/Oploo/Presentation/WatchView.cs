using UnityEngine;
using System.Collections.Generic;

// Shared materials and a reusable cast. No navigation or health rules here.
public sealed partial class WatchView
{
    readonly Transform root;
    readonly Material boots,trim;
    readonly Hollow.Wardrobe wardrobe;
    readonly Transform actor;
    readonly List<Hollow> cast=new();
    readonly List<Sparrow> sparrows=new();
    readonly List<Pig> pigs=new();
    readonly Transform blaster,slash;
    readonly GameObject flash;
    int shots;
    readonly AudioSource sound;
    readonly AudioClip zap;
    AudioClip click;                     // SupplyView's purchase confirm (kept as before)
    AudioSource[] nearby;
    int channel;

    void PlayNearby(AudioClip clip,Vector3 position,float volume,float pitch)
    {
        // Near emitters use the filtered voices (0..FilteredVoices-1) first, far ones the
        // unfiltered rest; each range falls back to the other when every voice is busy.
        bool near=Vector3.Distance(actor.position+Vector3.up*1.52f,position)<FilteredRange;
        int first=near?0:FilteredVoices;
        int count=near?FilteredVoices:nearby.Length-FilteredVoices;
        if(PlayNearbyRange(first,count,clip,position,volume,pitch)) return;
        PlayNearbyRange(near?FilteredVoices:0,near?nearby.Length-FilteredVoices:FilteredVoices,clip,position,volume,pitch);
    }

    bool PlayNearbyRange(int first,int count,AudioClip clip,Vector3 position,float volume,float pitch)
    {
        for(int i=0;i<count;i++)
        {
            channel=first+(channel+1)%count;
            var emitter=nearby[channel];
            if(emitter.isPlaying) continue;
            emitter.transform.position=position;
            emitter.pitch=pitch;
            MixEmitter(channel,position);
            emitter.PlayOneShot(clip,volume);
            return true;
        }
        return false;
    }
    int cleared;
    float lastReload,voiceTimer;
    Vector3 lastPosition;
    float movement,phase;
    float previousHurt;
    int knocks=-1;
    readonly PorchDoor porch;

    static Transform Shape(Transform parent,string name,Vector3 position,Vector3 size,Material mat,PrimitiveType type=PrimitiveType.Cube)
    {
        var item=GameObject.CreatePrimitive(type);
        item.name=name;
        var collider=item.GetComponent<Collider>();
        collider.enabled=false;
        Object.Destroy(collider);
        item.transform.SetParent(parent,false);
        item.transform.localPosition=position;
        item.transform.localScale=size;
        item.GetComponent<Renderer>().sharedMaterial=mat;
        return item.transform;
    }

    static AudioClip Tone(string name,float frequency,float length,float grit=0)
    {
        int n=(int)(44100*length);
        var data=new float[n];
        var rng=new System.Random(n);
        float rumble=0;
        for(int i=0;i<n;i++)
        {
            float t=i/44100f, phase=t*frequency*2*Mathf.PI;
            float noise=(float)rng.NextDouble()*2-1;
            rumble=Mathf.Lerp(rumble,noise,.08f);
            phase*=1-.24f*t/length;
            float body=.4f*Mathf.Sin(phase)+.2f*Mathf.Sin(phase*2.02f)+.12f*Mathf.Sin(phase*2.73f);
            float attack=Mathf.Min(1,t*(length>.5f?10:500));
            data[i]=attack*Mathf.Exp(-5*t/length)*Mathf.Clamp(body+grit*(rumble*2+noise*Mathf.Exp(-90*t)),-1,1);
        }
        var clip=AudioClip.Create(name,n,1,44100,false);
        clip.SetData(data,0);
        return clip;
    }

    internal WatchView(VillageWalk player,Aftermath aftermath)
    {
        // Both have a light grey surface, so the code is the colour that you see. The second one glows.
        // A keyword that is only set at runtime is missing from the build, so it has its own asset.
        var plain=Resources.Load<Material>("Enamel");
        var shining=Resources.Load<Material>("Glow");
        Material Paint(string code,bool lit=false)
        {
            ColorUtility.TryParseHtmlString("#"+code,out var colour);
            var m=new Material(lit?shining:plain){color=lit?colour*.5f:colour};
            if(lit) m.SetColor("_EmissionColor",colour.linear*1.1f);
            return m;
        }
        porch=Object.FindAnyObjectByType<PorchDoor>();
        actor=player.transform;
        boots=Paint("252633");

        trim=Paint("E5A94A");
        wardrobe=new Hollow.Wardrobe(Paint("80D9FF",true));
        var warning=Paint("D9581C");
        var amber=Paint("FFA43C",true);
        root=new GameObject("Night watch").transform;
        sound=root.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake=false;
        sound.spatialBlend=0;
        zap=Tone("Starter",134,.26f,.94f);   // GearView.voices[0]; all other clips come from SoundBank
        click=Tone("Latch",1230,.067f,.66f); // SupplyView purchase confirm
        InitAudio(player);
        var rig=player.transform;
        Shape(rig,"Satchel",new(0,1.16f,-.226f),new(.39f,.46f,.15f),boots);
        Shape(rig,"Pocket",new(0,1.08f,-.319f),new(.31f,.2f,.078f),trim);
        Shape(rig,"Reflector",new(0,1.30f,-.306f),new(.31f,.045f,.021f),amber);
        for(int i=0;i<2;i++)
        {
            Shape(player.limbs[i],"Shoe",new(0,-.755f,.05f),new(.215f,.16f,.34f),boots);
            Shape(player.limbs[i+2],"Glove",new(0,-.54f,0),new(.168f,.187f,.18f),boots);
        }
        BuildMill(Paint("403C36"),Paint("D0B06C"),Paint("62FFE3",true),amber,warning);
        BuildMeadow(Paint("403C36"),amber,warning);
        Cordons(Paint("3A3F45"),Paint("FF6620",true),warning,Paint("928465"),Paint("345566"));
        BuildChurch(Paint("342C29"),Paint("AD8550"),amber,Paint("74FFE4",true));
        BuildSites(Paint("6C4126"),Paint("A52F21"),Paint("D9D3C2"),amber);
        BuildRewards(Paint("19242A"),Paint("CBFFE1",true),Paint("CDA866"),new[]{Paint("EF5621"),Paint("D19D41"),Paint("20806B"),
            Paint("FFFFB4"),Paint("FFFFFF")});
        blaster=new GameObject("Starter").transform;
        viewFrame=Group(player.view.transform,"View model",Vector3.zero);
        blaster.SetParent(viewFrame,false);
        blaster.localScale=Vector3.one*.36f;
        slash=new GameObject("Melee").transform;
        slash.SetParent(viewFrame,false);
        slash.gameObject.SetActive(false);
        GunMesh.charge=new[]{Paint("3DFF1F",true),Paint("386BFF",true),Paint("8FE3FF",true),Paint("FF7A1F",true)};
        BuildGear(Paint("22242B"),Paint("855133"),Paint("CDA866"),new[]{amber,Paint("44D9FF",true),Paint("FF5620",true),Paint("FFE070",true),Paint("C181FF",true)});
        flash=new GameObject("Spark");
        flash.transform.SetParent(blaster,false);
        flash.transform.localPosition=new Vector3(0,.03f,.30f);
        lens=player.view;
        BuildViewmodel();
        BuildDrink(Paint("18433D"),Paint("FFE5AF"),Paint("102624"));
        BuildViewModel();
        BuildDefences(Paint("345566"),aftermath);
        BuildBus();
        BuildFlames();
        BuildGiant();
        BuildVillageLook(player.compactVillage);
        DrapeAll();
        Hide();
    }


    Hollow portrait;
    readonly NightWatch.Walker visitor=new(){slot=1};
    public void Title(Transform camera)
    {
        if(portrait==null)
        {
            portrait=new Hollow(actor.parent,wardrobe);
            var glow=new GameObject("Ember light").AddComponent<Light>();
            glow.transform.SetParent(portrait.body,false);
            glow.transform.localPosition=new(.43f,1.76f,.63f);
            glow.color=new Color(1,.51f,.28f);
            glow.range=1.6f;
            glow.intensity=.31f;
            glow.shadows=LightShadows.None;
        }
        visitor.heading=(-camera.forward-camera.right*.43f);
        visitor.heading.y=0;
        visitor.age=1+Time.unscaledTime*.09f;
        visitor.position=camera.position+camera.forward*.89f+camera.right*.5f;
        visitor.position.y=.03f;
        portrait.Pose(visitor,1,5);
    }

    public void Hide()
    {
        if(portrait!=null) portrait.body.gameObject.SetActive(false);
        porch.SetAccess(false,false);
        ShowClosures(NightWatch.Battleground.Auto);
        root.gameObject.SetActive(false);
        blaster.gameObject.SetActive(false);
        slash.gameObject.SetActive(false);
        DropNade();
        drinkOwner=null;
        StopDrink();
        shots=cleared=0;
        previousHurt=lastReload=voiceTimer=movement=phase=0;
        AudioReset();
        ResetViewModel();
        lastPosition=actor.position;
        foreach(var f in cast) f.Restore();
        ClearBodies();
        foreach(var h in sparrows) h.Deactivate();
        foreach(var p in pigs) p.Deactivate();
        // Outside a match he sits on his bench.
        foreach(var part in statue) part.SetActive(true);
        Tremor=0;
        knocks=-1;
    }

    // Whether players fight each other in the match on screen.
    internal bool Contest {get;private set;}
    // A beast keeps its own body while others fall, because the body remembers how it was turning.
    static T BodyOf<T>(List<T> pool,NightWatch.Walker e,int place,System.Func<int,T> make) where T:class,IBeast
    {
        int pick=-1;
        for(int i=place;i<pool.Count;i++)
        {
            if(pool[i].Owner==e){pick=i;break;}
            if(pick<0 && pool[i].Owner==null) pick=i;
        }
        if(pick<0)
        {
            pick=pool.Count;
            pool.Add(make(pick));
        }
        (pool[place],pool[pick])=(pool[pick],pool[place]);
        return pool[place];
    }
    Sparrow SparrowOf(NightWatch.Walker e,int place)=>BodyOf(sparrows,e,place,newSparrow??=i=>new Sparrow(root,i));
    Pig PigOf(NightWatch.Walker e,int place)=>BodyOf(pigs,e,place,newPig??=i=>new Pig(root,i));
    System.Func<int,Sparrow> newSparrow;
    System.Func<int,Pig> newPig;

    internal void ChangeEyes(int count)
    {
        poseShots=count;
        pendingCase=-1;
        flashTimer=0;
        poseGear=-1;
    }

    public void Draw(NightWatch state,float aim=0,NightWatch spectated=null)
    {
        Contest=state.Versus;
        DrawDrops(state,spectated!=null);
        bool fired=DrawHooks(state);
        root.gameObject.SetActive(true);
        for(int i=0;i<signals.Count;i++)
        {
            var lamp=signals[i];
            lamp.enabled=(lamp.transform.position-actor.position).sqrMagnitude<225;
            if(lamp.enabled) lamp.intensity=Mathf.Sin(Time.time*5+i)>.54f?6:.35f;
        }
        DrawSites(state,spectated??state);
        DrawDefences(state);
        DrawThrowables(state,Time.deltaTime);
        DrawBus(state);
        DrawMeadow(state);
        DrawGiant(state);
        DrawRewards(state);
        // Thrown back by a pig.
        if(state.KnockCount!=knocks)
        {
            if(knocks>=0)
            {
                Tremor=Mathf.Max(Tremor,.85f);
                if(bank!=null) sound.PlayOneShot(bank.Pick("pig_ram"),.9f);
            }
            knocks=state.KnockCount;
        }
        TakeBodies(state);
        NightWatch.Walker closest=null;
        float closestSq=121;
        int used=0,sparrowUsed=0,sparrowLights=0,pigUsed=0;
        for(int i=0;i<state.Enemies.Count;i++)
        {
            var e=state.Enemies[i];
            float sq=(actor.position-e.PoseOrigin).sqrMagnitude;
            if(e.sparrow)
            {
                // At most three sparrows carry an ember light, and only inside 30 m, so a big
                // co-op flock never floods URP's additional-light list.
                bool lit=e.hp>0 && sparrowLights<3 && sq<900f;
                if(lit) sparrowLights++;
                var bird=SparrowOf(e,sparrowUsed++);
                bird.Pose(e,Mathf.Sqrt(sq),lit);
                if(bird.Beats && sq<484) AudioWing(e,Mathf.Sqrt(sq));
                continue;
            }
            if(e.pig)
            {
                var pig=PigOf(e,pigUsed++);
                pig.Pose(e,Mathf.Sqrt(sq));
                if(pig.Beats && sq<400) AudioHoof(e,Mathf.Sqrt(sq));
                continue;
            }
            ActorOf(e,used);
            bool walked=cast[used].Slot==e.slot && !cast[used].Lacks(HollowMesh.Calf) && !cast[used].Lacks(HollowMesh.Calf+HollowMesh.Side);
            cast[used].Pose(e,state.Round,Mathf.Sqrt(sq));
            if(walked && e.crawler) LoseLegs(cast[used],e);
            if(sq<closestSq && e.age>.65f){closestSq=sq;closest=e;}
            if(cast[used].Stepped && sq<144)   // audio: zombie steps audible within ~12 m
            {
                AudioFootstep(e.position,e.slot,e.runner);
                if(e.farmer) Near("clog_step",e.position,.55f*VoiceGain(Mathf.Sqrt(sq)),Random.Range(.93f,1.07f));
            }
            used++;
        }
        for(int i=0;i<state.Fallen.Count;i++)
        {
            var fallen=state.Fallen[i];
            if(fallen.sparrow)
            {
                SparrowOf(fallen,sparrowUsed++).Pose(fallen,Vector3.Distance(actor.position,fallen.position),false);
                continue;
            }
            if(fallen.pig)
            {
                PigOf(fallen,pigUsed++).Pose(fallen,Vector3.Distance(actor.position,fallen.position));
                continue;
            }
        }
        for(int i=used;i<cast.Count;i++) cast[i].Restore();
        DrawBodies(state,Time.deltaTime);
        for(int i=sparrowUsed;i<sparrows.Count;i++) sparrows[i].Deactivate();
        for(int i=pigUsed;i<pigs.Count;i++) pigs[i].Deactivate();
        blaster.gameObject.SetActive(!(spectated??state).Scoped(aim));
        CheckDrink(state,spectated!=null);
        DrawAudio(state,closest,Time.deltaTime,fired);
        // Consume events once per draw, even when the audio bank is unavailable.
        shots=state.Shots;
        cleared=state.Cleared;
        lastReload=state.Reload;
        if(spectated!=null){state=spectated;fired=state.Shots>poseShots;fxState=state;}
        float kick=Mathf.Clamp01(state.Cooldown/state.FireDelay);
        float distance=Vector3.Distance(lastPosition,actor.position);
        lastPosition=actor.position;
        phase+=distance*3.4f;
        movement=Mathf.MoveTowards(movement,distance>.001f?1:0,Time.deltaTime*8);
        float bob=movement*(1-aim);
        float lowered=0;
        slash.gameObject.SetActive(state.MeleeTime>0);
        if(state.MeleeTime>0)
        {
            float t=1-state.MeleeTime/state.KnifeDuration;
            PoseKnife(t);
            lowered=.30f*Mathf.Sin(Mathf.PI*Mathf.Pow(t,.65f));
        }
        float away=Stow(state,Time.deltaTime);
        if(away>=1) blaster.gameObject.SetActive(false);
        lowered=Mathf.Max(lowered,.42f*away);
        lowered=Mathf.Max(lowered,.42f*PoseNade(state,state.Scoped(aim),Time.deltaTime));
        if(fired || aim>.05f || state.MeleeTime>0 || state.Down || state.Finished ||
            state.Reload>0 || nade.gameObject.activeSelf || away>0 || spectated!=null) StopDrink();
        if(drinkTime>0)
        {
            drinkTime=Mathf.Max(0,drinkTime-Time.deltaTime);
            lowered=Mathf.Max(lowered,.46f*PoseDrink(1-drinkTime/DrinkDuration));
        }
        PoseViewModel(state,aim,kick,bob,lowered,Time.deltaTime);

        MuzzleWorld=flash.transform.position;
        if(fired) FxShot(MuzzleWorld,state.Ammo<=1 && state.Reserve>0);
        DrawFlames(Time.time);
    }
}
