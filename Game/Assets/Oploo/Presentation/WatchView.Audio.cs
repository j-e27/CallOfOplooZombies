using UnityEngine;

// WS-8: audio realism. SoundBank (SoundBank.cs) synthesises every clip once; this
// partial owns the 24-voice spatial pool, the ambience bed, the indoor/outdoor
// reverb and every audio event that used to be a raw Tone() one-shot in Draw.
public sealed partial class WatchView
{
    // Gunshots play on 2D sources; the ambience bed sits 22 dB below them.
    const float GunLevel=.60f;
    const float AmbienceLevel=GunLevel*.0794f;
    const int VoiceCount=24;
    const int FlatCount=12;      // 2D one-shots: guns + scheduled outdoor slap-back taps
    const int EchoCount=12;      // pending outdoor slap-back / tail taps
    const int SlotTable=64;      // per-walker ring keyed by slot (max active 24)
    // Only the nearest voices carry an AudioLowPassFilter; the rest play unfiltered so the
    // audio thread runs 6 filter chains instead of 24.
    const int FilteredVoices=6;
    const float FilteredRange=7.5f;

    SoundBank bank;
    AudioLowPassFilter[] nearbyMuffle;
    AudioSource[] flat;
    AudioLowPassFilter[] flatMuffle;
    AudioSource ambience;
    AudioLowPassFilter ambienceMuffle;
    AudioReverbFilter reverb;
    bool indoors;
    float boltDelay,threatDuck;
    int shotFrame=-1,reloadFrame=-1;
    float ambientTimer=15f,dogTimer=24f,dogAgainTimer=-1f;
    int ambientCycle,groanCount,playerStep;
    float playerStride;
    float windGain=1f;
    Vector3 audioAt;

    // Variant histories: no immediate repeats (and avoid the previous pick too when
    // the role has 3+ recordings).
    readonly int[] gunLast=new int[NightWatch.Catalogue.Length],gunPrev=new int[NightWatch.Catalogue.Length];
    readonly int[] stepLast=new int[4],stepPrev=new int[4];
    readonly int[] zombieStepLast=new int[4],zombieStepPrev=new int[4];
    int voiceLast=-1,voicePrev=-1,attackLast=-1,attackPrev=-1;
    int zombieHurtLast=-1,zombieHurtPrev=-1,hurtLast=-1,hurtPrev=-1;
    int chimeLast=-1,chimePrev=-1,crowLast=-1,crowPrev=-1,dogLast=-1,dogPrev=-1;
    float sparrowTimer=1.2f,feedTimer,wingAt;
    int flatNext;

    // Per-walker animation/audio edge detection (swing start, stagger rise, hurt cooldown).
    readonly int[] swingSlot=new int[SlotTable],staggerSlot=new int[SlotTable];
    readonly float[] swingPrev=new float[SlotTable],tuckPrev=new float[SlotTable],staggerPrev=new float[SlotTable],hurtCool=new float[SlotTable];

    // Outdoor slap-back taps, played a frame-accurate delay after the shot.
    readonly AudioClip[] echoClip=new AudioClip[EchoCount];
    readonly float[] echoLeft=new float[EchoCount],echoGain=new float[EchoCount];
    readonly float[] echoPitch=new float[EchoCount],echoCutoff=new float[EchoCount];

    // Called from the WatchView ctor where the Tone() clips and the 12-voice pool were
    // built. Everything here is once-per-startup; nothing allocates per frame later.
    void InitAudio(VillageWalk player)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        bank=new SoundBank();
        nearby=new AudioSource[VoiceCount];
        nearbyMuffle=new AudioLowPassFilter[VoiceCount];
        for(int i=0;i<VoiceCount;i++)
        {
            var emitter=new GameObject("Village sound").AddComponent<AudioSource>();
            emitter.transform.SetParent(root,false);
            emitter.playOnAwake=false;
            emitter.spatialBlend=1;
            emitter.dopplerLevel=0;
            emitter.rolloffMode=AudioRolloffMode.Linear;
            emitter.minDistance=1.6f;
            emitter.maxDistance=13f;
            // T8.3: the nearest voices carry a low-pass that MixEmitter closes with distance.
            if(i<FilteredVoices)
            {
                var muffle=emitter.gameObject.AddComponent<AudioLowPassFilter>();
                muffle.cutoffFrequency=22000f;
                muffle.lowpassResonanceQ=1f;
                nearbyMuffle[i]=muffle;
            }
            nearby[i]=emitter;
        }
        flat=new AudioSource[FlatCount];
        flatMuffle=new AudioLowPassFilter[FlatCount];
        for(int i=0;i<FlatCount;i++)
        {
            var oneShot=new GameObject("Flat sound").AddComponent<AudioSource>();
            oneShot.transform.SetParent(root,false);
            oneShot.playOnAwake=false;
            oneShot.spatialBlend=0;
            oneShot.dopplerLevel=0;
            oneShot.volume=1f;
            var muffle=oneShot.gameObject.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency=22000f;
            muffle.lowpassResonanceQ=1f;
            flat[i]=oneShot;
            flatMuffle[i]=muffle;
        }
        // Ambience bed: looping wind on the listener, 2D, -22 dB under the gunshots.
        ambience=root.gameObject.AddComponent<AudioSource>();
        ambience.clip=bank.Wind;
        ambience.loop=true;
        ambience.spatialBlend=0;
        ambience.playOnAwake=false;
        ambience.volume=windVolume*AmbienceLevel;
        ambienceMuffle=ambience.gameObject.AddComponent<AudioLowPassFilter>();
        ambienceMuffle.cutoffFrequency=22000f;
        // Reverb lives on the camera that owns the AudioListener.
        if(player!=null && player.view!=null)
        {
            reverb=player.view.gameObject.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset=AudioReverbPreset.Alley;
        }
        indoors=false;
        audioAt=actor.position;
        ResetVariantHistory();
        ResetAmbientTimers();
        clock.Stop();
        // The roster table in SoundBank follows the frozen catalogue order; flag drift.
        bool roster=NightWatch.Catalogue.Length==bank.Guns.Length;
        Debug.Log($"OPLOO audio ms={clock.Elapsed.TotalMilliseconds:0.0} synth={bank.SynthMs:0.0} voices={VoiceCount} filtered={FilteredVoices} "+
            $"clips={SoundBank.ClipCount} roster={NightWatch.Catalogue.Length}/{bank.Guns.Length} ok={roster}");
    }

    void ResetVariantHistory()
    {
        for(int i=0;i<gunLast.Length;i++) gunLast[i]=gunPrev[i]=-1;
        for(int i=0;i<4;i++) stepLast[i]=stepPrev[i]=zombieStepLast[i]=zombieStepPrev[i]=-1;
        voiceLast=voicePrev=attackLast=attackPrev=-1;
        zombieHurtLast=zombieHurtPrev=hurtLast=hurtPrev=-1;
        chimeLast=chimePrev=crowLast=crowPrev=dogLast=dogPrev=-1;
        for(int i=0;i<SlotTable;i++)
        {
            swingSlot[i]=staggerSlot[i]=-1;
            swingPrev[i]=tuckPrev[i]=staggerPrev[i]=hurtCool[i]=0f;
        }
        for(int i=0;i<EchoCount;i++){ echoClip[i]=null; echoLeft[i]=echoGain[i]=0f; echoPitch[i]=1f; echoCutoff[i]=22000f; }
        flatNext=0;
    }

    void ResetAmbientTimers()
    {
        ambientTimer=Random.Range(9f,15f);
        sparrowTimer=Random.Range(1.0f,1.8f);
        dogTimer=Random.Range(16f,30f);
        dogAgainTimer=-1f;
    }

    // Hide() resets the audio state (the root, and the ambience on it, goes inactive).
    void AudioReset()
    {
        shotFrame=reloadFrame=-1;
        ambientTimer=15f;
        ambientCycle=groanCount=playerStep=0;
        playerStride=0f;
        windGain=1f;
        audioAt=actor.position;
        if(ambience!=null) ambience.Stop();
        if(sound!=null) sound.Stop();
        if(siren!=null) siren.Stop();
        sirenTimer=Random.Range(25f,50f);
        if(nearby!=null) foreach(var voice in nearby) if(voice!=null) voice.Stop();
        if(flat!=null) for(int i=0;i<flat.Length;i++) if(flat[i]!=null) flat[i].Stop();
        indoors=false;
        if(reverb!=null) reverb.reverbPreset=AudioReverbPreset.Alley;
        if(ambienceMuffle!=null) ambienceMuffle.cutoffFrequency=22000f;
        boltDelay=threatDuck=0;
        if(ambience!=null) ambience.volume=windVolume*AmbienceLevel;
        ResetVariantHistory();
        ResetAmbientTimers();
        ResetEvents();
    }

    // T8.3: PlayNearby calls this before starting a one-shot; the further the emitter
    // is from the listener, the duller it sounds.
    void MixEmitter(int index,Vector3 position)
    {
        var muffle=nearbyMuffle!=null?nearbyMuffle[index]:null;
        if(muffle==null) return;
        float distance=Vector3.Distance(actor.position+Vector3.up*1.52f,position);
        float far=Mathf.Clamp01((distance-4.5f)/8f);
        var ear=actor.position+Vector3.up*1.52f;
        bool behindWall=distance>1 && Physics.Linecast(ear,position+Vector3.up*.12f,1,QueryTriggerInteraction.Ignore);
        muffle.cutoffFrequency=behindWall?1850f:Mathf.Lerp(20000f,1300f,far*(indoors?.7f:far));
    }

    // 2D one-shot on a pooled source so pitch / low-pass stay per-event (the shared
    // `sound` source keeps pitch 1 for hit/reload/hurt/chime).
    internal void PingCue()
    {
        if(bank!=null) PlayFlat(bank.Chime,.48f,1.12f,18000);
    }

    void PlayFlat(AudioClip clip,float volume,float pitch,float cutoff)
    {
        if(clip==null || flat==null) return;
        for(int n=0;n<flat.Length;n++)
        {
            int i=(flatNext+n)%flat.Length;
            if(flat[i].isPlaying) continue;
            flatNext=(i+1)%flat.Length;
            flat[i].clip=clip;
            flat[i].pitch=pitch;
            flat[i].volume=effectsGain*Mathf.Clamp01(volume);
            if(flatMuffle!=null) flatMuffle[i].cutoffFrequency=cutoff;
            flat[i].Play();
            return;
        }
        int k=flatNext;
        flatNext=(flatNext+1)%flat.Length;
        flat[k].clip=clip;
        flat[k].pitch=pitch;
        flat[k].volume=effectsGain*Mathf.Clamp01(volume);
        if(flatMuffle!=null) flatMuffle[k].cutoffFrequency=cutoff;
        flat[k].Play();
    }

    void ScheduleEcho(AudioClip clip,float delay,float gain,float pitch,float cutoff)
    {
        if(clip==null || delay<=0f) return;
        for(int i=0;i<EchoCount;i++)
        {
            if(echoLeft[i]>0f) continue;
            echoClip[i]=clip;
            echoLeft[i]=delay;
            echoGain[i]=gain;
            echoPitch[i]=pitch;
            echoCutoff[i]=cutoff;
            return;
        }
    }

    void DrawAudio(NightWatch state,NightWatch.Walker closest,float dt,bool fired)
    {
        if(bank==null) return;
        if(!ambience.isPlaying && root.gameObject.activeInHierarchy) ambience.Play();

        // --- T8.3: indoor/outdoor reverb and muffled ambience; wind drops in lee/shelter ---
        bool inside=Indoors(actor.position);
        bool sheltered=inside || Sheltered(actor.position);
        indoors=inside;
        bool nave=inside && actor.position.y<NaveTrusses && InChurch(actor.position);
        var space=!inside?AudioReverbPreset.Alley:nave?AudioReverbPreset.StoneCorridor:
            NightWatch.InsideHall(actor.position)?AudioReverbPreset.Hallway:AudioReverbPreset.Room;
        if(reverb!=null && reverb.reverbPreset!=space) reverb.reverbPreset=space;
        ambienceMuffle.cutoffFrequency=Mathf.Lerp(ambienceMuffle.cutoffFrequency,inside?1450f:21000f,1-Mathf.Exp(-8*dt));
        if(boltDelay>0 && (boltDelay-=dt)<=0)
            PlayFlat(bank.Bolt,.29f,ReloadPitch(gearIndex)*Random.Range(.97f,1.03f),16000);
        threatDuck=Mathf.Max(0,threatDuck-dt);
        float windTarget=(inside?.55f:(sheltered?.72f:1f))*(1-.38f*Mathf.Clamp01(threatDuck*2));
        if(windGain!=windTarget)
        {
            windGain=Mathf.MoveTowards(windGain,windTarget,dt*.5f);
            ambience.volume=windVolume*AmbienceLevel*windGain;
        }

        // --- outdoor slap-back / reverb tail taps become due at their distance-scaled delay ---
        for(int i=0;i<EchoCount;i++)
        {
            if(echoLeft[i]<=0f) continue;
            echoLeft[i]-=dt;
            if(echoLeft[i]>0f) continue;
            var clip=echoClip[i];
            echoClip[i]=null;
            PlayFlat(clip,echoGain[i],echoPitch[i],echoCutoff[i]);
        }

        // Count confirmed kills independently of trigger frames, including delayed guest hits.
        if(state.Cleared>cleared && cleared>=0 && state.Cleared-cleared<=24)
            PlayFlat(bank.Chime,.19f,state.KillLabel=="HEADSHOT"?1.9f:1.55f,13500);
        // --- weapon: layered gunshot, meaty hit or kill crack ---
        // Online the gun sounds at once and the hit follows when the host has seen it.
        if(fired){AudioShot(state.Packed);sinceShot=0;}
        else sinceShot+=dt;
        if(sinceShot<.6f && state.MeleeTime<=0)
        {
            if(state.Cleared>cleared && cleared>=0) AudioKill();
            else if(state.Hit>heardHit) Flat("hit_flesh",.42f);
        }
        heardHit=state.Hit;

        // --- reload foley: magazine out on start, magazine in + bolt as it finishes ---
        if(state.Reload>lastReload) AudioReload(false);
        else if(lastReload>.34f && state.Reload<=.34f) AudioReload(true);

        // --- hurt: the old low thump-thump heartbeat read as a drum and is no longer
        // played. SoundBank.Heartbeat is a short breathy gasp; HurtSets holds the CC0
        // recorded hurt grunts, chosen without immediate repeats.
        if(state.Hurt>previousHurt)
            sound.PlayOneShot(PickSpread(bank.HurtSets,bank.Heartbeat,ref hurtLast,ref hurtPrev),.7f);
        previousHurt=state.Hurt;

        // --- rounds, doors, perks, boards, power-ups, equipment and the ambient loops ---
        EventAudio(state,inside,dt);

        // --- walker events: swing-start snarls, stagger hurt grunts, closest groan ---
        NightWatch.Walker near=null,nearSparrow=null,nearPig=null,eater=null;
        float nearSq=16f*16f,nearSparrowSq=784f,nearPigSq=400f,eaterSq=225f;
        for(int i=0;i<state.Enemies.Count;i++)
        {
            var e=state.Enemies[i];
            float sq=(actor.position-e.PoseOrigin).sqrMagnitude;
            if(e.attack==NightWatch.Attack.Eat && sq<eaterSq && Random.value<.7f){ eaterSq=sq; eater=e; }
            if(!e.sparrow && !e.pig && sq<nearSq && e.age>.65f){ nearSq=sq; near=e; }
            int at=e.slot&(SlotTable-1);
            if(swingSlot[at]!=e.slot)
            {
                swingSlot[at]=e.slot;
                staggerSlot[at]=e.slot;
                swingPrev[at]=tuckPrev[at]=0f;
                staggerPrev[at]=0f;
                hurtCool[at]=0f;
                // Lightning lets each of them out of the clouds.
                if(e.sparrow && sq<1600f)
                    Carry(bank.Pick("sparrow_spawn"),e.PoseOrigin,.55f,Random.Range(.92f,1.06f),44);
                // The whole sty is heard as he comes in at the gate.
                else if(e.farmer) Carry(bank.Pick("pig_call"),e.position+Vector3.up,.9f,Random.Range(.96f,1.03f),90);
                // Some of the sprinters scream as they break into a run.
                else if(e.runner && !e.pig && sq<196f && e.slot%3==0)
                    Near("zombie_sprint",e.position+Vector3.up*1.5f,.6f*VoiceGain(Mathf.Sqrt(sq)),Random.Range(.92f,1.05f));
            }
            if(hurtCool[at]>0f) hurtCool[at]-=dt;
            float sw=e.swing;
            if(e.sparrow)
            {
                if(sq<nearSparrowSq && e.age>.65f){ nearSparrowSq=sq; nearSparrow=e; }
                // The scream when it folds its wings is the warning to look up and step aside.
                if(e.vault>.08f && tuckPrev[at]<=.08f && sq<900f)
                {
                    threatDuck=.8f;
                    Carry(bank.Pick("sparrow_dive"),e.PoseOrigin,.95f,Random.Range(.95f,1.06f),34);
                }
                tuckPrev[at]=e.vault;
                // The end of the dive, hit or miss, right past the face.
                if(sw<=.46f && swingPrev[at]>.46f && sq<144f)
                    Near("sparrow_strike",e.PoseOrigin,.85f*VoiceGain(Mathf.Sqrt(sq)),Random.Range(.94f,1.06f));
                swingPrev[at]=sw;
                float hs=e.stagger;
                if(hs>staggerPrev[at]+.02f && hurtCool[at]<=0f && sq<484f)
                {
                    hurtCool[at]=.35f;
                    Near("sparrow_hurt",e.PoseOrigin,.62f*VoiceGain(Mathf.Sqrt(sq)),Random.Range(.95f,1.1f));
                }
                staggerPrev[at]=hs;
                continue;
            }
            if(e.pig)
            {
                if(sq<nearPigSq && e.age>.65f){ nearPigSq=sq; nearPig=e; }
                PigAudio(e,at,Mathf.Sqrt(sq));
                continue;
            }
            // NightWatch starts a swing by setting swing=.84 from zero; the first draw
            // frame sees that rising edge. Snarl only in hearing range (~16 m).
            if(sw>swingPrev[at] && swingPrev[at]<=.001f && sw>=.55f && sq<256f)
            {
                float d=Mathf.Sqrt(sq);
                threatDuck=.8f;
                if(e.attack==NightWatch.Attack.Thrust) Near("fork_thrust",e.position+Vector3.up*1.2f,.7f*VoiceGain(d),Random.Range(.95f,1.06f));
                float vol=.72f*VoiceGain(d)*(e.runner?1.08f:1f);
                PlayNearby(PickSpread(bank.AttackSets,bank.Voices[0],ref attackLast,ref attackPrev),
                    e.position+Vector3.up*1.5f,vol,PitchFor(e)*(e.runner?1.06f:1f));
            }
            swingPrev[at]=sw;
            // ResolveHit resets stagger to .19; a rise means the walker was struck.
            float st=e.stagger;
            if(st>staggerPrev[at]+.02f && hurtCool[at]<=0f && sq<225f)
            {
                hurtCool[at]=.35f;
                float d=Mathf.Sqrt(sq);
                PlayNearby(PickSpread(bank.ZombieHurtSets,bank.Voices[2],ref zombieHurtLast,ref zombieHurtPrev),
                    e.position+Vector3.up*1.42f,VoiceGain(d)*.62f,
                    PitchFor(e)*(e.runner?1.05f:1f)*Random.Range(.96f,1.05f));
            }
            staggerPrev[at]=st;
        }

        // --- zombie voices: 1.45-2.35 s cadence, no immediate variant repeats,
        // quieter with distance; closest walker within 16 m gets the groan ---
        voiceTimer-=dt;
        if(voiceTimer<=0 && near!=null)
        {
            int g=groanCount++;
            float d=Mathf.Sqrt(nearSq);
            float vol=.64f*VoiceGain(d)*(near.runner?1.05f:1f);
            PlayNearby(PickSpread(bank.VoiceSets,bank.Voices[g&3],ref voiceLast,ref voicePrev),
                near.position+Vector3.up*1.48f,vol,
                PitchFor(near)*(near.runner?1.08f:1f)+Random.Range(-.04f,.04f));
            voiceTimer=Random.Range(1.45f,2.35f)*(near.runner?.85f:1f);
        }
        // --- the nearest hell mus within 28 m calls now and then ---
        if(nearSparrow!=null)
        {
            sparrowTimer-=dt;
            if(sparrowTimer<=0)
            {
                float d=Mathf.Sqrt(nearSparrowSq);
                Near("sparrow_chirp",nearSparrow.PoseOrigin,.8f*VoiceGain(d),
                    Random.Range(.92f,1.04f)+.02f*(nearSparrow.slot%3));
                sparrowTimer=Random.Range(1.3f,2.6f);
            }
        }
        // --- and so does the nearest pig that has no plans ---
        if(nearPig!=null)
        {
            pigTimer-=dt;
            if(pigTimer<=0)
            {
                if(nearPig.swing<=0) Near("pig_grunt",nearPig.position+Vector3.up*.6f,.8f*VoiceGain(Mathf.Sqrt(nearPigSq)),Random.Range(.92f,1.05f)-.03f*(nearPig.slot%3));
                pigTimer=Random.Range(1.1f,2.4f);
            }
        }
        // --- beaks and teeth in the mussenvoer ---
        feedTimer-=dt;
        if(eater!=null && feedTimer<=0)
        {
            Near(eater.sparrow?"feed_peck":"feed_chew",eater.position+Vector3.up*(eater.sparrow?0:.7f),
                .8f*VoiceGain(Mathf.Sqrt(eaterSq)),Random.Range(.92f,1.1f));
            feedTimer=Random.Range(.24f,.46f);
        }

        // --- T8.4: player footsteps at VillageWalk's stride rate (stride += step*2.4),
        // subtle against the gunshots ---
        var deltaStep=actor.position-audioAt;
        float travelled=new Vector2(deltaStep.x,deltaStep.z).magnitude;
        audioAt=actor.position;
        if(travelled>2f){playerStride=0f;travelled=0f;}   // teleport or mode switch
        playerStride+=travelled*2.4f;
        int step=Mathf.FloorToInt(playerStride/Mathf.PI);
        if(step>playerStep)
        {
            int sf=SurfaceIndex(actor.position);
            bool wading=Wading.Wet(actor.position);
            PlayNearby(wading?bank.Pick("step_water"):PickSpread(bank.StepSets[sf],bank.Steps[sf],ref stepLast[sf],ref stepPrev[sf]),
                actor.position+actor.right*((step&1)==0?.14f:-.14f),
                (wading?.29f:.145f)*(runSprint?1.35f:1)*Random.Range(.92f,1.04f),
                (runSprint?1.03f:.96f)+.035f*(step&1)+Random.Range(-.025f,.025f));
        }
        playerStep=step;

        // --- T8.1: distant crows and dogs with varied timing/pitch ---
        ambientTimer-=dt;
        if(ambientTimer<=0)
        {
            ambientCycle++;
            PlayFlat(PickSpread(bank.CrowSets,bank.Crow,ref crowLast,ref crowPrev),
                Random.Range(.055f,.085f)*(inside?.65f:1f),Random.Range(.94f,1.08f),inside?2200f:9000f);
            ambientTimer=Random.Range(9f,22f);
        }
        if(dogTimer>0f && !state.SparrowRound)
        {
            dogTimer-=dt;
            if(dogTimer<=0f)
            {
                PlayFlat(PickSpread(bank.DogSets,bank.Dog,ref dogLast,ref dogPrev),
                    Random.Range(.05f,.085f)*(inside?.6f:1f),Random.Range(.94f,1.08f),inside?1800f:6000f);
                dogTimer=Random.Range(17f,41f);
                if(Random.value<.35f) dogAgainTimer=Random.Range(1.1f,2.1f);
            }
        }
        if(dogAgainTimer>0f)
        {
            dogAgainTimer-=dt;
            if(dogAgainTimer<=0f)
                PlayFlat(PickSpread(bank.DogSets,bank.Dog,ref dogLast,ref dogPrev),
                    Random.Range(.035f,.065f)*(inside?.55f:1f),Random.Range(.90f,1.05f),inside?1500f:4500f);
        }
        FarSirens(dt,inside);

    }

    // Random recorded variant for the role, avoiding an immediate repeat (and the
    // previous pick when the role has 3+ variants); falls back to the synth clip.
    static AudioClip PickSpread(AudioClip[] set,AudioClip fallback,ref int last,ref int prev)
    {
        if(set==null || set.Length==0){ last=prev=-1; return fallback; }
        int n=set.Length;
        if(n==1){ last=prev=0; return set[0]!=null?set[0]:fallback; }
        int pick=UnityEngine.Random.Range(0,n);
        for(int tries=0;tries<6 && (pick==last || (n>2 && pick==prev));tries++)
            pick=UnityEngine.Random.Range(0,n);
        if(pick==last || (n>2 && pick==prev)) pick=(last+1)%n;
        prev=last;
        last=pick;
        var clip=set[pick];
        return clip!=null?clip:fallback;
    }

    // The farmer has the deepest voice of all.
    static float PitchFor(NightWatch.Walker e)=>e.farmer?.62f:PitchForSlot(e.slot,e.runner);
    static float PitchForSlot(int slot,bool runner)=>(.72f+.087f*(slot%6))*(runner?1.12f:1f);

    // Distance gain for voices/snarls/grunts: full inside 2.5 m, .28 at 14.5 m+.
    static float VoiceGain(float distance)=>Mathf.Lerp(1f,.28f,Mathf.Clamp01((distance-2.5f)/12f));

    // --- SoundBank event points. DrawAudio already fires these; the WS-4 hooks in
    // WatchView.Hooks.cs may stay empty or call AudioShot / AudioReload (same frame is
    // de-duplicated, so wiring both is harmless).
    // An upgraded gun sounds clearly higher.
    const float PackedPitch=1.22f;
    float sinceShot=9,heardHit;
    void AudioKill()
    {
        Flat("hit_flesh",.5f);
        // A guest only receives the award, and 100 (200 doubled) is always a headshot.
        if(LastHitHead || fxState!=null && (fxState.Award==100 || fxState.Award==200)) Flat("headshot",.42f);
    }
    void AudioShot(bool packed)
    {
        if(bank==null || shotFrame==Time.frameCount) return;
        shotFrame=Time.frameCount;
        int gun=gearIndex>=0 && gearIndex<bank.Guns.Length?gearIndex:0;
        float pitch=SoundBank.GunPitch[gun]*(packed?PackedPitch:1f);
        var clip=PickSpread(bank.GunSets[gun],bank.Guns[gun],ref gunLast[gun],ref gunPrev[gun]);
        // The sniper's own clip already carries a long tail; slap-back taps on top read as a second shot.
        bool sniper=SoundBank.IsSniper(gun);
        PlayFlat(clip,GunLevel*SoundBank.GunGain[gun]*(indoors?.86f:1f),pitch+Random.Range(-.02f,.02f),indoors?14500f:22000f);
        if(indoors && clip!=null && !sniper)
        {
            // In the nave the far wall answers later, with a much darker second return.
            bool nave=actor.position.y<NaveTrusses && InChurch(actor.position);
            ScheduleEcho(clip,nave?.063f:.032f,nave?.078f:.055f,pitch*.98f,nave?2900f:3800f);
            if(nave) ScheduleEcho(clip,.138f,.032f,pitch*.94f,1450f);
        }
        // Pack-a-Punched guns carry an electric discharge over the report.
        if(packed)
        {
            float accent=NightWatch.Catalogue[gun].Class switch {
                NightWatch.WeaponClass.Sniper or NightWatch.WeaponClass.Shotgun=>.78f,
                NightWatch.WeaponClass.Smg or NightWatch.WeaponClass.Pistol=>1.2f,_=>1f};
            PlayFlat(bank.Pick("gun_packed"),GunLevel*.78f,accent*Random.Range(.97f,1.04f),indoors?9000f:16000f);
        }
        // Outdoor slap-back / diffuse tail only outside: delay grows, level and
        // brightness fall as the shooter gets farther from nearby reflecting walls.
        if(!indoors && clip!=null && !sniper)
        {
            float reach=ReflectorDistance(actor.position);
            float far=Mathf.Clamp01((reach-2.5f)/22f);
            float delay=Mathf.Lerp(.055f,.17f,far);
            float tapGain=GunLevel*SoundBank.GunGain[gun]*Mathf.Lerp(.26f,.07f,far);
            float cutoff=Mathf.Lerp(4200f,900f,far);
            ScheduleEcho(clip,delay,tapGain,pitch*.97f,cutoff);
            ScheduleEcho(clip,delay*2.15f+.025f,tapGain*.42f,pitch*.92f,cutoff*.65f);
        }
    }

    void AudioReload(bool done)
    {
        if(bank==null || reloadFrame==Time.frameCount) return;
        reloadFrame=Time.frameCount;
        // The Cinder feeds one shell at a time, so each start is a shell and nothing drops out.
        bool tube=gearIndex==2;
        float pitch=ReloadPitch(gearIndex)+Random.Range(-.015f,.015f);
        if(done)
        {
            if(!tube) PlayFlat(bank.MagIn,.4f,pitch,20000);
            else if(fxState!=null && fxState.Ammo+1<fxState.Capacity && fxState.Reserve>1) return;
            // A fresh power cell hums up to strength. There is no bolt to rack.
            if(IsBoltGun(gearIndex)) PlayFlat(bank.Pick("ray_charge"),.5f,1,20000);
            else if(IsWindGun(gearIndex)) PlayFlat(bank.Pick("wind_charge"),.5f,1,20000);
            else boltDelay=tube?.4f:.13f;
        }
        else if(tube) PlayFlat(bank.Pick("reload_shell"),.5f,pitch,20000);
        else PlayFlat(bank.MagOut,.34f,pitch,20000);
    }

    // Small guns click, big ones clunk.
    static float ReloadPitch(int gun)=>SoundBank.RosterClass(gun) switch
    {
        SoundBank.GunClass.Pistol=>1.09f, SoundBank.GunClass.Smg=>1.04f, SoundBank.GunClass.Lmg=>.84f,
        SoundBank.GunClass.Shotgun=>.94f, SoundBank.GunClass.Heavy=>.9f, SoundBank.GunClass.Sniper=>.88f, _=>1f
    };

    // Another survivor's gun: spatial up close, a dull report across the village.
    internal void PartnerShot(int gun,Vector3 muzzle,bool packed)
    {
        if(bank==null || gun<0 || gun>=bank.GunSets.Length) return;
        var clip=PickSpread(bank.GunSets[gun],bank.Guns[gun],ref partnerLast,ref partnerPrev);
        Carry(clip,muzzle,.55f*SoundBank.GunGain[gun],SoundBank.GunPitch[gun]*(packed?PackedPitch:1f)*Random.Range(.98f,1.02f),75);
        if(packed) Near("gun_packed",muzzle,.4f);
    }
    int partnerLast=-1,partnerPrev=-1;

    // T8.4: zombie footsteps from Hollow.Stepped (called in the Draw enemy loop where
    // PlayNearby(scuff,...) was); runners are louder and higher. Audible only within
    // ~12 m, falling off quickly towards that edge.
    // One wing at a time: a whole flock would use up every voice.
    void AudioWing(NightWatch.Walker e,float distance)
    {
        if(bank==null || Time.time<wingAt) return;
        wingAt=Time.time+.13f;
        Near("sparrow_wing",e.PoseOrigin,.62f*Mathf.Lerp(1,.2f,Mathf.Clamp01((distance-3)/18)),.92f+.05f*(e.slot%4)+Random.Range(-.03f,.03f));
    }

    // The snort and the scraping hoof are the warning; the squeal says that it comes.
    void PigAudio(NightWatch.Walker e,int at,float distance)
    {
        var mouth=e.position+Vector3.up*.6f;
        bool charges=e.attack==NightWatch.Attack.Charge;
        float now=e.swing,was=swingPrev[at];
        if(charges)
        {
            if(now>2 && was<=2 && distance<26)
            {
                threatDuck=.8f;
                Carry(bank.Pick("pig_scrape"),mouth,.9f,Random.Range(.95f,1.05f),30);
            }
            else if(now<=2 && now>1 && was>2 && distance<30)
            {
                threatDuck=.8f;
                Carry(bank.Pick("pig_charge"),mouth,.95f,Random.Range(.95f,1.06f),36);
            }
            // Its run ends against a wall.
            else if(now<=1 && now>.5f && was>1 && distance<24) Near("pig_ram",mouth,.9f*VoiceGain(distance),Random.Range(.94f,1.05f));
        }
        else if(now>was && was<=.001f && now>=.55f && distance<16)
        {
            threatDuck=.8f;
            Near("pig_hurt",mouth,.7f*VoiceGain(distance),Random.Range(.72f,.8f));
        }
        swingPrev[at]=now;
        float st=e.stagger;
        if(st>staggerPrev[at]+.02f && hurtCool[at]<=0 && distance<18)
        {
            hurtCool[at]=.4f;
            Near("pig_hurt",mouth,.66f*VoiceGain(distance),Random.Range(.94f,1.08f));
        }
        staggerPrev[at]=st;
    }

    // Trotting and galloping hooves. The run of a charging pig is heard first.
    void AudioHoof(NightWatch.Walker e,float distance)
    {
        if(bank==null || !e.Runs && Time.time<hoofAt) return;
        hoofAt=Time.time+.09f;
        Near("pig_hoof",e.position,(e.Runs?.85f:.4f)*Mathf.Lerp(1,.16f,Mathf.Clamp01((distance-2)/18)),(e.Runs?.92f:1.12f)+Random.Range(-.05f,.05f));
    }
    float hoofAt,pigTimer;

    void AudioFootstep(Vector3 position,int slot,bool runner,bool partner=false,bool enemy=false)
    {
        if(bank==null) return;
        float distance=Vector3.Distance(actor.position,position);
        float reach=runner?(partner?23:16):12;
        if(distance>reach) return;
        float gain=Mathf.Lerp(1f,.12f,Mathf.InverseLerp(2,reach,distance));
        // Enemy steps keep the same spatial falloff and wall filter as squad steps.
        float volume=enemy?(runner?.88f:.48f):partner?(runner?.58f:.25f):(runner?.39f:.20f);
        float pitch=runner?.98f+.03f*(slot%3):.84f+.055f*(slot%6);
        int sf=SurfaceIndex(position);
        bool wading=Wading.Wet(position);
        PlayNearby(wading?bank.Pick("step_water"):PickSpread(bank.StepSets[sf],bank.Steps[sf],ref zombieStepLast[sf],ref zombieStepPrev[sf]),
            position,volume*gain*(wading?1.5f:1f),pitch);
    }

    // Bullet impacts on the world. Callers only know masonry from the rest, so anything
    // else is soil at ground level and timber above it.
    void AudioImpact(Vector3 position,bool stone)
    {
        if(bank==null) return;
        Near(stone?"impact_stone":position.y<.3f?"impact_dirt":"impact_wood",position,.42f,.94f+.05f*(channel%3));
    }

    // --- T8.3: indoor volumes. Copied from Aftermath.Indoor() in Aftermath.cs (WS-3),
    // whose members are private — keep the numbers in sync with it.
    //   House rooms (Editor/House.cs): living room x 9.27..19.25, z -27.45..-14.95;
    //   kitchen x 19.25..27.36, z -22.24..-13.6; eave y 3.6.
    //   Church nave/tower in its oriented frame (NightWatch.ChurchOrigin/Nave/Aisle),
    //   compact village and survey origin (29.9, 0, 143.02): a -2.2..35.6, c +-5.6, y < 9.5.
    //   Mill ground floor (Editor/MillInterior.cs): octagon radius 4 round (-42.35,0,-58.1), y < 2.7.
    const float HouseWest=9.2f,HouseSplit=19.3f,HouseEast=27.45f,HouseEave=3.6f;
    const float LivingSouth=-27.55f,LivingNorth=-14.9f,KitchenSouth=-22.3f,KitchenNorth=-13.55f;
    const float NaveRear=-2.2f,NaveFront=35.6f,NaveHalfWidth=5.6f,NaveTrusses=9.5f;
    static readonly Vector3 SurveyNaveOrigin=new(29.9f,0,143.02f);
    static readonly Vector3 MillCentre=new(-42.35f,0,-58.1f);
    const float MillRadius=4.0f,MillCeiling=2.7f;

    static bool InChurch(Vector3 p)=>InChurchRange(p,0f);

    static bool InChurchRange(Vector3 p,float margin)
    {
        var d=p-NightWatch.ChurchOrigin;
        float a=Vector3.Dot(d,NightWatch.Nave),c=Vector3.Dot(d,NightWatch.Aisle);
        if(a>NaveRear-margin && a<NaveFront+margin && c>-NaveHalfWidth-margin && c<NaveHalfWidth+margin) return true;
        d=p-SurveyNaveOrigin;
        a=Vector3.Dot(d,NightWatch.Nave);
        c=Vector3.Dot(d,NightWatch.Aisle);
        return a>NaveRear-margin && a<NaveFront+margin && c>-NaveHalfWidth-margin && c<NaveHalfWidth+margin;
    }

    internal static bool Indoors(Vector3 p)
    {
        if(NightWatch.InsideHall(p)) return true;
        if(p.y<HouseEave)
        {
            if(p.x>HouseWest && p.x<HouseSplit && p.z>LivingSouth && p.z<LivingNorth) return true;
            if(p.x>=HouseSplit && p.x<HouseEast && p.z>KitchenSouth && p.z<KitchenNorth) return true;
        }
        else if(Upstairs.Inside(p) && p.y<Upstairs.Ceiling && !Upstairs.Exposed(p)) return true;
        if(p.y<NaveTrusses && InChurch(p)) return true;
        if(p.y<MillCeiling)
        {
            var m=Quaternion.Inverse(NightWatch.MillRotation)*(p-MillCentre);
            if(m.x>-MillRadius && m.x<MillRadius && m.z>-MillRadius && m.z<MillRadius) return true;
        }
        return false;
    }

    // Wind-sheltered ground: lee of the house walls/porch, the church's wall belt and
    // the mill's leeward apron (plus anything indoors, handled separately). Drops the
    // wind bed to 72 % instead of 55 % indoors.
    static bool Sheltered(Vector3 p)
    {
        if(p.y<HouseEave+1.2f && p.x>HouseWest-2.2f && p.x<HouseEast+2.2f
            && p.z>LivingSouth-2.2f && p.z<KitchenNorth+2.2f) return true;
        if(p.y<NaveTrusses+1.5f && InChurchRange(p,3f)) return true;
        if(p.y<MillCeiling+.8f)
        {
            var m=Quaternion.Inverse(NightWatch.MillRotation)*(p-MillCentre);
            if(m.x>-MillRadius-2.5f && m.x<MillRadius+2.5f && m.z>-MillRadius-2.5f && m.z<MillRadius+2.5f) return true;
        }
        return false;
    }

    // Distance to the nearest reflecting building surface (house, church, mill), clamped
    // to an open-field 30 m; drives the outdoor slap-back delay/level/brightness.
    static float ReflectorDistance(Vector3 p)
    {
        float dx=Mathf.Max(Mathf.Max(HouseWest-p.x,0f),p.x-HouseEast);
        float dz=Mathf.Max(Mathf.Max(LivingSouth-p.z,0f),p.z-KitchenNorth);
        float best=Mathf.Sqrt(dx*dx+dz*dz);
        var d=p-NightWatch.ChurchOrigin;
        float a=Vector3.Dot(d,NightWatch.Nave),c=Vector3.Dot(d,NightWatch.Aisle);
        float da=Mathf.Max(Mathf.Max(NaveRear-a,0f),a-NaveFront);
        float dc=Mathf.Max(Mathf.Max(-NaveHalfWidth-c,0f),c-NaveHalfWidth);
        best=Mathf.Min(best,Mathf.Sqrt(da*da+dc*dc));
        d=p-SurveyNaveOrigin;
        a=Vector3.Dot(d,NightWatch.Nave);
        c=Vector3.Dot(d,NightWatch.Aisle);
        da=Mathf.Max(Mathf.Max(NaveRear-a,0f),a-NaveFront);
        dc=Mathf.Max(Mathf.Max(-NaveHalfWidth-c,0f),c-NaveHalfWidth);
        best=Mathf.Min(best,Mathf.Sqrt(da*da+dc*dc));
        float mill=Vector3.Distance(new Vector3(p.x,0f,p.z),MillCentre)-MillRadius;
        best=Mathf.Min(best,Mathf.Max(0f,mill));
        return Mathf.Min(best,30f);
    }

    // Footstep surface at p, indexed like SoundBank.Surface: timber floors in the house
    // and mill, flagstones in the church, gravel round the mill and in the churchyard,
    // grass in the house gardens, cobbles/paving everywhere else.
    static int SurfaceIndex(Vector3 p)
    {
        if(Indoors(p)) return (int)(NightWatch.InsideHall(p) || p.y<NaveTrusses && InChurch(p)?SoundBank.Surface.Paving:SoundBank.Surface.Wood);
        var m=Quaternion.Inverse(NightWatch.MillRotation)*(p-MillCentre);
        if(m.x*m.x+m.z*m.z<196f) return (int)SoundBank.Surface.Gravel;
        if((p.x>54f && p.x<75f && p.z>31f && p.z<59f) || (p.x>65f && p.x<86f && p.z>141f && p.z<169f))
            return (int)SoundBank.Surface.Gravel;
        if((p.x>27.4f && p.x<45.5f && p.z>-27.5f && p.z<-13.25f)
            || (p.x>19.35f && p.x<27.35f && p.z>-27.4f && p.z<-22.4f))
            return (int)SoundBank.Surface.Grass;
        return (int)SoundBank.Surface.Paving;
    }
}
