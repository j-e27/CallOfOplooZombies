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
    bool stairsWereOpen;
    void Survey(float dt)
    {
        bool fresh=footpaths==null;
        footpaths??=paths.Scout();
        if(footpaths.Follow(paths) || fresh || streetWas!=StreetOpen || stairsWereOpen!=StairsOpen)
        {
            stairsWereOpen=StairsOpen;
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
        Vector3 closest;
        // How long it has stood still for one that is close.
        float heldFor;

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
        // Where it stands on the way to a counter or in a match, and for how long already.
        Vector3 stoodAt;
        float stoodFor;
        // Time left to walk somewhere else after a fight in which it could not get off its place.
        float moveOn;
        // Rolled the weapon box, and waits for what comes out.
        bool rolling;
        // Looks at the counter instead of at the horde for a moment.
        bool serves;

        // Against the horde no two of them are the same: how quick they are, how long they rest between
        // bursts, which guns they like, and in which order they want their perks.
        readonly float quick=1,rest=1,patience=1.1f;
        readonly float[] likes=new float[Catalogue.Length];
        readonly List<Site> thirst=new(){Site.Cabinet,Site.Shrine,Site.Oranje,Site.Mout,Site.DoubleTap,Site.Deadshot};
        readonly bool gambler,millFirst;
        // How many perks it wants before it upgrades its gun.
        readonly int packAfter;
        // Places it could not get to lately.
        readonly float[] shut=new float[Sites.Length];

        // Its own place around the one it stays with, and where that one stood when it chose.
        Vector3 post,postOf;
        bool posted;
        float postIn;
        // For how long it walks closer before it tries again to reach somebody it cannot help yet.
        float cutOff;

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
            if(game.Versus) return;
            quick=Roll(.8f,1.5f);
            rest=Roll(.7f,1.7f);
            patience=Roll(.9f,2.4f);
            for(int i=0;i<likes.Length;i++) likes[i]=Roll(.7f,1.4f);
            for(int i=thirst.Count-1;i>0;i--)
            {
                int k=dice.Next(i+1);
                (thirst[i],thirst[k])=(thirst[k],thirst[i]);
            }
            // More health is what keeps it on its feet, so that comes first or second.
            thirst.Remove(Site.Cabinet);
            thirst.Insert(Chance(.75f)?0:1,Site.Cabinet);
            // Every other bot tries its luck at the box, the rest buy from the walls.
            gambler=me.slot%2==0;
            millFirst=Chance(.5f);
            packAfter=1+me.slot%2;
            shopIn=Roll(1,8);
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
                serves=false;
                if(game.Versus) Hunt(dt,ref keys,ref face);else Survive(dt,ref keys,ref face);
                Part(dt);
                if(!game.Versus) Settle(dt);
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
            spotAge=99;seenFor=lookIn=escapeFor=moveOn=stoodFor=0;
            toss=0;errand=Site.None;rolling=posted=false;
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
            swapIn-=dt;knifeIn-=dt;tossIn-=dt;tapIn-=dt;shopIn-=dt;postIn-=dt;
            for(int i=0;i<shut.Length;i++) shut[i]-=dt;
            moveOn-=dt;
            bool going=game.Versus || Dry && sees && near<6 || errand!=Site.None && (Feet-counter).sqrMagnitude>.06f;
            if(going && (Feet-stoodAt).sqrMagnitude<(Dry?1.2f:.4f)) stoodFor+=dt;
            else {stoodFor=0;stoodAt=Feet;}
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
                react=talent.React*quick*Roll(.75f,1.3f)*(known?.4f:1);
                // Nobody is in a hurry for a walker that is still far off.
                if(!game.Versus && !known) react+=Roll(0,.03f)*Mathf.Max(0,(found.position-Feet).magnitude-6);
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
                // One behind a wall or outside a window is no reason to run, not even right against that wall.
                bool hidden=distance>.7f && distance<9 && !Clear(Chest(w)) && !Clear(Head(w));
                if(!hidden && distance<near){near=distance;closest=w.position;}
                if(!hidden && distance<5) crowd++;
                float score=distance-(w==target?1.5f:0);
                // Somebody else already shoots at that one. Up close the nearest goes first.
                if(distance>5) score+=3.5f*Claims(w);
                if(hidden || w.age<.6f || distance>48 || score>=best || !Clear(Chest(w)) && !Clear(Head(w))) continue;
                best=score;found=w;
            }
            Notice(found);
            atGiant=false;
            // The giant only when nothing else is close.
            if(found!=null && (found.position-Feet).magnitude<9 || !game.FaceGiant()) return;
            giantAt=Giant.Place(game.sightMoment,game.sightPose.Heart);
            atGiant=(giantAt-Feet).magnitude<Self.Current.MaxRange && Clear(Vector3.MoveTowards(giantAt,Eye,1.2f));
            if(atGiant) sees=false;
        }
        int Claims(Walker w)
        {
            int others=0;
            foreach(var m in game.squad) if(m!=me && m.mind!=null && m.mind.sees && m.mind.target==w && !m.survivor.Down) others++;
            return others;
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
            speed*=Wading.Pace(Feet);
            if(Self.Reload>0) speed*=ReloadPace;
            if(Self.GrabTime>0) speed*=.56f;
            if((keys&32)!=0) speed*=Self.AimedSpeed;
            return speed;
        }
        bool Run(float dt,bool want,ref int keys)
        {
            if(winded && breath>.5f) winded=false;
            bool run=want && !winded && Self.GrabTime<=0 && Self.Reload<=0;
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
                // Another place around the player as well, if that is where it was going.
                if(still){Free();postIn=0;}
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
            // Wedged between a wall and its own steps to the side, or in sight of somebody it cannot
            // reach: a walk along a route first. It keeps shooting on the way.
            if(stoodFor>3)
            {
                stoodFor=0;
                moveOn=3;
                routed=false;
                roamTo=Wander();
            }
            if(moveOn>0 && (Feet-roamTo).sqrMagnitude>2.5f && Go(roamTo,Pace(false,keys),dt))
            {
                if(!sees) face=Heading;
                return;
            }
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
            // Something keeps it from the counter, often a walker in a doorway. It goes back and tries later.
            if(stoodFor>4 && errand!=Site.None)
            {
                shut[(int)errand]=25;
                EndErrand();
                stoodFor=0;
                posted=false;
            }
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
                    // No route, such as to somebody behind a closed gate: first as near as it can come. From
                    // there it keeps trying, because Go finds a way out of a dead end after a while.
                    if((cutOff-=dt)>0 || !Go(game.Stand(hurt.position,out _),Pace(run,keys),dt))
                    {
                        bool walks=Gather(dt,hurt,far,ref keys,ref face);
                        if(!walks) cutOff=0;
                        else if(cutOff<=0) cutOff=1;
                        return;
                    }
                    face=Heading;
                }
                return;
            }
            // Nothing left to shoot with and a single one in the way: the knife. Keeping its distance
            // from that one would last for ever.
            if(Dry && stoodFor>2) moveOn=4;
            if(moveOn>0 && Dry && sees && near<6 && crowd<2 && Self.Health>ZombieSwipe && !Halfway && Mathf.Abs(target.position.y-Feet.y)<.3f)
            {
                if((target.position-Feet).sqrMagnitude>1.4f*1.4f) Go(target.position,Pace(false,keys),dt);
                else velocity=Vector3.zero;
                return;
            }
            // One more hit and it is down: well out of reach until it has recovered.
            bool weak=Self.Health<=ZombieSwipe;
            if(near<(weak?4.2f:3.1f) || crowd>=3 && near<4.5f)
            {
                if(!Halfway) Flee(dt,leader,ref keys);
                else
                {
                    // On a stair there are only two ways, and one of them has a walker on it.
                    bool up=closest.y<Feet.y-.1f;
                    bool house=Upstairs.OnStair(Feet);
                    var to=house?up?UpRoom:DownRoom:leader==null?Feet:game.Stand(leader.position,out _);
                    Go(to,Pace(false,keys),dt);
                }
                return;
            }
            // First the one that comes closer, before it walks on: in a doorway the two would keep each
            // other out for ever.
            if(near>6) heldFor=0;
            if(sees && near<5 && crowd<2 && Self.Reload<=0 && Self.Ammo>0 && (heldFor+=dt)<5 && !Halfway){velocity=Vector3.zero;return;}
            if(Shop(dt,ref keys,ref face)) return;
            Group();
            if(Gather(dt,leader,distance,ref keys,ref face)) return;
            Run(dt,false,ref keys);
            velocity=Vector3.zero;
            // Nothing to do: look around.
            if((glanceIn-=dt)<=0)
            {
                // Mostly away from the others, so that together they see all sides.
                glanceIn=Roll(1.4f,3.5f);
                var away=leader==null?Vector3.zero:Feet-leader.position;
                bool outward=new Vector2(away.x,away.z).sqrMagnitude>1;
                glance=(outward?Mathf.Atan2(away.x,away.z)*Mathf.Rad2Deg:me.yaw)+Roll(-90,90);
            }
            face=Quaternion.Euler(0,glance,0)*Vector3.forward;
        }
        // Stays near the one it follows, on a place of its own. True while it walks.
        bool Gather(float dt,OplooParty.Member leader,float distance,ref int keys,ref Vector3 face)
        {
            var centre=leader==null?posted?postOf:Feet:game.Stand(leader.position,out _);
            if(leader!=null && game.bus.Now.Holds(leader.position))
            {
                if(!game.bus.Still) return false;
                centre=game.BusTarget;
            }
            float gap=(centre-Feet).magnitude;
            var to=centre;
            if(centre.y>.3f || Feet.y>.3f)
            {
                // No room to spread out on a stair or a gallery. Nobody stops halfway or at the head of
                // the stair, where the others have to pass.
                posted=false;
                bool passing=Upstairs.OnStair(Feet) || Upstairs.On(Feet) && (Feet-Upstairs.Top).sqrMagnitude<4;
                // With nobody left to follow it walks on into the living room.
                if(leader==null && passing) to=centre=DownRoom;
                following=passing || Mathf.Abs(centre.y-Feet.y)>.2f || gap>(following?2+me.slot%4:6);
            }
            else
            {
                // Everyone notices at their own moment that it is time to move.
                if(!posted || postIn<=0 || (postOf-centre).sqrMagnitude>16 && postIn>1.5f)
                    postIn=posted && postIn>0?Roll(.2f,1.4f):Choose(centre)?Roll(9,22):1.5f;
                if(posted) to=post;
                following=(to-Feet).sqrMagnitude>(following?.2f:1.4f);
            }
            if(!following) return false;
            bool run=Run(dt,gap>11 && distance>7,ref keys);
            if(run) keys&=~32;
            if(!Go(to,Pace(run,keys),dt)) postIn=Mathf.Min(postIn,.3f);
            face=Heading;
            return true;
        }
        // Looks for a place around this point with the most room between it and everybody else.
        bool Choose(Vector3 centre)
        {
            postOf=centre;
            way.Track(centre);
            routed=false;
            float wide=4.2f+.45f*Mathf.Min(6,game.squad.Count),best=float.NegativeInfinity,turn=Roll(0,360);
            bool found=false;
            // Somebody behind a closed gate: as near as it can come on this side of it.
            if(Feet.y<=.3f && !way.Joined(Feet) && way.Toward(Feet,centre,out var near))
            {
                centre=near;
                way.Track(centre);
                wide*=.4f;
            }
            for(int i=0;i<24;i++)
            {
                float far=wide*(i%3==0?.55f:i%3==1?.8f:1);
                var at=centre+Quaternion.Euler(0,turn+i*15,0)*Vector3.forward*far;
                at.y=.08f;
                // Not on the other side of a wall or a fence, and not in the water.
                if(!way.CanPass(at,at) || !way.Connected(at) || way.Left(at)*.4f>far*1.42f+3 || Shallows(at)) continue;
                float room=6;
                foreach(var m in game.squad)
                {
                    if(m==me || m.survivor.Out) continue;
                    var theirs=m.mind!=null && m.mind.posted?m.mind.post:m.position;
                    room=Mathf.Min(room,(theirs-at).magnitude);
                }
                float score=room*1.5f-(at-Feet).magnitude*.12f+Roll(0,1.5f);
                if(score<=best) continue;
                best=score;post=at;found=true;
            }
            return posted=found;
        }
        // The closest person to stay with, and otherwise another bot with a lower number. With nobody else
        // on their feet it guards the one who is down.
        OplooParty.Member Leader()
        {
            OplooParty.Member chosen=null;
            float best=float.MaxValue;
            foreach(var m in game.squad)
            {
                if(m==me || m.survivor.Out || m.Bot && m.slot>me.slot) continue;
                float d=(m.position-Feet).sqrMagnitude+(m.Bot?1e6f:0)+(m.survivor.Down?1e7f:0);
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
        // Between two floors, where a step to the side would leave it hanging in the air.
        bool Halfway=>Upstairs.OnStair(Feet) || Feet.y>.3f && Feet.y<5.4f && !Upstairs.On(Feet);
        static readonly Vector3 UpRoom=new(14,Upstairs.Level,-20),DownRoom=new(10.6f,.08f,-18.5f);
        // Pushed along a stair it keeps its feet on the treads.
        void Settle(float dt)
        {
            var p=Feet;
            if(!Upstairs.OnStair(p) || p.x<Upstairs.Foot.x || p.x>Upstairs.Top.x || Mathf.Abs(p.z-Upstairs.StairZ)>Upstairs.StairWidth/2) return;
            p.y=Mathf.MoveTowards(p.y,Upstairs.Tread(p.x),dt*5);
            me.position=p;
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
                    // Not into a wall, and not into the arms of the next one.
                    if(!way.CanPass(Feet,Feet+out1*1.1f) || Vector3.Dot(game.LimitPlayerStep(Feet,out1*.5f),out1)<.2f) continue;
                    var at=Feet+out1*2.4f;
                    float score=way.CanPass(Feet,at)?.35f:0;
                    foreach(var w in game.active)
                    {
                        float d=(w.position-at).sqrMagnitude;
                        if(d<64) score-=1.6f/(.4f+d);
                    }
                    if(leader!=null) score-=.05f*(leader.position-at).magnitude;
                    // Not all into the same corner.
                    foreach(var m in game.squad)
                        if(m!=me && !m.survivor.Out) score-=.12f*Mathf.Max(0,3-(m.position-at).magnitude);
                    score+=.18f*Vector3.Dot(before,out1);
                    if(score<=best) continue;
                    best=score;flee=out1;
                }
            }
            // A single one it can shoot while it walks back. Running, it would not get a shot off.
            bool alone=crowd<2 && Self.Reload<=0 && Self.Ammo>0 && near>1.3f;
            bool run=Run(dt,!alone && near<2.8f && flee!=Vector3.zero || Self.Health<=ZombieSwipe,ref keys);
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
        // What a gun is worth to this bot. One that somebody else already carries is less interesting.
        float Liking(Gear gun,bool packed)=>Worth(gun,packed)*likes[System.Array.IndexOf(Catalogue,gun)];
        bool Common(Gear gun)
        {
            foreach(var m in game.squad) if(m!=me && m.survivor.Own(gun)) return true;
            return false;
        }
        bool Dry=>Rounds==0;
        int Rounds=>Self.Ammo+Self.Reserve+(Self.Spare==null?0:Self.stored+Self.stock);
        // One bot at a time goes to a counter, and some always stay behind to fight.
        bool Taken(Site site)
        {
            foreach(var m in game.squad) if(m!=me && m.mind!=null && m.mind.errand==site && !m.survivor.Down) return true;
            return false;
        }
        bool Busy()
        {
            int bots=0,away=0;
            foreach(var m in game.squad)
            {
                if(!m.Bot || m.survivor.Out) continue;
                bots++;
                if(m!=me && m.mind!=null && m.mind.errand!=Site.None) away++;
            }
            return away>=(bots+1)/2;
        }
        // A person who stands at the box goes first.
        bool Wanted(Site site)
        {
            foreach(var m in game.squad) if(!m.Bot && !m.survivor.Down && (m.position-Sites[(int)site]).sqrMagnitude<12) return true;
            return false;
        }
        const float Close=24;
        bool Reachable(Site site)=>shut[(int)site]<=0 && !Taken(site) && Worthwhile(site);
        // A long walk only when the round is over or nearly so, and not with half the squad.
        bool Worthwhile(Site site)
        {
            var home=Leader()?.position ?? Feet;
            if((Sites[(int)site]-home).sqrMagnitude<Close*Close || IsDoor(site) && (Sites[(int)site]-Feet).sqrMagnitude<Close*Close) return true;
            // The upgrade is worth a longer absence.
            bool pack=site==Site.Pack;
            if(game.State==Phase.Wave && game.Remaining>(pack?8+game.Players:2+game.Players)) return false;
            int bots=0,away=0;
            foreach(var m in game.squad)
            {
                if(!m.Bot || m.survivor.Out) continue;
                bots++;
                if(m!=me && m.mind!=null && m.mind.errand!=Site.None && (Sites[(int)m.mind.errand]-home).sqrMagnitude>Close*Close) away++;
            }
            return away<(bots>4 || pack && bots>1?2:1);
        }
        static bool IsBox(Site site)=>site>=Site.GardenBox && site<=Site.MillBox;
        static bool IsDoor(Site site)=>site is Site.Porch or Site.Gate or Site.Church or Site.Shortcut or Site.Mill or Site.Power;
        // The next door of the village, a little later than a good player would open it. A bot with money
        // to burn does not wait for the round.
        Site Door()
        {
            bool Due(int round,int cost)=>Self.Points>=cost && (game.Round>=round || Self.Points>=cost+6000);
            if(game.MillOpen && !game.Powered && Reachable(Site.Power)) return Site.Power;
            foreach(var m in game.squad) if(m!=me && m.mind!=null && !m.survivor.Down && IsDoor(m.mind.errand)) return Site.None;
            if(!game.StreetOpen)
            {
                if(!Due(2,StreetCost)) return Site.None;
                bool porch=(Sites[0]-Feet).sqrMagnitude<(Sites[1]-Feet).sqrMagnitude;
                Site near=porch?Site.Porch:Site.Gate,other=porch?Site.Gate:Site.Porch;
                return Reachable(near)?near:Reachable(other)?other:Site.None;
            }
            for(int i=0;i<2;i++)
            {
                bool mill=(i==0)==millFirst;
                if(mill?game.MillOpen:game.ChurchOpen) continue;
                if(Reachable(mill?Site.Mill:Site.Church) && Due(game.MillOpen || game.ChurchOpen?6:4,mill?MillCost:ChurchCost)) return mill?Site.Mill:Site.Church;
            }
            return game.ChurchOpen && !game.ShortcutOpen && Reachable(Site.Shortcut) && Due(8,ShortcutCost)?Site.Shortcut:Site.None;
        }
        // The perk it wants most. It saves for that one instead of taking the cheapest.
        Site Perk()
        {
            var s=Self;
            foreach(var site in thirst)
            {
                bool open=site switch {Site.Cabinet or Site.DoubleTap=>game.StreetOpen,Site.Shrine or Site.Deadshot=>game.ChurchOpen,Site.Mout=>game.MillOpen,Site.Oranje=>game.StairsOpen,_=>true};
                bool owned=site switch {Site.Cabinet=>s.MaxHealth>PlayerHealth,Site.Shrine=>s.Ward,_=>s.Has(site-Site.Oranje)};
                if(!open || owned || shut[(int)site]>0) continue;
                int price=site switch {Site.Cabinet=>CabinetCost,Site.Shrine=>ShrineCost,_=>Prices[site-Site.Oranje]};
                if(s.Points<s.PerkCost(price)) return Site.None;
                // Too far to walk now: something else in the meantime.
                if(Reachable(site)) return site;
            }
            return Site.None;
        }
        // With the mill running it keeps its money together for the Pack-a-Punch, one sooner than the other.
        bool Upgrades=>Saves && Self.Points>=PackCost;
        bool Saves=>game.ChurchOpen && game.Powered && !Self.Packed && !Self.SparePacked && Worth(Self.Current,false)>=800 && Self.PerkCount>=packAfter;
        Site Wish()
        {
            var s=Self;
            if(s.InPress!=null) return s.PressReady?Site.Pack:Site.None;
            float held=Liking(s.Current,s.Packed),kept=s.Spare==null?0:Liking(s.Spare,s.SparePacked);
            bool low=s.Ammo+s.Reserve<s.Capacity*1.5f,empty=low && Rounds<s.Capacity;
            // Still with the pistol that everybody starts with.
            bool poor=Mathf.Max(Worth(s.Current,s.Packed),s.Spare==null?0:Worth(s.Spare,s.SparePacked))<500;
            Site gun=Site.None;
            float best=empty?0:Mathf.Max(held,kept)*1.05f;
            for(var site=Site.HouseWall;site<=Site.UpperWall;site++)
            {
                if(site==Site.UpperWall && !game.StairsOpen || site==Site.MillWall && !game.MillOpen || site==Site.ChoirWall && !game.ChurchOpen || !Reachable(site)) continue;
                var item=Wall(site);
                if(s.Own(item))
                {
                    if(low && item==s.Current && !s.Rules.Ammo && s.Points>=s.AmmoCost(item)) return site;
                    continue;
                }
                float worth=Liking(item,false)*(Common(item)?.75f:1);
                if(s.Points<item.Price || worth<=best) continue;
                best=worth;gun=site;
            }
            bool pack=game.ChurchOpen && game.Powered && !s.PressBusy && !s.Packed && Worth(s.Current,false)>=800 && s.Points>=PackCost && Reachable(Site.Pack);
            if(Saves && !low) return pack?Site.Pack:s.Points>=PackCost+2500?Perk():Site.None;
            // The box: a gambler starts there, anybody else goes when there is money left over.
            bool box=Reachable(game.ActiveBox) && !Wanted(game.ActiveBox) && s.Points>=RollCost && !s.BoxBusy && game.RollOwner.OfferTime<=0 && !(s.Packed && !poor);
            bool plain=Common(s.Current) && (s.Spare==null || Common(s.Spare));
            // More health comes before a second try at the box, and before the doors further on.
            bool tough=s.MaxHealth>PlayerHealth || s.Points>=s.PerkCost(CabinetCost)+3000;
            if(box && (gambler && poor || tough && (gambler || plain) && Chance(.35f) && s.Points>=RollCost*2)) return game.ActiveBox;
            if(gun!=Site.None && !(gambler && poor && !empty && Reachable(game.ActiveBox) && s.Points<RollCost*2)) return gun;
            // First a gun, then the doors.
            if((!game.StreetOpen || tough || game.Round>=7) && (!poor || game.Round>=5 || s.Points>=5000))
            {
                var door=Door();
                if(door!=Site.None) return door;
            }
            var perk=Perk();
            if(perk!=Site.None) return perk;
            if(pack) return Site.Pack;
            return box && s.Points>=RollCost+2500 && Chance(.3f)?game.ActiveBox:Site.None;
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
                // Not behind the door that is still closed.
                if(!way.Connected(Feet) || !way.Connected(p)) continue;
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
                if(shopIn>0 || Feet.y>.3f || game.State==Phase.Wave && near<(waits?3:Upgrades?5:7)) return false;
                shopIn=waits?.5f:Upgrades?.8f:Roll(1.5f,4.5f);
                if(!waits && Busy()) return false;
                var wish=Wish();
                if(wish==Site.None) return false;
                if(!Counter(wish)){shut[(int)wish]=40;return false;}
                errand=wish;
                errandFor=30;
                rolling=false;
            }
            if((errandFor-=dt)<=0){shut[(int)errand]=30;EndErrand();return false;}
            // Somebody else was first, or the teddy bear took the box away.
            if(IsDoor(errand)?Opened(errand):IsBox(errand) && errand!=game.ActiveBox){EndErrand();return false;}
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
            // Shooting goes on while the box still turns.
            serves=near>3.5f && !(rolling && Self.OfferTime>BoxWait);
            if((!sees || serves) && Mathf.Abs(Mathf.DeltaAngle(me.yaw,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg))>12) return true;
            if(Self.Nearby(Feet,Quaternion.Euler(0,me.yaw,0)*Vector3.forward)!=errand) return true;
            if(IsBox(errand)) return RollBox(ref keys);
            // A new gun takes the place of the one in the hands, so that has to be the worst one.
            if(errand>=Site.HouseWall && errand<=Site.UpperWall && !Self.Own(Wall(errand))) HoldWorst(ref keys);
            keys|=4;
            EndErrand();
            return true;
        }
        void EndErrand()
        {
            errand=Site.None;
            rolling=false;
            shopIn=Roll(1,5);
        }
        bool Opened(Site site)=>site switch {
            Site.Porch or Site.Gate=>game.StreetOpen,Site.Church=>game.ChurchOpen,Site.Shortcut=>game.ShortcutOpen,
            Site.Mill=>game.MillOpen,_=>game.Powered};
        void HoldWorst(ref int keys)
        {
            // The swap comes before the purchase in the same tick.
            if(Self.Spare!=null && !Self.FreeSlot && Liking(Self.Spare,Self.SparePacked)<Liking(Self.Current,Self.Packed)) keys|=8;
        }
        bool RollBox(ref int keys)
        {
            var s=Self;
            if(!rolling)
            {
                if(s.BoxBusy || s.Points<RollCost || Wanted(errand)){EndErrand();return true;}
                rolling=true;
                shut[(int)errand]=Roll(20,60);
                keys|=4;
                return true;
            }
            // The gun went back in.
            if(s.OfferTime<=0){EndErrand();return true;}
            if(s.OfferTime>BoxWait-.6f) return true;
            float kept=s.Spare==null?0:Liking(s.Spare,s.SparePacked);
            if(s.FreeSlot || Liking(s.Offer,false)>Mathf.Min(kept,Liking(s.Current,s.Packed)))
            {
                HoldWorst(ref keys);
                keys|=4;
            }
            EndErrand();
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
            if(serves || !sees && !atGiant)
            {
                fireFor=0;
                bool quiet=spotAge>patience && (game.Versus || near>7 || s.Ammo==0);
                if(quiet && s.Ammo<s.Capacity*.65f && s.Reserve>0 && s.Reload<=0){keys|=2;keys&=~16384;}
                // Back to the better gun.
                if(quiet && s.Reload<=0 && swapIn<=0 && s.Spare!=null && s.stored+s.stock>0 && Worth(s.Spare,s.SparePacked)>Worth(s.Current,s.Packed)*1.3f && !(game.Versus && s.Current.Class==WeaponClass.Sniper)){keys|=8;swapIn=3;}
                if(face.sqrMagnitude<.01f) return;
                Angles(new Vector3(face.x,0,face.z),out float yaw,out _);
                Turn(yaw,0,dt*.7f);
                return;
            }
            // Running and shooting do not go together.
            if((keys&16384)!=0 && near<2.8f)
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
                tapIn=Roll(.8f,1.5f)*rest*(talent.Rest*.45f+.06f);
                return;
            }
            if(fireFor<=0 && (restFor-=dt)>0) return;
            if(fireFor<=0) fireFor=distance<6?Roll(.5f,1):Roll(.22f,.6f);
            keys|=1|16;
            if((fireFor-=dt)<=0) restFor=talent.Rest*rest*Roll(.6f,1.5f)*(distance<6?.3f:1);
        }
        void Stab(ref int keys)
        {
            if(target==null || !sees || knifeIn>0 || Self.Reload>0 || Self.Down) return;
            var to=target.position-Feet;
            to.y=0;
            if(to.magnitude>QuickReach || Vector3.Dot(to.normalized,Quaternion.Euler(0,me.yaw,0)*Vector3.forward)<.8f) return;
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
