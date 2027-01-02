using UnityEngine;

// Where you stand decides how the night sounds. A few rays measure the space around the listener.
// From that follow the room reverb, the recorded tail behind each of your shots (tools/make_soundscape.py)
// and how much of the village comes in from outside.
public sealed partial class WatchView
{
    internal enum EchoSpace { Field, Street, Room, Hall, Church }
    enum Weight { Light, Mid, Heavy }
    EchoSpace space=EchoSpace.Street;

    // Reverb of a space, in the units of AudioReverbFilter: millibels, seconds and percent.
    struct Echo
    {
        public float dry,hf,decay,hfRatio,early,earlyDelay,late,lateDelay,diffusion;
        public static Echo Lerp(Echo a,Echo b,float t)=>new()
        {
            dry=Mathf.Lerp(a.dry,b.dry,t),hf=Mathf.Lerp(a.hf,b.hf,t),decay=Mathf.Lerp(a.decay,b.decay,t),
            hfRatio=Mathf.Lerp(a.hfRatio,b.hfRatio,t),early=Mathf.Lerp(a.early,b.early,t),
            earlyDelay=Mathf.Lerp(a.earlyDelay,b.earlyDelay,t),late=Mathf.Lerp(a.late,b.late,t),
            lateDelay=Mathf.Lerp(a.lateDelay,b.lateDelay,t),diffusion=Mathf.Lerp(a.diffusion,b.diffusion,t)
        };
    }
    static readonly Echo[] echoes=
    {
        new(){hf=-2000,decay=1.3f,hfRatio=.5f,early=-2700,earlyDelay=.12f,late=-2700,lateDelay=.09f,diffusion=30},
        new(){hf=-800,decay=1.5f,hfRatio=.67f,early=-1700,earlyDelay=.02f,late=-1500,lateDelay=.03f,diffusion=60},
        new(){hf=-500,decay=.45f,hfRatio=.8f,early=-1300,earlyDelay=.003f,late=-150,lateDelay=.004f,diffusion=100},
        new(){hf=-400,decay=1.15f,hfRatio=.7f,early=-1250,earlyDelay=.008f,late=100,lateDelay=.012f,diffusion=100},
        new(){hf=-350,decay=3.1f,hfRatio=.68f,early=-1150,earlyDelay=.016f,late=250,lateDelay=.026f,diffusion=100}
    };
    Echo echo=echoes[(int)EchoSpace.Street];
    bool echoSettled;
    float probeAt;

    // Sound of your own gun in each space: the recorded tail comes on top of the dry shot.
    static readonly string[,] tailRoles=
    {
        {"tail_field_light","tail_field_mid","tail_field_heavy"},
        {"tail_street_light","tail_street_mid","tail_street_heavy"},
        {"tail_room_light","tail_room_mid","tail_room_heavy"},
        {"tail_hall_light","tail_hall_mid","tail_hall_heavy"},
        {"tail_church_light","tail_church_mid","tail_church_heavy"}
    };
    static readonly string[] farRoles={"far_light","far_mid","far_heavy"},actionRoles={"action_light","action_mid","action_heavy"};
    static readonly float[] tailLevel={.50f,.58f,.50f,.56f,.66f};
    const int TailCount=6;
    readonly AudioSource[] tails=new AudioSource[TailCount];
    int tailNext;
    float tailAt=-1;

    AudioLowPassFilter shockFilter;
    float deafened;
    internal float RingLevel=.5f;

    void InitAcoustics()
    {
        for(int i=0;i<TailCount;i++)
        {
            var tail=tails[i]=new GameObject("Gun tail").AddComponent<AudioSource>();
            tail.transform.SetParent(root,false);
            tail.playOnAwake=false;
            tail.spatialBlend=0;
            tail.dopplerLevel=0;
            tail.priority=100;
            // The place is already in the recording.
            tail.bypassListenerEffects=true;
        }
        if(reverb==null) return;
        reverb.reverbPreset=AudioReverbPreset.User;
        reverb.room=-1000;
        reverb.density=100;
        SetEcho(echo);
        shockFilter=reverb.gameObject.AddComponent<AudioLowPassFilter>();
        shockFilter.cutoffFrequency=22000;
        shockFilter.enabled=false;
    }

    void ResetAcoustics()
    {
        space=EchoSpace.Street;
        echo=echoes[(int)space];
        SetEcho(echo);
        echoSettled=true;
        deafened=probeAt=0;
        tailAt=-1;
        if(shockFilter!=null) shockFilter.enabled=false;
        foreach(var tail in tails) if(tail!=null) tail.Stop();
    }

    void SetEcho(Echo e)
    {
        if(reverb==null) return;
        reverb.dryLevel=e.dry;
        reverb.roomHF=e.hf;
        reverb.decayTime=e.decay;
        reverb.decayHFRatio=e.hfRatio;
        reverb.reflectionsLevel=e.early;
        reverb.reflectionsDelay=e.earlyDelay;
        reverb.reverbLevel=e.late;
        reverb.reverbDelay=e.lateDelay;
        reverb.diffusion=e.diffusion;
    }

    // Eight rays around the ear and one up. Solid walls only: layer 0, without triggers.
    internal static EchoSpace SpaceAt(Vector3 feet)
    {
        bool known=Indoors(feet);
        if(known)
        {
            if(feet.y<NaveTrusses && InChurch(feet)) return EchoSpace.Church;
            return NightWatch.InsideHall(feet)?EchoSpace.Hall:EchoSpace.Room;
        }
        var ear=feet+Vector3.up*1.52f;
        bool roof=Physics.Raycast(ear,Vector3.up,5.5f,1,QueryTriggerInteraction.Ignore);
        int walls=0,near=0;
        float sum=0;
        for(int i=0;i<8;i++)
        {
            float turn=i*Mathf.PI/4;
            if(!Physics.Raycast(ear,new Vector3(Mathf.Sin(turn),0,Mathf.Cos(turn)),out var hit,24,1,QueryTriggerInteraction.Ignore)) continue;
            walls++;
            if(hit.distance<11){near++;sum+=hit.distance;}
        }
        if(roof && near>=6) return sum/near>4.2f?EchoSpace.Hall:EchoSpace.Room;
        return walls>=3?EchoSpace.Street:EchoSpace.Field;
    }

    void Acoustics(float dt)
    {
        probeAt-=dt;
        if(probeAt<=0)
        {
            probeAt=.22f;
            var now=SpaceAt(actor.position);
            if(now!=space){space=now;echoSettled=false;}
        }
        if(!echoSettled)
        {
            var goal=echoes[(int)space];
            echo=Echo.Lerp(echo,goal,1-Mathf.Exp(-7*dt));
            if(Mathf.Abs(echo.late-goal.late)<4 && Mathf.Abs(echo.decay-goal.decay)<.01f){echo=goal;echoSettled=true;}
            SetEcho(echo);
        }
        if(deafened<=0) return;
        deafened=Mathf.MoveTowards(deafened,0,dt/2.2f);
        if(shockFilter==null) return;
        shockFilter.enabled=deafened>0;
        shockFilter.cutoffFrequency=22000*Mathf.Pow(.03f,Mathf.SmoothStep(0,1,deafened));
    }
    bool Enclosed=>space>=EchoSpace.Room;

    // An explosion close by leaves everything dull for a moment, with a ring in the ears.
    void ShockBy(Vector3 point)
    {
        float near=1-Vector3.Distance(point,lens.transform.position)/10;
        if(near<=.1f) return;
        deafened=Mathf.Max(deafened,Mathf.Sqrt(near));
        if(near>.3f && RingLevel>0) Flat("flash_ring",near*.5f*RingLevel);
    }

    static Weight WeightOf(int gun)=>SoundBank.RosterClass(gun) switch
    {
        SoundBank.GunClass.Pistol or SoundBank.GunClass.Smg=>Weight.Light,
        SoundBank.GunClass.Rifle or SoundBank.GunClass.Lmg=>Weight.Mid,_=>Weight.Heavy
    };
    // Bolts, wind and the crossbow have no powder to echo.
    static bool Powder(int gun)=>!IsBoltGun(gun) && !IsWindGun(gun) && NightWatch.Catalogue[gun].Class!=NightWatch.WeaponClass.Crossbow;

    void ShotTail(int gun)
    {
        if(!Powder(gun)) return;
        int weight=(int)WeightOf(gun);
        // In a burst the tails pile up, so each one is softer and the fastest guns skip some.
        float since=Time.time-tailAt;
        if(since>.11f || since<0)
        {
            tailAt=Time.time;
            PlayTail(bank.Pick(tailRoles[(int)space,weight]),GunLevel*SoundBank.GunGain[gun]*tailLevel[(int)space]*(since is >0 and <.2f?.62f:1),0);
        }
        PlayFlat(bank.Pick(actionRoles[weight]),GunLevel*.30f,Random.Range(.96f,1.04f),20000);
    }

    void PlayTail(AudioClip clip,float volume,float pan)
    {
        if(clip==null) return;
        int pick=tailNext;
        for(int n=0;n<TailCount;n++)
            if(!tails[(tailNext+n)%TailCount].isPlaying){pick=(tailNext+n)%TailCount;break;}
        tailNext=(pick+1)%TailCount;
        var tail=tails[pick];
        tail.clip=clip;
        tail.panStereo=pan;
        tail.pitch=Random.Range(.97f,1.03f);
        tail.volume=effectsGain*Mathf.Clamp01(volume)*(1-.7f*deafened);
        tail.Play();
    }

    // Left or right of where you look, for sounds from too far away for the spatial voices.
    float PanTo(Vector3 point)
    {
        var way=point-lens.transform.position;
        way.y=0;
        return way.sqrMagnitude<1?0:Vector3.Dot(way.normalized,lens.transform.right)*.72f;
    }

    // Another survivor's gun: the shot itself close by, a rolling report from further away. Sound needs
    // a third of a second for a hundred metres.
    internal void PartnerShot(int gun,Vector3 muzzle,Vector3 forward,bool packed)
    {
        if(bank==null || gun<0 || gun>=bank.GunSets.Length) return;
        var ear=lens.transform.position;
        float distance=Vector3.Distance(ear,muzzle),gain=SoundBank.GunGain[gun];
        float pitch=SoundBank.GunPitch[gun]*(packed?PackedPitch:1)*Random.Range(.98f,1.02f);
        if(distance<26)
            Carry(PickSpread(bank.GunSets[gun],bank.Guns[gun],ref partnerLast,ref partnerPrev),muzzle,.55f*gain,pitch,40);
        if(Powder(gun))
        {
            int weight=(int)WeightOf(gun);
            if(distance<26) PlayTail(bank.Pick(tailRoles[(int)space,weight]),.17f*gain*(1-distance/40),PanTo(muzzle));
            float far=Mathf.InverseLerp(9,26,distance)*Mathf.Clamp01(1-Mathf.InverseLerp(40,130,distance)*.85f);
            if(far>.02f) ScheduleEcho(bank.Pick(farRoles[weight]),distance/343,.34f*gain*far*(Enclosed?.6f:1),pitch>1.1f?1.06f:Random.Range(.96f,1.04f),
                Mathf.Lerp(9000,1800,Mathf.InverseLerp(20,110,distance))*(Enclosed?.35f:1),PanTo(muzzle));
            NearMiss(ear,muzzle,forward);
        }
        if(packed) Near("gun_packed",muzzle,.4f);
    }

    // A bullet that passes close to your head.
    void NearMiss(Vector3 ear,Vector3 muzzle,Vector3 forward)
    {
        float along=Vector3.Dot(ear-muzzle,forward);
        if(along<4 || along>90 || bank.WhizSets.Length==0) return;
        var closest=muzzle+forward*along;
        float miss=Vector3.Distance(ear,closest);
        if(miss>2.4f || Physics.Linecast(muzzle,closest,1,QueryTriggerInteraction.Ignore)) return;
        PlayNearby(bank.WhizSets[Random.Range(0,bank.WhizSets.Length)],closest+(closest-ear).normalized*.6f,
            Mathf.Lerp(.75f,.25f,miss/2.4f),Random.Range(.94f,1.08f));
    }

    // Brass on the ground. A burst would otherwise use up every voice.
    float brassAt;
    void BrassLands(Vector3 at,bool shell,float speed)
    {
        if(bank==null || Time.time<brassAt) return;
        brassAt=Time.time+.07f;
        int surface=SurfaceIndex(at);
        bool soft=surface is (int)SoundBank.Surface.Grass or (int)SoundBank.Surface.Mud or (int)SoundBank.Surface.Gravel;
        Near(shell?"case_shell":"case_brass",at,Mathf.Clamp(speed*.05f,.05f,.17f)*(soft?.35f:1),Random.Range(.92f,1.1f));
    }

    // Each place once, so that a change to the map or the rays shows up in a test.
    internal bool VerifyAcoustics()
    {
        bool ok=bank!=null;
        void Expect(string name,Vector3 at,params EchoSpace[] allowed)
        {
            var found=SpaceAt(at);
            bool fits=System.Array.IndexOf(allowed,found)>=0;
            ok&=fits;
            Debug.Log($"Acoustics {name}={found} surface={(SoundBank.Surface)SurfaceIndex(at)} passed={fits}");
        }
        Expect("living room",new(14,.08f,-21),EchoSpace.Room);
        Expect("church",NightWatch.ChurchPoint(15,.08f,0),EchoSpace.Church);
        Expect("hall",NightWatch.HallPoint(0,.08f,-2.5f),EchoSpace.Hall);
        Expect("meadow",new(-6,.08f,-125),EchoSpace.Field,EchoSpace.Street);
        Expect("street",new(2,.08f,-20),EchoSpace.Street,EchoSpace.Field);
        int missing=0;
        void Need(string role){if(!bank.Has(role)){missing++;Debug.Log("Acoustics missing "+role);}}
        foreach(string role in tailRoles) Need(role);
        foreach(string role in farRoles) Need(role);
        foreach(string role in actionRoles) Need(role);
        foreach(string role in SoundBank.SceneRoles) Need(role);
        ok&=missing==0;
        Debug.Log($"Acoustics passed={ok} missing={missing}");
        return ok;
    }
}
