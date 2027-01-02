using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

// A planned handover is taken between ticks. Use fresh, single-use seat tokens so the
// successor never needs an old reconnect ticket, and names need not be unique.
public sealed partial class NightWatch
{
    [Serializable]
    internal class MatchCopy
    {
        public List<GroundGun> weapons;
        public string match;
        public int round,pending,serial,limit,next,field,box,spawned;
        public int[] teams,boards,fitted;
        public Phase phase;
        public float time,instant,twice;
        public bool street,mill,church,power,shortcut,stairs,drained,sparrows;
        public List<SeatCopy> seats=new();
        public List<EnemyCopy> enemies=new();
        public int bossHp,bossMax,bossNext,woken,summoned;
        public Giant.Act bossAct;
        public float bossAge,bossYaw;
        public bool prized,blooded;
        public bool weir,broken;
        public Vector3 boss;
        public int stop;
        public SideQuests quests;
        public int rolls,boxUse,bell;
        public bool firstBox;
        public List<Pickup> pickups;
        public Shuttle.Stage stage;
        public float wait,speed,z;
    }
    [Serializable]
    internal class EnemyCopy
    {
        public int slot,hp;
        public Vector3 at,heading;
        public bool runner,crawler,sparrow,farmer,pig;
        public float age,lift;
    }
    [Serializable]
    internal class GunCopy
    {
        public int gun,ammo,stock;
        public Mod mod;
        public bool packed;
        public GunCopy((Gear gun,bool packed,Mod mod,int ammo,int stock) g)
        {
            gun=Array.IndexOf(Catalogue,g.gun);packed=g.packed;mod=g.mod;ammo=g.ammo;stock=g.stock;
        }
        public (Gear,bool,Mod,int,int) Get()=>(gun>=0?Catalogue[gun]:null,packed,mod,ammo,stock);
    }
    [Serializable]
    internal class SeatCopy
    {
        public string token,name;
        // The one who hosted when this copy was made.
        public bool host;
        // The gun in the Pack-a-Punch and the one in the weapon box. Minus one is none.
        public int press=-1,offer=-1,offerBox;
        public float pressTime,offerTime;
        public bool pressWas;
        public Mod pressBefore,pressAfter;
        public int slot,team,tier,kills,points,hp,max,downs,heads,revives,assists,frags,lures,packs,charges,extra,birds,road;
        public bool down,outOfPlay,meal,tomb,clean,giantHurt;
        public int shots,streak,boons;
        public Throw firstThrow,secondThrow;
        public float shield;
        public string nextKit;
        public float bleed,yaw;
        public Vector3 at;
        public bool[] perks;
        public int[] weapons,weaponHeads;
        public GunCopy held,second,third,before;
        public RunStats stats;
    }
    // A host who leaves on purpose needs no seat. One who loses the connection comes back.
    internal MatchCopy CopyMatch(string id,bool everyone=false,OplooParty.Member solo=null)
    {
        var c=new MatchCopy{match=id,round=Round,pending=pending+partyLeft,serial=serial,limit=Limit,next=NextSparrowRound,
            weapons=new(drops),field=(int)Field,box=(int)ActiveBox,spawned=spawned,teams=TeamScore,boards=boards,fitted=fitted,
            phase=State,time=Timer,instant=Instant,twice=Double,street=StreetOpen,mill=MillOpen,church=ChurchOpen,
            power=Powered,shortcut=ShortcutOpen,stairs=StairsOpen,drained=Drained,sparrows=SparrowRound,
            weir=giant.Open,bossHp=giant.hp,bossMax=giant.max,bossNext=giant.nextRound,woken=giant.woken,
            bossAct=giant.now.act,bossAge=giant.now.age,bossYaw=giant.now.yaw,summoned=summoned,prized=prized,blooded=blooded,
            quests=quests,boss=giant.now.position,broken=giant.now.broken,rolls=rolls,boxUse=boxUse,bell=bellRound,firstBox=firstBox,pickups=new(pickups),stop=bus.Target,stage=bus.State,wait=bus.Wait,speed=bus.Speed,z=bus.Now.Route};
        if(!Versus) foreach(var e in active)
        {
            if(e.nestOwner!=null) continue;
            c.enemies.Add(new EnemyCopy{slot=e.slot,hp=e.hp,at=e.position,heading=e.heading,age=e.age,
                runner=e.runner,crawler=e.crawler,sparrow=e.sparrow,farmer=e.farmer,pig=e.pig,lift=e.gateLift});
        }
        foreach(var m in solo==null?squad:new List<OplooParty.Member>{solo})
        {
            if(m.id==0 && !everyone) continue;
            var s=m.survivor;
            var copy=new SeatCopy{token=Guid.NewGuid().ToString("N"),name=m.name,host=m.id==0,
                press=s.InPress==null?-1:Array.IndexOf(Catalogue,s.InPress),pressTime=s.PressTime,pressWas=s.PressWas,
                pressBefore=s.PressBefore,pressAfter=s.PressAfter,
                offer=s.OfferTime>0?Array.IndexOf(Catalogue,s.Offer):-1,offerTime=s.OfferTime,offerBox=(int)s.Box,
                slot=m.slot,team=m.team,tier=m.tier,
                kills=s.Cleared,points=s.Points,hp=s.Health,max=s.MaxHealth,downs=s.Downs,heads=s.Headshots,
                shots=s.Shots,streak=s.Streak,boons=s.boons,shield=s.shield,giantHurt=s.giantHurt,
                firstThrow=s.FirstThrow,secondThrow=s.SecondThrow,nextKit=Versus?m.kit?.Save():null,
                revives=m.revives,assists=Versus?s.Assists:m.assists,frags=s.Frags,lures=s.Lures,packs=s.FreePacks,charges=s.Revives,
                extra=s.extraSlot,birds=s.birdKills,road=s.roadKills,down=s.Down,outOfPlay=s.Out,meal=s.MealPerk,
                tomb=s.Tombstone,clean=s.cleanGiant,bleed=s.Bleed,yaw=m.yaw,at=m.position,perks=s.perks,
                held=new(s.HeldGun),second=new(s.SecondGun),third=new(s.third),before=new(s.savedBeforeDown),
                stats=s.stats,weaponHeads=s.weaponHeads,weapons=new int[Catalogue.Length]};
            foreach(var pair in s.runWeaponKills) copy.weapons[Array.IndexOf(Catalogue,pair.Key)]=pair.Value;
            c.seats.Add(copy);
        }
        return c;
    }

    internal void ResumeMatch(MatchCopy c,OplooParty.Member solo=null)
    {
        Round=c.round;pending=c.pending;serial=c.serial;Limit=c.limit;NextSparrowRound=c.next;spawned=c.spawned;
        rolls=c.rolls;boxUse=c.boxUse;bellRound=c.bell;firstBox=c.firstBox;pickups.Clear();if(c.pickups!=null) pickups.AddRange(c.pickups);
        drops.Clear();if(c.weapons!=null) drops.AddRange(c.weapons);
        ActiveBox=(Site)c.box;c.teams.CopyTo(TeamScore,0);c.boards.CopyTo(boards,0);c.fitted.CopyTo(fitted,0);
        State=c.phase;Timer=c.time;Instant=c.instant;Double=c.twice;StreetOpen=c.street;MillOpen=c.mill;
        ChurchOpen=c.church;Powered=c.power;ShortcutOpen=c.shortcut;StairsOpen=c.stairs;Drained=c.drained;SparrowRound=c.sparrows;
        CopyQuests(c.quests);
        bus.Receive(0,c.stage,c.stop,c.wait,c.speed,c.z);
        blooded=c.blooded;
        if(!Versus)
        {
            paths.SetMill(MillOpen);
            paths.SetNorth(ChurchOpen,ShortcutOpen);
            paths.SetSouth(c.weir);
            giant.Open=c.weir;giant.nextRound=c.bossNext;giant.woken=c.woken;
            giant.hp=c.bossHp;giant.max=c.bossMax;
            summoned=c.summoned;prized=c.prized;
            // Keep waking and freezing on their timelines, including the prize.
            // Restart attacks in pursuit so damage cannot fire twice.
            if(c.bossAct!=Giant.Act.Bronze)
            {
                bool transition=c.bossAct is Giant.Act.Waking or Giant.Act.Freeze;
                giant.now=new Giant.Moment{act=transition?c.bossAct:Giant.Act.Hunt,age=transition?c.bossAge:0,
                    position=c.boss,yaw=c.bossYaw,broken=c.broken};
                if(giant.Fighting) giant.BakeGround();
            }
        }
        active.Clear();
        foreach(var e in c.enemies) active.Add(new Walker{level=Level,slot=e.slot,hp=e.hp,position=e.at,heading=e.heading,
            age=e.age,runner=e.runner,crawler=e.crawler,sparrow=e.sparrow,farmer=e.farmer,pig=e.pig,gateLift=e.lift});
        foreach(var m in solo==null?squad:new List<OplooParty.Member>{solo})
        {
            var a=c.seats.Find(p=>p.slot==m.slot);
            var s=m.survivor;
            m.tier=a.tier;m.revives=a.revives;m.assists=a.assists;m.yaw=a.yaw;m.position=s.lastPlayer=a.at;m.respawns++;
            s.Round=c.round;s.State=c.phase;s.Timer=c.time;s.Cleared=a.kills;s.Points=a.points;s.Health=a.hp;s.MaxHealth=a.max;
            s.Downs=a.downs;s.Headshots=a.heads;s.Frags=a.frags;s.Lures=a.lures;s.FreePacks=a.packs;s.Revives=a.charges;
            s.extraSlot=a.extra;s.birdKills=a.birds;s.roadKills=a.road;s.Down=a.down;s.Out=a.outOfPlay;s.MealPerk=a.meal;
            s.Tombstone=a.tomb;s.cleanGiant=a.clean;s.Bleed=a.bleed;a.perks.CopyTo(s.perks,0);
            s.HeldGun=a.held.Get();s.SecondGun=a.second.Get();s.third=a.third.Get();s.savedBeforeDown=a.before.Get();
            a.weaponHeads?.CopyTo(s.weaponHeads,0);
            s.stats=a.stats??new();
            for(int i=0;i<a.weapons.Length;i++) if(a.weapons[i]>0) s.runWeaponKills[Catalogue[i]]=a.weapons[i];
            if(a.press>=0)
            {
                s.InPress=Catalogue[a.press];s.PressTime=a.pressTime;s.PressWas=a.pressWas;
                s.PressBefore=a.pressBefore;s.PressAfter=a.pressAfter;
            }
            if(a.offer>=0){s.Offer=Catalogue[a.offer];s.OfferTime=a.offerTime;s.Box=(Site)a.offerBox;}
            s.Shots=a.shots;s.giantHurt=a.giantHurt;
            if(Versus)
            {
                // A class chosen mid-life applies on the next spawn only.
                m.kit=Kit.Load(a.nextKit,Kits[0]);
                s.boons=a.boons;s.FirstThrow=a.firstThrow;s.SecondThrow=a.secondThrow;
                s.Assists=a.assists;s.Streak=a.streak;s.shield=a.shield;
            }
            s.Hurt=2;
        }
        RefreshRoutes();
    }
}

internal sealed partial class OplooParty
{
    internal NightWatch.MatchCopy resume;
    readonly System.Text.StringBuilder incoming=new();
    string transferTicket;
    // Keep the last complete copy separate from the next one in flight.
    // The room code and private seat tokens stay valid across refreshes so a
    // disconnect between deliveries cannot strand guests on different copies.
    float backupAt;
    string backupCode,backupToken,backupJson;
    int backupSeat;
    readonly List<Member> backupRoster=new();
    readonly Dictionary<int,string> backupTokens=new();
    internal bool testHostLoss;
    // Where a host finds its own match back after losing the connection. This outlives the
    // backup, which goes as soon as the first guest drops out.
    string homeCode,homeToken;
    float homeUntil;

    void ClearBackup()
    {
        backupCode=backupToken=backupJson=null;
        backupRoster.Clear();
        backupTokens.Clear();
        incoming.Clear();
        backupAt=0;
    }

    void RefreshBackup()
    {
        if(Migrating || Time.realtimeSinceStartup<backupAt || !CanPass) return;
        backupAt=Time.realtimeSinceStartup+4;
        var next=people.Find(p=>p.id!=0 && !p.Bot);
        SendTransfer(next,true);
    }

    void SendTransfer(Member next,bool backup=false)
    {
        var copy=CanPass?people[0].survivor.CopyMatch(matchId,backup):null;
        // A planned handover uses the same code and seats as the backups. Somebody who loses the
        // connection before the news arrives then still ends up in the same room.
        if(copy!=null)
        {
            if(backupCode==null)
            {
                backupRoster.AddRange(people);
                backupCode=Guid.NewGuid().ToString("N");
                foreach(var p in people) backupTokens.Add(p.slot,Guid.NewGuid().ToString("N"));
            }
            foreach(var seat in copy.seats) seat.token=backupTokens[seat.slot];
            homeCode=backupCode;homeToken=backupTokens[Local.slot];
            homeUntil=Time.realtimeSinceStartup+40;
        }
        if(copy!=null)
        {
            string json=JsonUtility.ToJson(copy);
            for(int i=0;i<json.Length;i+=450)
            {
                using var part=Packet(18);
                part.WriteValueSafe(i==0);
                part.WriteValueSafe(json.Substring(i,Math.Min(450,json.Length-i)));
                Send(next.id,part);
            }
        }
        string code=copy!=null?backupCode:Guid.NewGuid().ToString("N");
        foreach(var p in people)
        {
            if(p.id==0 || p.Bot) continue;
            using var w=Packet(backup?(byte)19:(byte)16);
            w.WriteValueSafe(code);w.WriteValueSafe((byte)next.slot);
            w.WriteValueSafe(copy?.seats.Find(a=>a.slot==p.slot)?.token??"");
            Send(p.id,w);
        }
    }

    void ReceiveBackup(FastBufferReader r)
    {
        if(!playing || Migrating || Local==null) return;
        r.ReadValueSafe(out backupCode);
        r.ReadValueSafe(out byte seat);
        backupSeat=seat;
        r.ReadValueSafe(out backupToken);
        if(Local.slot==seat) backupJson=incoming.ToString();
        incoming.Clear();
    }

    void ReceiveTransfer(ulong sender,FastBufferReader r)
    {
        if(sender!=0 || host || !playing || Migrating) return;
        r.ReadValueSafe(out bool first);r.ReadValueSafe(out string piece);
        if(first) incoming.Clear();
        if(incoming.Length<131072) incoming.Append(piece);
    }
    internal bool CanPass=>host && live && playing && !people[0].survivor.Finished &&
        people.Exists(p=>!p.Bot && p.id!=0) && (mode==NightWatch.Contest.Zombies || people.Count>2) &&
        (mode!=NightWatch.Contest.Teams || people.Exists(p=>p.id!=0 && p.team==0) && people.Exists(p=>p.id!=0 && p.team==1));
}
