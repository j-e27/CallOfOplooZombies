using UnityEngine;

// WS-8: audio realism. SoundBank (SoundBank.cs) synthesises every clip once; this
// partial owns the 24-voice spatial pool, the ambience bed, the indoor/outdoor
// reverb and every audio event that used to be a raw Tone() one-shot in Draw.
public sealed partial class WatchView
{
    // Gunshots play on the 2D `sound` source; the ambience bed sits 22 dB below them.
    const float GunLevel=.60f;
    const float AmbienceLevel=GunLevel*.0794f;
    const int VoiceCount=24;
    // Only the nearest voices carry an AudioLowPassFilter; the rest play unfiltered so the
    // audio thread runs 6 filter chains instead of 24.
    const int FilteredVoices=6;
    const float FilteredRange=7.5f;

    SoundBank bank;
    AudioLowPassFilter[] nearbyMuffle;
    AudioSource ambience;
    AudioLowPassFilter ambienceMuffle;
    AudioReverbFilter reverb;
    bool indoors;
    int shotFrame=-1,reloadFrame=-1;
    float ambientTimer=15f;
    int ambientCycle,groanCount,playerStep;
    float playerStride,lastMessageLeft;
    Vector3 audioAt;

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
        // Ambience bed: looping wind on the listener, 2D, -22 dB under the gunshots.
        ambience=root.gameObject.AddComponent<AudioSource>();
        ambience.clip=bank.Wind;
        ambience.loop=true;
        ambience.spatialBlend=0;
        ambience.playOnAwake=false;
        ambience.volume=AmbienceLevel;
        ambienceMuffle=ambience.gameObject.AddComponent<AudioLowPassFilter>();
        ambienceMuffle.cutoffFrequency=22000f;
        // Reverb lives on the camera that owns the AudioListener: Alley outdoors,
        // Room once the player is inside the house, church or mill (T8.3).
        if(player!=null && player.view!=null)
        {
            reverb=player.view.gameObject.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset=AudioReverbPreset.Alley;
        }
        indoors=false;
        audioAt=actor.position;
        clock.Stop();
        // The roster table in SoundBank follows the frozen catalogue order; flag drift.
        bool roster=NightWatch.Catalogue.Length==bank.Guns.Length;
        Debug.Log($"OPLOO audio ms={clock.Elapsed.TotalMilliseconds:0.0} synth={bank.SynthMs:0.0} voices={VoiceCount} filtered={FilteredVoices} "+
            $"clips={SoundBank.ClipCount} roster={NightWatch.Catalogue.Length}/{bank.Guns.Length} ok={roster}");
    }

    // Hide() resets the audio state (the root, and the ambience on it, goes inactive).
    void AudioReset()
    {
        shotFrame=reloadFrame=-1;
        ambientTimer=15f;
        ambientCycle=groanCount=playerStep=0;
        playerStride=0f;
        lastMessageLeft=0f;
        audioAt=actor.position;
        if(ambience!=null) ambience.Stop();
        indoors=false;
        if(reverb!=null) reverb.reverbPreset=AudioReverbPreset.Alley;
        if(ambienceMuffle!=null) ambienceMuffle.cutoffFrequency=22000f;
        if(ambience!=null) ambience.volume=AmbienceLevel;
    }

    // T8.3: PlayNearby calls this before starting a one-shot; the further the emitter
    // is from the listener, the duller it sounds.
    void MixEmitter(int index,Vector3 position)
    {
        var muffle=nearbyMuffle!=null?nearbyMuffle[index]:null;
        if(muffle==null) return;
        float distance=Vector3.Distance(actor.position+Vector3.up*1.52f,position);
        float far=Mathf.Clamp01((distance-4.5f)/8f);
        muffle.cutoffFrequency=Mathf.Lerp(20000f,1300f,far*(indoors?.7f:far));
    }

    // The single audio entry point in Draw, replacing the old PlayOneShot / PlayNearby
    // lines. Mirrors the old timers exactly (shots, cleared, lastReload, previousHurt,
    // voiceTimer) so the WS-4 hooks still see the same values on the next frame.
    void DrawAudio(NightWatch state,NightWatch.Walker closest,float dt)
    {
        if(bank==null) return;
        if(!ambience.isPlaying && root.gameObject.activeInHierarchy) ambience.Play();

        // --- T8.3: indoor/outdoor reverb and muffled ambience ---
        bool inside=Indoors(actor.position);
        if(inside!=indoors)
        {
            indoors=inside;
            if(reverb!=null) reverb.reverbPreset=inside?AudioReverbPreset.Room:AudioReverbPreset.Alley;
            ambienceMuffle.cutoffFrequency=inside?1200f:22000f;
            ambience.volume=AmbienceLevel*(inside?.55f:1f);
        }

        // --- weapon: layered gunshot, meaty hit or kill crack ---
        if(state.Shots>shots)
        {
            bool killed=state.Cleared>cleared;
            AudioShot(killed);
            if(!killed && state.Hit>0) sound.PlayOneShot(bank.HitFlesh,.42f);
        }

        // --- reload foley: magazine out on start, magazine in + bolt as it finishes ---
        if(state.Reload>lastReload) AudioReload(false);
        else if(lastReload>.34f && state.Reload<=.34f) AudioReload(true);

        // --- hurt: the old low thump-thump heartbeat read as a drum and is no longer
        // played. SoundBank.Heartbeat is now a short breathy gasp (non-tonal), kept so a
        // recorded hurt grunt/gasp can be wired here later. previousHurt is still tracked.
        if(state.Hurt>previousHurt) sound.PlayOneShot(Pick(bank.HurtSets,bank.Heartbeat),.7f);
        previousHurt=state.Hurt;

        // --- zombie voices: same 1.65-2.2 s cadence, four synth variants ---
        voiceTimer-=dt;
        if(voiceTimer<=0 && closest!=null)
        {
            int g=groanCount++;
            var voiceSet=(g%5==4 && bank.AttackSets!=null && bank.AttackSets.Length>0)?bank.AttackSets:bank.VoiceSets;
            PlayNearby(Pick(voiceSet,bank.Voices[g&3]),closest.position+Vector3.up*1.48f,.64f,
                (.72f+.087f*(closest.slot%6))*(closest.runner?1.12f:1f));
            voiceTimer=1.65f+.22f*(closest.slot%5);
        }

        // --- T8.4: player footsteps at VillageWalk's stride rate (stride += step*2.4) ---
        float travelled=Vector3.Distance(audioAt,actor.position);
        audioAt=actor.position;
        if(travelled>2f){playerStride=0f;travelled=0f;}   // teleport or mode switch
        playerStride+=travelled*2.4f;
        int step=Mathf.FloorToInt(playerStride/Mathf.PI);
        if(step>playerStep)
        {   int sf=SurfaceIndex(actor.position);
            PlayNearby(Pick(bank.StepSets[sf],bank.Steps[sf]),actor.position,.21f,.94f+.03f*(step%3)); }
        playerStep=step;

        // --- T8.1: distant crows, dogs and the church bell (bell every ~66 s) ---
        ambientTimer-=dt;
        if(ambientTimer<=0)
        {
            int slot=ambientCycle%6;
            ambientCycle++;
            if(slot==3) sound.PlayOneShot(Pick(bank.BellSets,bank.Bell),.16f);
            else if(slot==1 || slot==5) sound.PlayOneShot(Pick(bank.DogSets,bank.Dog),.085f);
            else sound.PlayOneShot(Pick(bank.CrowSets,bank.Crow),.08f);
            ambientTimer=8f+3f*(ambientCycle%3);
        }

        // --- pickup chime: Rewards.Notify(PrizeNames[kind]) when a drop is collected ---
        if(state.MessageLeft>lastMessageLeft && state.Message!=null
            && System.Array.IndexOf(NightWatch.PrizeNames,state.Message)>=0)
            sound.PlayOneShot(Pick(bank.ChimeSets,bank.Chime),.5f);
        lastMessageLeft=state.MessageLeft;

        shots=state.Shots;
        cleared=state.Cleared;
        lastReload=state.Reload;
    }

    // Random recorded variant for the role (falls back to the synth clip).
    static AudioClip Pick(AudioClip[] set,AudioClip fallback)
    {
        if(set!=null && set.Length>0)
        {
            var clip=set[set.Length==1?0:UnityEngine.Random.Range(0,set.Length)];
            if(clip!=null) return clip;
        }
        return fallback;
    }

    // --- SoundBank event points. DrawAudio already fires these; the WS-4 hooks in
    // WatchView.Hooks.cs may stay empty or call AudioShot / AudioReload (same frame is
    // de-duplicated, so wiring both is harmless).
    void AudioShot(bool killed)
    {
        if(bank==null || shotFrame==Time.frameCount) return;
        shotFrame=Time.frameCount;
        int gun=gearIndex>=0 && gearIndex<bank.Guns.Length?gearIndex:0;
        sound.PlayOneShot(Pick(bank.GunSets[gun],bank.Guns[gun]),GunLevel);
        if(killed)
        {
            sound.PlayOneShot(bank.HitFlesh,.5f);
            sound.PlayOneShot(bank.Headshot,.36f);
        }
    }

    void AudioReload(bool done)
    {
        if(bank==null || reloadFrame==Time.frameCount) return;
        reloadFrame=Time.frameCount;
        if(done)
        {
            sound.PlayOneShot(bank.MagIn,.4f);
            sound.PlayOneShot(bank.Bolt,.34f);
        }
        else sound.PlayOneShot(bank.MagOut,.34f);
    }

    // T8.4: zombie footsteps from Hollow.Stepped (called in the Draw enemy loop where
    // PlayNearby(scuff,...) was); runners are louder and higher.
    void AudioFootstep(Vector3 position,int slot,bool runner)
    {
        if(bank==null) return;
        float pitch=runner?.98f+.03f*(slot%3):.84f+.055f*(slot%6);
        int sf=SurfaceIndex(position);
        PlayNearby(Pick(bank.StepSets[sf],bank.Steps[sf]),position,runner?.36f:.22f,pitch);
    }

    // T8.1: bullet impacts on the world. Nothing calls this yet — the WS-4 hooks expose
    // no wall-hit event — so the lead/WS-7 can call AudioImpact(point, stone) from Fx
    // the frame a round strikes geometry.
    void AudioImpact(Vector3 position,bool stone)
    {
        if(bank==null) return;
        PlayNearby(stone?bank.ImpactStone:bank.ImpactSoft,position,.42f,.94f+.05f*(channel%3));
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

    static bool InChurch(Vector3 p)
    {
        var d=p-NightWatch.ChurchOrigin;
        float a=Vector3.Dot(d,NightWatch.Nave),c=Vector3.Dot(d,NightWatch.Aisle);
        if(a>NaveRear && a<NaveFront && c>-NaveHalfWidth && c<NaveHalfWidth) return true;
        d=p-SurveyNaveOrigin;
        a=Vector3.Dot(d,NightWatch.Nave);
        c=Vector3.Dot(d,NightWatch.Aisle);
        return a>NaveRear && a<NaveFront && c>-NaveHalfWidth && c<NaveHalfWidth;
    }

    static bool Indoors(Vector3 p)
    {
        if(p.y<HouseEave)
        {
            if(p.x>HouseWest && p.x<HouseSplit && p.z>LivingSouth && p.z<LivingNorth) return true;
            if(p.x>=HouseSplit && p.x<HouseEast && p.z>KitchenSouth && p.z<KitchenNorth) return true;
        }
        if(p.y<NaveTrusses && InChurch(p)) return true;
        if(p.y<MillCeiling)
        {
            var m=Quaternion.Inverse(NightWatch.MillRotation)*(p-MillCentre);
            if(m.x>-MillRadius && m.x<MillRadius && m.z>-MillRadius && m.z<MillRadius) return true;
        }
        return false;
    }

    // Footstep surface at p, indexed like SoundBank.Surface: timber floors in the house
    // and mill, flagstones in the church, gravel round the mill and in the churchyard,
    // grass in the house gardens, cobbles/paving everywhere else.
    static int SurfaceIndex(Vector3 p)
    {
        if(Indoors(p)) return (int)(p.y<NaveTrusses && InChurch(p)?SoundBank.Surface.Paving:SoundBank.Surface.Wood);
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
