using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public partial class VillageWalk
{
    float nextFrame,nextInput,frameAt;
    int squadButtons,framesReceived;
    void BeginSquad()
    {
        startingRound=party.round;
        preRound=startingRound>1;
        Switch(Mode.Survive);
        lastSpawn=watchSlot=0;nextPing=nextFrame=nextInput=0;
        frameAt=Time.realtimeSinceStartup;
        saveAt=0;squadButtons=framesReceived=0;
        shotMarks.Clear();
        foreach(var p in party.people)
        {
            if(party.host) p.position=start+new Vector3(p.slot%4*.8f,0,p.slot/4*.88f);
            p.spawn=p.position;p.yaw=-90;p.inputAt=Time.realtimeSinceStartup;
            if(p==party.Local)
            {
                body.enabled=false;transform.position=p.position;body.enabled=true;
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
                p.survivor.FleshHit=MarkBlood;
                p.survivor.Fired=MarkShot;
            }
        }
        Debug.Log($"Squad started players={party.people.Count} round={watch.Round} slot={party.Local.slot}");
    }
    void MakePartner(OplooParty.Member p)
    {
        p.model=new GameObject("Partner "+p.slot).transform;
        p.model.position=p.position;
        p.rig=new WatchView.PartnerRig(watchView,p.model,Colours[p.slot]);
    }
    void RejoinPartner(OplooParty.Member p)
    {
        if(party.host)
        {
            watch.Players=party.people.Count;
            p.survivor.ResumeSeat(p,watch.Round);
        }
        MakePartner(p);
    }
    OplooParty.Member localRecord;
    float saveAt;
    void SaveSquad()
    {
        var p=localRecord;
        if(p==null || !party.host && framesReceived==0) return;
        var data=OplooSave.Current;
        if(data.AddSquad(party.matchId,watch.Round,watch.Cleared,watch.Headshots,p.revives)) OplooSave.Save();
    }
    bool squadSprint;
    int lastSpawn,watchSlot;
    float nextPing;
    void BroadcastBlast(Vector3 point)
    {
        watchView.BlastAt(point);
        if(!party.playing) return;
        using var packet=OplooParty.Packet(7);
        packet.WriteValueSafe(point);
        foreach(var p in party.people) if(p.id!=0) party.Send(p.id,packet);
    }
    void PlaceAfterRespawn(OplooParty.Member p)
    {
        if(p.respawns==lastSpawn) return;
        lastSpawn=p.respawns;
        body.enabled=false;transform.position=p.position;body.enabled=true;
        fallSpeed=diveTime=0;
        squadButtons=0;
    }
    void ReadFrame(FastBufferReader r)
    {
        frameAt=Time.realtimeSinceStartup;
        watch.ReceiveFrame(r,party,Time.unscaledTimeAsDouble);
        PlaceAfterRespawn(party.Local);
        framesReceived++;
    }
    void SquadFrame(bool fire,bool reload,bool aim,int scripted=-1)
    {
        float now=Time.realtimeSinceStartup;
        var local=party.Local;
        var direction=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
        if(watch.Out){squadButtons=0;if(fire) watchSlot=(watchSlot+1)%8;}
        else if(scripted>=0) squadButtons=(squadButtons&OplooParty.Edges)|scripted;
        else
        {
            bool swap=Control(Bind.Swap).wasPressedThisFrame || (Mouse.current!=null && Mouse.current.scroll.ReadValue().y!=0);
            squadButtons|=(fire?1:0)|(reload?2:0)|(Control(Bind.Interact).wasPressedThisFrame?4:0)|(swap?8:0);
            squadButtons=(squadButtons&OplooParty.Edges)|(Control(Bind.Fire).isPressed?16:0)|(aim?32:0)|
                (Control(Bind.Interact).isPressed?64:0)|(low?128:0)|(Control(Bind.Repair).isPressed?256:0)|(Control(Bind.Melee).wasPressedThisFrame?512:0)|
                (Control(Bind.Frag).wasPressedThisFrame?1024:0)|(Control(Bind.Frag).isPressed?2048:0)|
                (Control(Bind.Decoy).wasPressedThisFrame?4096:0)|(diveTime>0?8192:0)|(squadSprint?16384:0);
        }
        if(squadMenu) squadButtons=0;
        if(watch.Down) squadButtons&=1|2|16|32;
        if(party.host)
        {
            local.position=transform.position;local.pitch=pitch;local.yaw=yaw;local.buttons=squadButtons;
            if(squadMenu && watch.Cooking) watch.EquipmentInput(false,false,false,transform.position,direction);
            if(!watch.Down && scripted<0)
            {
                if((squadButtons&8)!=0) watch.Swap();
                bool saving=false;
                foreach(var mate in party.people)
                    if(mate.down && !mate.outOfPlay && (mate.position-local.position).sqrMagnitude<4) saving=true;
                if(!saving) Interact();
                watch.EquipmentInput(Control(Bind.Frag).wasPressedThisFrame,Control(Bind.Frag).isPressed,
                    Control(Bind.Decoy).wasPressedThisFrame,transform.position,watch.Recoiled(direction));
                meleeRequested|=Control(Bind.Melee).wasPressedThisFrame;
            }
            int ticks=NightWatch.FrameTicks(ref accumulated,Time.deltaTime);
            while(ticks-->0 && !watch.Finished)
            {
                foreach(var m in party.people)
                {
                    if(m==local) continue;
                    if(now-m.inputAt>.4f) m.buttons=0;
                    watch.GuestStep(m,TickTime);
                }
                watch.Tick(TickTime,transform.position,direction,(squadButtons&1)!=0,(squadButtons&2)!=0,meleeRequested,aim,(squadButtons&16)!=0);
                watch.ReviveTick(TickTime);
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
                using var details=OplooParty.Packet(6);
                watch.WriteDetails(details);
                watchView.WriteFair(details);
                SendMarks();
                foreach(var m in party.people)
                {
                    if(m==local) continue;
                    party.Send(m.id,details,true);
                    using var frame=OplooParty.Packet(5);
                    watch.Frame(frame,m.survivor);
                    party.Send(m.id,frame,!watch.Finished);
                }
            }
        }
        else
        {
            if(framesReceived>0 && (local.position-transform.position).sqrMagnitude>9 && now-frameAt<.15f)
            {
                body.enabled=false;
                transform.position=local.position;
                body.enabled=true;
                fallSpeed=0;
            }
            if(now-frameAt>15){party.Leave("Host stopped responding.");return;}
            if((squadButtons&4)!=0 && LocalAction()==4) EscapeGallery();
            if(now>=nextInput || (squadButtons&OplooParty.Edges)!=0)
            {
                using var msg=OplooParty.Packet(4);
                msg.WriteValueSafe(transform.position);msg.WriteValueSafe(yaw);msg.WriteValueSafe(pitch);msg.WriteValueSafe(squadButtons);msg.WriteValueSafe((ushort)local.respawns);
                msg.WriteValueSafe(watch.ViewTime);
                party.Send(0,msg,(squadButtons&OplooParty.Edges)==0);
                squadButtons&=~OplooParty.Edges;nextInput=now+1f/30;
            }
            watch.ShowEnemies(Time.unscaledTimeAsDouble,Time.unscaledDeltaTime);
            watch.AgeBodies(Time.deltaTime);
        }
        foreach(var p in party.people)
        {
            if(party.host)
            {
                p.outOfPlay=p.survivor.Out;p.bleed=p.survivor.Bleed;
                p.health=p.survivor.Health;p.down=p.survivor.Down;p.score=p.survivor.Points;
                p.kills=p.survivor.Cleared;p.shots=p.survivor.Shots;
            }
            if(p.model==null) continue;
            var t=p.model;
            float motion=Mathf.Clamp01((t.position-p.position).magnitude*5);
            t.position=Vector3.Lerp(t.position,p.position,1-Mathf.Exp(-18*Time.deltaTime));
            t.rotation=Quaternion.Euler(0,p.yaw,0);
            p.rig.Draw(p,motion);
        }
        if(now>=saveAt || watch.Finished){SaveSquad();saveAt=now+5;}
        runSeconds+=Time.deltaTime;
        FadeRoundLight(Time.deltaTime);
        AimView(aim && !watch.Out && watch.Reload<=0,Time.deltaTime);
        watchView.Draw(watch,AimBlend);
        if(watch.Out) watchView.HideHands();
        if(watch.Finished) Cursor.lockState=CursorLockMode.None;
    }
    static readonly Color[] Colours={
        new(.35f,.86f,1),new(1,.62f,.22f),new(.45f,1,.46f),new(1,.38f,.46f),
        new(.78f,.56f,1),new(1,.93f,.34f),new(.21f,1,.8f),new(1,.55f,.84f)};
    OplooParty.Member Followed()
    {
        for(int i=0;i<8;i++)
        {
            foreach(var p in party.people) if(p.slot==watchSlot && !p.down && p!=party.Local) return p;
            watchSlot=(watchSlot+1)%8;
        }
        return null;
    }
    void FollowPartner(ref Vector3 pivot,ref Vector3 offset,ref Quaternion look)
    {
        var p=Followed();
        if(p==null) return;
        pivot=p.model.position+Vector3.up*((p.pose&128)!=0?1:1.55f);
        look=Quaternion.Euler(p.pitch,p.yaw,0);
        offset=look*new Vector3(.43f,.24f,-2.5f);
        if(Physics.SphereCast(pivot,.14f,offset.normalized,out var wall,offset.magnitude,1,QueryTriggerInteraction.Ignore))
            offset=offset.normalized*Mathf.Max(.03f,wall.distance-.05f);
    }
    static string Condition(OplooParty.Member p)=>p.outOfPlay?"OUT":p.down?$"DOWN {Mathf.CeilToInt(p.bleed)}s":p.health<=NightWatch.PlayerHealth/4?"CRITICAL":p.health<NightWatch.PlayerHealth?"HURT":"ACTIVE";
    void Latency(OplooParty.Member p,float x,float y)
    {
        Caption(x,y,95,25,p.id==0?"HOST":p.ping==0?"...":p.ping+" ms",15,p.ping>180?Ember:p.ping>95?Gold:Mist);
    }
    void Scoreboard(float w,float h)
    {
        float height=182+party.people.Count*44;
        float x=w*.5f-480,y=(h-height)/2;
        Fill(x,y,960,height,new Color(.025f,.03f,.04f,.95f));
        Caption(x+24,y+18,900,48,(watch.Finished?"SQUAD LOST":"OPLOO")+"   /   ROUND "+watch.Round,30,Gold);
        string[] labels={"SURVIVOR","STATUS","POINTS","KILLS","HEADSHOTS","DOWNS","REVIVES","PING"};
        int[] left={28,244,360,464,548,670,760,868};
        for(int i=0;i<labels.Length;i++) Caption(x+left[i],y+77,120,25,labels[i],15,Mist);
        int row=0;
        foreach(var p in party.people)
        {
            float top=y+115+row++*44;
            Fill(x+10,top-5,940,36,p==party.Local?new Color(.23f,.44f,.56f,.5f):Ink);
            var c=Colours[p.slot];
            Fill(x+12,top,5,25,c);
            Caption(x+28,top,208,25,p.name+(p==party.Local?"  (you)":""),18,c);
            Caption(x+244,top,115,25,Condition(p),16,p.down?Ember:Mist);
            int[] stats={p.score,p.kills,p.heads,p.downs,p.revives};
            for(int i=0;i<stats.Length;i++) Caption(x+left[i+2],top,95,25,stats[i].ToString(),17,Mist);
            Latency(p,x+868,top);
        }
        Caption(x+28,y+height-47,895,28,"Esc   Match menu",17,Gold);
    }
    void SquadHud(float w,float h)
    {
        int row=0;
        foreach(var p in party.people)
        {
            bool expanded=party.people.Count<=4;
            float y=35+row++*(expanded?39:28);
            var c=Colours[p.slot];
            Fill(w-424,y,398,expanded?36:26,Ink);
            if(expanded && !p.outOfPlay && p.health<NightWatch.PlayerHealth){
                Fill(w-411,y+27,363,4,new Color(1,1,1,.16f));
                Fill(w-411,y+27,363*Mathf.Clamp01(p.health/(float)NightWatch.PlayerHealth),4,p.down?Ember:c);
            }
            Fill(w-424,y,4,25,c);
            Caption(w-411,y,158,25,p.name+(p==party.Local?" (you)":""),16,c);
            Caption(w-250,y,100,25,Condition(p),15,p.down?Ember:Mist);
            Caption(w-151,y,71,25,p.score.ToString(),15,Mist);
            Latency(p,w-84,y);
            if(p==party.Local || p.outOfPlay) continue;
            var screen=view.WorldToViewportPoint(p.position+Vector3.up*(p.down?1:2));
            if(screen.z>0 && screen.x>0 && screen.x<1)
                Caption(screen.x*w-125,(1-screen.y)*h,250,25,p.down?$"REVIVE   {p.revive:P0}":p.name,15,p.down?Gold:c,true);
        }
        if(watch.Out)
        {
            var followed=Followed();
            Fill(w*.5f-370,h-151,740,117,Ink);
            if(followed!=null){
                var gun=NightWatch.Catalogue[Mathf.Clamp(followed.gun,0,NightWatch.Catalogue.Length-1)];
                Fill(w*.5f-370,h-151,740,3,Colours[followed.slot]);
                Caption(w*.5f-360,h-146,720,32,$"{Condition(followed)}     /     {(followed.packed?gun.Packed:gun.Name)}",18,Mist,true);
            }
            Caption(w*.5f-360,h-115,720,40,"SPECTATING   /   "+followed?.name,23,Gold,true);
            Caption(w*.5f-360,h-75,720,32,"Fire to switch   /   "+(watch.State==NightWatch.Phase.Break?$"Return in {Mathf.CeilToInt(watch.Timer)}s":"Return next round")+"   /   Tab for scores",17,Mist,true);
        }
        else if(watch.Down) Caption(w*.5f-350,h*.4f,700,44,$"DOWN   /   {Mathf.CeilToInt(watch.Bleed)}s   /   Revive {party.Local.revive:P0}",23,Gold,true);
        else foreach(var p in party.people) if(p.down && !p.outOfPlay && Vector3.Distance(p.position,transform.position)<2)
        {
            Fill(w*.5f-220,h*.6f+42,440*Mathf.Clamp01(p.revive),4,Gold);
            Caption(w*.5f-310,h*.6f,620,42,"Hold "+KeyName(Bind.Interact)+" to revive "+p.name,20,Gold,true);
            break;
        }
    }
}
