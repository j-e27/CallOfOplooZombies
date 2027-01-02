using UnityEngine;
using System.Collections.Generic;

// Replay actors never move the transforms the host uses for hit detection.
public partial class VillageWalk
{
    struct ReplayPose
    {
        internal float time,yaw,pitch,reload,melee;
        internal Vector3 position;
        internal int life,gun,mod,pose,shots;
        internal byte flags;
        internal bool dead;

        internal void Show(OplooParty.Member actor,ReplayPose next,float at)
        {
            float t=life==next.life && (position-next.position).sqrMagnitude<16?
                Mathf.InverseLerp(time,next.time,at):0;
            actor.position=Vector3.Lerp(position,next.position,t);
            actor.yaw=Mathf.LerpAngle(yaw,next.yaw,t);
            actor.pitch=Mathf.LerpAngle(pitch,next.pitch,t);
            actor.outOfPlay=dead;actor.gun=gun;actor.mod=mod;actor.pose=pose;
            actor.shots=shots;actor.weaponFlags=flags;actor.reload=reload;actor.melee=melee;
        }
    }
    sealed class Film
    {
        // Four seconds of history and three of ongoing play during the death camera.
        const int Capacity=320;
        readonly ReplayPose[] frames=new ReplayPose[Capacity];
        int index,count;
        internal readonly OplooParty.Member actor=new();
        ReplayPose Back(int n)=>frames[(index+Capacity-1-n)%Capacity];
        internal void Record(OplooParty.Member p,float now,bool force)
        {
            if(!force && count>0 && now-Back(0).time<.025f) return;
            frames[index]=new ReplayPose{time=now,position=p.position,yaw=p.yaw,pitch=p.pitch,
                life=p.respawns,dead=p.outOfPlay,gun=p.gun,mod=p.mod,pose=p.pose,shots=p.shots,
                flags=p.weaponFlags,reload=p.reload,melee=p.melee};
            index=(index+1)%Capacity;
            count=Mathf.Min(count+1,Capacity);
        }
        internal float Start(float end)
        {
            int n=0;
            while(n+1<count && Back(n).time>end-4 && Back(n+1).life==Back(0).life && !Back(n+1).dead) n++;
            return Mathf.Max(end-4,Back(n).time);
        }
        internal bool Seek(float time)
        {
            if(count==0 || time<Back(count-1).time) return false;
            int n=0;
            while(n+1<count && Back(n).time>time) n++;
            Back(n).Show(actor,Back(Mathf.Max(0,n-1)),time);
            return true;
        }
    }
    readonly Dictionary<OplooParty.Member,Film> films=new();
    OplooParty.Member replayEye;
    int replayVictim,replayCause;
    bool replayHead,finalShown,deathShown;
    float replayStart,replayEnd,replayAt,replayDuration,replayProgress;
    int replayFrame=-1;

    void EndReplay()
    {
        if(replayEye==null) return;
        foreach(var pair in films)
        {
            var live=pair.Key;
            if(live.model) live.model.gameObject.SetActive(live!=party.Local || watch.Out && !watch.Finished);
            if(pair.Value.actor.model) pair.Value.actor.model.gameObject.SetActive(false);
        }
        replayEye=null;spectating=null;spectatorGun=null;
        watchView.ChangeEyes(watch.Shots);
        aimProgress=0;
        if(watch.Finished)
        {
            AimView(false,1);
            watchView.HideHands();
        }
    }
    void ClearFilms()
    {
        EndReplay();
        foreach(var film in films.Values) if(film.actor.model) Destroy(film.actor.model.gameObject);
        films.Clear();
        deathShown=finalShown=false;
    }
    bool PlayKillcam()
    {
        if(!watch.Versus) return false;
        if(replayFrame==Time.frameCount) return replayEye!=null;
        replayFrame=Time.frameCount;
        bool final=watch.Finished;
        if(!watch.Out) deathShown=false;
        bool start=final?!finalShown:watch.Out && !deathShown;
        if(start || !watch.Out && !final) EndReplay();
        float now=Time.unscaledTime;
        if(!final || start)
        {
            foreach(var p in party.people)
            {
                if(!films.TryGetValue(p,out var film)) films.Add(p,film=new Film());
                film.Record(p,now,start);
            }
        }
        if(start)
        {
            if(final) finalShown=true;else deathShown=true;
            int by=final?watch.finalBy:watch.HitFrom;
            var killer=party.people.Find(p=>p.slot==by);
            if(killer==null) return false;
            replayStart=films[killer].Start(now);
            if(now-replayStart<.05f) return false;
            replayEnd=replayAt=now;
            replayDuration=Mathf.Min(now-replayStart,final?4:Mathf.Max(.1f,watch.Bleed-.75f));
            replayVictim=final?watch.finalOf:party.Local.slot;
            replayCause=final?watch.finalGun:watch.lethalWeapon;
            replayHead=final?watch.finalHead:watch.lethalHead;
            spectating=killer;
            replayEye=films[killer].actor;
            spectatorGun=NightWatch.SpectatorWeapon();
            aimProgress=0;
        }
        if(replayEye==null) return false;
        if(final && now-replayAt>replayDuration+.85f){EndReplay();return false;}
        replayProgress=Mathf.Clamp01((now-replayAt)/replayDuration);
        float at=Mathf.Lerp(replayStart,replayEnd,replayProgress);
        float dt=Time.unscaledDeltaTime;
        films[spectating].Seek(at);
        // A Gun Game promotion happens on the same tick as the hit.
        if(replayProgress>=1 && watch.Mode==NightWatch.Contest.GunGame && replayCause<NightWatch.Catalogue.Length)
            replayEye.gun=replayCause;
        foreach(var p in party.people)
        {
            if(p.model) p.model.gameObject.SetActive(false);
            if(p==spectating || !films.TryGetValue(p,out var film)) continue;
            var actor=film.actor;
            bool wasDead=actor.outOfPlay;
            if(!film.Seek(at))
            {
                if(actor.model) actor.model.gameObject.SetActive(false);
                continue;
            }
            if(!actor.model)
            {
                actor.slot=p.slot;
                actor.model=new GameObject("Replay "+p.slot).transform;
                actor.model.position=actor.position;
                actor.rig=new WatchView.PartnerRig(watchView,actor.model,Tint(p),p.slot);
            }
            actor.model.gameObject.SetActive(true);
            actor.model.SetPositionAndRotation(actor.position,Quaternion.Euler(0,actor.yaw,0));
            if(!wasDead && actor.outOfPlay && p.slot==replayVictim)
                actor.rig.Killed(replayEye.position,replayCause,replayHead);
            actor.rig.Draw(actor,dt,false,!Mate(p),true);
        }
        if(start) watchView.ChangeEyes(replayEye.shots);
        spectatorGun.FollowWeapon(replayEye,dt);
        bool run=(replayEye.pose&16384)!=0;
        watchView.SetMoving(run?1:0,run);
        AimView((replayEye.pose&32)!=0 && !spectatorGun.Cooking && replayEye.reload<=0 && replayEye.melee<=0,dt,spectatorGun);
        watchView.Draw(watch,AimBlend,spectatorGun);
        return true;
    }

    void ReplayHud(float w,float h)
    {
        if(spectatorGun.Scoped(AimBlend))
            overlay.Scope(w,h,spectatorGun.Current.Class==NightWatch.WeaponClass.Sniper,Mathf.InverseLerp(.8f,1,AimBlend));
        else if(spectatorGun.Fitted==NightWatch.Mod.Reflex)
            overlay.SightDot(w*.5f,h*.5f,true,Mathf.InverseLerp(.6f,1,AimBlend),0);
        float x=w*.5f-210;
        overlay.Board(x,26,420,76,Theme.Panel);
        Caption(x,29,420,36,watch.Finished?"FINAL KILLCAM":"KILLCAM",26,Gold,true);
        Caption(x,63,420,28,spectating.name+"  /  "+Cause(replayCause),18,Theme.Chalk,true);
        Fill(x,99,420*replayProgress,3,Gold);
        if(watch.Finished) Caption(x,h-66,420,30,"["+KeyName(Bind.Interact)+"]  Skip",18,Theme.Chalk,true);
        else
        {
            overlay.Board(x+142,106,136,34,Theme.Panel);
            Caption(x,108,420,30,"Back in "+Mathf.Max(1,Mathf.CeilToInt(watch.Bleed)),19,Theme.Chalk,true);
            KitRow(w,h,true);
        }
    }
}
