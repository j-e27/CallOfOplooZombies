using System.Collections.Generic;
using UnityEngine;

// Players that the computer of the host plays. A bot presses the same buttons as a guest and has the
// same speed, aim, weapons and health, so every rule of a match counts for it without exceptions.
public sealed partial class NightWatch
{
    public enum BotSkill : byte { Easy, Normal, Hard }
    public static readonly string[] BotSkillNames={"Easy","Normal","Hard"};
    internal static readonly string[] BotNames={"Harrie","Toon","Mien","Sjef","Riek","Wim","Nellie","Frits","Truus","Dora"};

    readonly struct Talent
    {
        // Seconds before it answers somebody it has just seen, the size of its mistakes in degrees,
        // how fast it turns in degrees a second, and the seconds between two bursts.
        internal readonly float React,Error,Turn,Rest;
        // How often it aims for the head, notices a shot nearby, and throws something.
        internal readonly float Heads,Hears,Throws;
        internal Talent(float react,float error,float turn,float rest,float heads,float hears,float throws)
        {React=react;Error=error;Turn=turn;Rest=rest;Heads=heads;Hears=hears;Throws=throws;}
    }
    static class Talents
    {
        internal static readonly Talent[] All={
            new(.60f,4.4f,210,.55f,.05f,.35f,.12f),
            new(.36f,2.5f,340,.30f,.20f,.65f,.25f),
            new(.20f,1.3f,540,.16f,.45f,.95f,.40f)};
    }

    HousePaths footpaths;
    bool streetWas;
    float barAgain;
    void ResetBots(){footpaths=null;barAgain=0;}

    // Host, before every tick.
    internal void ThinkBots(float dt)
    {
        if(squad==null || Finished) return;
        foreach(var m in squad)
        {
            if(!m.Bot) continue;
            Survey(dt);
            (m.mind??=new Bot(this,m)).Step(dt);
        }
    }
    // Which gates and fences are closed to a player.
    void Survey(float dt)
    {
        bool fresh=footpaths==null;
        footpaths??=paths.Scout();
        if(footpaths.Follow(paths) || fresh || streetWas!=StreetOpen)
        {
            streetWas=StreetOpen;
            footpaths.Bar();
            // An opened gate only disappears with the next picture.
            barAgain=.3f;
        }
        else if(barAgain>0 && (barAgain-=dt)<=0) footpaths.Bar();
    }

    internal sealed class Bot
    {
        const float LookEvery=.1f,WalkSpeed=3.6f,RunSpeed=7,FastRun=7.7f;
        readonly NightWatch game;
        readonly OplooParty.Member me;
        readonly HousePaths way;
        readonly System.Random dice;
        readonly Talent talent;
        // Shots of everyone at the last look, to hear the new ones.
        readonly int[] heard=new int[8];
        int life=-1;

        // Who it fights, and where that one was last seen or heard.
        Walker target;
        // `covered` when only the head sticks out above a wall or a grave.
        bool sees,headshot,covered,atGiant;
        Vector3 giantAt,spot;
        float seenFor,react,spotAge=99,lookIn;
        // The nearest walker of the horde, and how many are close.
        float near=99;
        int crowd;

        Vector2 miss,missTo;
        float missIn,fireFor,restFor,tapIn,swapIn,knifeIn;

        Vector3 goal,waypoint,velocity,anchor,escape,flee;
        bool roaming,routed,following;
        float routeIn,waypointIn,anchorIn,escapeFor,fleeIn,strafeIn,breath=1,glanceIn,glance,lost;
        int strafe=1;
        bool winded;
        // Downward speed after a step through the broken corner of the house.
        float fall;

        // 1 cooks a grenade, 2 and 3 throw what is in the first and the second pocket.
        int toss;
        Vector3 tossAt;
        float tossFor,cookFor,tossIn;

        Site errand=Site.None;
        Vector3 counter;
        float errandFor,shopIn;

        NightWatch Self=>me.survivor;
        Vector3 Feet=>me.position;
        Vector3 Eye=>me.position+Vector3.up*Self.EyeHeight;
        float Roll(float from,float to)=>from+(to-from)*(float)dice.NextDouble();
        bool Chance(float part)=>dice.NextDouble()<part;

        internal Bot(NightWatch game,OplooParty.Member me)
        {
            this.game=game;
            this.me=me;
            way=game.footpaths.Scout();
            dice=new System.Random(game.loot.Next());
            talent=Talents.All[(int)me.Skill];
        }

        internal void Step(float dt)
        {
            me.view=-1;
            if(me.respawns!=life) Awake();
            if(Self.Out || game.Waiting){me.buttons=0;return;}
            way.Follow(game.footpaths);
            if(fall>0)
            {
                var feet=Feet;
                if(NightWatch.Plunge(ref feet,ref fall,dt)) waypointIn=0;
                me.position=feet;
            }
            Age(dt);
            if((lookIn-=dt)<=0)
            {
                lookIn=LookEvery;
                if(game.Versus) LookForRivals();else LookForHorde();
            }
            int keys=0;
            var face=Vector3.zero;
            if(!Self.Down && fall<=0)
            {
                if(game.Versus) Hunt(dt,ref keys,ref face);else Survive(dt,ref keys,ref face);
                Part(dt);
                // Thrown back by a pig, like everybody.
                var push=Self.TakeKnock(Vector3.zero,dt);
                if(push!=Vector3.zero) Try(push);
            }
            if(toss>0 && !Self.Down) Throw(dt,ref keys);
            else Fight(dt,ref keys,face);
            me.buttons=keys;
        }

        // A new life starts somewhere else, with nobody in sight.
        void Awake()
        {
            life=me.respawns;
            fall=0;
            target=null;sees=atGiant=roaming=routed=following=false;
            spotAge=99;seenFor=lookIn=escapeFor=0;
            toss=0;errand=Site.None;
            velocity=Vector3.zero;
            anchor=Feet;anchorIn=1;
            breath=1;winded=false;
            me.pitch=0;
            foreach(var m in game.squad) heard[m.slot&7]=m.survivor.Shots;
            if(!game.Versus) return;
            var open=game.Area.Middle-Feet;
            me.yaw=Mathf.Atan2(open.x,open.z)*Mathf.Rad2Deg;
            // Now and then it takes another class into its next life.
            if(me.kit==null || Chance(.35f)) me.kit=Kits[dice.Next(Kits.Length)];
        }
        void Age(float dt)
        {
            spotAge+=dt;
            seenFor=sees || atGiant?seenFor+dt:0;
            swapIn-=dt;knifeIn-=dt;tossIn-=dt;tapIn-=dt;shopIn-=dt;
        }

        // ---- eyes and ears

        bool Clear(Vector3 at)
        {
            var eye=Eye;
            if(Physics.Linecast(eye,at,1,QueryTriggerInteraction.Ignore)) return false;
            foreach(var cloud in game.Clouds)
            {
                if(cloud.age<.6f) continue;
                var centre=cloud.point+Vector3.up;
                var line=at-eye;
                float t=Mathf.Clamp01(Vector3.Dot(centre-eye,line)/Mathf.Max(.01f,line.sqrMagnitude));
                if((eye+line*t-centre).sqrMagnitude<SmokeRadius*SmokeRadius*.7f) return false;
            }
            return true;
        }
        static Vector3 Chest(Walker w)
        {
            if(w.rival==null) return w.PoseOrigin+Vector3.up*(w.sparrow?0:w.pig?.5f:w.crawler?.36f:1.08f);
            return w.position+Vector3.up*(w.crawler?.35f:1.12f-w.stoop);
        }
        static Vector3 Head(Walker w)=>w.rival==null?w.Skull:w.position+Vector3.up*(w.crawler?.48f:1.59f-w.stoop);
        void Notice(Walker found)
        {
            if(found==null)
            {
                if(sees && !Self.Down) Consider();
                sees=false;
                return;
            }
            if(found!=target || !sees)
            {
                bool known=found==target && spotAge<1.5f;
                target=found;
                seenFor=0;
                react=talent.React*Roll(.75f,1.3f)*(known?.4f:1);
                headshot=Chance(talent.Heads);
                missIn=0;
            }
            sees=true;
            covered=!Clear(Chest(found));
            spot=found.position;
            spotAge=0;
        }
        void LookForRivals()
        {
            // Blinded, it sees nobody until it has almost worn off.
            bool blind=Self.Dazed>.8f;
            Walker found=null;
            float best=float.MaxValue;
            var ahead=Quaternion.Euler(0,me.yaw,0)*Vector3.forward;
            foreach(var o in game.squad)
            {
                int fired=o.survivor.Shots;
                bool loud=fired!=heard[o.slot&7];
                heard[o.slot&7]=fired;
                if(o.survivor.Out || !game.Foes(me,o) || blind) continue;
                var to=o.position-Feet;
                float distance=to.magnitude;
                bool struck=Self.HitFrom==o.slot && Self.Hurt>.6f;
                if(distance<65 && !o.survivor.Shielded)
                {
                    to.y=0;
                    bool front=distance<3.5f || struck || Vector3.Dot(to.normalized,ahead)>(sees && target==o.body?.1f:.5f);
                    float score=distance-(o.body==target?6:0)-(struck?8:0);
                    if(front && score<best && (Clear(Chest(o.body)) || Clear(Head(o.body)))){best=score;found=o.body;continue;}
                }
                // Somebody it cannot see: it goes and looks where the noise came from.
                if(sees || !struck && !(loud && distance<32 && spotAge>1.5f && Chance(talent.Hears))) continue;
                float off=struck?1:distance*.12f;
                spot=o.position+new Vector3(Roll(-off,off),0,Roll(-off,off));
                spotAge=0;
                routed=false;
            }
            Notice(found);
        }
        void LookForHorde()
        {
            Walker found=null;
            float best=float.MaxValue;
            near=99;crowd=0;
            foreach(var w in game.active)
            {
                float distance=(w.position-Feet).magnitude;
                near=Mathf.Min(near,distance);
                if(distance<5) crowd++;
                float score=distance-(w==target?1.5f:0);
                if(w.age<.6f || distance>48 || score>=best || !Clear(Chest(w)) && !Clear(Head(w))) continue;
                best=score;found=w;
            }
            Notice(found);
            atGiant=false;
            // The giant only when nothing else is close.
            if(best<9 || !game.FaceGiant()) return;
            giantAt=Giant.Place(game.sightMoment,game.sightPose.Heart);
            atGiant=(giantAt-Feet).magnitude<Self.Current.MaxRange && Clear(Vector3.MoveTowards(giantAt,Eye,1.2f));
            if(atGiant) sees=false;
        }
        // Just lost sight of somebody: a throw may drive them out.
        void Consider()
        {
            float distance=Vector3.Distance(spot,Feet);
            if(!game.Versus || toss>0 || tossIn>0 || distance<8 || distance>22 || !Chance(talent.Throws)) return;
            bool second=Self.Lures>0 && (Self.Frags<=0 || Chance(.4f));
            if(!second && Self.Frags<=0) return;
            Prepare(second?3:Self.FirstThrow==NightWatch.Throw.Grenade?1:2,spot);
        }
        void Prepare(int kind,Vector3 at)
        {
            toss=kind;tossAt=at;tossFor=2.5f;
            cookFor=-1;
            tossIn=8;
        }

        // ---- legs

        float Pace(bool run,int keys)
        {
            float speed=run?(Self.Has(0)?FastRun:RunSpeed):WalkSpeed;
            if(Shallows(Feet)) speed*=.58f;
            if(Self.GrabTime>0) speed*=.56f;
            if((keys&32)!=0) speed*=Self.AimedSpeed;
            return speed;
        }
        bool Run(float dt,bool want,ref int keys)
        {
            if(winded && breath>.5f) winded=false;
            bool run=want && !winded && Self.GrabTime<=0;
            breath=Mathf.Clamp01(breath+dt*(run?Self.Has(0)?-.125f:-.25f:.33f));
            if(breath<=0) winded=true;
            if(run) keys|=16384;
            return run;
        }
        // One step at this speed. Slides along whatever is in the way.
        bool Move(Vector3 want,float dt)
        {
            velocity=Vector3.Lerp(velocity,want,1-Mathf.Exp(-14*dt));
            var step=velocity*dt;
            if(step.sqrMagnitude<1e-8f) return true;
            if(Try(step)) return true;
            for(int i=1;i<=3;i++)
            for(int side=-1;side<=1;side+=2)
                if(Try(Quaternion.Euler(0,side*strafe*i*28,0)*new Vector3(step.x,0,step.z)*(1-.18f*i))) return true;
            velocity=Vector3.zero;
            return false;
        }
        bool Try(Vector3 step)
        {
            // The horde stands in the way of a bot like it does for everybody.
            if(!game.Versus) step=game.LimitPlayerStep(Feet,step);
            var to=Feet+step;
            if(step.sqrMagnitude<1e-9f || !Allowed(to) || !way.CanPass(Feet,to)) return false;
            me.position=to;
            return true;
        }
        // Fighting never takes it out of the area. From outside, every step back in is fine.
        bool Allowed(Vector3 to)=>
            (!game.Versus || VillageBoundary.Inside(game.Area.Outline,to.x,to.z,.3f) || !VillageBoundary.Inside(game.Area.Outline,Feet.x,Feet.z,.3f)) &&
            // Nor into a corner that no route comes out of.
            (Feet.y>.09f || way.Joined(to) || !way.Joined(Feet));
        // Follows a route. False when there is none.
        bool Go(Vector3 to,float speed,float dt)
        {
            routeIn-=dt;waypointIn-=dt;
            if(!routed || routeIn<=0 && (to-goal).sqrMagnitude>.25f)
            {
                goal=to;
                routed=true;
                routeIn=.5f;
                waypointIn=0;
                way.Track(goal);
            }
            if(escapeFor>0)
            {
                // Wedged in a corner: straight out of it, like the walkers do.
                escapeFor-=dt;
                me.position=Vector3.MoveTowards(Feet,escape,WalkSpeed*.6f*dt);
                if((Feet-escape).sqrMagnitude<.001f){escapeFor=0;waypointIn=0;}
                return true;
            }
            if(waypointIn<=0 || (waypoint-Feet).sqrMagnitude<.01f)
            {
                waypointIn=.12f;
                way.Track(goal);
                waypoint=way.Aim(Feet,goal);
                if((waypoint-Feet).sqrMagnitude<1e-6f && (Feet-goal).sqrMagnitude>.5f)
                {
                    lost+=.12f;
                    if(!Free()){routed=false;return false;}
                    return true;
                }
            }
            lost=0;
            if(waypoint==Upstairs.Drop && Upstairs.On(Feet)){fall=.01f;return true;}
            if(HousePaths.StepOff(Feet,goal)) me.position.y=Mathf.MoveTowards(Feet.y,.08f,dt*2);
            var delta=waypoint-Feet;
            Move(Vector3.ClampMagnitude(delta/Mathf.Max(dt,.001f),speed),dt);
            var feet=Feet;
            Upstairs.Lift(ref feet);
            me.position=feet;
            if((anchorIn-=dt)<=0)
            {
                bool still=(Feet-anchor).sqrMagnitude<.09f && (Feet-goal).sqrMagnitude>1;
                anchorIn=.9f;anchor=Feet;
                if(still) Free();
            }
            return true;
        }
        bool Free()
        {
            // Upstairs in the house there are no dead corners, and the way out below is not one from here.
            if(Upstairs.On(Feet) || Upstairs.OnStair(Feet)){strafe=-strafe;lost=0;return true;}
            bool found=way.Escape(Feet,out escape,out bool free);
            if(!found) found=way.Nearest(Feet,out escape,lost>2?30:4);
            // Something that is not on the map, such as another player: the other way round.
            if(found && free && (escape-Feet).sqrMagnitude<.01f) found=false;
            if(found) escapeFor=lost>2?6:.8f;
            strafe=-strafe;
            return found;
        }
        // Two players do not stand in each other.
        void Part(float dt)
        {
            var push=Vector3.zero;
            foreach(var o in game.squad)
            {
                if(o==me || o.survivor.Out) continue;
                var away=Feet-o.position;
                if(Mathf.Abs(away.y)>1) continue;
                away.y=0;
                float gap=away.magnitude;
                if(gap>=.8f) continue;
                push+=(gap>.01f?away/gap:Quaternion.Euler(0,me.slot*45,0)*Vector3.forward)*(.8f-gap)*4;
            }
            if(push!=Vector3.zero) Try(Vector3.ClampMagnitude(push,2)*dt);
        }
        Vector3 Heading=>new(waypoint.x-Feet.x,0,waypoint.z-Feet.z);

        // ---- a match between players

        float Reach=>Self.Current.Class switch {
            WeaponClass.Shotgun=>4.5f,WeaponClass.Smg=>9,WeaponClass.Pistol=>10,WeaponClass.Wind=>6,
            WeaponClass.Sniper=>28,_=>16};
        void Hunt(float dt,ref int keys,ref Vector3 face)
        {
            if(sees)
            {
                roaming=false;
                var to=target.position-Feet;
                to.y=0;
                float distance=to.magnitude;
                if(distance>5.5f && Self.Current.Class!=WeaponClass.Shotgun && Self.Reload<=0) keys|=32;
                if((strafeIn-=dt)<=0)
                {
                    strafeIn=Roll(.45f,1.3f);
                    strafe=Chance(.5f)?1:-1;
                }
                float ahead=distance>Reach*1.25f?1:distance<Reach*.55f?-.8f:0;
                // Nothing to shoot with: out of sight, or at them with the knife.
                if(Self.Reload>0) ahead=distance<3?1:-1;
                var line=to.normalized;
                var side=Vector3.Cross(Vector3.up,line)*strafe;
                // Neither of them hits: go there and end it.
                if(seenFor>4.5f && distance>3 && Go(target.position,Pace(false,keys),dt)) return;
                routed=false;
                if(!Move((side+line*ahead).normalized*Pace(false,keys),dt)) {strafe=-strafe;strafeIn=Roll(.4f,.9f);}
                return;
            }
            bool search=spotAge<7;
            if(search && (Feet-spot).sqrMagnitude<2.2f){spotAge=99;search=false;}
            if(!search && (!roaming || (Feet-goal).sqrMagnitude<2.5f))
            {
                roaming=true;
                routed=false;
                roamTo=Wander();
            }
            bool run=Run(dt,(!search || spotAge>1.5f && (spot-Feet).sqrMagnitude>150) && Self.Reload<=0 && toss==0,ref keys);
            if(!Go(search?spot:roamTo,Pace(run,keys),dt)){spotAge=99;roaming=false;}
            face=search && (spot-Feet).sqrMagnitude<200 && Clear(spot+Vector3.up*1.2f)?spot-Feet:Heading;
        }
        Vector3 roamTo;
        // Somewhere else in the area, more often than not where the others are.
        Vector3 Wander()
        {
            var posts=game.spawns;
            var foe=Vector3.zero;
            int foes=0;
            if(Chance(.6f)) foreach(var o in game.squad)
                if(!o.survivor.Out && game.Foes(me,o) && dice.Next(++foes)==0) foe=o.position;
            var chosen=posts[0].at;
            float best=float.MaxValue;
            for(int i=0;i<6;i++)
            {
                var at=posts[dice.Next(posts.Count)].at;
                float score=(at-Feet).magnitude<9?60:0;
                score+=foes>0?(at-foe).magnitude:Roll(0,30);
                if(score<best){best=score;chosen=at;}
            }
            return chosen;
        }

        // ---- a match against the horde

        void Survive(float dt,ref int keys,ref Vector3 face)
        {
            if(game.bus.Now.Holds(Feet)) return;
            if(StepAside(dt) || Dodge(dt)) return;
            float distance=sees?(target.position-Feet).magnitude:99;
            if(sees && distance>4 && Self.Reload<=0 && Self.Current.Class!=WeaponClass.Shotgun) keys|=32;
            var leader=Leader();
            var hurt=Fallen(out float far);
            // Someone who bleeds goes before everything, except when the horde would only get two.
            if(hurt!=null && !(near<1.4f && Self.Health<=ZombieSwipe))
            {
                errand=Site.None;
                keys|=far<1.7f && !Physics.Linecast(Feet+Vector3.up,hurt.position+Vector3.up,1)?64:0;
                if((keys&64)==0)
                {
                    bool run=Run(dt,far>5 && near>1.8f,ref keys);
                    if(run) keys&=~32;
                    Go(game.Stand(hurt.position,out _),Pace(run,keys),dt);
                    face=Heading;
                }
                return;
            }
            if(near<3.1f || crowd>=3 && near<4.5f){Flee(dt,leader,ref keys);return;}
            if(Shop(dt,ref keys,ref face)) return;
            Group();
            if(leader!=null)
            {
                var to=game.Stand(leader.position,out _);
                if(game.bus.Now.Holds(leader.position)) to=game.bus.Still?game.BusTarget:Feet;
                float gap=(to-Feet).magnitude;
                following=gap>(following?4:7);
                if(following)
                {
                    // Everyone has their own place around the one they follow.
                    var place=to+Quaternion.Euler(0,me.slot*77,0)*Vector3.forward*2.4f;
                    if(gap<9 && to.y<.3f && way.CanPass(to,place)) to=place;
                    bool run=Run(dt,gap>11 && distance>7,ref keys);
                    if(run) keys&=~32;
                    Go(to,Pace(run,keys),dt);
                    face=Heading;
                    return;
                }
            }
            Run(dt,false,ref keys);
            velocity=Vector3.zero;
            // Nothing to do: look around.
            if((glanceIn-=dt)<=0){glanceIn=Roll(1.4f,3.5f);glance=me.yaw+Roll(-110,110);}
            face=Quaternion.Euler(0,glance,0)*Vector3.forward;
        }
        // The closest person to stay with, and otherwise another bot with a lower number.
        OplooParty.Member Leader()
        {
            OplooParty.Member chosen=null;
            float best=float.MaxValue;
            foreach(var m in game.squad)
            {
                if(m==me || m.survivor.Down || m.Bot && m.slot>me.slot) continue;
                float d=(m.position-Feet).sqrMagnitude+(m.Bot?1e6f:0);
                if(d<best){best=d;chosen=m;}
            }
            return chosen;
        }
        OplooParty.Member Fallen(out float far)
        {
            OplooParty.Member chosen=null;
            far=float.MaxValue;
            foreach(var m in game.squad)
            {
                if(m==me || !m.survivor.Down || m.survivor.Out) continue;
                float d=(m.position-Feet).magnitude;
                // One helper is enough. The others keep the horde away.
                bool helped=false;
                foreach(var o in game.squad)
                {
                    if(o==me || o==m || !o.Bot || o.survivor.Down) continue;
                    float theirs=(o.position-m.position).magnitude;
                    helped|=theirs<d-.3f || Mathf.Abs(theirs-d)<=.3f && o.slot<me.slot;
                }
                if(helped || d>=far) continue;
                far=d;chosen=m;
            }
            return chosen;
        }
        void Flee(float dt,OplooParty.Member leader,ref int keys)
        {
            if((fleeIn-=dt)<=0)
            {
                fleeIn=.16f;
                float best=float.NegativeInfinity;
                var before=flee;
                flee=Vector3.zero;
                for(int i=0;i<12;i++)
                {
                    var out1=Quaternion.Euler(0,i*30,0)*Vector3.forward;
                    if(!way.CanPass(Feet,Feet+out1*1.1f)) continue;
                    var at=Feet+out1*2.4f;
                    float score=way.CanPass(Feet,at)?.35f:0;
                    foreach(var w in game.active)
                    {
                        float d=(w.position-at).sqrMagnitude;
                        if(d<64) score-=1.6f/(.4f+d);
                    }
                    if(leader!=null) score-=.05f*(leader.position-at).magnitude;
                    score+=.18f*Vector3.Dot(before,out1);
                    if(score<=best) continue;
                    best=score;flee=out1;
                }
            }
            bool run=Run(dt,near<2.1f && flee!=Vector3.zero || Self.Health<=ZombieSwipe,ref keys);
            if(run) keys&=~32;
            routed=false;
            Move(flee*Pace(run,keys),dt);
        }
        // The bus stops for whoever stands in front of it, so a bot has to leave the road.
        bool StepAside(float dt)
        {
            var bus=game.bus;
            if(bus.Still || Feet.y>.5f) return false;
            var l=bus.Now.Local(Feet);
            if(!Shuttle.Overlaps(l,.45f) && bus.GapTo(Feet)>=Shuttle.LookAhead) return false;
            var side=bus.Now.World(new Vector3(l.x<0?-3:3,l.y,l.z))-bus.Now.World(new Vector3(0,l.y,l.z));
            side.y=0;
            if(!Move(side.normalized*WalkSpeed,dt)) Move(-side.normalized*WalkSpeed,dt);
            routed=false;
            return true;
        }
        // A pig that is about to run this way: out of its line, to the side it already stands on.
        bool Dodge(float dt)
        {
            foreach(var w in game.active)
            {
                if(!w.Scrapes && !w.Runs) continue;
                var off=Feet-w.position;
                off.y=0;
                float along=Vector3.Dot(off,w.commit);
                var side=Vector3.Cross(Vector3.up,w.commit);
                float aside=Vector3.Dot(off,side);
                // Too early and it just turns along.
                if(w.swing>2.2f || along<0 || along>ChargeFar+2 || Mathf.Abs(aside)>1.5f) continue;
                side*=aside<0?-1:1;
                routed=false;
                if(!Move(side*RunSpeed,dt)) Move(-side*RunSpeed,dt);
                return true;
            }
            return false;
        }
        // A grenade for a group that is still far enough away.
        void Group()
        {
            if(!sees || toss>0 || tossIn>0 || Self.Frags<=0 || Self.Reload>0) return;
            tossIn=1;
            float d=(target.position-Feet).magnitude;
            if(d<9 || d>18) return;
            int together=0;
            foreach(var w in game.active) if((w.position-target.position).sqrMagnitude<9) together++;
            if(together>=5 && Chance(talent.Throws)) Prepare(1,target.position);
        }

        // ---- shopping between the fights

        static float Worth(Gear gun,bool packed)
        {
            var shot=gun.Fire(packed);
            return shot.Close*shot.Pellets/gun.Cadence(packed)*(gun.Class==WeaponClass.Shotgun?.6f:1);
        }
        int Rounds=>Self.Ammo+Self.Reserve+(Self.Spare==null?0:Self.stored+Self.stock);
        Site Wish()
        {
            var s=Self;
            if(s.InPress!=null) return s.PressReady?Site.Pack:Site.None;
            float held=Worth(s.Current,s.Packed),kept=s.Spare==null?0:Worth(s.Spare,s.SparePacked);
            bool low=s.Ammo+s.Reserve<s.Capacity*1.5f;
            Site gun=Site.None;
            float best=low && Rounds<s.Capacity?0:Mathf.Max(held,kept)*1.05f;
            for(var site=Site.HouseWall;site<=Site.UpperWall;site++)
            {
                if(site==Site.MillWall && !game.MillOpen || site==Site.ChoirWall && !game.ChurchOpen) continue;
                var item=Wall(site);
                if(s.Own(item))
                {
                    if(low && item==s.Current && s.Points>=s.AmmoCost(item)) return site;
                    continue;
                }
                if(s.Points<item.Price || Worth(item,false)<=best) continue;
                best=Worth(item,false);gun=site;
            }
            if(gun!=Site.None) return gun;
            if(!s.PerksFull)
            {
                if(game.StreetOpen && s.MaxHealth==PlayerHealth && s.Points>=CabinetCost) return Site.Cabinet;
                if(game.ChurchOpen && !s.Ward && s.Points>=ShrineCost) return Site.Shrine;
            }
            if(game.Powered && !s.PressBusy && !s.Packed && held>=800 && s.Points>=PackCost) return Site.Pack;
            if(!s.PerksFull && game.StreetOpen && s.MaxHealth>PlayerHealth && !s.DoubleTap && s.Points>=Prices[2]) return Site.DoubleTap;
            return Site.None;
        }
        // Somewhere to stand from which the machine answers, and nothing else does.
        bool Counter(Site site)
        {
            var centre=Sites[(int)site];
            foreach(float radius in new[]{1.3f,1.6f,1.05f})
            for(int i=0;i<16;i++)
            {
                var p=centre+Quaternion.Euler(0,i*22.5f,0)*Vector3.forward*radius;
                p.y=FloorAt(site);
                if(!way.CanPass(p,p) || Self.DefenceAt(p)>=0 || Self.Nearby(p,centre-p-Vector3.up*1.52f)!=site) continue;
                way.Track(p);
                routed=false;
                if(!way.Connected(Feet)) continue;
                counter=p;
                return true;
            }
            return false;
        }
        bool Shop(float dt,ref int keys,ref Vector3 face)
        {
            // Its gun is in the Pack-a-Punch, so it stays with the machine unless something comes close.
            bool waits=Self.InPress!=null;
            if(errand==Site.None && waits && !Self.PressReady && near>4 && (Feet-counter).sqrMagnitude<.5f)
            {
                velocity=Vector3.zero;
                face=Sites[(int)Site.Pack]-Feet;
                face.y=0;
                shopIn=0;
                return true;
            }
            if(errand==Site.None)
            {
                if(shopIn>0 || Feet.y>.3f || game.State==Phase.Wave && near<(waits?3:9)) return false;
                shopIn=2.5f;
                var wish=Wish();
                if(wish==Site.None) return false;
                if(!Counter(wish)){shopIn=12;return false;}
                errand=wish;
                errandFor=30;
            }
            if((errandFor-=dt)<=0){errand=Site.None;shopIn=10;return false;}
            if((Feet-counter).sqrMagnitude>.06f)
            {
                bool run=Run(dt,near>6 && Self.Reload<=0,ref keys);
                if(run) keys&=~32;
                if(!Go(counter,Pace(run,keys),dt)){errand=Site.None;shopIn=10;}
                face=Heading;
                return true;
            }
            velocity=Vector3.zero;
            face=Sites[(int)errand]-Feet;
            face.y=0;
            if(!sees && Mathf.Abs(Mathf.DeltaAngle(me.yaw,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg))>12) return true;
            if(Self.Nearby(Feet,Quaternion.Euler(0,me.yaw,0)*Vector3.forward)==errand){keys|=4;errand=Site.None;shopIn=1;}
            return true;
        }

        // ---- hands

        static void Angles(Vector3 to,out float yaw,out float pitch)
        {
            yaw=Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg;
            pitch=-Mathf.Atan2(to.y,new Vector2(to.x,to.z).magnitude)*Mathf.Rad2Deg;
        }
        // Turns towards an angle and says how far it still is.
        float Turn(float yaw,float pitch,float dt)
        {
            float off=Mathf.DeltaAngle(me.yaw,yaw),up=pitch-me.pitch;
            float apart=new Vector2(off,up).magnitude;
            if(apart<.001f) return 0;
            float step=Mathf.Min(apart,Mathf.Min(talent.Turn,30+apart*11)*dt)/apart;
            me.yaw=Mathf.Repeat(me.yaw+off*step,360);
            me.pitch=Mathf.Clamp(me.pitch+up*step,-85,66);
            return apart*(1-step);
        }
        void Fight(float dt,ref int keys,Vector3 face)
        {
            var s=Self;
            if(s.Ammo==0 && s.Reserve==0 && s.Spare!=null && s.stored+s.stock>0 && swapIn<=0){keys|=8;swapIn=1.5f;}
            if(!sees && !atGiant)
            {
                fireFor=0;
                bool quiet=spotAge>1.1f && (game.Versus || near>7 || s.Ammo==0);
                if(quiet && s.Ammo<s.Capacity*.65f && s.Reserve>0 && s.Reload<=0){keys|=2;keys&=~16384;}
                // Back to the better gun.
                if(quiet && s.Reload<=0 && swapIn<=0 && s.Spare!=null && s.stored+s.stock>0 && Worth(s.Spare,s.SparePacked)>Worth(s.Current,s.Packed)*1.3f && !(game.Versus && s.Current.Class==WeaponClass.Sniper)){keys|=8;swapIn=3;}
                if(face.sqrMagnitude<.01f) return;
                Angles(new Vector3(face.x,0,face.z),out float yaw,out _);
                Turn(yaw,0,dt*.7f);
                return;
            }
            // Running and shooting do not go together.
            if((keys&16384)!=0 && near<2.1f)
            {
                Angles(flee,out float yaw,out _);
                Turn(yaw,0,dt);
                Stab(ref keys);
                return;
            }
            var aim=atGiant && !sees?giantAt:headshot || covered?Head(target):Chest(target);
            var to=aim-Eye;
            float distance=to.magnitude;
            if((missIn-=dt)<=0)
            {
                missIn=Roll(.22f,.5f);
                // The first shots are the worst ones, and it is harder to hit somebody who runs.
                float size=talent.Error*Mathf.Lerp(2.3f,1,seenFor/1.3f)*(target?.rival!=null && (target.rival.buttons&16384)!=0?1.4f:1)*(s.Dazed>.2f?4:1);
                float angle=Roll(0,Mathf.PI*2),far=Mathf.Sqrt((float)dice.NextDouble())*size;
                missTo=new Vector2(Mathf.Cos(angle)*far,Mathf.Sin(angle)*far*.6f);
            }
            miss=Vector2.Lerp(miss,missTo,1-Mathf.Exp(-7*dt));
            Angles(to,out float side,out float down);
            // It pulls the climbing gun back down, the better the more skilled.
            float hold=1-talent.Error*.09f;
            float apart=Turn(side+miss.x-s.Kick.x*hold,down+miss.y+s.Kick.y*hold,dt);
            if(seenFor<react) return;
            Stab(ref keys);
            var gun=s.Current;
            // The Ray Gun would hurt itself up close.
            if(gun.Class==WeaponClass.Energy && distance<4) return;
            if(distance>s.Reach*.95f || gun.Class==WeaponClass.Shotgun && distance>14 || apart>3+60/Mathf.Max(8,distance*4)) return;
            if(gun.Class==WeaponClass.Sniper && distance>6 && s.aimHold<.95f) return;
            if(!s.Automatic)
            {
                if(tapIn>0 || s.Cooldown>0 || s.ReadyIn>0 || s.Reload>0) return;
                keys|=1;
                tapIn=Roll(.8f,1.5f)*(talent.Rest*.45f+.06f);
                return;
            }
            if(fireFor<=0 && (restFor-=dt)>0) return;
            if(fireFor<=0) fireFor=distance<6?Roll(.5f,1):Roll(.22f,.6f);
            keys|=1|16;
            if((fireFor-=dt)<=0) restFor=talent.Rest*Roll(.6f,1.5f)*(distance<6?.3f:1);
        }
        void Stab(ref int keys)
        {
            if(target==null || !sees || knifeIn>0 || Self.Reload>0 || Self.Down) return;
            var to=target.position-Feet;
            to.y=0;
            if(to.magnitude>1.65f || Vector3.Dot(to.normalized,Quaternion.Euler(0,me.yaw,0)*Vector3.forward)<.8f) return;
            keys|=512;
            knifeIn=Roll(.6f,.9f)+talent.Rest;
        }
        // The lowest throw that comes down at this distance.
        static float Lob(float distance)
        {
            for(int degrees=0;degrees<40;degrees+=2)
            {
                float a=degrees*Mathf.Deg2Rad,up=16*Mathf.Sin(a)+2;
                float time=(up+Mathf.Sqrt(up*up+2*15*1.38f))/15;
                if(16*Mathf.Cos(a)*time>=distance*.92f) return -degrees;
            }
            return -40;
        }
        void Throw(float dt,ref int keys)
        {
            keys&=~(16384|32);
            var to=tossAt-Feet;
            to.y=0;
            Angles(to,out float yaw,out _);
            float apart=Turn(yaw,Lob(to.magnitude),dt);
            if((tossFor-=dt)<=0){toss=0;return;}
            if(toss==1)
            {
                if(Self.Cooking)
                {
                    if((cookFor-=dt)>0) keys|=2048;
                    else toss=0;
                    return;
                }
                if(apart>4) return;
                if(Self.Frags<=0){toss=0;return;}
                keys|=1024|2048;
                cookFor=Roll(.4f,1.1f);
                return;
            }
            if(apart>4 || Self.handsBusy>0 || Self.Reload>0 || Self.MeleeTime>0) return;
            keys|=toss==2?1024:4096;
            toss=0;
        }
    }
}
