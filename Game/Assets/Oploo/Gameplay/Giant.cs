using System.Collections.Generic;
using UnityEngine;

// Tôntje d'n Reus, the boss at the Watermolen. The host moves him and strikes; every guest draws
// what the host reports. One object is shared by all survivors of a match, like the bus.
internal sealed class Giant
{
    internal enum Act : byte { Bronze, Waking, Hunt, Slam, Stone, Charge, Dazed, Skid, Stamp, Snap, Freeze }
    internal const int GateCost=1250,Fee=2000,FirstRound=12,RestRounds=10,Health=60000,HealthPerPlayer=Health/2,Prize=2000;
    // What a blow costs in the first round he can be woken. Force() makes it count for more later on.
    internal const int BenchHurt=95,WaveHurt=60,StoneHurt=55,ChargeHurt=95,StampHurt=75;
    internal const float Walk=2.5f,Hurry=3.7f,Rush=11,WaveSpeed=10.5f,WaveReach=11,WaveStart=1.2f,StampReach=4.4f,
        StoneReach=2.1f,JumpClear=.36f,Patience=45;
    const float Turn=150,Aiming=130,Steering=32;

    // Every round after the first makes him tougher, stronger and quicker, until he is at his worst.
    internal const int WorstRound=32,HealthPerRound=8000;
    internal static int Toughness(int round,int players,int wokenBefore)=>
        Mathf.RoundToInt((Health+HealthPerRound*Mathf.Clamp(round-FirstRound,0,WorstRound-FirstRound))*(1+.5f*(Mathf.Max(1,players)-1))*(1+.25f*wokenBefore));
    // 0 in the first round, 1 in the worst. The round he was woken in follows from the next one he
    // may be woken in, which guests and a new host already know.
    internal float Rage=>Mathf.Clamp01((nextRound-RestRounds-FirstRound)/(float)(WorstRound-FirstRound));
    internal int Force(int hurt)=>Mathf.RoundToInt(hurt*(1+.5f*Rage));
    // His attacks run through the moments of GiantPose this much faster than the clock.
    internal float Tempo(Act act)=>act is Act.Slam or Act.Stone or Act.Charge or Act.Skid or Act.Stamp?1.2f+.3f*Rage:1;

    // Where he stands after he has climbed off his bench.
    internal static readonly Vector3 Home=new(19.4f,0,-132.6f);
    internal static readonly Vector3 Plate=new(21.9f,0,-136.2f);
    internal static readonly Vector3 Gate=new(VillageBoundary.WeirX,0,VillageBoundary.Weir);
    static float SeatYaw{get{var d=Watermill.BenchFoot-Watermill.BenchEnd;return Mathf.Atan2(-d.z,d.x)*Mathf.Rad2Deg;}}

    // Everything a picture or a bullet needs to know about him at one moment.
    internal struct Moment
    {
        public double time;
        public Act act;
        public float age,yaw,travel,gait;
        public Vector3 position;
        public bool broken;
    }
    internal Moment now;
    internal bool Open;
    // Sparrows are out or on their way, so he cannot be woken.
    internal bool Kennel;
    internal int hp,max,woken,nextRound;
    internal float waveAge=-1,stoneAge=-1,stoneSpan;
    internal Vector3 waveAt,stoneFrom,stoneTo;
    internal bool Awake=>now.act!=Act.Bronze;
    // His death ends the fight; the statue still has to form.
    internal bool Fighting=>Awake && now.act!=Act.Freeze;
    internal bool Vulnerable=>Fighting && now.act!=Act.Waking;
    internal bool Beaten=>now.act==Act.Freeze && hp<=0;
    internal float Share=>max>0?Mathf.Clamp01(hp/(float)max):0;

    // Rings for the view: what happened since it last looked.
    internal System.Action<Vector3,bool> Struck;

    internal readonly GiantPose pose=new();
    internal static float Growth(in Moment m)=>m.act switch
    {
        Act.Bronze=>Small,
        Act.Waking=>Mathf.Lerp(Small,1,Mathf.SmoothStep(0,1,(m.age-GiantPose.GrowAt)/(GiantPose.GrownAt-GiantPose.GrowAt))),
        Act.Freeze=>Mathf.Lerp(1,Small,Mathf.SmoothStep(0,1,(m.age-GiantPose.ShrinkAt)/(GiantPose.GoneAt-GiantPose.ShrinkAt))),
        _=>1
    };
    const float Small=.30f;
    internal static Vector3 Place(in Moment m,Vector3 own)=>Feet(m)+Quaternion.Euler(0,m.yaw,0)*own*Growth(m);
    // He walks over flat ground too, and stands on the bed of the stream.
    internal static Vector3 Feet(in Moment m)=>m.position+Vector3.down*Wading.Depth(m.position);
    internal static Vector3 Own(in Moment m,Vector3 world)=>Quaternion.Euler(0,-m.yaw,0)*(world-Feet(m))/Growth(m);
    internal void Shape(in Moment m)
    {
        pose.Solve(m.act,m.age,m.travel,m.gait,m.broken,(float)(m.time%600));
        pose.Outline();
    }

    internal void Reset()
    {
        Open=Kennel=false;
        woken=nextRound=hp=max=0;
        now=default;
        waveAge=stoneAge=-1;
        past.Clear();
        frames.Clear();
        resting=0;alone=0;
        prey=null;
    }

    // --- the past, for shots that guests fired at what they saw ---
    readonly List<Moment> past=new();
    internal void Record(double clock)
    {
        now.time=clock;
        if(!Awake){past.Clear();return;}
        if(past.Count>32) past.RemoveAt(0);
        past.Add(now);
    }
    internal Moment At(double time)
    {
        for(int i=past.Count-1;i>=0;i--) if(past[i].time<=time) return past[i];
        return past.Count>0?past[0]:now;
    }

    // --- guests ---
    readonly List<Moment> frames=new();
    internal void Receive(in Moment m)
    {
        if(frames.Count>0 && m.time<=frames[frames.Count-1].time) frames.Clear();
        if(frames.Count>12) frames.RemoveAt(0);
        frames.Add(m);
    }
    internal void Show(double time,float dt)
    {
        if(waveAge>=0) waveAge+=dt;
        if(stoneAge>=0) stoneAge+=dt;
        if(frames.Count==0) return;
        int i=frames.Count-1;
        while(i>0 && frames[i].time>time) i--;
        var a=frames[i];
        if(i+1<frames.Count)
        {
            var b=frames[i+1];
            float t=Mathf.Clamp01((float)((time-a.time)/(b.time-a.time)));
            if((b.position-a.position).sqrMagnitude<9)
            {
                a.position=Vector3.Lerp(a.position,b.position,t);
                a.yaw=Mathf.LerpAngle(a.yaw,b.yaw,t);
                a.travel=Mathf.Lerp(a.travel,b.travel,t);
                a.gait=Mathf.Lerp(a.gait,b.gait,t);
            }
        }
        a.age+=Mathf.Clamp((float)(time-a.time),0,.25f)*Tempo(a.act);
        a.time=time;
        now=a;
    }

    // --- the fight, on the host ---
    float resting,alone,walked,charged,seekAt,choiceAt;
    bool struck,thrown;
    Act last;
    NightWatch prey;
    Vector3 preyAt,preyWas,preySpeed;
    readonly GiantGround ground=new();
    internal bool Alone=>alone>1.5f;

    void Begin(Act act)
    {
        if(act!=Act.Hunt && act!=Act.Dazed && act!=Act.Skid) last=act;
        now.act=act;
        now.age=0;
        now.gait=0;
        struck=thrown=false;
        walked=charged=0;
    }
    internal void Wake(int round,int players)
    {
        max=hp=Toughness(round,players,woken);
        woken++;
        nextRound=round+RestRounds;
        now=new Moment{time=now.time,yaw=SeatYaw,position=Watermill.BenchEnd+Vector3.up*Watermill.BenchTop};
        Begin(Act.Waking);
        alone=0;resting=.4f;
        prey=null;
        ground.Bake();
    }
    internal void Wound(int damage)
    {
        hp=Mathf.Max(0,hp-damage);
        if(hp>0) return;
        waveAge=stoneAge=-1;
        Begin(Act.Freeze);
    }
    // The wind gun puts him off his stride and out of a blow he has not struck yet.
    internal void Stagger()
    {
        resting=Mathf.Max(resting,.8f);
        if(!struck && (now.act==Act.Slam || now.act==Act.Stamp || now.act==Act.Stone && now.age<GiantPose.StoneUp))
        {
            Begin(Act.Hunt);
            resting=1.1f;
        }
    }

    Vector3 Ahead=>Quaternion.Euler(0,now.yaw,0)*Vector3.forward;
    static float Flat(Vector3 a,Vector3 b){float x=a.x-b.x,z=a.z-b.z;return Mathf.Sqrt(x*x+z*z);}
    void Face(Vector3 at,float speed,float dt)
    {
        var d=at-now.position;
        if(d.x*d.x+d.z*d.z<.01f) return;
        now.yaw=Mathf.MoveTowardsAngle(now.yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,speed*dt);
    }
    // Looks for somebody in the meadow. He keeps after the same one for a while.
    bool Seek(List<(NightWatch who,Vector3 at)> people,float dt)
    {
        int best=-1;
        float near=float.MaxValue;
        for(int i=0;i<people.Count;i++)
        {
            if(!HousePaths.South(people[i].at)) continue;
            float d=Flat(people[i].at,now.position)-(people[i].who==prey && now.age<seekAt?6:0);
            if(d<near){near=d;best=i;}
        }
        if(best<0){prey=null;return false;}
        if(prey!=people[best].who){prey=people[best].who;preyWas=people[best].at;preySpeed=Vector3.zero;}
        preyAt=people[best].at;
        if(dt>0) preySpeed=Vector3.Lerp(preySpeed,Vector3.ClampMagnitude((preyAt-preyWas)/dt,7),1-Mathf.Exp(-6*dt));
        preySpeed.y=0;
        preyWas=preyAt;
        return true;
    }

    // He stops turning this long before a blow lands, in the time of GiantPose.
    const float Locked=.26f;
    // Where his prey will be after this many seconds if it keeps going.
    Vector3 Lead(float seconds)=>preyAt+preySpeed*seconds;

    // `strike` hurts a survivor: who and how hard. `crush` clears the horde away.
    internal void Tick(float dt,List<(NightWatch who,Vector3 at)> people,System.Action<NightWatch,int> strike,System.Action<Vector3,float> crush)
    {
        if(!Awake) return;
        void hurt(NightWatch who,int blow)=>strike(who,Force(blow));
        now.age+=dt*Tempo(now.act);
        bool found=Seek(people,dt);
        TickStone(dt,people,hurt);
        TickWave(dt,people,hurt);
        alone=found?0:alone+dt;
        if(Vulnerable && !now.broken && hp*2<=max && now.act!=Act.Snap) Begin(Act.Snap);
        float distance=found?Flat(preyAt,now.position):99;
        switch(now.act)
        {
            case Act.Waking:
                float step=Mathf.SmoothStep(0,1,(now.age-GiantPose.GrowAt)/(GiantPose.GrownAt-GiantPose.GrowAt));
                now.position=Vector3.Lerp(Watermill.BenchEnd+Vector3.up*Watermill.BenchTop,Home,step);
                float turned=Mathf.SmoothStep(0,1,(now.age-GiantPose.GrowAt)/(GiantPose.TearAt-.4f-GiantPose.GrowAt));
                if(now.age<GiantPose.TearAt+.3f) now.yaw=Mathf.LerpAngle(SeatYaw,Mathf.Atan2(Plate.x-Home.x,Plate.z-Home.z)*Mathf.Rad2Deg,turned);
                else if(found) Face(preyAt,Turn,dt);
                if(now.age>=GiantPose.WakeEnd)
                {
                    // Once more, now that his bench is out of the way.
                    ground.Bake();
                    Begin(Act.Hunt);
                }
                break;
            case Act.Hunt:
                Hunt(dt,found,distance);
                break;
            case Act.Slam:
                float hit=now.broken?GiantPose.PoundAt:GiantPose.SlamAt;
                if(found && now.age<hit-Locked) Face(Lead(.25f),Aiming,dt);
                if(!struck && now.age>=hit)
                {
                    struck=true;
                    float reach=now.broken?3.4f:5.6f;
                    foreach(var (who,at) in people)
                    {
                        var d=at-now.position;
                        float ahead=Vector3.Dot(d,Ahead),aside=Mathf.Abs(d.x*Ahead.z-d.z*Ahead.x);
                        if(ahead>.2f && ahead<reach && aside<(now.broken?1.5f:1.15f) && at.y<3) hurt(who,BenchHurt);
                    }
                    waveAt=now.position+Ahead*(now.broken?2.2f:4);
                    waveAge=0;
                    crush(waveAt,2.4f);
                }
                if(now.age>=(now.broken?GiantPose.PoundEnd:GiantPose.SlamEnd)) Settle(now.broken?.3f:.7f);
                break;
            case Act.Stone:
                if(found && now.age<GiantPose.StoneAt-.1f) Face(preyAt,Aiming,dt);
                if(!thrown && now.age>=GiantPose.StoneAt)
                {
                    thrown=true;
                    if(!found) break;
                    pose.Solve(now.act,now.age,now.travel,0,now.broken,0);
                    stoneFrom=Place(now,pose.at[(int)GiantPose.Joint.HandL]);
                    stoneSpan=Mathf.Clamp(distance/21,.45f,1.4f);
                    // Sometimes short of somebody who runs, sometimes right where the run ends.
                    stoneTo=Lead(stoneSpan*Random.Range(.55f,1.05f));
                    stoneTo.y=.1f;
                    stoneAge=0;
                }
                if(now.age>=GiantPose.StoneEnd) Settle(now.broken?.3f:.6f);
                break;
            case Act.Charge: Charge(dt,found,people,hurt,crush);break;
            case Act.Dazed: if(now.age>=GiantPose.DazedEnd) Settle(.3f);break;
            case Act.Skid: if(now.age>=GiantPose.SkidEnd) Settle(.3f);break;
            case Act.Stamp:
                if(found && now.age<GiantPose.StampAt-Locked) Face(preyAt,Aiming,dt);
                if(!struck && now.age>=GiantPose.StampAt)
                {
                    struck=true;
                    var foot=now.position+Ahead*.8f;
                    foreach(var (who,at) in people) if(Flat(at,foot)<StampReach && at.y<3) hurt(who,StampHurt);
                    crush(foot,3);
                }
                if(now.age>=GiantPose.StampEnd) Settle(.4f);
                break;
            case Act.Snap:
                if(now.age>=GiantPose.SnapAt) now.broken=true;
                if(now.age>=GiantPose.SnapEnd) Settle(.2f);
                break;
            case Act.Freeze:
                if(now.age>=GiantPose.FreezeEnd) now=new Moment{time=now.time};
                break;
        }
    }
    void Settle(float rest){Begin(Act.Hunt);resting=rest*.7f;seekAt=4;choiceAt=0;}

    void Hunt(float dt,bool found,float distance)
    {
        resting-=dt;
        if(!found)
        {
            now.gait=Mathf.MoveTowards(now.gait,0,dt*3);
            Face(Gate,Turn*.5f,dt);
            // Nobody left to fight: back to sleep, without a prize.
            if(alone>Patience) Begin(Act.Freeze);
            return;
        }
        if(resting<=0 && now.age>=choiceAt)
        {
            choiceAt=now.age+.25f;
            if(Choose(distance)) return;
        }
        ground.Seek(preyAt);
        var goal=ground.Aim(now.position,preyAt);
        float close=now.broken?2.6f:4.2f;
        Face(distance<close?preyAt:goal,Turn,dt);
        float square=Mathf.Clamp01(Vector3.Dot(Ahead,(new Vector3(goal.x-now.position.x,0,goal.z-now.position.z)).normalized)*1.6f-.6f);
        float speed=(now.broken?Hurry:Walk)*square*Mathf.Clamp01((distance-close)*1.5f+.05f)*(resting>.4f && now.age<.4f?0:1);
        var to=now.position+Ahead*(speed*dt);
        if(!ground.Clear(to) && ground.Clear(now.position))
        {
            to=Vector3.MoveTowards(now.position,goal,speed*dt);
            if(!ground.Clear(to)) to=Vector3.MoveTowards(now.position,ground.Hop(now.position),speed*dt);
        }
        float moved=Flat(to,now.position);
        now.position=new Vector3(to.x,0,to.z);
        now.travel+=moved;
        now.gait=Mathf.MoveTowards(now.gait,Mathf.Clamp01(speed/1.2f),dt*3.5f);
    }
    bool Choose(float distance)
    {
        var to=preyAt-now.position;
        bool facing=Vector3.Dot(Ahead,new Vector3(to.x,0,to.z).normalized)>.55f;
        if(now.broken && distance<StampReach && last!=Act.Stamp){Begin(Act.Stamp);return true;}
        if(!facing) return false;
        if(distance<(now.broken?5:6.4f)){Begin(Act.Slam);return true;}
        if(distance<8 && now.age<2.5f) return false;
        // Ranged attacks alternate, unless there is no straight way for a charge.
        bool run=distance<24 && last!=Act.Charge && ground.Straight(now.position,preyAt);
        Begin(run?Act.Charge:Act.Stone);
        return true;
    }

    void Charge(float dt,bool found,List<(NightWatch who,Vector3 at)> people,System.Action<NightWatch,int> hurt,System.Action<Vector3,float> crush)
    {
        if(now.age<GiantPose.BullAt)
        {
            if(found && now.age<GiantPose.BullAt-.15f) Face(Lead(.35f),Aiming,dt);
            return;
        }
        now.gait=Mathf.MoveTowards(now.gait,1,dt*6);
        float speed=Rush*Mathf.Clamp01(.35f+charged*.35f);
        // He bends after his prey, but not once it is beside him.
        var d=preyAt-now.position;
        if(found && Vector3.Dot(Ahead,new Vector3(d.x,0,d.z).normalized)>.7f) Face(preyAt,Steering,dt);
        var to=now.position+Ahead*(speed*dt);
        if(!ground.Clear(to))
        {
            // Trees, bales and the flood wall do not give way.
            Begin(charged>3?Act.Dazed:Act.Skid);
            if(now.act==Act.Dazed) waveAge=-1;
            return;
        }
        now.position=to;
        now.travel+=speed*dt;
        charged+=speed*dt;
        crush(now.position+Ahead,1.7f);
        foreach(var (who,at) in people)
            if(Flat(at,now.position+Ahead*.6f)<1.75f && at.y<3) hurt(who,ChargeHurt);
        if(charged>26) Begin(Act.Skid);
    }

    void TickWave(float dt,List<(NightWatch who,Vector3 at)> people,System.Action<NightWatch,int> hurt)
    {
        if(waveAge<0) return;
        float before=WaveStart+waveAge*WaveSpeed;
        waveAge+=dt;
        float after=WaveStart+waveAge*WaveSpeed;
        foreach(var (who,at) in people)
        {
            float d=Flat(at,waveAt);
            if(d>before-.25f && d<=after+.1f && d<WaveReach && at.y<JumpClear) hurt(who,WaveHurt);
        }
        if(after>WaveReach) waveAge=-1;
    }

    internal static Vector3 Arc(Vector3 from,Vector3 to,float span,float age)
    {
        float t=Mathf.Clamp01(age/span);
        return Vector3.Lerp(from,to,t)+Vector3.up*(4*(.35f+span*1.1f)*t*(1-t));
    }
    internal Vector3 StoneNow=>Arc(stoneFrom,stoneTo,stoneSpan,stoneAge);
    // Set when a stone bursts, so that every screen shows it in the same place.
    internal Vector3 burstAt;
    internal int bursts;
    void TickStone(float dt,List<(NightWatch who,Vector3 at)> people,System.Action<NightWatch,int> hurt)
    {
        if(stoneAge<0) return;
        var from=StoneNow;
        stoneAge+=dt;
        var to=StoneNow;
        var d=to-from;
        bool wall=stoneAge>.12f && d.sqrMagnitude>1e-6f && Physics.SphereCast(from,.3f,d.normalized,out var hit,d.magnitude,1,QueryTriggerInteraction.Ignore);
        bool body=false;
        foreach(var (_,at) in people) body|=(at+Vector3.up-to).sqrMagnitude<1;
        if(!wall && !body && stoneAge<stoneSpan) return;
        var point=wall?from:to;
        point.y=Mathf.Max(.25f,point.y);
        foreach(var (who,at) in people)
            if((at+Vector3.up*.6f-point).magnitude<StoneReach && !Physics.Linecast(point,at+Vector3.up,1,QueryTriggerInteraction.Ignore))
                hurt(who,StoneHurt);
        burstAt=point;
        bursts++;
        stoneAge=-1;
    }

    // For the checks: puts him in the middle of an action.
    internal void Pretend(Act act,float age,Vector3 position,float yaw,bool broken)
    {
        now=new Moment{time=now.time,act=act,age=age,position=position,yaw=yaw,broken=broken};
        if(max==0) max=hp=Health;
        struck=thrown=false;charged=0;resting=0;
    }
    internal bool GroundClear(Vector3 p)=>ground.Clear(p);
    internal void BakeGround()=>ground.Bake();
    internal int GroundCells=>ground.Open;
}

// The meadow in steps of 80 centimetres, with room for a body of his size. He steps over
// railings and kerbs, so only what is taller than his knees stops him.
internal sealed class GiantGround
{
    const int Width=64,Height=98;
    const float Step=.8f,Low=1.45f,High=4.2f,Girth=.75f;
    static readonly Vector3 Corner=new(-18.4f,0,-152);
    readonly bool[] open=new bool[Width*Height];
    readonly int[] next=new int[Width*Height],queue=new int[Width*Height];
    static readonly int[] around={1,-1,Width,-Width,Width+1,Width-1,-Width+1,-Width-1};
    int target=-1;
    internal int Open {get;private set;}
    static Vector3 Centre(int i)=>Corner+new Vector3(i%Width*Step,0,i/Width*Step);
    static int Cell(Vector3 p)
    {
        int x=Mathf.RoundToInt((p.x-Corner.x)/Step),z=Mathf.RoundToInt((p.z-Corner.z)/Step);
        return x<1 || z<1 || x>=Width-1 || z>=Height-1?-1:z*Width+x;
    }
    internal void Bake()
    {
        target=-1;
        Open=0;
        for(int i=0;i<open.Length;i++)
        {
            var p=Centre(i);
            open[i]=i%Width>0 && i%Width<Width-1 && i>=Width && i<open.Length-Width && p.z<VillageBoundary.Weir-2 &&
                VillageBoundary.Inside(VillageBoundary.Meadow,p.x,p.z,1.2f) &&
                !Physics.CheckCapsule(p+Vector3.up*(Low+Girth),p+Vector3.up*High,Girth,1,QueryTriggerInteraction.Ignore);
            if(open[i]) Open++;
        }
    }
    internal bool Clear(Vector3 p){int i=Cell(p);return i>=0 && open[i];}
    int Closest(Vector3 p)
    {
        int best=-1;
        float near=float.MaxValue;
        int middle=Cell(p);
        if(middle>=0 && open[middle]) return middle;
        for(int i=0;i<open.Length;i++)
        {
            if(!open[i]) continue;
            var d=Centre(i)-p;
            float far=d.x*d.x+d.z*d.z;
            if(far<near){near=far;best=i;}
        }
        return best;
    }
    internal void Seek(Vector3 goal)
    {
        int cell=Closest(goal);
        if(cell<0 || cell==target) return;
        target=cell;
        System.Array.Fill(next,-1);
        next[cell]=cell;
        queue[0]=cell;
        for(int head=0,tail=1;head<tail;head++)
            foreach(int turn in around)
            {
                int i=queue[head]+turn;
                if(!open[i] || next[i]>=0) continue;
                // Not past the corner of something solid.
                int x=queue[head]%Width-i%Width;
                if(x!=0 && turn!=1 && turn!=-1 && !(open[i+x] && open[queue[head]-x])) continue;
                next[i]=queue[head];
                queue[tail++]=i;
            }
    }
    internal bool Straight(Vector3 from,Vector3 to,float spare=1.5f)
    {
        var d=to-from;
        d.y=0;
        float length=d.magnitude-spare;
        d.Normalize();
        for(float t=.2f;t<length;t+=.2f) if(!Clear(from+d*t)) return false;
        return true;
    }
    // The next step of the route alone, which never leaves open ground.
    internal Vector3 Hop(Vector3 from)
    {
        int at=Closest(from);
        return at<0 || next[at]<0?from:Centre(next[at]);
    }
    internal Vector3 Aim(Vector3 from,Vector3 goal)
    {
        if(target<0) return from;
        if(Straight(from,goal,0) && Clear(goal)) return goal;
        int at=Closest(from);
        if(at<0 || next[at]<0) return from;
        int ahead=next[at];
        for(int i=0;i<10 && ahead!=target;i++)
        {
            if(!Straight(from,Centre(next[ahead]),0)) break;
            ahead=next[ahead];
        }
        return Centre(ahead);
    }
}
