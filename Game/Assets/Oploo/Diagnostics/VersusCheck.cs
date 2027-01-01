using System.Collections.Generic;
using UnityEngine;

// The rules of the matches between players, without a network. High above the village, so no wall is in the way.
public sealed partial class NightWatch
{
    sealed class Duel
    {
        internal readonly List<OplooParty.Member> people=new();
        internal readonly NightWatch host=new(new HousePaths());
        internal int kills,last=-1,lastWeapon;
        const float Dt=1f/60;
        internal static readonly Vector3 Sky=new(0,300,0);
        internal Duel(Contest mode,int size,Battleground ground=Battleground.Auto)
        {
            for(int i=0;i<size;i++) people.Add(new OplooParty.Member{id=(ulong)i,slot=i,name="P"+i,team=i%2});
            foreach(var p in people) p.survivor=p.slot==0?host:host.Partner();
            foreach(var p in people) p.survivor.Team(people);
            host.StartVersus(mode,PickGround(ground,size,0));
            host.Killed=(by,of,weapon,head)=>{kills++;last=by;lastWeapon=weapon;};
        }
        internal OplooParty.Member this[int i]=>people[i];
        // Everyone in one row, ten metres apart and looking along it.
        internal void Line(float gap=10)
        {
            foreach(var p in people){p.position=Sky+Vector3.forward*gap*p.slot;p.yaw=p.pitch=0;}
        }
        internal void Step(float seconds)
        {
            for(int i=Mathf.RoundToInt(seconds/Dt);i>0;i--){host.VersusTick(Dt);host.RecordTick(Dt);}
        }
        internal void Begin()
        {
            Step(Countdown+.1f);
            foreach(var p in people) p.survivor.shield=0;
            Line();
            Step(1);
        }
        // Aim for the chest and hold the trigger until somebody falls.
        internal bool Shoot(int by,int at,float limit=6)
        {
            int before=kills;
            for(float t=0;t<limit && kills==before && !host.Finished;t+=Dt)
            {
                var a=people[by];var b=people[at];
                Aim(a,b.position);
                a.buttons|=1|16|32;
                a.view=-1;
                Step(Dt);
            }
            people[by].buttons=0;
            return kills==before+1 && last==people[by].slot;
        }
        internal static void Aim(OplooParty.Member a,Vector3 feet)
        {
            var to=feet+Vector3.up*1.1f-(a.position+Vector3.up*1.52f);
            // The gun climbs while it fires.
            to=a.survivor.Compensate(to);
            a.yaw=Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg;
            a.pitch=-Mathf.Atan2(to.y,new Vector2(to.x,to.z).magnitude)*Mathf.Rad2Deg;
        }
        internal bool Stab(int by,int at)
        {
            int before=kills;
            people[at].survivor.shield=0;
            people[by].position=people[at].position-Vector3.forward*1.2f;
            Step(1);
            Aim(people[by],people[at].position);
            people[by].buttons|=512;
            Step(Dt);
            return kills==before+1 && lastWeapon==KnifeKill;
        }
    }

    // Every area has enough places to come back, and neither team starts with an advantage.
    static bool VerifyGrounds(out string layout)
    {
        var text=new System.Text.StringBuilder();
        bool ok=true;
        for(int i=1;i<GroundCount;i++)
        {
            var area=Grounds.All[i];
            var duel=new Duel(Contest.Teams,area.Most,(Battleground)i);
            var host=duel.host;
            // The room that is left for one player, in square metres.
            float size=host.paths.Reached*HousePaths.CellArea,tight=size/area.Most,wide=size/area.Least;
            int nearWest=0,nearEast=0,ends=0;
            foreach(var post in host.spawns)
            {
                if(post.west<post.east) nearWest++;
                if(post.east<post.west) nearEast++;
                ends=Mathf.Max(ends,Mathf.Abs(post.west-post.east));
            }
            // Before the first shot, teammates stand closer to each other than to anyone on the other side.
            float mates=0,foes=float.MaxValue;
            foreach(var a in duel.people)
            foreach(var b in duel.people)
            {
                if(a==b) continue;
                float d=Vector3.Distance(a.position,b.position);
                if(a.team==b.team) mates=Mathf.Max(mates,d);else foes=Mathf.Min(foes,d);
            }
            bool good=host.spawns.Count>=area.Most+4 && tight>=120 && wide<=450 && Mathf.Abs(nearWest-nearEast)<=host.spawns.Count*.3f && mates<12 && foes>25;
            foreach(var post in host.spawns) good&=VillageBoundary.Inside(area.Outline,post.at.x,post.at.z) && post.west<int.MaxValue && post.east<int.MaxValue;
            ok&=good;
            text.Append($"{(Battleground)i}={size:F0}m2/{host.spawns.Count}/{nearWest}:{nearEast}/ends{ends*.4f:F0}/mates{mates:F0}/foes{foes:F0}/{good} ");
        }
        // Automatic always finds a place, and a rematch is somewhere else.
        for(int n=2;n<=8;n++)
        {
            var first=PickGround(Battleground.Auto,n,0);
            ok&=first!=Battleground.Auto && Fits((int)first,n) && (n>6 || PickGround(Battleground.Auto,n,1)!=first);
        }
        ok&=PickGround(Battleground.Mill,2,5)==Battleground.Mill;
        layout=text.ToString();
        return ok;
    }

    // What a class brings, what the host refuses, and what flashes and smoke do.
    static bool VerifyClasses()
    {
        Duel Fresh(Kit first,Kit second,Contest mode=Contest.Everyone)
        {
            var d=new Duel(mode,2);
            d.Line();
            d.host.ChooseKit(d[0],first);
            d.host.ChooseKit(d[1],second);
            return d;
        }
        // Every gun with everything that fits on it.
        bool guns=true;
        int primaries=0,secondaries=0;
        // One match for all of them: laying out an area is by far the slowest part.
        var rack=Fresh(Kits[0],Kits[1]);
        var s=rack[0].survivor;
        foreach(var gun in Catalogue)
        {
            if(gun.Wonder || gun.LadderOnly){guns &= !Primary(gun) && !Secondary(gun);continue;}
            guns &= Primary(gun)!=Secondary(gun);
            if(Primary(gun)) primaries++;else secondaries++;
            for(var mod=Mod.None;mod<=LastMod;mod++)
            {
                var wanted=Kits[0].Copy();
                if(Primary(gun)){wanted.Main=gun;wanted.MainMod=mod;}
                else {wanted.Side=gun;wanted.SideMod=mod;}
                rack.host.ChooseKit(rack[0],wanted);
                var expected=Fits(gun,mod)?mod:Mod.None;
                if(!Primary(gun)) guns &= s.Swap();
                guns &= s.Current==gun && s.Fitted==expected && s.Ammo==s.Capacity && s.Capacity==MagSize(gun,false,expected) && s.Reserve>0;
            }
        }
        guns &= primaries>=20 && secondaries>=5;

        // Nobody brings more than the page offers, and an old or broken save gives an ordinary class.
        var greedy=new Kit{Name="a|b\nc",Main=Gun("straal"),MainMod=(Mod)200,Side=Gun("brak"),SideMod=Mod.Stock,First=(Throw)9,Second=Throw.Grenade,Perks=255};
        var held=greedy.Sound(Kits[0]);
        bool honest=held.Main==Kits[0].Main && held.MainMod==Kits[0].MainMod && held.Side==Kits[0].Side && held.SideMod==Kits[0].SideMod && held.First==Throw.Grenade && held.Second==Throw.Flash &&
            held.PerkCount==BoonLimit && held.Name=="abc" && new Kit().Sound(Kits[1]).Main==Kits[1].Main;
        honest &= Kit.Load("rubbish",Kits[2]).Save()==Kits[2].Save() && Kit.Load(null,Kits[2]).Save()==Kits[2].Save() && Kit.Load("X|no|9|no|9|9|9|999",Kits[2]).Main==Kits[2].Main;
        foreach(var set in Kits) honest &= Kit.Load(set.Save(),Kits[0]).Save()==set.Save();
        var full=Kits[0].Copy();
        honest &= !full.Toggle(Boon.Juggernog) && full.Toggle(Boon.Meal) && full.Toggle(Boon.Juggernog) && full.PerkCount==BoonLimit && Kits[0].Has(Boon.Meal);

        // Chosen during the countdown it counts at once, during a life from the next one on.
        var duel=Fresh(Kits[0],Kits[1]);
        var a=duel[0].survivor;
        bool chosen=a.Current==Kits[0].Main && a.Frags==FirstThrows && a.Lures==SecondThrows && a.MealPerk && a.Deadshot && a.Swift && !a.Tough && a.MaxHealth==PlayerHealth;
        duel.host.ChooseKit(duel[0],Kits[3]);
        chosen &= a.Current==Kits[3].Main && a.Tough && !a.Swift && a.SecondThrow==Throw.Smoke;
        duel.Begin();
        duel.host.ChooseKit(duel[0],Kits[4]);
        chosen &= a.Current==Kits[3].Main && duel.Shoot(1,0);
        duel.Step(RespawnTime+.2f);
        chosen &= !a.Out && a.Current==Kits[4].Main && a.FirstThrow==Throw.Smoke;
        // Gun game ignores all of it.
        var game=Fresh(Kits[3],Kits[3],Contest.GunGame)[0].survivor;
        chosen &= game.Current==Ladder[0] && game.Frags==0 && game.Lures==0 && !game.Tough && !game.MealPerk;

        // One key press throws one flash. It blinds whoever looks at it, and less so the tough and those who look away.
        float Blind(int perks,float turned,Contest mode=Contest.Everyone,bool mates=false,int by=0)
        {
            var seen=Kits[0].Copy();
            seen.Perks=perks;
            var d=Fresh(Kits[0],seen,mode);
            if(mates) d[1].team=d[0].team;
            d.Begin();
            d.Line(9);
            d[1].yaw=180+turned;
            var s=d[by].survivor;
            s.match.Cans.Add(new Can{id=1,kind=Throw.Flash,by=d[by],age=FlashFuse-.01f});
            var body=s.match.Cans[0].body;
            body.active=true;body.position=Duel.Sky+new Vector3(0,1.5f,5);
            d.Step(1f/60);
            return d[1].survivor.Dazed;
        }
        float facing=Blind(0,0),away=Blind(0,180),tough=Blind(1<<(int)Boon.Juggernog,0),mate=Blind(0,0,Contest.Teams,true),self=Blind(0,0,by:1);
        bool flash=facing>2.5f && away>0 && away<facing*.4f && tough>0 && tough<facing*.6f && mate==0 && self>2.5f;
        duel=Fresh(Kits[0],Kits[1]);
        duel.Begin();
        a=duel[0].survivor;
        int bangs=0;
        duel.host.Explosion=(_,burn)=>{if(burn==Burn.White) bangs++;};
        duel[0].buttons|=4096;
        duel.Step(1f/60);
        flash &= a.Lures==0 && a.Frags==FirstThrows && duel.host.Cans.Count==1;
        duel[0].buttons|=4096;
        duel.Step(1);
        flash &= bangs==0 && duel.host.Cans.Count==1;
        duel.Step(1);
        flash &= bangs==1 && duel.host.Cans.Count==0 && a.Lures==0;
        float dazed=a.Dazed=2;
        duel.Step(1);
        flash &= Mathf.Abs(dazed-a.Dazed-1)<.05f;

        // Smoke with the grenade key: two of them, each leaves a cloud that goes away again.
        duel=Fresh(Kits[4],Kits[1]);
        duel.Begin();
        a=duel[0].survivor;
        int most=0;
        for(int i=0;i<3;i++)
        {
            duel[0].buttons|=1024|2048;
            duel.Step(1f/60);
            duel[0].buttons=0;
            duel.Step(1);
            most=Mathf.Max(most,duel.host.Cans.Count);
        }
        bool smoke=a.Frags==0 && a.Lures==1 && !a.Cooking && most==2;
        duel.Step(5);
        smoke &= duel.host.Clouds.Count==2 && duel.host.Cans.Count==0 && duel.host.Clouds[0].id!=duel.host.Clouds[1].id;
        duel.Step(SmokeLife+1);
        smoke &= duel.host.Clouds.Count==0;
        // A new life brings new ones.
        duel.Line();
        smoke &= duel.Shoot(1,0);
        duel.Step(RespawnTime+.2f);
        smoke &= a.Frags==FirstThrows && a.Lures==SecondThrows;

        // Quick Revive heals sooner, and Juggernog softens a grenade.
        float Healed(int perks)
        {
            var set=Kits[0].Copy();
            set.Perks=perks;
            var d=Fresh(set,Kits[1]);
            d.Begin();
            var s=d[0].survivor;
            d[1].survivor.Wound(d[0],60,false,0);
            float t=0;
            for(;t<20 && s.Health<PlayerHealth;t+=.1f) d.Step(.1f);
            return t;
        }
        int Blasted(int perks)
        {
            var set=Kits[0].Copy();
            set.Perks=perks;
            var d=Fresh(set,Kits[1]);
            d.Begin();
            var frag=d[1].survivor.frag;
            frag.active=frag.landed=true;frag.fuse=.01f;
            frag.position=d[0].position+new Vector3(2.6f,.5f,0);
            d.Step(.05f);
            return PlayerHealth-d[0].survivor.Health;
        }
        float slow=Healed(0),quick=Healed(1<<(int)Boon.QuickRevive);
        int plain=Blasted(0),soft=Blasted(1<<(int)Boon.Juggernog);
        bool perks=quick<slow-.8f && soft>0 && soft<plain;

        // Back in a game against zombies nothing of it is left.
        duel.host.Reset();
        bool clean=duel.host.Clouds.Count==0 && !duel.host.Swift && !duel.host.Tough && duel.host.Dazed==0;
        bool ok=guns && honest && chosen && flash && smoke && perks && clean;
        Debug.Log($"Versus classes guns={guns} ({primaries}/{secondaries}) honest={honest} chosen={chosen} flash={flash} ({facing:F1}/{away:F1}/{tough:F1}/{mate:F1}/{self:F1}) smoke={smoke} perks={perks} ({slow:F1}/{quick:F1}, {plain}/{soft}) clean={clean} passed={ok}");
        return ok;
    }

    // Series, streaks, help and what ends them.
    static bool VerifyMedals()
    {
        var given=new List<(int slot,Medal medal)>();
        Duel Fresh(int size,Contest mode=Contest.Everyone)
        {
            var d=new Duel(mode,size);
            given.Clear();
            d.host.Honoured=(slot,medal)=>given.Add((slot,medal));
            d.Begin();
            return d;
        }
        // Straight through the rules, without waiting for bullets.
        void Hit(Duel d,int by,int at,int damage)
        {
            d[at].survivor.shield=0;
            if(d[at].survivor.Out){d.host.Spawn(d[at]);d[at].survivor.shield=0;}
            d[by].survivor.Wound(d[at],damage,false,0);
        }
        int Count(int slot,Medal medal)=>given.FindAll(g=>g==(slot,medal)).Count;

        var a=Fresh(3);
        Hit(a,0,1,200);Hit(a,0,2,200);Hit(a,0,1,200);Hit(a,0,2,200);
        bool series=Count(0,Medal.FirstBlood)==1 && Count(0,Medal.Double)==1 && Count(0,Medal.Triple)==1 && Count(0,Medal.Quad)==1 && Count(0,Medal.Multi)==0;
        a.Step(ChainTime+.5f);
        Hit(a,0,1,200);
        bool streak=Count(0,Medal.Five)==1 && given.Count==5 && a[0].survivor.Streak==5;
        // The victim takes revenge and ends the streak at the same time.
        Hit(a,1,0,200);
        streak &= Count(1,Medal.Spoilsport)==1 && Count(1,Medal.Revenge)==1 && Count(1,Medal.FirstBlood)==0 && a[0].survivor.Streak==0 && a[1].survivor.Streak==1;
        a.Step(ChainTime+.5f);
        given.Clear();
        for(int i=0;i<20;i++){Hit(a,2,i%2,200);a.Step(.5f);}
        streak &= Count(2,Medal.Five)==1 && Count(2,Medal.Ten)==1 && Count(2,Medal.Fifteen)==1 && Count(2,Medal.Twenty)==1 && Count(2,Medal.Multi)==16 && a.host.Finished;

        // Help counts, a scratch or a wound that healed does not, and nobody helps themselves.
        var b=Fresh(4);
        Hit(b,1,0,40);Hit(b,2,0,HelpDamage-1);Hit(b,3,0,200);
        bool help=Count(1,Medal.Assist)==1 && Count(2,Medal.Assist)==0 && Count(3,Medal.Assist)==0 && b[1].survivor.Assists==1 && b[1].survivor.Cleared==0;
        Hit(b,1,0,40);
        b.Step(12);
        help &= b[0].survivor.Health==PlayerHealth;
        Hit(b,3,0,200);
        help &= b[1].survivor.Assists==1;
        // Two players never take revenge, and a match starts without anything of the last one.
        var c=Fresh(2);
        Hit(c,0,1,200);Hit(c,1,0,200);
        bool clean=Count(1,Medal.Revenge)==0 && given.Count==1;
        c.host.Reset();
        clean &= c.host.Assists==0 && c.host.Streak==0 && c.host.Honoured==null && MedalNames.Length==(int)Medal.Assist+1;
        bool ok=series && streak && help && clean;
        Debug.Log($"Versus medals series={series} streak={streak} help={help} clean={clean} passed={ok}");
        return ok;
    }

    static bool VerifySpawnsAndDrops()
    {
        var duel=new Duel(Contest.Everyone,2);
        duel.Begin();
        var host=duel.host;
        var guest=duel[1].survivor;
        host.spawns.Clear();
        var safe=Duel.Sky-Vector3.forward*18;
        host.spawns.Add(new Post(Duel.Sky+Vector3.forward*18,0,0,0));
        host.spawns.Add(new Post(safe,0,0,0));
        host.spawns.Add(new Post(Duel.Sky,0,0,0));
        duel[1].position=Duel.Sky+Vector3.right*20;
        if(host.PickSpawn(duel[1])!=safe) return false;
        duel.Line();
        host.HeldGun=(Gun("reiger"),false,Mod.Quickdraw,2,7);
        var original=guest.HeldGun;
        var spare=guest.SecondGun;
        if(!duel.Shoot(1,0) || host.drops.Count!=1 || host.Exchange(guest,duel[1].position)) return false;
        var fired=guest.HeldGun;
        duel[1].position=Duel.Sky;
        duel[1].buttons=4;
        duel.Step(.03f);
        if(guest.HeldGun!=(Gun("reiger"),false,Mod.Quickdraw,2,7) || guest.SecondGun!=spare ||
            host.drops[0].ammo!=fired.ammo || host.drops[0].gun!=System.Array.IndexOf(Catalogue,original.gun)) return false;
        host.AgeDrops(23);
        return host.drops.Count==0;
    }

    static bool VerifyKnifeInput()
    {
        var duel=new Duel(Contest.Everyone,2);
        duel.Begin();
        duel.Line(2);
        var guest=duel[1];
        guest.yaw=180;
        guest.buttons=512;
        duel.Step(.6f);
        if(duel.host.Out) return false;
        guest.buttons=512|OplooParty.Lunge;
        duel.Step(.03f);
        return duel.host.Out && guest.survivor.KnifeDuration==LungeTime && (guest.buttons&OplooParty.Lunge)==0;
    }

    internal static bool VerifyVersus()
    {
        // Every gun has a place in the numbers, and the lists only name guns that exist.
        bool tables=Ladder.Length==20 && System.Array.TrueForAll(Ladder,g=>g!=null && g.Key!="wiek") && new HashSet<Gear>(Ladder).Count==Ladder.Length && Ladder[^3]==Catalogue[0] && Ladder[^2].Key=="buis" && Ladder[^1].Key=="boog";
        foreach(var set in Kits) tables &= set.Main!=null && set.Side!=null && set.PerkCount==BoonLimit && set.Sound(Kits[0]).Save()==set.Save();
        tables &= Kits.Length==ClassCount;
        var probe=new NightWatch(new HousePaths());
        var barrett=Gun("kanon");
        tables &= probe.RivalDamage(barrett,25,ZoneHit.Torso,1)>=PlayerHealth &&
            probe.RivalDamage(barrett,55,ZoneHit.Torso,1)<PlayerHealth &&
            probe.RivalDamage(barrett,10,ZoneHit.Leg,1)<PlayerHealth &&
            probe.RivalDamage(barrett,55,ZoneHit.Head,1)>=PlayerHealth;
        var svd=Gun("sperwer");
        // A higher health setting buys more hits. It never increases the SVD's damage.
        bool fixedDamage=true;
        foreach(int hp in new[]{100,150,200})
        {
            probe.MaxHealth=hp;
            foreach(var (distance,body,leg) in new[]{(3f,70,56),(svd.FalloffEnd,65,52)})
            {
                fixedDamage &= probe.RivalDamage(svd,distance,ZoneHit.Torso,1)==body &&
                    probe.RivalDamage(svd,distance,ZoneHit.Arm,1)==body &&
                    probe.RivalDamage(svd,distance,ZoneHit.Leg,1)==leg &&
                    probe.RivalDamage(svd,distance,ZoneHit.Head,1)==2*body;
            }
        }
        probe.MaxHealth=PlayerHealth;
        Debug.Log($"SVD fixed damage at 100/150/200 HP passed={fixedDamage}");
        tables &= fixedDamage;
        var slow=new System.Text.StringBuilder();
        foreach(var gun in Catalogue)
        {
            int pellets=gun.Base.Pellets,close=probe.RivalDamage(gun,3,ZoneHit.Torso,1)*pellets;
            float time=(Mathf.CeilToInt(PlayerHealth/(float)close)-1)*gun.Interval;
            // Between one shot and about a second of steady fire. The Lee-Enfield needs two shots, 1.05 seconds apart.
            tables &= close>0 && time<=1.1f;
            slow.Append(gun.Key).Append('=').Append(time.ToString("F2")).Append(' ');
        }

        bool places=VerifyGrounds(out string layout);

        // The countdown holds fire, and nobody moves off with a head start.
        var duel=new Duel(Contest.Everyone,2);
        duel.Line();
        foreach(var p in duel.people) p.survivor.shield=0;
        duel[1].buttons=1|16;
        duel.Step(2);
        bool start=duel.host.Waiting && duel[1].survivor.Shots==0 && duel[0].survivor.Health==PlayerHealth && duel[1].respawns==1;
        duel.Begin();
        start &= duel.host.State==Phase.Wave && !duel.host.Waiting && duel.host.Timer>VersusTime-5;

        // Three hits from the rifle, a point, and back after three seconds with a full gun.
        int shots=duel[0].survivor.Shots;
        bool kill=duel.Shoot(0,1) && duel[0].survivor.Cleared==1 && duel[1].survivor.Out && duel[1].survivor.Downs==1 && duel[1].survivor.HitFrom==0;
        shots=duel[0].survivor.Shots-shots;
        kill &= shots>=3 && shots<=6;
        duel.Step(RespawnTime-.3f);
        bool respawn=duel[1].survivor.Out && duel[1].respawns==1;
        duel.Step(.5f);
        var back=duel[1].survivor;
        respawn &= !back.Out && !back.Down && back.Health==PlayerHealth && back.Ammo==back.Capacity && duel[1].respawns==2 && back.Shielded && duel[1].position.y<10;
        // Safe at first, but not while attacking.
        duel.Line();
        int had=duel.kills;
        duel.Shoot(0,1,.8f);
        respawn &= back.Health==PlayerHealth && duel.kills==had;
        bool guest=duel.Shoot(1,0) && !back.Shielded;
        duel.Step(RespawnTime+SpawnShield+.2f);
        duel.Line();
        duel.Step(.2f);
        bool knife=duel.Stab(1,0);

        // A grenade that lands next to somebody, and one that is held for too long.
        duel.Step(RespawnTime+SpawnShield+.2f);
        duel.Line();
        duel.Step(.2f);
        var thrower=duel[1].survivor;
        int own=thrower.Downs,frags=thrower.Frags;
        duel[1].buttons=1024|2048;
        duel.Step(.1f);
        duel[1].buttons=2048;
        duel.Step(3.2f);
        bool blast=thrower.Downs==own+1 && thrower.Out && duel.last==Nobody && thrower.Frags==frags-1;
        duel.Step(RespawnTime+SpawnShield+.2f);
        duel.Line();
        duel.Step(.2f);
        had=duel.kills;
        duel[1].buttons=0;
        duel[1].survivor.frag.active=true;duel[1].survivor.frag.landed=true;duel[1].survivor.frag.fuse=.1f;
        duel[1].survivor.frag.position=duel[0].position+new Vector3(.5f,.5f,0);
        duel.Step(.3f);
        blast &= duel.kills==had+1 && duel.last==1 && duel.lastWeapon==GrenadeKill;

        // A guest who sees the target a moment ago hits it there, and not where it is now.
        bool Chase(float claimed)
        {
            var d=new Duel(Contest.Everyone,2);
            d.Begin();
            d[1].buttons=32;
            for(int i=0;i<40;i++){d[0].position+=Vector3.right*.1f;d.Step(1f/60);}
            Duel.Aim(d[1],d[0].position-Vector3.right*1.5f);
            d[1].buttons=1|32;
            d[1].view=claimed<0?-1:d.host.clock-claimed;
            d.Step(1f/60);
            return d[0].survivor.Health<PlayerHealth;
        }
        bool rewound=Chase(.25f) && !Chase(-1);
        // A crouching player is smaller.
        bool Over(int keys)
        {
            var d=new Duel(Contest.Everyone,2);
            d.Begin();
            var high=new Vector3(0,1.6f,0);
            d[0].buttons=keys;d[1].buttons=32;
            d.Step(.5f);
            Duel.Aim(d[1],d[0].position+high-Vector3.up*1.1f);
            d[1].buttons=1|32;d[1].view=-1;
            d.Step(1f/60);
            return d[0].survivor.Health<PlayerHealth;
        }
        bool crouch=Over(0) && !Over(128);

        // First to the limit wins the free for all.
        var race=new Duel(Contest.Everyone,3);
        race.Begin();
        race[2].survivor.Cleared=race.host.Limit-1;
        bool everyone=race.Shoot(2,1) && race.host.Finished && race.host.Limit==20;
        foreach(var p in race.people){p.kills=p.survivor.Cleared;p.downs=p.survivor.Downs;}
        everyone &= race.host.Outcome(race[2],race.people)==1 && race.host.Outcome(race[0],race.people)==-1;

        // Shots pass through a teammate and count for the team.
        var squads=new Duel(Contest.Teams,4);
        squads.Begin();
        bool teams=!squads.Shoot(0,2,1) || squads.last==0 && squads[2].survivor.Health==PlayerHealth;
        teams &= squads[2].survivor.Health==PlayerHealth;
        squads.Step(RespawnTime+SpawnShield+.2f);
        squads.Line();
        squads.Step(.2f);
        int scored=squads.host.TeamScore[1];
        teams &= squads.Shoot(3,2) && squads.host.TeamScore[1]==scored+1 && squads.host.Limit==40;
        squads.host.TeamScore[0]=39;
        squads.Step(RespawnTime+SpawnShield+.2f);
        squads.Line();
        squads.Step(.2f);
        teams &= squads.Shoot(0,1) && squads.host.Finished && squads.host.TeamScore[0]==40 && squads.host.Outcome(squads[2],squads.people)==1 && squads.host.Outcome(squads[3],squads.people)==-1;

        // Up one gun for a kill, down one for being stabbed, and the last gun wins.
        var climb=new Duel(Contest.GunGame,2);
        climb.Begin();
        bool ladder=climb[0].survivor.Current==Ladder[0] && climb[0].survivor.Spare==null && climb[0].survivor.Frags==0;
        ladder &= climb.Shoot(0,1) && climb[0].tier==1 && climb[0].survivor.Current==Ladder[1] && climb[1].tier==0;
        climb.Step(RespawnTime+SpawnShield+.2f);
        climb.Line();
        climb.Step(.2f);
        ladder &= climb.Stab(1,0) && climb[0].tier==0 && climb[1].tier==0;
        climb.Step(RespawnTime+SpawnShield+.2f);
        ladder &= climb[0].survivor.Current==Ladder[0];
        var stuck=new System.Text.StringBuilder();
        for(int step=0;step<Ladder.Length && !climb.host.Finished;step++)
        {
            // Close enough for the shotguns, and out of the blast of the Ray Gun.
            climb.Line(4.5f);
            climb[1].survivor.shield=0;
            climb.Step(1);
            bool won=climb.Shoot(0,1);
            if(!won) stuck.Append(Ladder[step].Key).Append(' ');
            ladder &= won;
            climb.Step(climb.host.Finished?0:RespawnTime+.2f);
        }
        ladder &= climb.host.Finished && climb[0].done && climb.host.Outcome(climb[0],climb.people)==1;

        bool medals=VerifyMedals();

        // Time runs out.
        var late=new Duel(Contest.Everyone,2);
        late.Begin();
        late.host.Timer=.5f;
        late.Step(1);
        bool timed=late.host.Finished && late[1].survivor.Finished && late.host.Outcome(late[0],late.people)==0;
        // Nothing of it remains in a game against zombies.
        late.host.Reset();
        timed &= !late.host.Versus && late.host.Limit==0 && late.host.Remaining==SquadTotal(1,late.host.Players) && !late.host.StreetOpen;

        bool pickups=VerifySpawnsAndDrops() && climb.host.drops.Count==0 && late.host.finalBy==Nobody;
        bool ok=pickups && VerifyKnifeInput() && VerifyClasses() && tables && places && start && kill && respawn && guest && knife && blast && rewound && crouch && everyone && teams && ladder && medals && timed;
        Debug.Log($"Versus time to kill {slow}");
        Debug.Log($"Versus areas {layout}passed={places}");
        Debug.Log($"Versus tables={tables} pickups={pickups} areas={places} start={start} kill={kill} shots={shots} respawn={respawn} guest={guest} knife={knife} blast={blast} rewound={rewound} crouch={crouch} everyone={everyone} teams={teams} ladder={ladder} medals={medals} stuck={stuck} timed={timed} passed={ok}");
        return ok;
    }
}
