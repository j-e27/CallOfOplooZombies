using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public partial class VillageWalk
{
    NightWatch spectatorGun;
    OplooParty.Member spectating;
    float nextFrame,nextInput,frameAt;
    int squadButtons,sentButtons,unforeseen,framesReceived,inputSequence;
    void BeginSquad()
    {
        customRun=false;
        startingRound=party.mode==NightWatch.Contest.Zombies?party.round:1;
        preRound=startingRound>1;
        Switch(Mode.Survive);
        if(System.Guid.TryParse(party.matchId,out var match)) watch.attachmentSeed=match.GetHashCode();
        settled=party.host;
        lastSpawn=watchSlot=0;nextPing=nextFrame=nextInput=0;
        frameAt=Time.realtimeSinceStartup;
        saveAt=0;squadButtons=sentButtons=unforeseen=framesReceived=0;lastSequence=frameSequence=0;lossUntil=lostPackets=receivedPackets=0;
        shotMarks.Clear();
        foreach(var p in party.people)
        {
            if(party.host) p.position=start+new Vector3(p.slot%4*.8f,0,p.slot/4*.88f);
            p.spawn=p.position;p.yaw=-90;OplooParty.Arrive(p);
            if(p==party.Local)
            {
                body.enabled=false;transform.position=p.position;body.enabled=true;
                if(party.mode!=NightWatch.Contest.Zombies)
                {
                    MakePartner(p);
                    p.model.gameObject.SetActive(false);
                }
                localRecord=p;
                lastSpawn=p.respawns;
                p.survivor=watch;
            }
            else
            {
                MakePartner(p);
                if(party.host) p.survivor=watch.Partner();
            }
            if(party.host)
            {
                p.survivor.Team(party.people);
                p.survivor.Explosion=BroadcastBlast;
                p.survivor.SceneryHit=watchView.HitFairProp;
                p.survivor.FleshHit=(at,head,killed,melee)=>MarkBlood(p,at,head,killed,melee);
                p.survivor.BronzeHit=MarkBronze;
                p.survivor.Fired=MarkShot;
            }
        }
        watch.Announce=party.host?party.SayAs:null;
        if(party.mode!=NightWatch.Contest.Zombies) BeginVersus();
        if(party.host && party.resume!=null)
        {
            watch.ResumeMatch(party.resume);
            Glazing.Continue();
            PlaceAfterRespawn(party.Local);
            yaw=party.Local.yaw;
        }
        else Glazing.Forget();
        Debug.Log($"Squad started mode={party.mode} players={party.people.Count} round={watch.Round} slot={party.Local.slot}");
    }
    void MakePartner(OplooParty.Member p)
    {
        p.model=new GameObject("Partner "+p.slot).transform;
        p.model.position=p.position;
        p.rig=new WatchView.PartnerRig(watchView,p.model,Tint(p),p.slot,p==party.Local);
    }
    void RejoinPartner(OplooParty.Member p)
    {
        if(party.host)
        {
            watch.Players=party.people.Count;
            if(p.survivor==null)
            {
                p.position=p.spawn=start+new Vector3(p.slot%4*.8f,0,p.slot/4*.88f);
                p.survivor=watch.Partner();
                p.survivor.Team(party.people);
                p.survivor.JoinWave(watch,p.position);
                p.survivor.Explosion=BroadcastBlast;
                p.survivor.SceneryHit=watchView.HitFairProp;
                p.survivor.FleshHit=(at,head,killed,melee)=>MarkBlood(p,at,head,killed,melee);
                p.survivor.BronzeHit=MarkBronze;
                p.survivor.Fired=MarkShot;
            }
            else p.survivor.ResumeSeat(p,watch.Round);
        }
        MakePartner(p);
    }
    OplooParty.Member localRecord;
    float saveAt;
    void SaveSquad()
    {
        var p=localRecord;
        if(p==null || !party.host && framesReceived==0 || currentReport?.Complete==true) return;
        var data=OplooSave.Current;
        if(!watch.Versus || watch.Finished)
            data.Track(watch,party.matchId,watch.Versus?4+((int)watch.Mode-1)*4+(int)watch.Field-1:
                watch.Level==NightWatch.Difficulty.Normal?2:3,watch.Versus?p.kills:watch.Round);
        if(watch.Versus)
        {
            if(watch.Finished && data.lastVersusMatch!=party.matchId &&
               data.AddVersus(party.matchId,watch.Outcome(p,party.people)>0,p.kills,watch.Headshots,p.downs,party.host?watch.Assists:p.assists)) OplooSave.Save();
            if(watch.Finished) FinishReport();
            return;
        }
        if(data.AddSquad(party.matchId,watch.Round,watch.Cleared,watch.Headshots,p.revives)) OplooSave.Save();
        if(watch.Finished) FinishReport();
    }
    bool squadSprint;
    int lastSpawn,watchSlot;
    float nextPing;
    void BroadcastBlast(Vector3 point,NightWatch.Burn burn)
    {
        watchView.BlastAt(point,burn);
        if(!party.playing) return;
        using var packet=OplooParty.Packet(7);
        packet.WriteValueSafe(point);packet.WriteValueSafe((byte)burn);
        foreach(var p in party.people) if(p.id!=0) party.Send(p.id,packet);
    }
    void PlaceAfterRespawn(OplooParty.Member p)
    {
        if(p.respawns==lastSpawn) return;
        lastSpawn=p.respawns;
        body.enabled=false;transform.position=p.position;body.enabled=true;
        fallSpeed=0;
        StandStill();
        squadButtons=0;
        if(!watch.Versus) return;
        killerName=killerGun="";
        stamina=1;
        FaceOpen();
    }
    void ReadFrame(FastBufferReader r)
    {
        r.ReadValueSafe(out ushort match);
        if(match!=party.MatchTag || !ReadSequence(r)) return;
        frameAt=Time.realtimeSinceStartup;
        watch.ReceiveFrame(r,party,Time.unscaledTimeAsDouble);
        PlaceAfterRespawn(party.Local);
        framesReceived++;
        if(watch.Finished) SaveSquad();
    }
    void SquadFrame(bool fire,bool reload,bool aim,int scripted=-1)
    {
        float now=Time.realtimeSinceStartup;
        var local=party.Local;
        var direction=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
        if(scripted<0 && !watch.Out && !squadMenu && Control(Bind.Ping).wasPressedThisFrame) MarkPlace(direction);
        if(watch.Out){squadButtons=0;if(fire) watchSlot=(watchSlot+1)%8;}
        else if(scripted>=0) squadButtons=(squadButtons&OplooParty.Edges)|scripted;
        else
        {
            bool swap=SwapPressed();
            squadButtons|=(fire?1:0)|(reload?2:0)|(Control(Bind.Interact).wasPressedThisFrame?4:0)|(swap?8:0);
            squadButtons=(squadButtons&OplooParty.Edges)|(Control(Bind.Fire).isPressed?16:0)|(aim?32:0)|
                (Control(Bind.Interact).isPressed?64:0)|(low?128:0)|(Control(Bind.Repair).isPressed?256:0)|(MeleePressed?512|(forwardKnife?OplooParty.Lunge:0):0)|
                (Control(Bind.Frag).wasPressedThisFrame?1024:0)|(Control(Bind.Frag).isPressed?2048:0)|
                (Control(Bind.Decoy).wasPressedThisFrame?4096:0)|(squadSprint?16384:0);
        }
        if(squadMenu || watch.Drinking || watchView.Drinking) squadButtons=0;
        if(watch.Down) squadButtons&=1|2|16|32;
        PickKit();
        if(party.host)
        {
            TakeSeat();
            watch.SettleRiders();
            local.position=TickPosition;local.pitch=pitch;local.yaw=yaw;local.buttons=squadButtons;
            if(squadMenu && watch.Cooking && !watch.Versus) watch.EquipmentInput(false,false,false,transform.position,direction);
            if(!watch.Down && !watch.Finished && scripted<0 && !watch.Versus)
            {
                // This action runs per frame, before the simulation clears buffered edges.
                if((squadButtons&8)!=0){squadButtons&=~8;watch.Swap();}
                bool saving=false;
                foreach(var mate in party.people)
                    if(mate.down && !mate.outOfPlay && (mate.position-local.position).sqrMagnitude<4) saving=true;
                if(!saving && !watch.Drinking && !watchView.Drinking)
                {
                    int before=watch.PurchaseFlags;
                    Interact();
                    watch.ReportPurchase(local,before);
                }
                if(!watchView.Drinking) watch.EquipmentInput(Control(Bind.Frag).wasPressedThisFrame,Control(Bind.Frag).isPressed,
                    Control(Bind.Decoy).wasPressedThisFrame,transform.position,watch.Recoiled(direction));
            }
            int ticks=NightWatch.FrameTicks(ref accumulated,Time.deltaTime);
            while(ticks-->0 && !watch.Finished)
            {
                watch.ThinkBots(TickTime);
                foreach(var m in party.people)
                {
                    if(m==local) continue;
                    // Nobody keeps firing through a gap in the connection, but a revive goes on a little longer.
                    if(!m.Bot && now-m.inputAt>.4f) m.buttons=now-m.inputAt>1.5f?0:m.buttons&64;
                    if(!m.Bot && !watch.Versus && now<m.arriving) m.survivor.Shelter();
                    if(!watch.Versus) watch.GuestStep(m,TickTime);
                }
                if(watch.Versus) watch.VersusTick(TickTime);
                else
                {
                    int keys=watch.ReviveInput(local,squadButtons);
                    watch.Tick(TickTime,TickPosition,direction,(keys&1)!=0,(keys&2)!=0,(keys&512)!=0,aim,(keys&16)!=0,(keys&OplooParty.Lunge)!=0);
                    watch.ReviveTick(TickTime);
                }
                watch.RecordTick(TickTime);
                PlaceAfterRespawn(local);
                meleeRequested=false;squadButtons&=~OplooParty.Edges;
            }
            if(now>=nextFrame || watch.Finished)
            {
                nextFrame=now+.05f;
                if(now>=nextPing)
                {
                    nextPing=now+1;
                    foreach(var m in party.people) m.ping=party.Ping(m.id);
                }
                frameSequence++;
                using var details=OplooParty.Packet(6);
                watch.WriteDetails(details);
                watchView.WriteFair(details);
                SendMarks();
                using var shared=new Unity.Netcode.FastBufferWriter(1024,Unity.Collections.Allocator.Temp,8192);
                watch.CrowdFrame(shared);
                foreach(var m in party.people)
                {
                    if(m==local || m.Bot) continue;
                    // The last one carries the final tally.
                    party.Send(m.id,details,!watch.Finished);
                    using var frame=OplooParty.Packet(5);
                    frame.WriteValueSafe(party.MatchTag);frame.WriteValueSafe(frameSequence);
                    watch.Frame(frame,m.survivor,shared);
                    party.Send(m.id,frame,!watch.Finished);
                }
            }
            watch.ShowRiders((float)accumulated);
            MoveWithBus();
        }
        else
        {
            // The own gun answers at once. The host still decides what it hits.
            if(framesReceived>0)
            {
                unforeseen|=squadButtons&1;
                for(int ticks=NightWatch.FrameTicks(ref accumulated,Time.deltaTime);ticks>0;ticks--)
                {
                    watch.Foresee(TickTime,transform.position,squadButtons&~1|unforeseen,.3f+local.ping*.001f);
                    unforeseen=0;
                }
            }
            if(framesReceived>0) FollowHost(local.position,now-frameAt<.15f);
            TakeSeat();
            // Nothing to report before the first snapshot has said where the bus is.
            // Letting go of the trigger or the sights goes out at once too, so the host stops when the player does.
            if(framesReceived>0 && (now>=nextInput || (squadButtons&OplooParty.Edges)!=0 || ((squadButtons^sentButtons)&(16|32))!=0))
            {
                inputSequence++;
                // Movement and held buttons never wait for a lost packet. A click is sent again until it
                // arrives, under the same number, so the host adds it to what it already knows.
                ReportInput(squadButtons&~OplooParty.Edges,true);
                if((squadButtons&OplooParty.Edges)!=0) ReportInput(squadButtons,false);
                sentButtons=squadButtons;
                squadButtons&=~OplooParty.Edges;nextInput=now+1f/30;
            }
            watch.ShowEnemies(Time.unscaledTimeAsDouble,Time.unscaledDeltaTime);
            watch.AgeBodies(Time.deltaTime);
            MoveWithBus();
        }
        watchView.SetOwnVoice(party.Local.slot);
        foreach(var p in party.people)
        {
            if(party.host)
            {
                p.outOfPlay=p.survivor.Out;p.bleed=p.survivor.Bleed;
                p.health=p.survivor.Health;p.down=p.survivor.Down;p.score=p.survivor.Points;
                p.kills=p.survivor.Cleared;p.shots=p.survivor.Shots;
            }
            if(p.model==null) continue;
            if(p==party.Local)
            {
                p.rig.Victim(p,transform.position,yaw,watch.Out,Time.deltaTime);
                continue;
            }
            var t=p.model;
            if(watch.Versus) MoveRival(p,t);
            else
            {
                MovePartner(p,t);
                Turn(p,t,Time.deltaTime);
            }
            p.rig.Draw(p,Time.deltaTime,WatchingKiller(p),!Mate(p));
        }
        TrackProgress(Time.deltaTime);
        if(now>=saveAt || watch.Finished){SaveSquad();saveAt=now+5;}
        runSeconds+=Time.deltaTime;
        FadeRoundLight(Time.deltaTime);
        if(PlayKillcam()) return;
        var killer=watch.Out && watch.Versus?party.people.Find(WatchingKiller):null;
        if(spectating!=killer)
        {
            aimProgress=0;
            spectating=killer;
            spectatorGun=killer==null?null:NightWatch.SpectatorWeapon();
            watchView.ChangeEyes(killer?.shots??watch.Shots);
        }
        if(killer!=null)
        {
            spectatorGun.FollowWeapon(killer,Time.deltaTime);
            bool run=(killer.pose&16384)!=0;
            watchView.SetMoving(run?1:0,run);
            aim=(killer.pose&32)!=0 && !spectatorGun.Cooking;
        }
        var hands=spectatorGun??watch;
        AimView(aim && (!watch.Out || killer!=null) && hands.Reload<=0 && hands.MeleeTime<=0,Time.deltaTime,hands);
        watchView.Draw(watch,AimBlend,spectatorGun);
        if(watch.Out && (killer==null || killer.unarmed)) watchView.HideHands();
        if(watch.Finished) Cursor.lockState=CursorLockMode.None;
    }
    void ReportInput(int keys,bool loose)
    {
        using var msg=OplooParty.Packet(4);
        msg.WriteValueSafe(inputSequence);
        msg.WriteValueSafe(transform.position);msg.WriteValueSafe(yaw);msg.WriteValueSafe(pitch);msg.WriteValueSafe(keys);msg.WriteValueSafe((ushort)party.Local.respawns);
        msg.WriteValueSafe(watch.ViewTime);
        msg.WriteValueSafe(riding);
        if(riding) msg.WriteValueSafe(seat);
        party.Send(0,msg,loose);
    }
    static Color[] Colours=>Theme.Team;
    OplooParty.Member Followed()
    {
        for(int i=0;i<8;i++)
        {
            foreach(var p in party.people) if(p.slot==watchSlot && !p.down && p!=party.Local) return p;
            watchSlot=(watchSlot+1)%8;
        }
        return null;
    }
    bool WatchingKiller(OplooParty.Member p)=>watch.Versus && watch.Out && !watch.Finished &&
        p!=party.Local && p.slot==watch.HitFrom && !p.outOfPlay && p.model!=null;
    void KillerCamera(ref Vector3 pivot,ref Quaternion look)
    {
        foreach(var p in party.people)
        {
            if(!WatchingKiller(p)) continue;
            var at=p.model.position;
            float eye=(p.pose&128)!=0?.92f:1.52f;
            pivot=at+Vector3.up*(eye-Wading.Depth(at));
            look=Gaze(p);
            return;
        }
    }
    void FollowPartner(ref Vector3 pivot,ref Vector3 offset,ref Quaternion look)
    {
        var p=Followed();
        if(p==null) return;
        pivot=p.model.position+Vector3.up*(((p.pose&128)!=0?1:1.55f)-Wading.Depth(p.model.position));
        look=Gaze(p);
        offset=look*new Vector3(.43f,.24f,-2.5f);
        if(Physics.SphereCast(pivot,.14f,offset.normalized,out var wall,offset.magnitude,1,QueryTriggerInteraction.Ignore))
            offset=offset.normalized*Mathf.Max(.03f,wall.distance-.05f);
    }
}
