using UnityEngine;

// Sounds for everything that is not a gun or a walker: rounds, boards, gates, power, perks,
// the weapon box, power-ups, grenades, the knife and going down. Every event is read from a
// change in NightWatch state, so a co-op guest hears it from the synced snapshot as well.
public sealed partial class WatchView
{
    internal NightMusic Music;
    internal AudioClip OverSting=>bank.Pick("mus_over");

    struct Heard
    {
        public NightWatch.Phase phase;
        public int round,points,revives,lures;
        public bool street,mill,weir,church,shortcut,drained,power,packed,cooking,down;
        public NightWatch.Mod mod;
        public NightWatch.Gear gun;
        public NightWatch.Site box;
        public float offer,melee,instant,twice,message;
    }
    Heard heard;
    bool heardReady;
    readonly int[] heardBoards=new int[2],heardWindows=new int[NightWatch.Windows.Length];
    static readonly int PrizeCount=NightWatch.PrizeNames.Length;
    readonly int[] prizeCount=new int[PrizeCount],prizeNow=new int[PrizeCount];
    readonly float[] prizeLife=new float[PrizeCount],prizeLeft=new float[PrizeCount];
    static readonly string[] PrizeSting={"mus_prize_1","mus_prize_2","mus_prize_3","mus_prize_4","mus_prize_5"};
    readonly int[] deadSlot=new int[SlotTable];
    readonly float[] deadFall=new float[SlotTable];
    readonly Vector3[] tossAt=new Vector3[2];
    readonly float[] tossDrop=new float[2];
    readonly bool[] tossed=new bool[2];

    // Looping sources: rain on the listener; fires, generator and the nearest power-up in the world.
    readonly AudioSource[] fireSound=new AudioSource[BurningCars.Length];
    AudioSource rainSound,generatorSound,pumpSound,snackSound,prizeSound;
    float rainGain,generatorGain;
    const float RainLevel=.3f,FireLevel=.42f,GeneratorLevel=.34f,PrizeLevel=.42f;

    AudioSource Loop(Transform parent,string role,float reach)
    {
        var source=new GameObject("Loop "+role).AddComponent<AudioSource>();
        source.transform.SetParent(parent,false);
        source.playOnAwake=false;
        source.clip=bank.Pick(role);
        source.loop=true;
        source.dopplerLevel=0;
        source.priority=190;
        source.volume=0;
        source.spatialBlend=reach>0?1:0;
        source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=1.4f;
        source.maxDistance=Mathf.Max(2,reach);
        return source;
    }

    void ResetEvents()
    {
        heardReady=false;
        for(int i=0;i<SlotTable;i++) deadSlot[i]=-1;
        rainGain=generatorGain=0;
        foreach(var fire in fireSound) if(fire!=null) fire.Stop();
        if(rainSound!=null) rainSound.Stop();
        if(generatorSound!=null) generatorSound.Stop();
        if(pumpSound!=null) pumpSound.Stop();
        if(prizeSound!=null) prizeSound.Stop();
    }

    void Near(string role,Vector3 position,float volume,float pitch=1)=>
        PlayNearby(bank.Pick(role),position,volume,pitch);
    void Flat(string role,float volume)
    {
        var clip=bank.Pick(role);
        if(clip!=null) sound.PlayOneShot(clip,volume);
    }
    // Loud events carry past the 13 m reach of the spatial pool as a dull, fading 2D layer.
    void Carry(AudioClip clip,Vector3 position,float volume,float pitch,float reach)
    {
        float d=Vector3.Distance(actor.position,position);
        if(d<11){PlayNearby(clip,position,volume,pitch);return;}
        float left=1-Mathf.InverseLerp(4,reach,d);
        if(left>0) PlayFlat(clip,volume*.62f*left*left,pitch,Mathf.Lerp(700,5200,left*left),PanTo(position));
    }

    void EventAudio(NightWatch state,bool inside,float dt)
    {
        LoopAudio(state,inside,dt);
        FallenAudio(state);
        EquipmentAudio(state);
        PrizeAudio(state);
        var was=heard;
        bool first=!heardReady;
        heardReady=true;
        heard=new Heard
        {
            phase=state.State,round=state.Round,points=state.Points,revives=state.Revives,lures=state.Lures,
            street=state.StreetOpen,mill=state.MillOpen,church=state.ChurchOpen,shortcut=state.ShortcutOpen,
            weir=state.giant.Open,drained=state.Drained,power=state.Powered,packed=state.Packed,cooking=state.Cooking,
            down=state.Down,mod=state.Fitted,gun=state.Current,box=state.ActiveBox,offer=state.OfferTime,melee=state.MeleeTime,
            instant=state.Instant,twice=state.Double,message=state.MessageLeft
        };
        var now=heard;

        BoardAudio(state,first);

        if(now.phase==NightWatch.Phase.Wave && (first || now.round!=was.round || was.phase!=NightWatch.Phase.Wave))
        {
            Music?.Sting(bank.Pick(state.SparrowRound?"mus_sparrow_start":"mus_round_start"));
            // The flock is heard above the clouds before it arrives.
            if(!state.Versus && now.round>0 && now.round%5==0) PlayFlat(bank.Bell,.46f,.92f,12000);
            if(state.SparrowRound) sound.PlayOneShot(bank.Pick("sparrow_call"),inside?.3f:.44f);
        }
        if(first) return;
        bool company=state.InSquad && !state.Versus;
        if(state.SparrowRound && now.round!=was.round) Speak(OwnVoice,"vo_danger",null,company?.8f:.4f);
        if(company && (now.street && !was.street || now.mill && !was.mill || now.church && !was.church || now.weir && !was.weir)) Speak(OwnVoice,"vo_go",null,.8f);
        if(now.phase==NightWatch.Phase.Break && was.phase==NightWatch.Phase.Wave) Music?.Sting(bank.Pick("mus_round_end"));

        if(now.street && !was.street){Gate(NightWatch.Sites[0]);Gate(NightWatch.Sites[1]);}
        if(now.mill && !was.mill) Gate(NightWatch.Sites[(int)NightWatch.Site.Mill]);
        if(now.weir && !was.weir) Gate(Giant.Gate);
        if(now.shortcut && !was.shortcut) Gate(NightWatch.Sites[(int)NightWatch.Site.Shortcut]);
        else if(now.church && !was.church) Gate(NightWatch.Sites[(int)NightWatch.Site.Church]);
        if(now.drained && !was.drained) Carry(bank.Pick("power_on"),NightWatch.Pump,.6f,.8f,40);
        if(now.power && !was.power) Carry(bank.Pick("power_on"),NightWatch.Sites[(int)NightWatch.Site.Power],.95f,1,90);

        bool upgraded=now.gun==was.gun && (now.packed && !was.packed || now.packed && was.packed && now.mod!=was.mod);
        // The machine makes its own noise (PackView).
        if(upgraded || now.gun!=was.gun) Flat("gun_raise",.5f);
        if(now.points<was.points && !now.down && !was.down) Flat("buy",.42f);

        if(now.offer>0 && was.offer<=0)
        {
            var box=NightWatch.Sites[(int)state.Box];
            Near("box_open",box,.8f);
            Near("mus_box_roll",box,.9f);
        }
        if(now.box!=was.box) Carry(bank.Pick("mus_box_move"),NightWatch.Sites[(int)was.box],.9f,1,30);

        if(now.melee>was.melee) Flat("knife_swing",.5f);
        if(now.message>was.message && Refused(state.Message)) Flat("deny",.5f);
        if(now.down && !was.down) Flat("down",.7f);
        else if(was.down && !now.down && !state.Out) Flat("revive",.6f);
        else if(now.revives<was.revives && state.Health>0){Flat("down",.7f);Flat("revive",.6f);}
    }

    void Gate(Vector3 at)=>Carry(bank.Pick("gate_open"),at,.9f,Random.Range(.95f,1.05f),32);

    static bool Refused(string text)=>!string.IsNullOrEmpty(text) &&
        (text.StartsWith("Need ",System.StringComparison.Ordinal) || text.StartsWith("Pack-a-Punch needs",System.StringComparison.Ordinal) ||
         text.IndexOf("/ short ",System.StringComparison.Ordinal)>=0 || text=="Reserve full" ||
         text=="Weapon box has nothing left" || text=="Nobody can reach the mussenvoer");

    void BoardAudio(NightWatch state,bool first)
    {
        // Carpenter fits every board at once: three hammers are enough.
        int voices=3;
        for(int i=0;i<heardWindows.Length;i++)
        {
            int n=state.fitted[i];
            if(!first && n!=heardWindows[i]) Board(NightWatch.Windows[i].point+Vector3.up*1.2f,n>heardWindows[i],ref voices);
            heardWindows[i]=n;
        }
        for(int i=0;i<heardBoards.Length;i++)
        {
            int n=state.Boards(i);
            // Opening the street clears these boards; the gate sound covers that.
            if(!first && n!=heardBoards[i] && !state.StreetOpen) Board(NightWatch.Sites[i],n>heardBoards[i],ref voices);
            heardBoards[i]=n;
        }
    }

    void Board(Vector3 at,bool fitted,ref int voices)
    {
        if(voices<=0 || (at-actor.position).sqrMagnitude>400) return;
        voices--;
        Carry(bank.Pick(fitted?"board_fit":"board_break"),at,fitted?.62f:.85f,Random.Range(.94f,1.06f),22);
    }

    // Bodies: a last breath when the walker drops, then the weight of it landing.
    void FallenAudio(NightWatch state)
    {
        int voices=2;
        for(int i=0;i<state.Fallen.Count;i++)
        {
            var e=state.Fallen[i];
            int at=e.slot&(SlotTable-1);
            float distance=Vector3.Distance(actor.position,e.position);
            if(deadSlot[at]!=e.slot)
            {
                deadSlot[at]=e.slot;
                deadFall[at]=0;
                // A shattered skull has nothing left to groan with.
                if(e.fall<.3f && distance<16 && voices-->0 && !e.LastHitHead)
                    Near(e.sparrow?"sparrow_hurt":e.pig?"pig_death":"zombie_death",e.position+Vector3.up*.9f,.62f*VoiceGain(distance),
                        e.sparrow?Random.Range(.76f,.88f):e.pig?Random.Range(.94f,1.06f):PitchForSlot(e.slot,false)+.14f);
            }
            // A walker needs a moment to fold; a bird lands when its fall ends.
            bool down=e.sparrow?e.fall>.05f && e.fling==Vector3.zero:e.fall>=(e.pig?.38f:.68f);
            if(down && deadFall[at]==0 && distance<(e.sparrow?16:11))
                Near("body_fall",e.position,(e.sparrow?.6f:.4f)*VoiceGain(distance),Random.Range(.92f,1.08f));
            if(down && deadFall[at]==0 && e.sparrow && distance<60 && fx!=null)
            {
                fx.CorpseBlood(e.position,1);
                fx.DeathDust(e.position,0);
            }
            if(down) deadFall[at]=1;
        }
    }

    bool spilled;
    int bellStrokes;
    float bellNext;
    void EquipmentAudio(NightWatch state)
    {
        Toss(0,state.frag,state.frag.active && !state.Cooking);
        Toss(1,state.lure,state.lure.active);
        // The bag bursts where it comes to rest.
        bool bell=state.LureActive && NightWatch.AtBell(state.DecoyPosition);
        if(bell)
        {
            // Four strokes, heard all over the village.
            if(!spilled){bellStrokes=4;bellNext=0;}
            if(bellStrokes>0 && Time.time>=bellNext){bellStrokes--;bellNext=Time.time+1.9f;PlayFlat(bank.Bell,.62f,1,12000);}
        }
        else bellStrokes=0;
        if(state.LureActive && !spilled && !bell) Near("feed_spill",state.DecoyPosition,.8f,Random.Range(.95f,1.05f));
        spilled=state.LureActive;
        if(!heardReady) return;
        if(state.Cooking && !heard.cooking) Flat("nade_pin",.6f);
        if(heard.cooking && !state.Cooking && state.frag.active && !state.Down) Flat("throw",.6f);
        if(state.Lures<heard.lures && state.lure.active) Flat("throw",.6f);
    }

    // The bounce is read from the path, which is all a guest receives.
    void Toss(int i,NightWatch.Canister item,bool flying)
    {
        if(!flying){tossed[i]=false;return;}
        if(!tossed[i]){tossed[i]=true;tossAt[i]=item.position;tossDrop[i]=0;return;}
        float rise=item.position.y-tossAt[i].y;
        if((item.position-tossAt[i]).sqrMagnitude<1e-6f) return;
        if(rise>.004f && tossDrop[i]<-.012f)
            Near("nade_bounce",item.position,Mathf.Clamp(.3f+tossDrop[i]*-3,.3f,.7f),i==1?.86f:Random.Range(.94f,1.08f));
        tossAt[i]=item.position;
        tossDrop[i]=rise;
    }

    // Tallied per kind instead of per object: a guest's list is rewritten by every snapshot.
    void PrizeAudio(NightWatch state)
    {
        System.Array.Clear(prizeNow,0,PrizeCount);
        NightWatch.Pickup nearest=null;
        float best=200;
        for(int i=0;i<PrizeCount;i++) prizeLeft[i]=0;
        foreach(var item in state.Pickups)
        {
            int kind=(int)item.kind;
            prizeNow[kind]++;
            prizeLeft[kind]=prizeNow[kind]==1?item.life:Mathf.Min(prizeLeft[kind],item.life);
            float sq=(item.point-actor.position).sqrMagnitude;
            if(sq<best){best=sq;nearest=item;}
        }
        for(int kind=0;kind<PrizeCount;kind++)
        {
            if(heardReady && prizeNow[kind]>prizeCount[kind] && nearest!=null && (int)nearest.kind==kind)
                Near("revive",nearest.point+Vector3.up*.5f,.5f,1.25f);
            // Gone with time on the clock means somebody took it.
            if(heardReady && prizeNow[kind]<prizeCount[kind] && prizeLife[kind]>.6f)
            {
                sound.PlayOneShot(PickSpread(bank.ChimeSets,bank.Chime,ref chimeLast,ref chimePrev),.4f);
                Music?.Sting(bank.Pick(PrizeSting[kind]),1.15f);
                if(kind==(int)NightWatch.Prize.Nuke) Flat("nuke",.85f);
            }
            prizeCount[kind]=prizeNow[kind];
            prizeLife[kind]=prizeLeft[kind];
        }
        if(prizeSound==null) return;
        if(nearest==null){if(prizeSound.isPlaying) prizeSound.Stop();return;}
        prizeSound.transform.position=nearest.point+Vector3.up*.6f;
        prizeSound.volume=PrizeLevel*effectsGain;
        if(!prizeSound.isPlaying) prizeSound.Play();
    }

    void LoopAudio(NightWatch state,bool inside,float dt)
    {
        if(rainSound==null)
        {
            rainSound=Loop(root,"rain_loop",0);
            rainSound.gameObject.AddComponent<AudioLowPassFilter>();
            generatorSound=Loop(root,"generator_loop",17);
            generatorSound.transform.position=NightWatch.Sites[(int)NightWatch.Site.Power];
            pumpSound=Loop(root,"generator_loop",12);
            pumpSound.transform.position=NightWatch.Pump;
            pumpSound.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=1850;
            // Kom Thai still has light, because its own small generator runs.
            snackSound=Loop(truckRoot,"generator_loop",13);
            snackSound.transform.localPosition=new(0,.6f,-TruckDepth);
            snackSound.pitch=1.32f;
            prizeSound=Loop(root,"prize_loop",11);
            for(int i=0;i<fireSound.Length;i++) fireSound[i]=Loop(fires[i],"fire_loop",13);
        }
        Run(snackSound,truckRoot.gameObject.activeInHierarchy?.085f*effectsGain:0);
        // Rain falls on the street and the garden (Rainfall.cs) and only shows after dusk.
        var p=actor.position;
        float street=new Vector2(Mathf.Max(0,Mathf.Abs(p.x-1.7f)-4.4f),Mathf.Max(0,Mathf.Abs(p.z+15.5f)-23.5f)).magnitude;
        float garden=new Vector2(Mathf.Max(0,Mathf.Abs(p.x-36.4f)-7),Mathf.Max(0,Mathf.Abs(p.z+20.5f)-6)).magnitude;
        float rain=(1-Mathf.Clamp01(Mathf.Min(street,garden)/14))*Shader.GetGlobalFloat("_OplooDusk")*(inside?.45f:1);
        float nearby=Mathf.Min(Vector3.Distance(p,NightWatch.ChurchOrigin),Mathf.Min(Vector3.Distance(p,Giant.Home),
            Vector3.Distance(p,NightWatch.MillPoint(0,0,0))));
        rain=Mathf.Max(rain,Mathf.Clamp01((30-nearby)/18)*Shader.GetGlobalFloat("_OplooDusk")*(inside?.35f:1));
        rainGain=Mathf.MoveTowards(rainGain,rain*Shader.GetGlobalFloat("_OplooRain"),dt*.6f);
        Run(rainSound,rainGain*RainLevel*windVolume);
        rainSound.GetComponent<AudioLowPassFilter>().cutoffFrequency=ambienceMuffle.cutoffFrequency;
        generatorGain=Mathf.MoveTowards(generatorGain,state.Powered && !Blackout?1:0,dt*.4f);
        Run(generatorSound,generatorGain*GeneratorLevel*effectsGain);
        pumpSound.pitch=.57f+.26f*pumpSpeed+.012f*Mathf.Sin(Time.time*6);
        Run(pumpSound,pumpSpeed*.23f*effectsGain*(inside?.45f:1));
        foreach(var fire in fireSound) Run(fire,fire.gameObject.activeInHierarchy?FireLevel*effectsGain:0);
    }

    static void Run(AudioSource source,float volume)
    {
        source.volume=volume;
        if(volume>0 && !source.isPlaying) source.Play();
        else if(volume<=0 && source.isPlaying) source.Stop();
    }

    // ---- called by the player controller
    internal void DryFire()=>Flat("dry_fire",.6f);
    internal void Landed(float speed)
    {
        float hard=Mathf.InverseLerp(3,9,speed);
        Flat("land",Mathf.Lerp(.2f,.6f,hard));
        Flat("gear_land",Mathf.Lerp(.1f,.32f,hard));
    }
}
