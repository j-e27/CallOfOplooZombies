using System.Collections.Generic;
using UnityEngine;

// Player against player: team deathmatch, free for all and gun game. The host resolves every shot,
// as in co-op. The other players stand in the shooter's list of enemies while that shooter's part
// of a tick runs, so every weapon, the knife and grenades work on them without a second set of rules.
public sealed partial class NightWatch
{
    public enum Contest : byte { Zombies, Teams, Everyone, GunGame }
    public static readonly string[] ContestNames={"Zombies","Team deathmatch","Free for all","Gun game"};
    public static readonly string[] ContestNotes={
        "Survive the rounds together.",
        "Two teams. Every kill is a point for your team.",
        "Everyone for themselves. Most kills wins.",
        "Climb through 20 guns. A knife sets your victim back one gun."};
    public static readonly string[] TeamNames={"Team Mill","Team Church"};
    public sealed partial class Walker
    {
        // Set on the stand-in of a player, never on a zombie.
        internal OplooParty.Member rival;
        // How far a crouching player ducks, metres.
        internal float stoop;
    }

    public Contest Mode {get;private set;}
    public bool Versus=>Mode!=Contest.Zombies;
    public bool Waiting=>Versus && State==Phase.Break;
    public readonly int[] TeamScore=new int[2];
    // The slot of the player who hit this one last.
    internal const int Nobody=255;
    internal int HitFrom {get;private set;}=Nobody;
    internal const float Countdown=8,RespawnTime=3,SpawnShield=2,VersusTime=600,GunGameTime=900;
    internal static int MatchMinutes(Contest mode)=>Mathf.RoundToInt((mode==Contest.GunGame?GunGameTime:VersusTime)/60);
    const float Crouch=.34f;
    // Killed with something that is not in the Catalogue.
    internal const int KnifeKill=254,GrenadeKill=253,NoWeapon=252;
    // Killer or Nobody, victim, what did it, and whether it was a headshot.
    internal System.Action<int,int,int,bool> Killed;
    // Everyone on their feet on the host, and everyone else on a guest.
    readonly List<Walker> bodies=new(8);
    NightWatch match;
    OplooParty.Member me;
    float shield,alone;
    bool promoted;

    static Gear Gun(string key)=>System.Array.Find(Catalogue,g=>g.Key==key);
    // Built on first use, so they do not depend on the order in which the static tables are made.
    static class Armoury
    {
        internal static readonly Kit[] Kits={
            new("Rifle","brak",Mod.Reflex,"k12",Mod.None,Throw.Grenade,Throw.Flash,Boon.Deadshot,Boon.Meal,Boon.QuickRevive),
            new("Fast","msmc",Mod.Quickdraw,"vijf",Mod.None,Throw.Flash,Throw.Smoke,Boon.Oranje,Boon.Meal,Boon.DoubleTap),
            new("Close","donder",Mod.Grip,"wolf",Mod.None,Throw.Flash,Throw.Smoke,Boon.Oranje,Boon.Juggernog,Boon.QuickRevive),
            new("Heavy","hamer",Mod.Grip,"k12",Mod.None,Throw.Grenade,Throw.Smoke,Boon.Juggernog,Boon.Meal,Boon.Deadshot),
            new("Sniper","reiger",Mod.Quickdraw,"vijf",Mod.None,Throw.Smoke,Throw.Flash,Boon.Oranje,Boon.Meal,Boon.QuickRevive)};
        internal static readonly Gear[] Ladder=Climb();
        // Pistols, automatic weapons, precision and the single-shot finish.
        static Gear[] Climb()=>System.Array.ConvertAll(new[]{
            "vijf","k12","msmc","spark","duin","brak","vespers","peel","valk","donder",
            "cinder","eclipse","zaag","sperwer","reiger","wolf","straal","op12","buis","boog"
        },Gun);
    }
    public static Gear[] Ladder=>Armoury.Ladder;

    public static int ScoreLimit(Contest mode,int players)=>mode switch {
        Contest.Teams=>Mathf.Clamp(players*10,20,60),
        Contest.Everyone=>Mathf.Clamp(5+players*5,15,30),
        _=>Ladder.Length};
    // Fixed when the match starts, so it does not drop when someone leaves.
    public int Limit {get;private set;}

    // Damage for 100 health: close, far. Zombie damage would make every rifle a one-shot kill.
    static (int close,int far) RivalBase(Gear gun)=>gun.Key switch {
        "op12"=>(34,20),"wolf"=>(70,45),"duin"=>(34,20),"msmc"=>(28,16),
        "vespers" or "galm"=>(30,22),"eclipse"=>(30,24),"valk"=>(40,30),"eik"=>(50,35),
        "cinder"=>(30,4),"donder"=>(18,3),"storm"=>(17,3),"reiger"=>(110,100),"kanon"=>(108,90),
        "dubbel"=>(28,3),"zaag"=>(22,17),"sperwer"=>(70,65),"boer"=>(75,65),"licht"=>(38,28),"prik"=>(20,11),
        _=>gun.Class switch {
            WeaponClass.Smg=>(29,17),WeaponClass.Rifle=>(36,26),WeaponClass.Lmg=>(32,25),
            WeaponClass.Shotgun=>(26,3),WeaponClass.Sniper=>(70,60),
            WeaponClass.Energy or WeaponClass.Wind or WeaponClass.Launcher or WeaponClass.Crossbow=>(PlayerHealth,PlayerHealth),
            _=>(36,22)}};
    const float FragDamage=160,BoltDamage=75;
    int RivalDamage(Gear gun,float distance,ZoneHit zone,float energy)
    {
        var (close,far)=RivalBase(gun);
        float t=Mathf.Clamp01((distance/RangeScale-gun.FalloffStart)/Mathf.Max(.01f,gun.FalloffEnd-gun.FalloffStart));
        float hit=Mathf.Lerp(close,far,t);
        if(zone==ZoneHit.Head) hit*=gun.Class==WeaponClass.Shotgun?1:gun.Class==WeaponClass.Sniper?2:1.4f;
        if(zone==ZoneHit.Leg || gun.Key=="kanon" && zone==ZoneHit.Arm) hit*=.8f;
        return Mathf.Max(1,Mathf.RoundToInt(hit*energy));
    }

    void ResetVersus()
    {
        Mode=Contest.Zombies;
        match=null;me=null;Killed=null;
        ResetBots();
        bodies.Clear();
        drops.Clear();
        finalBy=finalOf=Nobody;
        spawns.Clear();
        Field=Battleground.Auto;
        TeamScore[0]=TeamScore[1]=Limit=0;
        HitFrom=Nobody;
        shield=alone=0;
        promoted=false;
        ResetMedals();
        ResetThrowables();
    }
    // Everyone's own simulation, on the host and on the guest.
    void Enter(Contest mode,int players,Battleground ground)
    {
        Mode=mode;
        Field=ground;
        Limit=ScoreLimit(mode,players);
        var rules=MatchRules.Default;
        rules.Sparrows=SparrowRule.Off;
        rules.Ammo=mode==Contest.GunGame;
        Rules=rules;
        active.Clear();
        pending=0;Points=0;
        State=Phase.Break;
        Timer=Countdown;
        Drained=StairsOpen=StreetOpen=true;
        ChurchOpen=ShortcutOpen=Area.Church;
        System.Array.Fill(fitted,0);
        Frags=mode==Contest.GunGame?0:2;
        Lures=0;
    }
    internal void JoinVersus(Contest mode,int players,Battleground ground)=>Enter(mode,players,ground);
    // Host only, once every member has a survivor.
    internal void StartVersus(Contest mode,Battleground ground,int health=PlayerHealth)
    {
        foreach(var m in squad)
        {
            var s=m.survivor;
            s.Enter(mode,squad.Count,ground);
            s.MaxHealth=health;
            s.match=this;s.me=m;
            s.Out=true;
            m.tier=0;
            m.mind=null;
            if(m.Bot) m.kit=Kits[loot.Next(Kits.Length)];
            m.body=new Walker{slot=m.slot,rival=m,age=1,hp=health,heading=Vector3.forward};
        }
        FindSpawns();
        foreach(var m in squad) Spawn(m);
    }

    void Spawn(OplooParty.Member m)
    {
        var s=m.survivor;
        m.position=m.spawn=PickSpawn(m);
        m.respawns++;m.buttons=0;
        s.lastPlayer=m.position;
        s.Down=s.Out=false;
        s.Bleed=0;
        s.Health=s.MaxHealth;
        System.Array.Clear(s.harm,0,s.harm.Length);
        s.recovery=s.healing=s.Hurt=0;
        s.fullTime=2;
        s.HitFrom=Nobody;
        s.shield=SpawnShield;
        s.Dazed=0;
        s.Arm();
    }
    void Arm()
    {
        var kit=Mode==Contest.GunGame?null:me.kit??Kits[0];
        if(kit==null) Hand(Ladder[me.tier],Mod.None,null,Mod.None);
        else Hand(kit.Main,kit.MainMod,kit.Side,kit.SideMod);
        TakeKit(kit);
        promoted=false;
    }
    void Hand(Gear main,Mod mainMod,Gear side,Mod sideMod)
    {
        ResetGear();
        Current=main;
        Fitted=mainMod;
        Ammo=Capacity;
        Reserve=Gear.ReserveCount(main,false,main.Size);
        if(side!=null){Spare=side;spareMod=sideMod;stored=SpareCapacity;stock=Gear.ReserveCount(side,false,side.Size);}
        Reload=Cooldown=MeleeTime=0;
        burst=0;
        Kick=Vector2.zero;
        NameTime=2.5f;
        ChangeWeapon();
    }
    // A player who dropped out comes back at a fresh spot.
    void ResumeVersus(OplooParty.Member m)
    {
        m.survivor.State=State;
        m.survivor.Out=true;
        Spawn(m);
    }

    // ---- one tick on the host

    internal void VersusTick(float dt)
    {
        if(Finished) return;
        AgeDrops(dt);
        Timer=Mathf.Max(0,Timer-dt);
        if(Timer<=0)
        {
            if(State!=Phase.Break){Conclude();return;}
            foreach(var m in squad) m.survivor.State=Phase.Wave;
            Timer=Mode==Contest.GunGame?GunGameTime:VersusTime;
        }
        foreach(var m in squad) Mirror(m);
        // Nobody left on the other side: wait as long as a seat stays reserved, then stop.
        bool opposed=false;
        foreach(var a in squad) foreach(var b in squad) opposed |= Foes(a,b);
        alone=opposed?0:alone+dt;
        if(alone>120){Conclude();return;}
        for(int i=0;i<squad.Count && !Finished;i++) VersusStep(squad[i],dt);
        TickThrowables(dt);
        bodies.Clear();
        foreach(var m in squad) if(!m.survivor.Out){Mirror(m);bodies.Add(m.body);}
    }
    static void Mirror(OplooParty.Member m)
    {
        var b=m.body;
        b.position=m.position;
        b.heading=Quaternion.Euler(0,m.yaw,0)*Vector3.forward;
        b.hp=m.survivor.Health;
        b.crawler=false;
        b.stoop=(m.buttons&128)!=0?Crouch:0;
        b.legDamage=0;b.stagger=0;b.shove=Vector3.zero;
    }
    void VersusStep(OplooParty.Member m,float dt)
    {
        var s=m.survivor;
        bool local=s==this;
        var pos=m.position;
        var dir=Quaternion.Euler(m.pitch,m.yaw,0)*Vector3.forward;
        s.elapsed+=dt;
        s.NameTime=Mathf.Max(0,s.NameTime-dt);
        s.MessageLeft=Mathf.Max(0,s.MessageLeft-dt);
        s.Hurt=Mathf.Max(0,s.Hurt-dt);
        s.Hit=Mathf.Max(0,s.Hit-dt);
        s.TickKnife(dt);
        s.shield=Mathf.Max(0,s.shield-dt);
        s.Dazed=Mathf.Max(0,s.Dazed-dt);
        s.AgeAwards(dt);
        s.Timers(dt);
        s.active.Clear();
        foreach(var o in squad)
        {
            if(o.survivor.Out || !Foes(m,o)) continue;
            // The host aims at what is on screen, which trails the last input of a guest a little.
            if(local && o.model!=null) o.body.position=o.model.position;
            s.active.Add(o.body);
        }
        if(s.Out)
        {
            // Whatever they threw or fired still lands.
            s.TickEquipment(dt);
            s.active.Clear();
            m.buttons=0;
            if(!Finished && (s.Bleed=Mathf.Max(0,s.Bleed-dt))<=0) Spawn(m);
            Restore(local);
            return;
        }
        s.Recover(dt);
        // Inputs arrive about 30 times a second, so most ticks of a guest see no movement.
        var walked=pos-s.lastPlayer;
        walked.y=0;
        s.motionGrace=walked.sqrMagnitude>.0001f?.12f:Mathf.Max(0,s.motionGrace-dt);
        s.moving=s.motionGrace>0;
        s.lastPlayer=pos;
        // Until the start everyone can look around and aim, and nothing else.
        int keys=State==Phase.Break?m.buttons&(32|128):m.buttons;
        if(!local)
        {
            s.EyeHeight=(keys&128)!=0?.92f:1.52f;
            s.StanceSpread=(keys&128)!=0?.72f:1;
        }
        s.Sprinting=(keys&16384)!=0;
        if(s.Sprinting) s.CarryWeapon(.095f+s.AimTime*.25f);
        s.EquipmentInput((keys&1024)!=0,(keys&2048)!=0,(keys&4096)!=0,pos,s.Recoiled(dir));
        s.TickEquipment(dt);
        if(!s.Out)
        {
            s.aimHold=Mathf.MoveTowards(s.aimHold,(keys&32)!=0 && s.Reload<=0 && s.MeleeTime<=0?1:0,dt/s.AimTime);
            if((keys&4)!=0 && Exchange(s,pos)) keys=0;
            if((keys&8)!=0) s.Swap();
            bool shot=(keys&1)!=0;
            int before=s.Shots;
            s.ReloadTick(dt,(keys&2)!=0,shot);
            if(!local && m.view>=0)
            {
                s.sight=rewind;
                s.sightTime=System.Math.Max(m.view,clock-MaxRewind);
            }
            if((keys&512)!=0){s.shield=0;s.Knife(dir,(keys&OplooParty.Lunge)!=0);}
            s.Trigger(pos+Vector3.up*s.EyeHeight,dir,shot,(keys&16)!=0);
            s.sight=null;
            if(s.Shots!=before || s.Cooking) s.shield=0;
        }
        s.active.Clear();
        if(s.promoted && !s.Out && !Finished) s.Arm();
        m.buttons&=~OplooParty.Edges;
        Restore(local);
    }
    void Restore(bool moved)
    {
        if(moved) foreach(var o in squad) o.body.position=o.position;
    }

    // ---- damage between players. `this` is whoever fired.

    void Wound(OplooParty.Member target,int damage,bool head,int weapon)
    {
        var v=target.survivor;
        if(v.Out || v.shield>0 || State!=Phase.Wave) return;
        Hit=.12f;
        v.HitFrom=me.slot;
        v.NoteHarm(me.slot,damage);
        stats.dealt=RunStats.Add(stats.dealt,Mathf.Min(damage,v.Health));
        v.Damage(damage);
        target.body.hp=v.Health;
        if(v.Health<=0) match.Fell(v,this,weapon,head);
    }
    // The own grenade or Ray Gun.
    void HurtSelf(int damage)
    {
        if(Out || shield>0 || State!=Phase.Wave) return;
        HitFrom=Nobody;
        Damage(damage);
        if(Health<=0) match.Fell(this,null,NoWeapon,false);
    }
    void Fell(NightWatch v,NightWatch killer,int weapon,bool head)
    {
        if(Mode!=Contest.GunGame) DropWeapon(v);
        v.lethalWeapon=weapon;v.lethalHead=head;
        v.Down=v.Out=true;
        v.Downs++;
        v.Bleed=RespawnTime;
        if(v.Cooking){v.Cooking=false;v.frag.velocity=Vector3.zero;}
        v.MeleeTime=v.Reload=v.Cooldown=0;
        v.burst=0;
        bool setBack=killer==null || weapon==KnifeKill;
        if(Mode==Contest.GunGame && setBack) v.me.tier=Mathf.Max(0,v.me.tier-1);
        Killed?.Invoke(killer==null?Nobody:killer.me.slot,v.me.slot,weapon,head);
        Honour(killer,v);
        if(killer==null) return;
        killer.Cleared++;
        killer.stats.Kill();
        if(weapon==KnifeKill) killer.stats.knives++;
        else if(weapon==GrenadeKill) killer.stats.blasts++;
        else killer.stats.farthest=Mathf.Max(killer.stats.farthest,Vector3.Distance(killer.lastPlayer,v.lastPlayer));
        if(weapon<Catalogue.Length) killer.RecordKill(Catalogue[weapon],head);
        else if(head) killer.Headshots++;
        killer.Points+=100;
        killer.NoteAward(100,head?"HEADSHOT":weapon==KnifeKill?"MELEE":"KILL");
        if(Mode==Contest.Teams)
        {
            if(++TeamScore[killer.me.team]>=Limit) Conclude();
        }
        else if(Mode==Contest.Everyone)
        {
            if(killer.Cleared>=Limit) Conclude();
        }
        // Only the gun of this step counts, so one shot through two players is one step.
        else if(weapon<Catalogue.Length && Catalogue[weapon]==Ladder[killer.me.tier])
        {
            if(killer.me.tier==Ladder.Length-1){killer.me.done=true;Conclude();}
            else {killer.me.tier++;killer.promoted=true;}
        }
        if(Finished && finalBy==Nobody)
        {
            finalBy=killer.me.slot;finalOf=v.me.slot;finalGun=weapon;finalHead=head;
        }
    }
    void Conclude()
    {
        Timer=0;
        foreach(var m in squad) m.survivor.State=Phase.Lost;
    }

    // ---- standings, the same on every screen

    internal int Rank(OplooParty.Member a,OplooParty.Member b)
    {
        if(Mode==Contest.GunGame && a.done!=b.done) return a.done?-1:1;
        if(Mode==Contest.GunGame && a.tier!=b.tier) return b.tier-a.tier;
        if(a.kills!=b.kills) return b.kills-a.kills;
        return a.downs-b.downs;
    }
    // 1 for a win, -1 for a loss and 0 for a draw.
    internal int Outcome(OplooParty.Member of,List<OplooParty.Member> people)
    {
        if(Mode==Contest.Teams) return System.Math.Sign(TeamScore[of.team]-TeamScore[1-of.team]);
        int result=1;
        foreach(var p in people) if(p!=of) result=Mathf.Min(result,System.Math.Sign(Rank(p,of)));
        return result;
    }
}
