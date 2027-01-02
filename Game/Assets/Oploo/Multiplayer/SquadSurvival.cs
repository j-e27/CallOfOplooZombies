using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public sealed partial class NightWatch
{
    List<OplooParty.Member> squad;
    public bool InSquad=>squad!=null;
    internal bool Down {get;private set;}
    internal bool Out {get;private set;}
    internal float Bleed {get;private set;}
    internal int Downs {get;private set;}
    const float RescueWindow=60;
    (Gear gun,bool packed,Mod mod,int ammo,int stock) savedBeforeDown;
    void FallInSquad()
    {
        Down=true;Downs++;Bleed=RescueWindow;
        savedBeforeDown=HeldGun;
        HeldGun=(Catalogue[0],false,Mod.None,Catalogue[0].Size,24);
        if(Cooking){Cooking=false;frag.velocity=Vector3.zero;}
        MeleeTime=Reload=Cooldown=0;
        ChangeWeapon();
        Kick=Vector2.zero;
    }
    void ReturnSquad()
    {
        if(squad==null) return;
        foreach(var p in squad)
        {
            var s=p.survivor;
            if(!s.Out) continue;
            p.position=p.spawn;
            p.respawns++;p.buttons=0;
            s.lastPlayer=p.spawn;
            s.Down=s.Out=false;
            s.Health=s.MaxHealth;
            s.Hurt=3;
            s.ChangeWeapon();
        }
    }
    internal System.Action<OplooParty.Member,string> Announce;
    internal int PurchaseFlags=>(StreetOpen?1:0)|(MillOpen?2:0)|(ChurchOpen?4:0)|(StairsOpen?8:0)|
        (ShortcutOpen?16:0)|(Powered?32:0)|(Drained?64:0)|(giant.Open?128:0)|(InPress!=null?256:0)|
        (MealPerk?512:0)|(Tombstone?1024:0)|(DoubleTap?2048:0)|(Deadshot?4096:0);
    internal void ReportPurchase(OplooParty.Member member,int before)
    {
        if(Announce==null || Versus || Finished) return;
        int gained=member.survivor.PurchaseFlags & ~before;
        if(gained==0) return;
        string text=(gained & -gained) switch
        {
            1=>"opened the street",2=>"opened the mill",4=>"opened the church",8=>"opened the stairs",
            16=>"opened the shortcut",32=>"turned on the power",64=>"activated the pump",128=>"opened the weir",
            256=>"started Pack-a-Punch",512=>"bought quicker reloads",1024=>"bought Tombstone",
            2048=>"bought Double Tap",_=>"bought Deadshot"
        };
        Announce(member,text);
    }

    // A player who is still loading cannot run away yet.
    internal void Shelter()=>Hurt=Mathf.Max(Hurt,1);
    internal void JoinWave(NightWatch host,Vector3 position)
    {
        CopyWorld(host);
        lastPlayer=position;
        Round=host.Round;
        Points=StartingPoints(Round);
        Hurt=3;
    }
    internal void ResumeSeat(OplooParty.Member p,int wave)
    {
        // A disconnected survivor cannot leave a cooked grenade in suspended animation.
        Cooking=previousFrag.active=frag.active=lure.active=false;
        if(Versus){match.ResumeVersus(p);return;}
        if(Out && wave>Round)
        {
            p.position=p.spawn;p.respawns++;
            lastPlayer=p.position;
            Out=Down=false;Health=MaxHealth;Hurt=3;
            ChangeWeapon();
        }
        else if(p.riding && !Out)
        {
            // The bus drove on with an empty place. Back aboard, not on the road behind it.
            p.position=lastPlayer=bus.Now.World(p.seat);
        }
    }
    // Every survivor opens with the host's starting points and rules.
    internal NightWatch Partner()
    {
        var mate=new NightWatch(paths,ownsWorld:false){Rules=Rules,Points=Points,bus=bus,quests=quests,attachmentSeed=attachmentSeed};
        mate.ShareGiant(this);
        return mate;
    }
    internal void Team(List<OplooParty.Member> members)
    {
        squad=members;
        Players=members.Count;
    }
    Vector3 LivingPosition(Vector3 fallback)
    {
        if(squad!=null) foreach(var m in squad) if(!m.survivor.Down) return Stand(m.position,out m.survivor.Perch);
        return fallback;
    }
    Vector3 chasePoint;
    void PrepareTargets()
    {
        if(squad==null) return;
        foreach(var m in squad)
            if(!m.survivor.Down) m.survivor.chasePoint=Stand(m.position,out m.survivor.Perch);
    }
    NightWatch Victim(Walker walker,Vector3 lead,ref Vector3 target)
    {
        if(squad==null) return this;
        target=lead;
        NightWatch chosen=this;
        float best=float.MaxValue;
        foreach(var m in squad)
        {
            if(m.survivor.Down) continue;
            var point=m.survivor.chasePoint;
            float d=(walker.position-point).sqrMagnitude;
            if(d>=best ||
                HousePaths.AtSchool(lead)==HousePaths.AtSchool(point) && (m.position-lead).sqrMagnitude>.04f && (d>196 || !(m.survivor.Perch>0?paths.CanReach(walker.position,point):paths.CanPass(walker.position,point)))) continue;
            best=d;target=point;chosen=m.survivor;
        }
        return chosen;
    }
    static bool CanRevive(OplooParty.Member helper,OplooParty.Member target)=>
        !helper.survivor.Down && !helper.survivor.Out && (helper.buttons&64)!=0 &&
        target.survivor.Down && !target.survivor.Out && (helper.position-target.position).sqrMagnitude<=4 &&
        !Physics.Linecast(helper.position+Vector3.up,target.position+Vector3.up,1);

    internal int ReviveInput(OplooParty.Member helper,int keys)
    {
        if((keys&64)==0) return keys;
        foreach(var target in squad)
        {
            if(!CanRevive(helper,target)) continue;
            // A queued click or a burst can fire even after the trigger is released.
            helper.survivor.buffer=0;
            helper.survivor.burst=0;
            return keys & ~(1|16);
        }
        return keys;
    }

    internal void ReviveTick(float dt)
    {
        int alive=0;
        foreach(var p in squad)
        {
            var s=p.survivor;
            if(!s.Down){alive++;continue;}
            if(s.Out) continue;
            s.Bleed=Mathf.Max(0,s.Bleed-dt);
            if(s.Bleed<=0)
            {
                p.revive=0;
                s.Out=true;
                s.HeldGun=s.savedBeforeDown;
                if(s.Tombstone)
                {
                    s.DropGear();
                    s.RespawnPending=false;s.Health=0;
                }
                else
                {
                    s.LosePerks();s.ResetGear();s.Revives=0;
                    s.Ammo=s.Capacity;s.Reserve=NightWatch.Gear.ReserveCount(s.Current,s.Packed,s.Capacity);
                }
                s.Reload=0;
                continue;
            }
            OplooParty.Member helper=null;
            foreach(var q in squad)
            {
                if(!CanRevive(q,p)) continue;
                helper=q;break;
            }
            if(helper==null){p.revive=0;continue;}
            p.revive+=dt*(helper.survivor.Ward?1:.4f);
            if(p.revive<1) continue;
            p.revive=0;helper.revives++;
            s.HeldGun=s.savedBeforeDown;
            // BO2: a down costs every perk, also when a teammate gets you up.
            s.LosePerks();s.Revives=0;
            s.Bleed=s.Reload=s.Cooldown=0;
            s.ChangeWeapon();
            if(s.Ammo==0 && s.Reserve>0) s.BeginReload();
            s.Down=false;s.Health=s.MaxHealth;s.Hurt=2;alive++;
        }
        if(alive==0) State=Phase.Lost;
    }
    internal const float ReloadPace=.85f,QuickReach=1.6f,LungeReach=2.2f,QuickTime=.55f,LungeTime=.8f;
    const float ThrustTime=.15f;
    internal float KnifeDuration {get;private set;}=QuickTime;
    Vector3 thrust;
    float thrustLeft;
    // Feed the short forward impulse through the same crowd and world collision checks as walking.
    internal Vector3 KnifeStep(float dt)
    {
        if(Down || Out || Finished || MeleeTime<=0 || GrabTime>0) thrustLeft=0;
        float slice=Mathf.Min(dt,thrustLeft);
        thrustLeft-=slice;
        return thrust*(slice/ThrustTime);
    }
    void TickKnife(float dt)
    {
        MeleeTime-=dt;
        if(MeleeTime<.00001f) MeleeTime=0;
    }
    void Knife(Vector3 aim,bool forward=false)
    {
        if(!Down && !Out && !Cooking && MeleeTime<=0 && handsBusy<=0)
        {
            Reload=0;
            MeleeTime=KnifeDuration=forward?LungeTime:QuickTime;
            thrustLeft=forward?ThrustTime:0;
            thrust=Vector3.ProjectOnPlane(aim,Vector3.up).normalized*(LungeReach-QuickReach);
            Walker nearest=null;
            float best=forward?LungeReach:QuickReach;
            var from=lastPlayer+Vector3.up*(EyeHeight-.24f);
            foreach(var e in active)
            {
                // A guest's knife reaches for where they saw a player, like their bullets.
                var delta=SeenAt(e,e.position+Vector3.up*(e.sparrow?e.gateLift:e.pig?.5f:e.crawler?.45f:1.25f-e.stoop))-from;
                float distance=delta.magnitude;
                if(e.age<.5f || distance>=best || Vector3.Dot(delta,aim)<.65f*distance ||
                    Physics.Linecast(from,from+delta,1,QueryTriggerInteraction.Ignore)) continue;
                nearest=e;
                best=distance;
            }
            if(nearest!=null) ResolveHit(nearest,false,true,best,MeleeDamage);
            else if(!KnifeGnome(from,aim,best)) KnifeGiant(from,aim,best);
        }
    }
    internal int DefenceAt(Vector3 p)
    {
        if(Versus) return -1;
        if(bus.Shown.Holds(p) || bus.Now.Holds(p)) return -1;
        if(!Drained && Vector3.Distance(p,NightWatch.Pump)<2.35f) return 0;
        if(Shuttle.StopAt(p)>=0) return BusAction;
        // The truck itself keeps everyone on the serving side of the shelf.
        if(Vector3.Distance(p+Vector3.up*1.5f,NightWatch.Meal)<2.25f) return 3;
        if(ChurchOpen && Vector3.Distance(p,NightWatch.TombMachine)<2.3f) return 5;
        int quest=QuestAction(p);
        return quest>=0?quest:GiantAction(p);
    }
    internal NightWatch RollOwner
    {
        get
        {
            if(squad!=null) foreach(var mate in squad)
                if(mate.survivor.OfferTime>0) return mate.survivor;
            return this;
        }
    }
    bool otherRoll;
    bool BoxBusy=>otherRoll || RollOwner!=this;
    void CopyWorld(NightWatch from)
    {
        ActiveBox=from.ActiveBox;rolls=from.rolls;boxUse=from.boxUse;firstBox=from.firstBox;
        StairsOpen=from.StairsOpen;StreetOpen=from.StreetOpen;ChurchOpen=from.ChurchOpen;MillOpen=from.MillOpen;
        ShortcutOpen=from.ShortcutOpen;Powered=from.Powered;Drained=from.Drained;
        SparrowRound=from.SparrowRound;
        System.Array.Copy(from.boards,boards,2);System.Array.Copy(from.fitted,fitted,fitted.Length);
    }
    internal void GuestStep(OplooParty.Member member,float dt)
    {
        var s=member.survivor;
        if(s.Out) member.buttons=0;
        s.Hurt=Mathf.Max(0,s.Hurt-dt);
        s.GrabTime=Mathf.Max(0,s.GrabTime-dt);
        s.Recover(dt);
        s.CopyWorld(this);
        s.dropHost=this;
        s.TickSites(dt);
        ActiveBox=s.ActiveBox;rolls=s.rolls;boxUse=s.boxUse;firstBox=s.firstBox;
        s.Timers(dt);
        s.TickKnife(dt);
        s.Hit=Mathf.Max(0,s.Hit-dt);
        s.AgeAwards(dt);
        s.Instant=Instant;s.Double=Double;
        if(s.Round<Round) s.Frags=MaxFrags;
        s.Round=Round;
        s.active.Clear();s.active.AddRange(active);
        s.fallen.Clear();
        var pos=member.position;
        var dir=Quaternion.Euler(member.pitch,member.yaw,0)*Vector3.forward;
        int keys=ReviveInput(member,member.buttons);
        // Positions arrive about 30 times a second, so most ticks see no movement. Bridge
        // the gaps, or a walking guest's cone flickers between standing and moving.
        var walked=pos-s.lastPlayer;walked.y=0;
        s.motionGrace=walked.sqrMagnitude>.0001f?.12f:Mathf.Max(0,s.motionGrace-dt);
        s.moving=s.motionGrace>0;
        s.lastPlayer=pos;
        s.EyeHeight=(s.Down?.56f:(keys&128)!=0?.92f:1.52f)-Wading.Depth(pos);
        s.Sprinting=!s.Down && (keys&16384)!=0;
        s.StanceSpread=(keys&128)!=0?.72f:1;
        if(!s.Down)
        {
            s.TickRecovery(dt,pos);
            if(s.Sprinting) s.CarryWeapon(.095f+s.AimTime*.25f);
            if(OplooSave.Scripted && (keys&1024)!=0)
                Debug.Log($"Guest frag received count={s.Frags} busy={s.handsBusy} drink={s.Drinking} reload={s.Reload} melee={s.MeleeTime} type={s.FirstThrow}");
            if(s.Drinking) keys=0;
            s.EquipmentInput((keys&1024)!=0,(keys&2048)!=0,(keys&4096)!=0,pos,s.Recoiled(dir));
        }
        else keys&=1|2|16|32;
        s.TickEquipment(dt);
        if(s.Down) keys&=1|2|16|32;
        s.aimHold=Mathf.MoveTowards(s.aimHold,(keys&32)!=0 && !s.HandsEmpty?1:0,dt/s.AimTime);
        if((keys&8)!=0) s.Swap();
        if((keys&4)!=0) foreach(var mate in squad)
            if(mate.survivor.Down && !mate.survivor.Out && (mate.position-pos).sqrMagnitude<4) keys&=~4;
        if((keys&4)!=0)
        {
            int before=s.PurchaseFlags;
            int action=s.DefenceAt(pos);
            if(action>=0)
            {
                s.ActivateDefence(action);
            }
            else s.Use(s.Nearby(pos,dir),pos,dir);
            ReportPurchase(member,before);
            CopyWorld(s);
        }
        if((keys&256)!=0)
        {
            int window=s.RepairTarget(pos,dir);
            if(window>=0) s.Mend(window);else s.Use(s.Nearby(pos,dir),pos,dir,true);
            CopyWorld(s);
        }
        if(s.Drinking) keys=0;
        bool shot=(keys&1)!=0;
        if(!s.Out) s.ReloadTick(dt,(keys&2)!=0,shot);
        if((keys&512)!=0) s.Knife(dir,(keys&OplooParty.Lunge)!=0);
        if(!s.Out)
        {
            var eye=pos+Vector3.up*s.EyeHeight;
            bool past=(shot || (keys&16)!=0) && RewindBus(member,ref eye);
            GuestTrigger(s,member.view,eye,dir,shot,(keys&16)!=0);
            if(past) PlaceHull?.Invoke(bus.Now);
        }
        active.Clear();active.AddRange(s.active);
        fallen.AddRange(s.fallen);
        if(s.pickups.Count>0){pickups.AddRange(s.pickups);s.pickups.Clear();}
        member.buttons&=~OplooParty.Edges;
    }

    // One bounded, unreliable snapshot per recipient. Player and enemy positions
    // are centimetres relative to the village origin.
    internal static void Put(FastBufferWriter w,Vector3 v)
    {
        w.WriteValueSafe((short)Mathf.RoundToInt(v.x*100));
        w.WriteValueSafe((short)Mathf.RoundToInt(v.y*100));
        w.WriteValueSafe((short)Mathf.RoundToInt(v.z*100));
    }
    internal static Vector3 Get(FastBufferReader r)
    {
        r.ReadValueSafe(out short x);r.ReadValueSafe(out short y);r.ReadValueSafe(out short z);
        return new Vector3(x,y,z)*.01f;
    }
    internal static bool VerifyCrowdFrame()
    {
        var host=new NightWatch(new HousePaths());
        host.StageResidents(ActiveCap);
        host.squad=new();
        for(int i=0;i<4;i++) host.squad.Add(new OplooParty.Member{slot=i,position=new Vector3(i,0,i),survivor=host});
        using var shared=new FastBufferWriter(1024,Unity.Collections.Allocator.Temp);
        using var guest=new FastBufferWriter(1024,Unity.Collections.Allocator.Temp);
        host.CrowdFrame(shared);
        bool ok=guest.TryBeginWrite(shared.Length);
        if(!ok) return false;
        shared.CopyTo(guest);
        ok &= System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(shared.ToArray(),guest.ToArray());
        var timer=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<900;i++){guest.Seek(0);host.CrowdFrame(guest);}
        var old=timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        for(int i=0;i<300;i++)
        {
            shared.Seek(0);host.CrowdFrame(shared);
            for(int j=0;j<3;j++)
            {
                guest.Seek(0);
                if(!guest.TryBeginWrite(shared.Length)) return false;
                shared.CopyTo(guest);
            }
        }
        Debug.Log($"Round 20 four players {ActiveCap} enemies 300 broadcasts: separate={old:F2}ms shared={timer.Elapsed.TotalMilliseconds:F2}ms identical={ok}");
        return ok;
    }

    // Encode the identical player and enemy rows only once per host broadcast.
    internal void CrowdFrame(FastBufferWriter w)
    {
        w.WriteValueSafe((byte)squad.Count);
        foreach(var p in squad)
        {
            var s=p.survivor;
            w.WriteValueSafe((byte)p.slot);Put(w,p.position);w.WriteValueSafe((short)(p.yaw%360*80));
            w.WriteValueSafe((short)s.Health);w.WriteValueSafe(s.Points);w.WriteValueSafe(s.Cleared);
            w.WriteValueSafe(s.Shots);w.WriteValueSafe((byte)(p.revive*100));
            w.WriteValueSafe((ushort)(s.Bleed*100));w.WriteValueSafe(s.Out);w.WriteValueSafe((ushort)p.respawns);
        }
        w.WriteValueSafe((byte)active.Count);
        foreach(var e in active)
        {
            w.WriteValueSafe(e.slot);Put(w,e.position);
            w.WriteValueSafe((short)(Mathf.Atan2(e.heading.x,e.heading.z)*10000));
            w.WriteValueSafe((byte)((e.runner?1:0)|(e.crawler?2:0)|((int)e.attack<<2)|(e.sparrow?32:0)|(e.farmer?64:0)|(e.pig?128:0)));
            w.WriteValueSafe((byte)(e.swing*100));w.WriteValueSafe((byte)Mathf.Min(255,e.age*100));
            w.WriteValueSafe((short)(e.gateLift*100));w.WriteValueSafe((byte)(e.vault*100));
            w.WriteValueSafe(e.travel);w.WriteValueSafe((byte)(e.gait*100));
        }
    }
    internal void Frame(FastBufferWriter w,NightWatch self,FastBufferWriter? shared=null)
    {
        w.WriteValueSafe(Round);w.WriteValueSafe((byte)State);w.WriteValueSafe(Timer);w.WriteValueSafe(pending+partyLeft);
        w.WriteValueSafe((byte)((StreetOpen?1:0)|(MillOpen?2:0)|(ChurchOpen?4:0)|(Powered?8:0)|(ShortcutOpen?16:0)|(Drained?32:0)|(StairsOpen?64:0)|(SparrowRound?128:0)));
        foreach(int b in boards) w.WriteValueSafe((byte)b);
        foreach(int b in fitted) w.WriteValueSafe((byte)b);
        w.WriteValueSafe(Instant);w.WriteValueSafe(Double);
        // Reuse the two old trap timer slots for this guest's perk receipt.
        w.WriteValueSafe(self.perkPaid);
        w.WriteValueSafe(self.perkPaid>0?self.MessageLeft:0f);
        w.WriteValueSafe(self.MealPerk);
        var owner=RollOwner;
        w.WriteValueSafe((byte)ActiveBox);w.WriteValueSafe((byte)owner.Box);
        w.WriteValueSafe(owner.OfferTime>0 && owner!=self);
        w.WriteValueSafe(owner.OfferTime);
        w.WriteValueSafe((byte)(owner.Offer==null?255:System.Array.IndexOf(Catalogue,owner.Offer)));
        w.WriteValueSafe(self.MeleeTime);
        if(self.MeleeTime>0)
        {
            w.WriteValueSafe(self.KnifeDuration==LungeTime);
            if(self.KnifeDuration==LungeTime) w.WriteValueSafe(self.thrust);
        }
        w.WriteValueSafe(self.Tombstone);w.WriteValueSafe(self.RecoveryTime);Put(w,self.Grave);
        w.WriteValueSafe((byte)self.Frags);w.WriteValueSafe((byte)self.Lures);w.WriteValueSafe(self.Cooking);
        w.WriteValueSafe(self.frag.fuse);
        int drops=Mathf.Min(8,pickups.Count);
        w.WriteValueSafe((byte)drops);
        for(int i=0;i<drops;i++)
        {
            var item=pickups[i];Put(w,item.point);w.WriteValueSafe((byte)item.kind);
            w.WriteValueSafe((byte)(item.life*8));
        }
        w.WriteValueSafe(self.Ammo);w.WriteValueSafe(self.Reserve);w.WriteValueSafe(self.Reload);w.WriteValueSafe(self.ReloadDuration);
        w.WriteValueSafe(self.Hit);w.WriteValueSafe(self.Hurt);w.WriteValueSafe(self.Kick);w.WriteValueSafe(self.GrabTime);
        w.WriteValueSafe(self.KnockCount);
        w.WriteValueSafe((sbyte)Mathf.RoundToInt(self.Knock.x*12));w.WriteValueSafe((sbyte)Mathf.RoundToInt(self.Knock.z*12));
        w.WriteValueSafe(self.CurrentSpread);
        w.WriteValueSafe((byte)self.GunIndex);w.WriteValueSafe(self.Packed);w.WriteValueSafe((byte)self.Fitted);
        w.WriteValueSafe(self.MaxHealth);w.WriteValueSafe(self.Revives);
        foreach(bool owned in self.perks) w.WriteValueSafe(owned);
        if(shared.HasValue && w.TryBeginWrite(shared.Value.Length)) shared.Value.CopyTo(w);
        else CrowdFrame(w);
        // Optional snapshot tail. Replacing the list avoids replaying points after a lost frame.
        w.WriteValueSafe((byte)self.awards.Count);
        foreach(var note in self.awards)
        {
            w.WriteValueSafe((ushort)note.Award);
            w.WriteValueSafe((byte)Mathf.CeilToInt(note.Time*100));
        }
        // Only the host rolls the schedule. Every frame repeats it, so a lost frame or a
        // rejoining guest catches up. Kept in the tail so protocol 44 can still read it.
        w.WriteValueSafe((ushort)NextSparrowRound);
        w.WriteValueSafe(clock);
        w.WriteValueSafe((byte)((int)bus.State|bus.Target<<2));
        w.WriteValueSafe(bus.Wait);w.WriteValueSafe(bus.Speed);w.WriteValueSafe(bus.Now.Route);
        WriteGiant(w,self);
        w.WriteValueSafe(self.birdKills);w.WriteValueSafe(self.roadKills);w.WriteValueSafe(self.cleanGiant);
        w.WriteValueSafe((byte)self.runWeaponKills.Count);
        foreach(var entry in self.runWeaponKills)
        {
            w.WriteValueSafe((byte)System.Array.IndexOf(Catalogue,entry.Key));
            w.WriteValueSafe(entry.Value);
        }
        self.stats.Write(w);
        if(!Versus) WriteQuests(w,self);
        var presser=PressOwner;
        w.WriteValueSafe((byte)(presser.InPress==null?255:System.Array.IndexOf(Catalogue,presser.InPress)));
        if(presser.InPress!=null)
        {
            w.WriteValueSafe(presser!=self);w.WriteValueSafe(presser.PressTime);w.WriteValueSafe(presser.PressWas);
            w.WriteValueSafe((byte)presser.PressBefore);w.WriteValueSafe((byte)presser.PressAfter);
        }
        if(Versus) WriteContest(w,self);
        else
        {
            w.WriteValueSafe(self.NestAlert);
            // Share short-lived pickup and nest announcements, including their expiry.
            int notice=self.MessageLeft<=0?-1:self.Message==NestNotice?PrizeNames.Length:System.Array.IndexOf(PrizeNames,self.Message);
            w.WriteValueSafe((sbyte)notice);
            if(notice>=0) w.WriteValueSafe(self.MessageLeft);
            // Optional tail for Zombies guests. Send cumulative counts so packet loss is harmless.
            for(int i=0;i<Catalogue.Length;i++)
                if(self.weaponHeads[i]>0)
                {
                    w.WriteValueSafe((byte)i);
                    w.WriteValueSafe(self.weaponHeads[i]);
                }
        }
    }
    readonly Dictionary<int,Walker> previousWalkers=new(ActiveCap);
    readonly List<Walker> incoming=new(ActiveCap);
    readonly List<Sample> latest=new(ActiveCap);
    internal float sharedCone;
    internal void ReceiveFrame(FastBufferReader r,OplooParty party,double local)
    {
        r.ReadValueSafe(out int wave);Round=wave;r.ReadValueSafe(out byte phase);State=(Phase)phase;
        r.ReadValueSafe(out float time);Timer=time;r.ReadValueSafe(out pending);
        r.ReadValueSafe(out byte gates);
        StreetOpen=(gates&1)!=0;MillOpen=(gates&2)!=0;ChurchOpen=(gates&4)!=0;Powered=(gates&8)!=0;
        ShortcutOpen=(gates&16)!=0;Drained=(gates&32)!=0;StairsOpen=(gates&64)!=0;SparrowRound=(gates&128)!=0;
        for(int i=0;i<boards.Length;i++){r.ReadValueSafe(out byte v);boards[i]=v;}
        for(int i=0;i<fitted.Length;i++){r.ReadValueSafe(out byte v);fitted[i]=v;}
        r.ReadValueSafe(out float insta);Instant=insta;r.ReadValueSafe(out float dbl);Double=dbl;
        r.ReadValueSafe(out int paidForPerk);r.ReadValueSafe(out float receiptTime);r.ReadValueSafe(out MealPerk);
        r.ReadValueSafe(out byte box);ActiveBox=(Site)box;r.ReadValueSafe(out byte offerBox);Box=(Site)offerBox;r.ReadValueSafe(out otherRoll);
        r.ReadValueSafe(out float durationLeft);OfferTime=durationLeft;
        r.ReadValueSafe(out byte offer);Offer=offer==255?null:Catalogue[offer];
        r.ReadValueSafe(out float knife);
        if(knife>0)
        {
            r.ReadValueSafe(out bool lunge);
            KnifeDuration=lunge?LungeTime:QuickTime;
            if(lunge) r.ReadValueSafe(out thrust);
            // Only the first authoritative frame starts movement, never subsequent snapshots.
            if(knife>MeleeTime) thrustLeft=lunge?Mathf.Max(0,ThrustTime-(LungeTime-knife)):0;
        }
        MeleeTime=knife;
        r.ReadValueSafe(out bool tomb);Tombstone=tomb;r.ReadValueSafe(out float recover);RecoveryTime=recover;Grave=Get(r);
        r.ReadValueSafe(out byte frags);Frags=frags;r.ReadValueSafe(out byte lures);Lures=lures;
        r.ReadValueSafe(out bool cooking);Cooking=cooking;r.ReadValueSafe(out frag.fuse);
        r.ReadValueSafe(out byte drops);
        while(pickups.Count>drops) pickups.RemoveAt(pickups.Count-1);
        for(int i=0;i<drops;i++)
        {
            if(i==pickups.Count) pickups.Add(new Pickup());
            var item=pickups[i];item.point=Get(r);
            r.ReadValueSafe(out byte prize);item.kind=(Prize)prize;
            r.ReadValueSafe(out byte life);item.life=life/8f;
        }
        r.ReadValueSafe(out int ammo);Ammo=ammo;r.ReadValueSafe(out int reserve);Reserve=reserve;
        r.ReadValueSafe(out float reload);Reload=reload;r.ReadValueSafe(out float duration);ReloadDuration=duration;
        r.ReadValueSafe(out float hit);Hit=hit;r.ReadValueSafe(out float hurt);Hurt=hurt;
        r.ReadValueSafe(out Vector2 kick);r.ReadValueSafe(out float grab);GrabTime=grab;
        r.ReadValueSafe(out byte knocks);KnockCount=knocks;
        r.ReadValueSafe(out sbyte knockX);r.ReadValueSafe(out sbyte knockZ);Knock=new Vector3(knockX,0,knockZ)/12f;
        r.ReadValueSafe(out sharedCone);
        r.ReadValueSafe(out byte gun);Current=Catalogue[gun];r.ReadValueSafe(out bool pack);Packed=pack;
        r.ReadValueSafe(out byte mod);Fitted=(Mod)mod;r.ReadValueSafe(out int max);MaxHealth=max;
        r.ReadValueSafe(out int charges);Revives=charges;
        for(int i=0;i<perks.Length;i++) r.ReadValueSafe(out perks[i]);
        if(receiptTime>0 && PerkCount>4)
        {
            if(paidForPerk!=perkPaid || receiptTime>MessageLeft)
                Message=PerkReceipt(PerkCount,paidForPerk);
            MessageLeft=receiptTime;
            perkPaid=paidForPerk;
        }
        else if(perkPaid>0){MessageLeft=0;perkPaid=0;}
        int fired=counted;
        r.ReadValueSafe(out byte count);
        for(int i=0;i<count;i++)
        {
            r.ReadValueSafe(out byte slot);var pos=Get(r);r.ReadValueSafe(out short angle);
            r.ReadValueSafe(out short hp);r.ReadValueSafe(out int score);r.ReadValueSafe(out int kills);
            r.ReadValueSafe(out int shots);r.ReadValueSafe(out byte revive);
            r.ReadValueSafe(out ushort bleed);r.ReadValueSafe(out bool spectator);r.ReadValueSafe(out ushort respawns);
            foreach(var p in party.people)
            {
                if(p.slot!=slot) continue;
                p.position=pos;p.yaw=angle/80f;p.health=hp;p.down=hp<=0;p.score=score;p.kills=kills;p.shots=shots;p.revive=revive*.01f;
                p.outOfPlay=spectator;p.bleed=bleed*.01f;p.respawns=respawns;
                if(p==party.Local){Out=spectator;Bleed=p.bleed;Health=hp;Down=p.down;Points=score;Cleared=kills;fired=shots;}
            }
        }
        Settle(fired,kick);
        incoming.Clear();latest.Clear();
        previousWalkers.Clear();
        foreach(var old in active) previousWalkers[old.slot]=old;
        r.ReadValueSafe(out byte n);
        for(int i=0;i<n;i++)
        {
            r.ReadValueSafe(out int id);
            previousWalkers.Remove(id,out var e);
            e??=new Walker{slot=id,hp=1,level=Level};
            incoming.Add(e);
            var s=new Sample{position=Get(r)};
            r.ReadValueSafe(out short heading);s.heading=heading*.0001f;
            r.ReadValueSafe(out byte flags);s.runner=(flags&1)!=0;s.crawler=(flags&2)!=0;s.sparrow=(flags&32)!=0;s.farmer=(flags&64)!=0;s.pig=(flags&128)!=0;s.attack=(Attack)((flags>>2)&7);
            r.ReadValueSafe(out byte swing);s.swing=swing*.01f;r.ReadValueSafe(out byte age);s.age=age*.01f;
            r.ReadValueSafe(out short lift);s.gateLift=lift*.01f;r.ReadValueSafe(out byte vault);s.vault=vault*.01f;
            r.ReadValueSafe(out s.travel);r.ReadValueSafe(out byte gait);s.gait=gait*.01f;
            latest.Add(s);
        }
        foreach(var old in active) if(previousWalkers.ContainsKey(old.slot)){old.hp=0;fallen.Add(old);}
        active.Clear();active.AddRange(incoming);
        if(r.Position<r.Length)
        {
            r.ReadValueSafe(out byte awardCount);
            awards.Clear();
            for(int i=0;i<awardCount;i++)
            {
                r.ReadValueSafe(out ushort amount);
                r.ReadValueSafe(out byte remaining);
                awards.Add(new AwardNote(amount,"",remaining*.01f));
            }
        }
        if(r.Position<r.Length){r.ReadValueSafe(out ushort sparrows);NextSparrowRound=sparrows;}
        // Without the host clock, arrival time still gives a usable timeline.
        double sent=local;
        if(r.Position<r.Length) r.ReadValueSafe(out sent);
        guestClock.Receive(sent,local);
        if(r.Position<r.Length)
        {
            r.ReadValueSafe(out byte ride);r.ReadValueSafe(out float wait);
            r.ReadValueSafe(out float speed);r.ReadValueSafe(out float place);
            bus.Receive(sent,(Shuttle.Stage)(ride&3),ride>>2&3,wait,speed,place);
        }
        if(r.Position<r.Length)
        {
            ReadGiant(r,sent);
            r.ReadValueSafe(out birdKills);r.ReadValueSafe(out roadKills);r.ReadValueSafe(out cleanGiant);
            r.ReadValueSafe(out byte weapons);
            runWeaponKills.Clear();
            System.Array.Clear(weaponHeads,0,weaponHeads.Length);
            for(int i=0;i<weapons;i++)
            {
                r.ReadValueSafe(out byte id);r.ReadValueSafe(out int total);
                if(id<Catalogue.Length) runWeaponKills[Catalogue[id]]=total;
            }
            stats.Read(r);
            if(!Versus) ReadQuests(r);
        }
        if(r.Position<r.Length)
        {
            r.ReadValueSafe(out byte pressed);
            otherPress=false;
            if(pressed==255) ClearPress();
            else
            {
                InPress=Catalogue[pressed];
                r.ReadValueSafe(out otherPress);r.ReadValueSafe(out float left);PressTime=left;
                r.ReadValueSafe(out bool before);PressWas=before;
                r.ReadValueSafe(out byte old);PressBefore=(Mod)old;r.ReadValueSafe(out byte fresh);PressAfter=(Mod)fresh;
            }
        }
        if(Versus && r.Position<r.Length) ReadContest(r,party,sent);
        else if(r.Position<r.Length)
        {
            r.ReadValueSafe(out sbyte alert);NestAlert=alert;
            r.ReadValueSafe(out sbyte notice);
            if(notice>=0)
            {
                r.ReadValueSafe(out float noticeTime);
                Message=notice==PrizeNames.Length?NestNotice:PrizeNames[notice];
                MessageLeft=noticeTime;
            }
            else if(Message==NestNotice || System.Array.IndexOf(PrizeNames,Message)>=0) MessageLeft=0;
            while(r.Length-r.Position>=5)
            {
                r.ReadValueSafe(out byte gunIndex);
                r.ReadValueSafe(out int headCount);
                if(gunIndex<Catalogue.Length) weaponHeads[gunIndex]=headCount;
            }
        }
        for(int i=0;i<incoming.Count;i++)
        {
            var e=incoming[i];
            var s=latest[i];
            s.time=sent;
            bool arrived=e.track==null;
            (e.track??=new Track()).Add(s);
            if(arrived) e.track.Show(e,sent,0);
        }
    }
    internal void AgeBodies(float dt)
    {
        AgeAwards(dt);
        for(int i=fallen.Count-1;i>=0;i--) 
        {
            Catch(fallen[i]);
            Tumble(fallen[i]);
            Sail(fallen[i],dt);
            if((fallen[i].fall+=dt)>BodyLife(fallen[i])) fallen.RemoveAt(i);
        }
        for(int i=gales.Count-1;i>=0;i--) if((gales[i].age+=dt)>GaleLife) gales.RemoveAt(i);
    }
}
