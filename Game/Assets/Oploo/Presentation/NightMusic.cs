using UnityEngine;

// The score (tools/make_music.py). Beds loop and crossfade; night, battle and frenzy share
// tempo and length and start on the same DSP tick, so intensity can fade in at any moment.
// Stings are one-shots that duck the beds. Everything bypasses the camera's room reverb.
internal sealed class NightMusic
{
    internal enum Cue { Silent, Menu, Explore, Night, Sparrows, Over }
    const int Menu=0,Night=1,Battle=2,Frenzy=3,Sparrows=4,BedCount=5;
    static readonly string[] Files={"mus_menu","mus_night","mus_battle","mus_frenzy","mus_sparrows"};
    // Peak level at 100% music volume. Gunfire and voices stay well on top of this.
    const float Level=.62f;

    readonly AudioSource[] beds=new AudioSource[BedCount];
    readonly AudioLowPassFilter[] muffle=new AudioLowPassFilter[BedCount];
    readonly float[] fade=new float[BedCount];
    readonly AudioSource sting;
    Cue cue=Cue.Silent;
    float heat,duck=1,pauseGain=1,cutoff=22000,stingLeft,stingGain,volume;

    internal NightMusic(Transform parent)
    {
        for(int i=0;i<BedCount;i++)
        {
            beds[i]=Source(parent,Files[i]);
            beds[i].clip=Resources.Load<AudioClip>("Audio/"+Files[i]);
            beds[i].loop=true;
            muffle[i]=beds[i].gameObject.AddComponent<AudioLowPassFilter>();
            muffle[i].cutoffFrequency=cutoff;
        }
        sting=Source(parent,"Music sting");
    }

    static AudioSource Source(Transform parent,string name)
    {
        var source=new GameObject(name).AddComponent<AudioSource>();
        source.transform.SetParent(parent,false);
        source.playOnAwake=false;
        source.spatialBlend=0;
        source.priority=0;                    // never stolen by a burst of gunfire
        source.bypassListenerEffects=true;
        source.volume=0;
        return source;
    }

    internal void Sting(AudioClip clip,float gain=1)
    {
        if(clip==null) return;
        sting.Stop();
        sting.clip=clip;
        stingGain=gain;
        stingLeft=clip.length;
        sting.volume=volume*Level*gain;
        sting.Play();
    }

    internal void StopSting()
    {
        sting.Stop();
        stingLeft=0;
    }

    // Runs on unscaled time from LateUpdate. threat 0..1 is how much trouble the player is in,
    // hurt closes a low-pass over the score at critical health.
    internal void Tick(Cue next,float threat,bool paused,bool hurt,float musicVolume,AudioClip overClip,float dt)
    {
        dt=Mathf.Min(dt,.1f);
        volume=musicVolume;
        if(next!=cue)
        {
            if(next==Cue.Over) Sting(overClip,1.1f);
            // A restart has already queued its own round sting over the game-over music.
            else if(next==Cue.Menu || next==Cue.Explore || cue==Cue.Over && sting.clip==overClip) StopSting();
            if(next==Cue.Night) heat=0;
            cue=next;
        }
        stingLeft=Mathf.Max(0,stingLeft-dt);
        heat=Mathf.MoveTowards(heat,threat,dt*(threat>heat?.4f:.11f));
        duck=Mathf.MoveTowards(duck,stingLeft>.8f?.38f:1,dt*(stingLeft>.8f?3:.6f));
        pauseGain=Mathf.MoveTowards(pauseGain,paused?.4f:1,dt*2.5f);
        float open=hurt?750:paused?1600:22000;
        cutoff*=Mathf.Pow(open/cutoff,1-Mathf.Exp(-dt*5));

        bool night=cue==Cue.Night;
        float battle=night?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.5f,heat)):0;
        float frenzy=night?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.95f,heat)):0;
        Bed(Menu,cue==Cue.Menu?1:cue==Cue.Explore?.55f:cue==Cue.Over && stingLeft<=0?.5f:0,dt/2.2f);
        Bed(Night,night?1-.35f*battle:0,dt/1.8f);
        Bed(Battle,battle,dt/1.2f);
        Bed(Frenzy,frenzy*.9f,dt/1.2f);
        Bed(Sparrows,cue==Cue.Sparrows?1:0,dt/1.2f);
        // The three night layers run as one: start together, stop once all are silent.
        if(night)
        {
            if(!beds[Night].isPlaying || !beds[Battle].isPlaying || !beds[Frenzy].isPlaying)
            {
                double at=AudioSettings.dspTime+.12;
                for(int i=Night;i<=Frenzy;i++){beds[i].Stop();beds[i].PlayScheduled(at);}
            }
        }
        else if(fade[Night]+fade[Battle]+fade[Frenzy]<=0)
            for(int i=Night;i<=Frenzy;i++) if(beds[i].isPlaying) beds[i].Stop();
        Solo(Menu);
        Solo(Sparrows);
        for(int i=0;i<BedCount;i++)
        {
            beds[i].volume=fade[i]*duck*pauseGain*volume*Level;
            muffle[i].cutoffFrequency=cutoff;
        }
        sting.volume=stingGain*pauseGain*volume*Level;
    }

    void Bed(int i,float goal,float step)=>fade[i]=Mathf.MoveTowards(fade[i],goal,step);
    void Solo(int i)
    {
        if(fade[i]>0 && !beds[i].isPlaying) beds[i].Play();
        else if(fade[i]<=0 && beds[i].isPlaying) beds[i].Stop();
    }
}

public partial class VillageWalk
{
    NightMusic music;
    void BuildMusic()
    {
        var holder=new GameObject("Music").transform;
        holder.SetParent(transform.parent,false);
        music=new NightMusic(holder);
        watchView.Music=music;
    }
    void DriveMusic()
    {
        if(music==null) return;
        var cue=mode==Mode.Menu?NightMusic.Cue.Menu:mode==Mode.Walk?NightMusic.Cue.Explore:
            watch.Finished?NightMusic.Cue.Over:
            watch.giant.Fighting || watch.SparrowRound && watch.State==NightWatch.Phase.Wave?NightMusic.Cue.Sparrows:NightMusic.Cue.Night;
        bool playing=mode==Mode.Survive && !watch.Finished;
        // Every mode pauses alone; a party match keeps running behind its menu.
        bool hush=playing && (paused || squadMenu);
        music.Tick(cue,playing?watch.Threat(transform.position):0,hush,
            playing && !watch.Out && watch.Health>0 && watch.Health<=NightWatch.PlayerHealth/2,
            Value(Pref.Music)*.01f,watchView.OverSting,Time.unscaledDeltaTime);
    }
}

public sealed partial class NightWatch
{
    // How much trouble the player is in, 0..1, from the crowd around them, the size of the
    // horde, their health and the round. Reads state only, so guests hear the same score.
    internal float Threat(Vector3 player)
    {
        if(State!=Phase.Wave) return 0;
        if(Versus) return Out?.35f:Mathf.Lerp(.75f,.45f,Health/(float)PlayerHealth);
        float close=0;
        foreach(var e in active)
        {
            float d=(e.position-player).magnitude;
            close+=Mathf.InverseLerp(20,4,d)*(e.runner?1.35f:1);
        }
        float horde=active.Count/(float)ActiveCap;
        float wounded=1-Mathf.Clamp01(Health/(float)Mathf.Max(1,MaxHealth));
        return Mathf.Clamp01(close*.115f+horde*.3f+wounded*.25f+Mathf.Min(Round,20)*.009f);
    }
}
