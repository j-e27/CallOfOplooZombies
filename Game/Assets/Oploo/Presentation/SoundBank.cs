using UnityEngine;

// WS-8 T8.1: code-synthesised sound bank. Every clip is generated once, offline, at
// 44.1 kHz mono in the constructor — no recorded samples, no audio assets on disk.
// The synthesis is deterministic (fixed seeds) and the whole bank is built in a few
// tens of milliseconds (logged as "OPLOO audio ms=...").
//
// Recipes (reworked after playtest: old sine "thump" made shots read as drums, the
// saw/formant zombie buzzed like a bee and the footsteps were long swishes):
//  - gunshot = high-passed noise crack (sub-ms attack, 3-15 ms decay) + sweeping
//    band-pass noise body + resonant low-pass noise "whump" (no sine oscillator) +
//    diffuse band-passed noise tail, all driven into a soft-clip for punch; per class
//    brightness, length, low end and tail.
//  - zombie voice = Rosenberg glottal pulse train at 58-122 Hz with drift, jitter,
//    shimmer and creaky cycle drop-outs, three formant resonators moving slowly
//    through a vowel, chest resonance and breath noise that takes over at the edges.
//  - footsteps = damped resonances excited by noise (low thud 100-260 Hz + mid pat),
//    woody knock / hard tick / short grain bursts for grass and gravel; 0.13-0.16 s.
//  - reload foley (mag out, mag in, bolt rack), bullet impacts, meat hit and headshot
//    crack, heartbeat, pickup chime, 6 s wind loop, distant crow / dog / church bell.
//
// Inner loops are written for startup cost: one xorshift noise generator, a 4096-entry
// sine table instead of Mathf.Sin, filter coefficients updated per 32-64 sample block,
// envelopes decay by a multiply per sample, and saturation is a rational soft-clip.
public sealed class SoundBank
{
    public const int Rate=44100;

    // Gun classes. The catalogue order is frozen (Gear.cs): op12, spark, cinder,
    // vespers, eclipse, k12, wolf, duin, brak, peel, donder, reiger, msmc, straal, wiek,
    // vijf, trom, galm, valk, eik, storm, hamer, kanon.
    public enum GunClass { Pistol, Smg, Shotgun, Rifle, Lmg, Heavy, Sniper }
    public enum Surface { Wood, Paving, Grass, Gravel, Stone, Mud }
    public const int SurfaceCount=6;

    static readonly GunClass[] Roster =
    {
        GunClass.Pistol, GunClass.Smg, GunClass.Shotgun, GunClass.Rifle,
        GunClass.Lmg, GunClass.Pistol, GunClass.Heavy, GunClass.Smg,
        GunClass.Rifle, GunClass.Rifle, GunClass.Shotgun, GunClass.Sniper, GunClass.Smg,
        GunClass.Heavy, GunClass.Heavy, GunClass.Pistol, GunClass.Smg,
        GunClass.Rifle, GunClass.Rifle, GunClass.Rifle, GunClass.Shotgun, GunClass.Lmg, GunClass.Sniper,
        GunClass.Smg, GunClass.Smg, GunClass.Shotgun, GunClass.Rifle, GunClass.Rifle, GunClass.Rifle, GunClass.Lmg, GunClass.Sniper,
        GunClass.Pistol, GunClass.Pistol, GunClass.Smg, GunClass.Smg, GunClass.Rifle, GunClass.Rifle,
        GunClass.Heavy, GunClass.Rifle
    };

    static readonly string[] GunRoles={"gun_op12","gun_spark","gun_cinder","gun_vespers","gun_eclipse","gun_k12","gun_wolf",
        "gun_duin","gun_brak","gun_peel","gun_donder","gun_reiger","gun_msmc","gun_straal","gun_wiek",
        "gun_vijf","gun_trom","gun_galm","gun_valk","gun_eik","gun_storm","gun_hamer","gun_kanon",
        "gun_kort","gun_zwerm","gun_dubbel","gun_oud","gun_schar","gun_haan","gun_zaag","gun_sperwer",
        "gun_haak","gun_zak","gun_pijp","gun_prik","gun_licht","gun_boer","gun_cinder","knife_swing"};
    static readonly string[] EventRoles={"gun_packed","explosion","nuke","nade_pin","throw","nade_bounce","knife_swing","knife_hit",
        "body_fall","land","gun_raise","dry_fire","reload_shell","board_break","board_fit","gate_open","impact_wood","impact_dirt","glass_break",
        "power_on","electric","generator_loop","rain_loop","fire_loop","prize_loop","step_water","buy","deny","drink","box_open",
        "pack","down","revive","giant_growl","sparrow_strike","sparrow_hurt","sparrow_call","sparrow_spawn",
        "sparrow_chirp","sparrow_dive","sparrow_wing","feed_spill","feed_peck","feed_chew","zombie_death","zombie_sprint",
        "pig_grunt","pig_scrape","pig_charge","pig_hurt","pig_death","pig_hoof","pig_ram","pig_call","clog_step","fork_thrust",
        "flash_bang","flash_ring","smoke_pop","ray_blast","ray_charge","wind_charge","fair_organ","siren_close","gnome_break","amb_siren"};
    // Made by tools/make_soundscape.py. The game stays quiet where one is missing.
    internal static readonly string[] SceneRoles={"action_light","action_mid","action_heavy","far_light","far_mid","far_heavy",
        "tail_field_light","tail_field_mid","tail_field_heavy","tail_street_light","tail_street_mid","tail_street_heavy",
        "tail_room_light","tail_room_mid","tail_room_heavy","tail_hall_light","tail_hall_mid","tail_hall_heavy",
        "tail_church_light","tail_church_mid","tail_church_heavy",
        "vo_reload","vo_medic","vo_grenade","vo_cover","vo_danger","vo_go","vof_reload","vof_medic","vof_grenade","vof_cover","vof_danger","vof_go","breath_loop","horde_loop","wood_creak","gear_move","gear_land",
        "case_brass","case_shell","amb_cow","amb_owl","amb_rooster","amb_sheep","amb_clock","amb_scream",
        "mill_loop","wheel_loop","stream_loop","gate_loop","night_loop"};
    static readonly string[] MusicStings={"mus_over","mus_round_start","mus_round_end","mus_sparrow_start","mus_perk","mus_box_roll",
        "mus_box_move","mus_prize_1","mus_prize_2","mus_prize_3","mus_prize_4","mus_prize_5"};

    public static bool IsSniper(int gun)=>gun>=0 && gun<Roster.Length && Roster[gun]==GunClass.Sniper;
    public readonly AudioClip[] Guns=new AudioClip[Roster.Length];
    public readonly AudioClip[] Voices=new AudioClip[4];
    public readonly AudioClip[] Steps=new AudioClip[SurfaceCount];
    public AudioClip MagOut,MagIn,Bolt,ImpactStone,ImpactSoft,HitFlesh,Headshot,Heartbeat,Chime;
    public AudioClip Wind,Crow,Dog,Bell;
    // CC0 recorded samples (Resources/Audio, see Audio/CREDITS.md + manifest.json).
    // Each *Sets array holds the recording variants for a role; the single clips above
    // are the first variant (or the synth clip when no recording exists).
    public AudioClip[][] GunSets=new AudioClip[Roster.Length][];
    public AudioClip[] VoiceSets,HurtSets,ZombieHurtSets,AttackSets,ChimeSets,CrowSets,DogSets,BellSets,WhizSets;
    public AudioClip[][] StepSets=new AudioClip[SurfaceCount][];
    // Every role by name, for one-line events: Pick("board_break") returns a take that is
    // not the one played last. Roles are loaded on first use of the bank, never mid-game.
    sealed class Takes{public AudioClip[] clips;public int last=-1;}
    readonly System.Collections.Generic.Dictionary<string,Takes> roles=new();
    public bool Has(string role)=>roles.ContainsKey(role);
    public AudioClip Pick(string role)
    {
        if(!roles.TryGetValue(role,out var takes)) return null;
        int n=takes.clips.Length;
        int i=n==1?0:Random.Range(0,n-1);
        if(n>1 && i>=takes.last && takes.last>=0) i++;
        takes.last=i;
        return takes.clips[i];
    }
    // Per-weapon shot trim (multiplier on WatchView.Audio.GunLevel) and pitch, indexed like
    // the frozen catalogue/Roster table: pistols crisp, shotguns/sniper heavy.
    public static readonly float[] GunGain={1.00f,.86f,1.32f,1.12f,1.14f,1.04f,1.28f,.88f,1.16f,1.08f,1.38f,1.44f,.91f,1.05f,1.35f,1.02f,.95f,1.12f,1.24f,1.22f,1.34f,1.16f,1.42f,.92f,.84f,1.40f,1.10f,1.22f,1.06f,1.08f,1.36f,1.00f,.90f,.88f,.80f,1.08f,1.32f,1.45f,.68f};
    public static readonly float[] GunPitch={.98f,1.04f,.94f,1.00f,.97f,1.03f,.95f,1.05f,1.01f,.99f,.92f,.90f,1.08f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,1.00f,.72f,1.25f};
    public int SynthClipCount;
    public int SampleCount;
    public readonly double SynthMs;
    public static int ClipCount=>Roster.Length+4+SurfaceCount+9+4;

    // Class assigned to catalogue index i (the table above follows the frozen order;
    // InitAudio logs how many catalogue entries still agree with it).
    public static GunClass RosterClass(int index)=>Roster[Mathf.Clamp(index,0,Roster.Length-1)];

    public SoundBank()
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        // Load the CC0 recordings first; only roles with no recording are synthesised, so a
        // complete sample bank costs no synth time at startup (lazy fallback).
        LoadRecorded();
        BuildFallbacks();
        clock.Stop();
        SynthMs=clock.Elapsed.TotalMilliseconds;
        Debug.Log($"OPLOO audio ms={SynthMs:0.0} clips={ClipCount} rate={Rate} samples={SampleCount} synthClips={SynthClipCount}");
    }

    // Lazy fallback: synthesise only the roles the recordings did not cover (normally none;
    // when Resources/Audio is missing this builds the full synth bank as before).
    void BuildFallbacks()
    {
        for(int i=0;i<Guns.Length;i++)
        {
            if(Guns[i]==null) Guns[i]=Make("Shot "+i,GunSound(new System.Random(8100+i*37),Tone(Roster[i],i)));
            if(GunSets[i]==null || GunSets[i].Length==0) GunSets[i]=new[]{Guns[i]};
        }
        bool voicesMissing=false;
        for(int i=0;i<Voices.Length;i++) if(Voices[i]==null) voicesMissing=true;
        if(voicesMissing)
            for(int i=0;i<Voices.Length;i++)
                if(Voices[i]==null) Voices[i]=Make("Voice "+i,ZombieVoice(new System.Random(4200+i*53),i));
        if(VoiceSets==null || VoiceSets.Length==0) VoiceSets=Voices;
        if(AttackSets==null || AttackSets.Length==0) AttackSets=Voices;
        if(ZombieHurtSets==null || ZombieHurtSets.Length==0) ZombieHurtSets=AttackSets;
        for(int s=0;s<Steps.Length;s++)
        {
            if(Steps[s]==null) Steps[s]=Make("Step "+s,StepSound(new System.Random(700+s*11),(Surface)s));
            if(StepSets[s]==null || StepSets[s].Length==0) StepSets[s]=new[]{Steps[s]};
        }
        if(MagOut==null) MagOut=Make("Mag out",MagOutClip(new System.Random(31)));
        if(MagIn==null) MagIn=Make("Mag in",MagInClip(new System.Random(47)));
        if(Bolt==null) Bolt=Make("Bolt",BoltClip(new System.Random(59)));
        if(ImpactStone==null) ImpactStone=Make("Impact stone",ImpactStoneClip(new System.Random(71)));
        if(ImpactSoft==null) ImpactSoft=Make("Impact soft",ImpactSoftClip(new System.Random(83)));
        if(HitFlesh==null) HitFlesh=Make("Meat hit",FleshClip(new System.Random(97)));
        if(Headshot==null) Headshot=Make("Head crack",CrackClip(new System.Random(103)));
        if(Heartbeat==null) Heartbeat=Make("Heartbeat",HeartClip(new System.Random(113)));
        if(HurtSets==null || HurtSets.Length==0) HurtSets=new[]{Heartbeat};
        if(Chime==null) Chime=Make("Pickup chime",ChimeClip(new System.Random(127)));
        if(ChimeSets==null || ChimeSets.Length==0) ChimeSets=new[]{Chime};
        if(Wind==null) Wind=Make("Wind bed",WindClip(new System.Random(139)));
        if(Crow==null) Crow=Make("Crow",CrowClip(new System.Random(151)));
        if(CrowSets==null || CrowSets.Length==0) CrowSets=new[]{Crow};
        if(Dog==null) Dog=Make("Dog",DogClip(new System.Random(163)));
        if(DogSets==null || DogSets.Length==0) DogSets=new[]{Dog};
        if(Bell==null) Bell=Make("Church bell",BellClip(new System.Random(179)));
        if(BellSets==null || BellSets.Length==0) BellSets=new[]{Bell};
        if(WhizSets==null) WhizSets=new AudioClip[0];
    }

    // ------------------------------------------------------------------ recorded CC0 samples
    // Real recordings are preferred wherever one exists; any role left null here is filled
    // by BuildFallbacks() with a synth clip.
    void LoadRecorded()
    {
        var manifest=Resources.Load<TextAsset>("Audio/manifest");
        if(manifest==null) return;
        string text=manifest.text;

        AudioClip[] Role(string role)
        {
            var names=new System.Collections.Generic.List<string>();
            int key=text.IndexOf("\""+role+"\"",System.StringComparison.Ordinal);
            if(key<0) return null;
            int end=text.IndexOf(']',key);
            if(end<0) return null;
            foreach(string file in text.Substring(key,end-key).Split('"'))
                if(file.EndsWith(".wav",System.StringComparison.Ordinal) || file.EndsWith(".ogg",System.StringComparison.Ordinal))
                    names.Add("Audio/"+file.Substring(0,file.Length-4));
            if(names.Count==0) return null;
            if(roles.TryGetValue(role,out var known)) return known.clips;
            var clips=new System.Collections.Generic.List<AudioClip>(names.Count);
            foreach(string path in names)
            {
                var clip=Resources.Load<AudioClip>(path);
                if(clip!=null){clips.Add(clip);SampleCount++;}
            }
            if(clips.Count==0) return null;
            var set=clips.ToArray();
            roles[role]=new Takes{clips=set};
            return set;
        }

        AudioClip First(AudioClip[] set)=>set!=null && set.Length>0?set[0]:null;

        // Guns, indexed like the catalogue: class -> role.
        string[] gunRoles={"gun_pistol","gun_smg","gun_shotgun","gun_rifle","gun_lmg","gun_rifle","gun_sniper"};
        for(int i=0;i<Guns.Length;i++)
        {
            // One voice per weapon (tools/make_sfx.py); the shared class recordings are the fallback.
            var set=Role(GunRoles[i]) ?? Role(gunRoles[(int)Roster[i]]);
            GunSets[i]=set;
            if(set!=null && set.Length>0) Guns[i]=set[0];
        }
        VoiceSets=Role("zombie_voice");
        for(int i=0;i<Voices.Length;i++) if(VoiceSets!=null && VoiceSets.Length>0) Voices[i]=VoiceSets[i%VoiceSets.Length];
        AttackSets=Role("zombie_attack");
        ZombieHurtSets=Role("zombie_hurt");
        HurtSets=Role("hurt_grunt");
        if(First(HurtSets)!=null) Heartbeat=First(HurtSets);
        string[] stepRoles={"step_wood","step_paving","step_grass","step_gravel","step_stone","step_mud"};
        for(int s=0;s<Steps.Length;s++)
        {
            var set=Role(stepRoles[s]);
            StepSets[s]=set;
            if(set!=null && set.Length>0) Steps[s]=set[0];
        }
        AudioClip Single(string role)
        {
            var clips=Role(role);
            return clips!=null && clips.Length>0?clips[0]:null;
        }
        MagOut=Single("reload_magout");
        MagIn=Single("reload_magin");
        Bolt=Single("reload_bolt");
        ImpactStone=Single("impact_stone");
        ImpactSoft=Single("impact_soft");
        HitFlesh=Single("hit_flesh");
        Headshot=Single("headshot");
        ChimeSets=Role("pickup_chime");
        if(First(ChimeSets)!=null) Chime=First(ChimeSets);
        CrowSets=Role("amb_crow");
        if(First(CrowSets)!=null) Crow=First(CrowSets);
        DogSets=Role("amb_dog");
        if(First(DogSets)!=null) Dog=First(DogSets);
        BellSets=Role("amb_bell");
        if(First(BellSets)!=null) Bell=First(BellSets);
        WhizSets=Role("bullet_whiz");
        foreach(string role in EventRoles)
            if(Role(role)==null) Debug.LogWarning("OPLOO audio missing "+role);
        foreach(string role in SceneRoles)
            if(Role(role)==null) Debug.LogWarning("OPLOO audio missing "+role);
        foreach(string role in MusicStings)
        {
            var clip=Resources.Load<AudioClip>("Audio/"+role);
            if(clip!=null) roles[role]=new Takes{clips=new[]{clip}};
            else Debug.LogWarning("OPLOO audio missing "+role);
        }
        var wind=Role("amb_wind");
        if(wind!=null && wind.Length>0) Wind=wind[wind.Length-1]; // longest loop
    }

    // ------------------------------------------------------------------ shared DSP

    // Per-sample multiplier for an exponential decay with time constant `seconds`.
    static float Decay(float seconds)=>Mathf.Exp(-1f/(seconds*Rate));

    // Fast deterministic white noise in [-1,1): xorshift32, no method call per sample.
    static float Rnd(ref uint s)
    {
        s^=s<<13; s^=s>>17; s^=s<<5;
        return (s>>8)*(2f/16777216f)-1f;
    }

    // 4096-entry sine table, indexed by phase in turns (0..1 = one cycle).
    const int SinBits=12, SinSize=1<<SinBits, SinMask=SinSize-1;
    static readonly float[] SinTable=BuildSinTable();
    static float[] BuildSinTable()
    {
        var t=new float[SinSize];
        for(int i=0;i<SinSize;i++) t[i]=Mathf.Sin(2f*Mathf.PI*i/SinSize);
        return t;
    }
    static float SinT(float turns)
    {
        float f=turns*SinSize;
        int i=(int)f;
        int a=i&SinMask;
        return SinTable[a]+(SinTable[(a+1)&SinMask]-SinTable[a])*(f-i);
    }

    // One-pole low-pass; a = 1-exp(-2*pi*fc/fs).
    static float OnePole(ref float state,float x,float a)
    {
        state+=(x-state)*a;
        return state;
    }
    static float OnePoleA(float hz)=>1f-Mathf.Exp(-2f*Mathf.PI*Mathf.Clamp(hz,10f,20000f)/Rate);

    // Band-pass prewarp for the TPT state-variable filter.
    static float G(float hz)=>Mathf.Tan(Mathf.PI*Mathf.Clamp(hz,20f,19000f)/Rate);

    // TPT state-variable filter (Zavalishin): band-pass output, k = 1/Q, g = G(fc).
    // Coefficients are set per block; the per-sample path has no divisions.
    struct Svf
    {
        float ic1,ic2,a1,a2,a3,k;
        public void Set(float g,float q)
        {
            k=q;
            a1=1f/(1f+g*(g+q));
            a2=g*a1;
            a3=g*a2;
            ic1=0f;
            ic2=0f;
        }
        public float Band(float x,out float low,out float high)
        {
            float v3=x-ic2;
            float v1=a1*ic1+a2*v3;
            float v2=ic2+a2*ic1+a3*v3;
            ic1=2f*v1-ic1;
            ic2=2f*v2-ic2;
            low=v2;
            high=x-k*v1-v2;
            return v1;
        }
        public float Band(float x)=>Band(x,out _,out _);
    }



    // Rational tanh: saturates at +-1, no Math.Exp/Tanh in the inner loops.
    static float Clip(float x)
    {
        if(x>3f) return 1f;
        if(x<-3f) return -1f;
        float x2=x*x;
        return x*(27f+x2)/(27f+9f*x2);
    }

    // Peak-normalise to .92, fade the last 2 ms, upload as a 44.1 kHz mono clip.
    AudioClip Make(string name,float[] data)
    {
        SynthClipCount++;
        float peak=0f;
        for(int i=0;i<data.Length;i++)
        {
            if(float.IsNaN(data[i]) || float.IsInfinity(data[i])) data[i]=0f;
            float a=data[i]<0?-data[i]:data[i];
            if(a>peak) peak=a;
        }
        if(peak>1e-4f)
        {
            float gain=.92f/peak;
            for(int i=0;i<data.Length;i++) data[i]*=gain;
        }
        int fade=Mathf.Min(data.Length,88);
        for(int i=0;i<fade;i++) data[data.Length-1-i]*=i/(float)fade;
        var clip=AudioClip.Create(name,data.Length,1,Rate,false);
        if(!clip.SetData(data,0)) Debug.LogWarning("OPLOO audio SetData failed for "+name);
        return clip;
    }

    // ------------------------------------------------------------------ gunshots

    // Everything is noise shaped by envelopes and resonators — no sine oscillators.
    // Crack: high-passed noise, sub-millisecond attack, fast decay (the muzzle snap).
    // Body: band-pass noise whose centre sweeps down over BodySweep (the blast).
    // Low: broad low noise band (~260-400 Hz, Q ~ .9), short decay — the blast body
    // and chest pressure; noise, never a pitched boom.
    // Tail: band-pass noise with a slow build and long decay (street reflections).
    struct GunShape
    {
        public float CrackGain,CrackDecay,CrackHp;
        public float BodyGain,BodyHigh,BodyLow,BodyDecay,BodySweep;
        public float LowGain,LowHz,LowDecay,LowAtk;
        public float TailGain,TailHz,TailDecay,TailAtk;
        public float Length,Drive;
    }

    static GunShape Shape(GunClass kind)=>kind switch
    {
        GunClass.Pistol  => new GunShape{ CrackGain=3.0f,CrackDecay=.0050f,CrackHp=1500f,
            BodyGain=1.4f,BodyHigh=2500f,BodyLow=650f,BodyDecay=.036f,BodySweep=.032f,
            LowGain=2.2f,LowHz=360f,LowDecay=.050f,LowAtk=.004f,
            TailGain=.45f,TailHz=1100f,TailDecay=.14f,TailAtk=.015f,Length=.40f,Drive=2.4f },
        GunClass.Smg     => new GunShape{ CrackGain=2.9f,CrackDecay=.0038f,CrackHp=1800f,
            BodyGain=1.5f,BodyHigh=2900f,BodyLow=800f,BodyDecay=.026f,BodySweep=.026f,
            LowGain=1.8f,LowHz=400f,LowDecay=.034f,LowAtk=.003f,
            TailGain=.35f,TailHz=1300f,TailDecay=.10f,TailAtk=.012f,Length=.30f,Drive=2.2f },
        GunClass.Shotgun => new GunShape{ CrackGain=1.7f,CrackDecay=.015f,CrackHp=700f,
            BodyGain=1.7f,BodyHigh=1500f,BodyLow=400f,BodyDecay=.095f,BodySweep=.075f,
            LowGain=3.0f,LowHz=260f,LowDecay=.105f,LowAtk=.008f,
            TailGain=.90f,TailHz=720f,TailDecay=.42f,TailAtk=.022f,Length=.92f,Drive=3.2f },
        GunClass.Rifle   => new GunShape{ CrackGain=2.8f,CrackDecay=.0048f,CrackHp=1500f,
            BodyGain=1.5f,BodyHigh=2700f,BodyLow=560f,BodyDecay=.052f,BodySweep=.045f,
            LowGain=2.4f,LowHz=330f,LowDecay=.070f,LowAtk=.005f,
            TailGain=.55f,TailHz=1000f,TailDecay=.21f,TailAtk=.016f,Length=.58f,Drive=2.6f },
        GunClass.Lmg     => new GunShape{ CrackGain=2.5f,CrackDecay=.0070f,CrackHp=1200f,
            BodyGain=1.6f,BodyHigh=2300f,BodyLow=520f,BodyDecay=.064f,BodySweep=.055f,
            LowGain=2.6f,LowHz=300f,LowDecay=.080f,LowAtk=.006f,
            TailGain=.60f,TailHz=900f,TailDecay=.26f,TailAtk=.018f,Length=.68f,Drive=2.7f },
        GunClass.Heavy   => new GunShape{ CrackGain=2.3f,CrackDecay=.0090f,CrackHp=1000f,
            BodyGain=1.6f,BodyHigh=1900f,BodyLow=430f,BodyDecay=.074f,BodySweep=.062f,
            LowGain=3.0f,LowHz=270f,LowDecay=.090f,LowAtk=.007f,
            TailGain=.70f,TailHz=800f,TailDecay=.30f,TailAtk=.020f,Length=.72f,Drive=3.0f },
        _                => new GunShape{ CrackGain=3.4f,CrackDecay=.0042f,CrackHp=1700f,
            BodyGain=1.6f,BodyHigh=3100f,BodyLow=620f,BodyDecay=.044f,BodySweep=.042f,
            LowGain=3.6f,LowHz=330f,LowDecay=.080f,LowAtk=.006f,
            TailGain=.65f,TailHz=1200f,TailDecay=.46f,TailAtk=.020f,Length=1.15f,Drive=2.4f },
    };

    // Per-gun detune (-6 %..+6 %) so two guns of one class do not sound identical.
    static GunShape Tone(GunClass kind,int index)
    {
        var s=Shape(kind);
        float det=1f+.02f*((index*5)%7-3);
        float len=1f+.03f*((index*3)%5-2);
        s.BodyHigh*=det; s.BodyLow*=det; s.LowHz*=det; s.TailHz*=det;
        s.CrackDecay*=len; s.BodyDecay*=len; s.TailDecay*=len;
        return s;
    }

    static float[] GunSound(System.Random rng,GunShape s)
    {
        int n=(int)(Rate*s.Length);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var body=new Svf(); body.Set(G(s.BodyHigh),.74f);
        // Broad low band-pass (Q ~ .9): the blast body is noise, never a pitched boom.
        var low=new Svf(); low.Set(G(s.LowHz),1.15f);
        var tail=new Svf(); tail.Set(G(s.TailHz),.85f);
        float crackA=OnePoleA(s.CrackHp), lpCrack=0f;
        float subA=OnePoleA(115f), lpSub=0f, subEnv=1f, subStep=Decay(.026f);
        float crackEnv=1f,crackStep=Decay(s.CrackDecay);
        float bodyEnv=0f,bodyStep=Decay(s.BodyDecay);
        float lowEnv=1f,lowStep=Decay(s.LowDecay);
        float tailEnv=0f,tailStep=Decay(s.TailDecay);
        int crackAtk=(int)(.00035f*Rate);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0)
            {
                float u=Mathf.Clamp01(t/s.BodySweep);
                body.Set(G(Mathf.Lerp(s.BodyHigh,s.BodyLow,u)),.74f);
            }
            float noise=Rnd(ref seed);
            // 1. crack: high-passed noise with a 0.35 ms attack.
            lpCrack+=(noise-lpCrack)*crackA;
            float ce=i<crackAtk?i/(float)crackAtk:crackEnv;
            crackEnv*=crackStep;
            float crack=(noise-lpCrack)*ce;
            // 2. body: band-pass noise sweeping down.
            float bd=body.Band(noise);
            float be=t<.0012f?t/.0012f:bodyEnv*bodyStep;
            bodyEnv=be;
            // 3. low whump: resonant low-pass noise (no sine).
            float lw=low.Band(noise);
            float le=t<s.LowAtk?t/s.LowAtk:lowEnv*lowStep;
            lowEnv=le;
            // Sub: one-pole low noise below ~120 Hz, <50 ms, no tone.
            lpSub+=(noise-lpSub)*subA;
            float se=t<.003f?t/.003f:subEnv*subStep;
            subEnv=se;
            // 4. tail: diffuse band-passed noise with a slow build.
            float tl=tail.Band(noise);
            float te=t<s.TailAtk?(t/s.TailAtk)*(t/s.TailAtk):tailEnv*tailStep;
            tailEnv=te;
            float x=crack*s.CrackGain+bd*be*s.BodyGain+(lw*le+lpSub*se*3.5f)*s.LowGain+tl*te*s.TailGain;
            d[i]=Clip(x*s.Drive);
        }
        return d;
    }

    // ------------------------------------------------------------------ zombie voices

    // Male groan: glottal pulse train at 58-122 Hz (drifting, jittered, with creaky
    // period-doubled cycles) through three drifting formant resonators and a chest
    // low-pass; breath noise takes over at the onset and the tail.
    static float[] ZombieVoice(System.Random rng,int variant)
    {
        variant&=3;
        float length=new[]{1.10f,1.32f,.92f,1.52f}[variant];
        float f0a=new[]{104f,86f,122f,74f}[variant], f0b=new[]{80f,66f,98f,58f}[variant];
        float f1a=new[]{610f,720f,560f,470f}[variant], f1b=new[]{520f,560f,690f,540f}[variant];
        float f2a=new[]{1180f,1250f,1580f,860f}[variant], f2b=new[]{900f,980f,1180f,990f}[variant];
        float f3a=new[]{2520f,2600f,2720f,2440f}[variant], f3b=new[]{2400f,2520f,2680f,2480f}[variant];
        float jitterAmt=new[]{.030f,.045f,.035f,.055f}[variant];
        float shimmer=new[]{.10f,.15f,.10f,.18f}[variant];
        float creakProb=new[]{.07f,.10f,.05f,.16f}[variant];
        float att=new[]{.045f,.06f,.035f,.065f}[variant], rel=new[]{.16f,.20f,.13f,.22f}[variant];
        float voicingGain=new[]{52f,46f,58f,50f}[variant];
        float breathMix=new[]{.42f,.52f,.36f,.46f}[variant];
        int n=(int)(Rate*length);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var f1=new Svf(); var f2=new Svf(); var f3=new Svf();
        f1.Set(G(f1a),.17f); f2.Set(G(f2a),.13f); f3.Set(G(f3a),.11f);
        float phase=0f,prevFlow=0f,jitterCur=1f,ampCur=1f;
        float attack=0f,release=0f,voiced=0f,breath=1f,swell=1f,gate=1f,f0=100f;
        float driftNoise=0f,pitchDrift=0f,rough=0f,rattle=0f,chest=0f,hissLp=0f;
        const float oq=.60f, tp=.42f, tn=.58f, chestA=.0327f, hissA=.35f;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate,u=t/length;
            if((i&63)==0)
            {
                float shaped=u*u*(3f-2f*u);
                pitchDrift=Mathf.Clamp(driftNoise*4.5f,-.10f,.10f);
                float arch=1f+.10f*SinT(u*.5f+.02f);
                f0=Mathf.Lerp(f0a,f0b,shaped)*arch*(1f+.05f*SinT(t*(.8f+.2f*variant)+variant*.17f))*(1f+pitchDrift);
                float f1c=Mathf.Lerp(f1a,f1b,shaped)+55f*SinT(u*.75f+variant*.31f+.15f);
                float f2c=Mathf.Lerp(f2a,f2b,shaped)+130f*SinT(u*.65f+variant*.43f+.20f);
                float f3c=Mathf.Lerp(f3a,f3b,shaped)+170f*SinT(u*.55f+variant*.23f+.10f);
                f1.Set(G(f1c),.17f);
                f2.Set(G(f2c),.13f);
                f3.Set(G(f3c),.11f);
                attack=Mathf.Clamp01(t/att); attack=attack*attack*(3f-2f*attack);
                release=Mathf.Clamp01((length-t)/rel); release=release*release*(3f-2f*release);
                voiced=Mathf.Clamp01((u-.02f)/.05f)*Mathf.Clamp01((.86f-u)/.16f);
                breath=1f-.60f*voiced;
                swell=.55f+.45f*SinT(u*.30f+.10f);
                gate=.72f+.28f*SinT(t*(1.15f+.22f*variant)+variant*.37f+.25f);
            }
            float noise=Rnd(ref seed);
            // Slow pitch drift (random walk ~70 Hz corner) and tract roughness ~35 Hz.
            driftNoise+=(noise-driftNoise)*.010f;
            rough+=(noise-rough)*.005f;
            rattle+=(noise-rattle)*.016f;
            // Glottal source: Rosenberg pulse, per-cycle jitter/shimmer, occasional creak.
            phase+=f0*jitterCur/Rate;
            if(phase>=1f)
            {
                phase-=1f;
                float r1=Rnd(ref seed),r2=Rnd(ref seed);
                jitterCur=1f+jitterAmt*r1;
                ampCur=1f+shimmer*r2;
                if(rng.NextDouble()<creakProb*(1f-.4f*voiced)){ jitterCur=1.7f+.3f*r1; ampCur*=.45f; }
            }
            float p=phase/oq;
            float flow=0f;
            if(p<tp){ flow=SinT(p/tp*.25f); flow*=flow; }
            else if(p<1f) flow=1f-SinT((p-tp)/tn*.25f);
            float src=(flow-prevFlow)*voicingGain;
            prevFlow=flow;
            float inp=src*voiced*ampCur+noise*breath*breathMix;
            float v1=f1.Band(inp);
            float v2=f2.Band(inp);
            float v3=f3.Band(inp);
            chest+=(inp-chest)*chestA;
            hissLp+=(noise-hissLp)*hissA;
            float air=(noise-hissLp)*breath*.42f;
            float env=attack*release*swell*gate*(1f+3.2f*rough)*(1f+1.0f*rattle);
            d[i]=Clip((v1+v2*.62f+v3*.30f+chest*1.9f+air*.5f)*env*1.5f);
        }
        return d;
    }

    // ------------------------------------------------------------------ footsteps

    // Short (0.13-0.16 s) layering of damped resonances: low thud, mid pat, plus a
    // surface colour. Nothing sustained, nothing swishy.
    static void Grain(float[] g,int at,float amp,float atk,float dec)
    {
        float step=Decay(dec),e=1f;
        int n=g.Length;
        for(int i=at;i<n;i++)
        {
            float dt=(i-at)/(float)Rate;
            float v=dt<atk?dt/atk:e;
            g[i]+=amp*v;
            e*=step;
            if(e<2e-4f) break;
        }
    }

    static float[] StepSound(System.Random rng,Surface surface)
    {
        float length=surface==Surface.Grass?.15f:surface==Surface.Gravel?.16f:surface==Surface.Wood?.15f:.13f;
        int n=(int)(Rate*length);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var low=new Svf(); var pat=new Svf(); var top=new Svf();
        var grainEnv=new float[n];
        // Surface character: resonance centres and layer gains.
        float lowHz=surface==Surface.Wood?215f:surface==Surface.Grass?125f:surface==Surface.Gravel?135f:140f;
        float lowQ=surface==Surface.Wood?.30f:.60f;
        float patHz=surface==Surface.Wood?480f:surface==Surface.Gravel?850f:surface==Surface.Grass?520f:650f;
        float topHz=surface==Surface.Wood?860f:surface==Surface.Gravel?2400f:surface==Surface.Grass?3100f:1700f;
        float topQ=surface==Surface.Paving?.55f:.95f;
        low.Set(G(lowHz),lowQ);
        pat.Set(G(patHz),.80f);
        top.Set(G(topHz),topQ);
        float gLow,gPat,gTop,gGrain=0f,gClick=0f;
        switch(surface)
        {
            case Surface.Wood:   gLow=1.0f;  gPat=.90f;  gTop=2.40f;  gClick=.60f; break;   // hollow knock
            case Surface.Paving: gLow=.35f;  gPat=1.20f; gTop=4.00f;  gClick=.70f; break;   // hard tick
            case Surface.Grass:  gLow=1.20f; gPat=.60f;  gTop=0f;     gGrain=.30f; break;   // soft rustle
            default:             gLow=1.80f; gPat=.70f;  gTop=0f;     gGrain=.55f; break;   // gravel crunch
        }
        // Grain bursts for grass / gravel: many tiny high-frequency ticks, not a swish.
        if(surface==Surface.Grass || surface==Surface.Gravel)
        {
            int count=surface==Surface.Grass?14:13;
            float span=surface==Surface.Grass?.080f:.060f;
            for(int k=0;k<count;k++)
            {
                float at=span*(k+(float)rng.NextDouble()*.8f)/count;
                float amp=(surface==Surface.Grass?.22f:.40f)+.55f*(float)rng.NextDouble();
                float dec=(surface==Surface.Grass?.0022f:.0018f)+.003f*(float)rng.NextDouble();
                Grain(grainEnv,(int)(at*Rate),amp,.0009f,dec);
            }
            if(surface==Surface.Gravel)
                for(int k=0;k<5;k++)
                {
                    float at=.050f+.045f*(k+(float)rng.NextDouble()*.7f)/5f;
                    Grain(grainEnv,(int)(at*Rate),.30f+.35f*(float)rng.NextDouble(),.0009f,.0018f+.002f*(float)rng.NextDouble());
                }
        }
        float lowAtk=surface==Surface.Grass?.006f:surface==Surface.Gravel?.003f:.0018f;
        float lowDec=surface==Surface.Wood?.036f:surface==Surface.Grass?.036f:surface==Surface.Gravel?.028f:.026f;
        float patDec=surface==Surface.Wood?.016f:surface==Surface.Grass?.016f:surface==Surface.Gravel?.010f:.012f;
        float topDec=surface==Surface.Wood?.010f:.006f;
        float lowStep=Decay(lowDec),patStep=Decay(patDec),topStep=Decay(topDec),clickStep=Decay(.0016f);
        float lowEnv=1f,patEnv=1f,topEnv=1f,clickEnv=1f;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            // out parameter = low-pass output (v2): the damped low thud, peak 90-250 Hz.
            low.Band(noise,out float lw,out _);
            float le=t<lowAtk?t/lowAtk:lowEnv*lowStep;
            lowEnv=le;
            float pd=pat.Band(noise);
            float pe=t<.0012f?t/.0012f:patEnv*patStep;
            patEnv=pe;
            float x=lw*le*gLow+pd*pe*gPat;
            if(gTop>0f)
            {
                float tp=top.Band(noise);
                float tk=t<.001f?t/.001f:topEnv*topStep;
                topEnv=tk;
                x+=tp*tk*gTop;
            }
            if(gClick>0f)
            {
                float ck=t<.0005f?t/.0005f:clickEnv*clickStep;
                clickEnv*=clickStep;
                x+=noise*ck*gClick;
            }
            if(gGrain>0f) x+=top.Band(noise)*grainEnv[i]*gGrain;
            d[i]=Clip(x*1.3f);
        }
        return d;
    }

    // ------------------------------------------------------------------ reload foley

    static float[] MagOutClip(System.Random rng)
    {
        int n=(int)(Rate*.22f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var slide=new Svf();
        slide.Set(G(1700f),2.2f);
        var clackBand=new Svf();
        clackBand.Set(G(230f),1.3f);
        float lp=0;
        float clickEnv=1f,clickStep=Decay(.0022f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0) slide.Set(G(Mathf.Lerp(1700f,700f,Mathf.Clamp01(t/.09f))),2.2f);
            float noise=Rnd(ref seed);
            float low=OnePole(ref lp,noise,.5f);
            float click=(noise-low)*clickEnv*1.3f;
            clickEnv*=clickStep;
            float body=slide.Band(noise)*Mathf.Min(1f,t/.01f)*Mathf.Exp(-t/.05f)*1.6f;
            float clack=clackBand.Band(noise)*Mathf.Min(1f,t/.003f)*Mathf.Exp(-t/.03f)*.75f;
            d[i]=Clip((click*1.1f+body+clack)*1.2f);
        }
        return d;
    }

    static float[] MagInClip(System.Random rng)
    {
        int n=(int)(Rate*.24f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var body=new Svf();
        body.Set(G(880f),1f);
        var clunk=new Svf();
        clunk.Set(G(175f),1.4f);
        var ring=new Svf();
        ring.Set(G(1900f),2.2f);
        float lp=0;
        float clickEnv=1f,clickStep=Decay(.0018f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            float low=OnePole(ref lp,noise,.55f);
            float click=(noise-low)*clickEnv*1.2f;
            clickEnv*=clickStep;
            float seat=body.Band(noise)*Mathf.Min(1f,t/.002f)*Mathf.Exp(-t/.02f)*3.0f;
            float clunkBand=clunk.Band(noise)*Mathf.Min(1f,t/.004f)*Mathf.Exp(-t/.028f)*.60f;
            float ringBand=ring.Band(noise)*Mathf.Min(1f,t/.002f)*Mathf.Exp(-t/.010f)*.55f;
            d[i]=Clip((click*1.4f+seat+clunkBand+ringBand)*1.3f);
        }
        return d;
    }

    static float[] BoltClip(System.Random rng)
    {
        int n=(int)(Rate*.32f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var metal=new Svf();
        metal.Set(G(1900f),1.4f);
        var thud=new Svf();
        thud.Set(G(220f),1.3f);
        const float second=.12f;
        float aEnv=1f,aStep=Decay(.006f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0) metal.Set(G(t<second?1900f:2400f),1.4f);
            float noise=Rnd(ref seed);
            float a=aEnv;
            aEnv*=aStep;
            float b=t>second?Mathf.Exp(-(t-second)/.008f):0f;
            float band=metal.Band(noise);
            float clackBand=t>second?thud.Band(noise)*Mathf.Exp(-(t-second)/.03f)*1.1f:0f;
            d[i]=Clip((noise*a*2.0f+band*(a+b*1.2f)*2.4f+clackBand)*1.2f);
        }
        return d;
    }

    // ------------------------------------------------------------------ hits and impacts

    static float[] ImpactStoneClip(System.Random rng)
    {
        int n=(int)(Rate*.22f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var hit=new Svf();
        var dust=new Svf();
        var thud=new Svf();
        hit.Set(G(1500f),1.2f);
        dust.Set(G(600f),1.4f);
        thud.Set(G(320f),1.5f);
        float lp=0;
        float crackEnv=1f,crackStep=Decay(.0028f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            float low=OnePole(ref lp,noise,.55f);
            float crack=(noise-low)*crackEnv*1.5f;
            crackEnv*=crackStep;
            float chip=hit.Band(noise)*Mathf.Min(1f,t/.001f)*Mathf.Exp(-t/.022f)*1.8f;
            float puff=dust.Band(noise)*Mathf.Min(1f,t/.012f)*Mathf.Exp(-t/.07f)*.7f;
            float thudBand=thud.Band(noise)*Mathf.Min(1f,t/.002f)*Mathf.Exp(-t/.02f)*.85f;
            d[i]=Clip((crack+chip+puff+thudBand)*1.2f);
        }
        return d;
    }

    static float[] ImpactSoftClip(System.Random rng)
    {
        int n=(int)(Rate*.2f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var body=new Svf();
        body.Set(G(680f),1.1f);
        var thud=new Svf();
        thud.Set(G(180f),1.5f);
        float lp=0;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            float band=body.Band(noise)*Mathf.Min(1f,t/.003f)*Mathf.Exp(-t/.035f)*1.6f;
            float low=OnePole(ref lp,noise,.1f)*Mathf.Min(1f,t/.008f)*Mathf.Exp(-t/.06f)*1.2f;
            float thudBand=thud.Band(noise)*Mathf.Min(1f,t/.003f)*Mathf.Exp(-t/.03f)*.95f;
            d[i]=Clip((band+low+thudBand)*1.2f);
        }
        return d;
    }

    static float[] FleshClip(System.Random rng)
    {
        int n=(int)(Rate*.24f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var wet=new Svf();
        wet.Set(G(340f),.8f);
        var thud=new Svf();
        thud.Set(G(125f),1.4f);
        float lp=0;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            float squelch=wet.Band(noise)*Mathf.Min(1f,t/.004f)*Mathf.Exp(-t/.05f)*2.2f;
            float low=OnePole(ref lp,noise,.09f)*Mathf.Min(1f,t/.006f)*Mathf.Exp(-t/.09f)*.8f;
            float thudBand=thud.Band(noise)*Mathf.Min(1f,t/.004f)*Mathf.Exp(-t/.045f)*.75f;
            d[i]=Clip((squelch+low+thudBand)*1.4f);
        }
        return d;
    }

    static float[] CrackClip(System.Random rng)
    {
        int n=(int)(Rate*.3f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var crack=new Svf();
        var wet=new Svf();
        var thud=new Svf();
        crack.Set(G(1900f),1.3f);
        wet.Set(G(480f),.8f);
        thud.Set(G(140f),1.4f);
        float lp=0;
        float snapEnv=1f,snapStep=Decay(.002f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            float low=OnePole(ref lp,noise,.5f);
            float snap=(noise-low)*snapEnv*2.6f;
            snapEnv*=snapStep;
            float bone=crack.Band(noise)*Mathf.Min(1f,t/.0008f)*Mathf.Exp(-t/.012f)*2.6f;
            float gore=wet.Band(noise)*Mathf.Min(1f,t/.015f)*Mathf.Exp(-t/.07f)*1.2f;
            float thudBand=thud.Band(noise)*Mathf.Min(1f,t/.003f)*Mathf.Exp(-t/.03f)*.55f;
            d[i]=Clip((snap+bone+gore+thudBand)*1.3f);
        }
        return d;
    }

    // Hurt breath: short non-tonal gasp — noise through a drifting band-pass with a
    // quick inhale and a softer exhale. No pitched low thump (the old heartbeat read
    // as a drum); kept under the same field so a recorded grunt can be layered later.
    static float[] HeartClip(System.Random rng)
    {
        int n=(int)(Rate*.5f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var f=new Svf();
        var air=new Svf();
        f.Set(G(800f),1.1f);
        air.Set(G(1900f),1.2f);
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0)
            {
                float hz=t<.17f?Mathf.Lerp(860f,620f,Mathf.Clamp01(t/.17f)):Mathf.Lerp(580f,430f,Mathf.Clamp01((t-.19f)/.28f));
                f.Set(G(hz),1.1f);
            }
            float noise=Rnd(ref seed);
            float inEnv=t<.16f?SinT(t/.16f*.5f):0f;
            float exEnv=t>.19f && t<.47f?SinT((t-.19f)/.28f*.5f):0f;
            float band=f.Band(noise);
            float hi=air.Band(noise);
            d[i]=Clip((band*(inEnv+exEnv*.75f)+hi*(inEnv*.20f+exEnv*.12f))*1.5f);
        }
        return d;
    }

    // ------------------------------------------------------------------ pickup chime

    // Rising two-note bell (B5 -> E6): the power-up "ding". Each note is three bell
    // partials with multiplicative envelopes.
    static float[] ChimeClip(System.Random rng)
    {
        const float length=1.05f, second=.11f;
        int n=(int)(Rate*length);
        var d=new float[n];
        float[] hz={987.77f,987.77f*2.01f,1318.51f,1318.51f*2.01f};
        float[] amp={1f,.34f,.85f,.29f};
        float[] decay={.42f,.21f,.5f,.25f};
        float[] env=new float[hz.Length];
        float[] step=new float[hz.Length];
        var phase=new float[hz.Length];
        var inc=new float[hz.Length];
        for(int p=0;p<hz.Length;p++){env[p]=1f;step[p]=Decay(decay[p]);inc[p]=hz[p]/Rate;}
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float x=0f;
            for(int p=0;p<hz.Length;p++)
            {
                if(p>=2 && t<second) continue;
                phase[p]+=inc[p];
                if(phase[p]>=1f) phase[p]-=1f;
                float e=p>=2?env[p]*Mathf.Min(1f,(t-second)/.004f):env[p]*Mathf.Min(1f,t/.004f);
                x+=amp[p]*SinT(phase[p])*e;
                env[p]*=step[p];
            }
            d[i]=x;
        }
        return d;
    }

    // ------------------------------------------------------------------ ambience

    // 6 s wind bed: low rumble + airy band under slow gusts whose periods divide the
    // loop length; the last 0.5 s is cross-faded into the head so the loop is seamless.
    static float[] WindClip(System.Random rng)
    {
        const float length=6f, fadeSeconds=.5f;
        int n=(int)(Rate*length), fade=(int)(Rate*fadeSeconds), total=n+fade;
        var raw=new float[total];
        uint seed=(uint)rng.Next()|1u;
        var air=new Svf();
        var hiss=new Svf();
        air.Set(G(1150f),.8f);
        hiss.Set(G(3200f),1.1f);
        float rum=0,gust=0;
        for(int i=0;i<total;i++)
        {
            float t=i/(float)Rate;
            if((i&31)==0)
            {
                // Gusts: whole cycles of 7 s so the loop point is continuous.
                gust=.55f+.22f*Mathf.Sin(2f*Mathf.PI*t/length)
                    +.14f*Mathf.Sin(2f*Mathf.PI*3f*t/length+1f)
                    +.09f*Mathf.Sin(2f*Mathf.PI*5f*t/length+2.2f);
            }
            float noise=Rnd(ref seed);
            rum=OnePole(ref rum,noise,.022f);
            float breath=air.Band(noise);
            float hissBand=hiss.Band(noise);
            raw[i]=rum*1.4f*gust+breath*(.25f+.75f*gust)*.75f+hissBand*(.2f+.5f*gust)*.3f;
        }
        var d=new float[n];
        for(int i=0;i<n;i++)
        {
            if(i<fade)
            {
                float u=i/(float)fade;
                d[i]=raw[i]*u+raw[n+i]*(1f-u);
            }
            else d[i]=raw[i];
        }
        return d;
    }

    // Distant crow: two harsh "kaw" calls, saw ~720 Hz falling into a 52 Hz rasp, muffled.
    static float[] CrowClip(System.Random rng)
    {
        int n=(int)(Rate*.78f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var form=new Svf();
        form.Set(G(1350f),2.4f);
        float lp=0;
        float[] start={0f,.33f};
        const float caw=.2f;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            float x=0f;
            for(int c=0;c<start.Length;c++)
            {
                float u=t-start[c];
                if(u<0f || u>caw) continue;
                float v=u/caw;
                float ph=(720f+c*40f)*u-.5f*250f*u*v*v;
                ph-=Mathf.Floor(ph);
                float saw=ph*2f-1f;
                float band=form.Band(saw*.85f+noise*.25f);
                float rasp=.55f+.45f*Mathf.Sin(2f*Mathf.PI*52f*u+c);
                float env=Mathf.Min(1f,u/.012f)*Mathf.SmoothStep(0,1,Mathf.Clamp01((caw-u)/.05f));
                x+=band*env*rasp*(c==0?1f:.85f);
            }
            float soft=OnePole(ref lp,x,.35f);
            d[i]=Clip(soft*2.2f);
        }
        return d;
    }

    // Distant dog: three short falling barks through a 720 Hz band, muffled.
    static float[] DogClip(System.Random rng)
    {
        int n=(int)(Rate*.95f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        var form=new Svf();
        form.Set(G(720f),1.1f);
        float lp=0;
        float[] start={0f,.27f,.5f};
        const float bark=.15f;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=Rnd(ref seed);
            float x=0f;
            for(int b=0;b<start.Length;b++)
            {
                float u=t-start[b];
                if(u<0f || u>bark) continue;
                float v=u/bark;
                float ph=(240f-b*8f)*u-.5f*120f*u*v;
                ph-=Mathf.Floor(ph);
                float saw=ph*2f-1f;
                float body=form.Band(saw*.7f+noise*.55f);
                float env=Mathf.Min(1f,u/.008f)*Mathf.Exp(-u/.055f)*Mathf.SmoothStep(0,1,Mathf.Clamp01((bark-u)/.02f));
                x+=body*env*(b==2?.8f:1f);
            }
            float soft=OnePole(ref lp,x,.28f);
            d[i]=Clip(soft*2.4f);
        }
        return d;
    }

    // Tower bell on D4: inharmonic partial set (hum, prime, minor-third tierce, quint,
    // nominal, deciem, undeciem, duodeciem, upper) with slow beating between split
    // modes and a bright clapper strike. Upper partials die fast so the tail stays cheap.
    static float[] BellClip(System.Random rng)
    {
        const float length=3.4f;
        int n=(int)(Rate*length), fastUntil=(int)(Rate*.6f);
        var d=new float[n];
        uint seed=(uint)rng.Next()|1u;
        float[] ratio={.5f,1f,1.189f,2f,2.514f,3.011f,4.166f,6.6f,8.9f};
        float[] amp={.14f,.52f,.40f,.60f,.62f,.56f,.50f,.30f,.22f};
        float[] decay={2.6f,2.0f,1.4f,1.2f,1.0f,.85f,.60f,.32f,.22f};
        float[] beatRate={.6f,.8f,1.1f,1.7f,2.1f,2.5f,3.1f,4.1f,4.7f};
        int m=ratio.Length;
        var beat=new float[m]; var step=new float[m]; var g=new float[m]; var phase=new float[m]; var inc=new float[m];
        const float baseHz=294f;
        for(int p=0;p<m;p++){step[p]=Decay(decay[p]);inc[p]=baseHz*ratio[p]/Rate;beat[p]=1f;g[p]=amp[p];phase[p]=.13f*p*(p+1);}
        float strikeStep=Decay(.009f),strikeEnv=1f,tangStep=Decay(.09f),tangEnv=1f,gate=0f;
        const int slow=4;   // hum, prime, tierce, nominal
        for(int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            if((i&63)==0)
            {
                // Fast upper partials fade out smoothly before the loop stops running them.
                float fastFade=Mathf.Clamp01((fastUntil-i)/(.20f*Rate));
                for(int p=0;p<m;p++)
                {
                    float b=1f+.16f*SinT(t*beatRate[p]+p*.17f);
                    beat[p]=p<slow?b:b*fastFade;
                }
                float gt=Mathf.Clamp01((length-t)/.6f);
                gate=Mathf.Min(1f,t/.004f)*(gt*gt*(3f-2f*gt));
            }
            int count=i<fastUntil?m:slow;
            float x=0f;
            for(int p=0;p<count;p++)
            {
                phase[p]+=inc[p];
                if(phase[p]>=1f) phase[p]-=1f;
                g[p]*=step[p];
                x+=SinT(phase[p])*g[p]*beat[p];
            }
            x+=Rnd(ref seed)*(strikeEnv*1.6f+tangEnv*.25f);
            strikeEnv*=strikeStep;
            tangEnv*=tangStep;
            d[i]=Clip(x*.55f*gate);
        }
        return d;
    }
}
