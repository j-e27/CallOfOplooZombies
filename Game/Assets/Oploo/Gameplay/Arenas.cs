using System.Collections.Generic;
using UnityEngine;

// The parts of the village where players fight each other. Each is closed off and big enough
// for a certain number of players, so nobody has to search the whole village for an opponent.
public sealed partial class NightWatch
{
    public enum Battleground : byte { Auto, House, Graves, Mill, Church }
    public sealed class Arena
    {
        public string Name;
        // The number of players it is made for.
        public int Least,Most;
        // Survey metres, east and north. Mostly along walls and fences that are there already.
        internal Vector2[] Outline;
        // Fences that only stand here during a match in this area.
        internal (Vector2 from,Vector2 to)[] Closures=System.Array.Empty<(Vector2,Vector2)>();
        // Walls of boards that nobody sees or shoots through, also only for a match here.
        internal (Vector2 from,Vector2 to)[] Boards=System.Array.Empty<(Vector2,Vector2)>();
        // Where the two teams start. From each, half of the ground is nearer than from the other.
        internal Vector2 East,West;
        // The gates of the churchyard are open.
        internal bool Church;
        internal Vector3 Middle
        {
            get
            {
                var sum=Vector2.zero;
                foreach(var p in Outline) sum+=p;
                sum/=Outline.Length;
                return new(sum.x,.08f,sum.y);
            }
        }
    }
    // Built on first use, like the weapons.
    static class Grounds
    {
        // Boards that give the open graveyard some cover.
        static readonly (Vector2,Vector2)[] amongGraves={
            (new(58.5f,51),new(64.5f,51)),(new(69.5f,49.8f),new(72.6f,49.8f)),(new(72.4f,37),new(72.4f,43)),
            (new(59.3f,34),new(66,34)),(new(51,55.8f),new(52.6f,58.8f))};
        // Measured with -oplooGround: open ground, and the way from one end to the other.
        internal static readonly Arena[] All={
            null,
            // 840 square metres, 50 metres.
            new(){Name="House and garden",Least=2,Most=4,
                Outline=new Vector2[]{new(-5,-37.5f),new(-5,-12.5f),new(46.5f,-12.5f),new(46.5f,-37.5f)},
                West=new(-1.6f,-14),East=new(41.2f,-29.6f)},
            // 640 square metres, 46 metres.
            new(){Name="Graveyard",Least=2,Most=3,Church=true,
                Outline=new Vector2[]{new(40,32),new(48,46),new(48,66),new(80,66),new(80,25),new(40,25)},
                // The north side of the church and the door of the choir.
                Closures=new (Vector2,Vector2)[]{(new(48.4f,54),new(49.5f,62.2f)),(new(50.6f,48.9f),new(52,46.4f))},
                Boards=amongGraves,West=new(58,62),East=new(69.2f,29.6f)},
            // 1,150 square metres, 59 metres.
            new(){Name="Kermis and windmill",Least=4,Most=6,
                Outline=new Vector2[]{new(-57,-37.4f),new(-57,-74.6f),new(6,-74.6f),new(6,-37.4f)},
                // The path to the Vloetweg and the turn of the Grotestraat.
                Closures=new (Vector2,Vector2)[]{(new(-42.8f,-74),new(-28.6f,-73)),(new(-19.2f,-74),new(-13,-74))},
                Boards=new (Vector2,Vector2)[]{(new(-13,-50.5f),new(-12,-56)),(new(-30.5f,-56.5f),new(-32,-61.5f)),(new(-4.8f,-49.2f),new(.3f,-51))},
                West=new(-46.8f,-54.4f),East=new(2.4f,-38.8f)},
            // 1,580 square metres, 92 metres.
            new(){Name="Church",Least=5,Most=8,Church=true,
                Outline=new Vector2[]{new(-1,24),new(-1,66),new(80,66),new(80,24)},
                // Close the mill road and the western route out of the PvP arena to the hall.
                Closures=new (Vector2,Vector2)[]{(new(1,25.7f),new(12.5f,24.6f)),(new(.6f,39.6f),new(.6f,60.5f))},
                Boards=amongGraves,West=new(2.8f,40.8f),East=new(73.6f,35.2f)}};
    }
    internal static Arena ArenaOf(Battleground ground)=>Grounds.All[(int)ground];
    internal static int GroundCount=>Grounds.All.Length;
    // Automatic takes turns between the areas that fit, so a rematch is somewhere else.
    internal static Battleground PickGround(Battleground choice,int players,int turn)
    {
        if(choice!=Battleground.Auto) return choice;
        players=Mathf.Clamp(players,2,8);
        int fits=0;
        for(int i=1;i<GroundCount;i++) if(Fits(i,players)) fits++;
        int pick=turn%Mathf.Max(1,fits);
        for(int i=1;i<GroundCount;i++) if(Fits(i,players) && pick--==0) return (Battleground)i;
        return Battleground.House;
    }
    static bool Fits(int ground,int players)=>players>=Grounds.All[ground].Least && players<=Grounds.All[ground].Most;

    public Battleground Field {get;private set;}
    internal Arena Area=>ArenaOf(Field);

    // A place to come back, with the steps to where each team starts.
    readonly struct Post
    {
        internal readonly Vector3 at;
        internal readonly int west,east;
        // The part of the other places that has a view of this one.
        internal readonly float open;
        internal Post(Vector3 at,int west,int east,float open){this.at=at;this.west=west;this.east=east;this.open=open;}
    }
    readonly List<Post> spawns=new();
    // Where the teams line up before the start: west and east.
    readonly List<Vector3>[] lineup={new(),new()};
    // Teams swap ends from match to match.
    bool swapped;
    float reach;
    const float PostGap=4;
    const int MostPosts=44;
    static Vector3 Flat(Vector2 p)=>new(p.x,.08f,p.y);
    // For -oplooGround: the places to come back in this area, and its size in square metres.
    internal List<Vector3> SurveyArea(Battleground ground,out float size)
    {
        Field=ground;
        FindSpawns();
        size=paths.Reached*HousePaths.CellArea;
        return spawns.ConvertAll(p=>p.at);
    }
    // Spread over all the ground you can walk to inside the area.
    void FindSpawns()
    {
        var area=Area;
        paths.SetNorth(area.Church,area.Church);
        paths.SetMill(true);
        paths.Limit(area.Outline,area.Closures);
        paths.Track(Flat(area.East));
        var places=paths.Spread(Flat(area.West),PostGap,MostPosts);
        var east=places.ConvertAll(paths.Left);
        lineup[1]=paths.Gather(1.8f,8);
        paths.Track(Flat(area.West));
        lineup[0]=paths.Gather(1.8f,8);
        spawns.Clear();
        reach=0;
        for(int i=0;i<places.Count;i++)
        {
            int views=0;
            foreach(var other in places)
            {
                reach=Mathf.Max(reach,Vector3.Distance(places[i],other));
                if(other!=places[i] && InView(places[i],other)) views++;
            }
            spawns.Add(new(places[i],paths.Left(places[i]),east[i],views/(float)places.Count));
        }
        if(spawns.Count==0) spawns.Add(new(Flat(area.West),0,0,0));
        swapped=loot.Next(2)==1;
    }
    static bool InView(Vector3 a,Vector3 b)=>!SightBlocked(a+Vector3.up*1.5f,b+Vector3.up*1.5f);
    bool Foes(OplooParty.Member a,OplooParty.Member b)=>a!=b && (Mode!=Contest.Teams || a.team!=b.team);
    // Far from enemies, out of their sight, and near the own team.
    Vector3 PickSpawn(OplooParty.Member who)
    {
        float far=Mathf.Clamp(reach*.6f,14,35);
        // At the start every team gathers at its own end.
        if(Mode==Contest.Teams && State==Phase.Break)
            foreach(var spot in lineup[(who.team==1)!=swapped?1:0])
                if(!squad.Exists(m=>m!=who && !m.survivor.Out && Vector3.Distance(m.position,spot)<1.3f)) return spot;
        var chosen=spawns[0].at;
        float best=float.NegativeInfinity;
        foreach(var post in spawns)
        {
            var spot=post.at;
            // A closed door can stand where it was open before.
            if(Physics.CheckCapsule(spot+Vector3.up*.39f,spot+Vector3.up*1.39f,.31f,1|1<<3,QueryTriggerInteraction.Ignore)) continue;
            float score=(float)loot.NextDouble()*4,nearest=far,friend=far;
            bool taken=false;
            foreach(var m in squad)
            {
                if(m==who || m.survivor.Out) continue;
                float d=Vector3.Distance(m.position,spot);
                taken |= d<1.3f;
                if(!Foes(who,m)){friend=Mathf.Min(friend,d);continue;}
                nearest=Mathf.Min(nearest,d);
                // Penalise exposed lanes most when the enemy already faces the spawn.
                var eye=m.position+Vector3.up*((m.buttons&128)!=0?.92f:1.52f);
                var target=spot+Vector3.up*1.5f;
                if(!SightBlocked(eye,target) ||
                   !SightBlocked(eye,target-Vector3.up*.6f))
                {
                    var forward=Quaternion.Euler(m.pitch,m.yaw,0)*Vector3.forward;
                    score-=38+32*Mathf.InverseLerp(.5f,.96f,Vector3.Dot(forward,(target-eye).normalized));
                }
                if(d<9) score-=(9-d)*9;
            }
            if(taken) continue;
            score+=nearest*(35/far)-20*post.open-friend*.24f;
            foreach(var m in squad)
            {
                var bomb=m.survivor.frag;
                if(bomb.active && !m.survivor.Cooking && (bomb.position-spot).sqrMagnitude<49) score-=95;
            }
            if(who.respawns>0 && Vector3.Distance(who.spawn,spot)<6) score-=12;
            if(who.respawns>0 && Vector3.Distance(who.position,spot)<10) score-=24;
            if(score<=best) continue;
            best=score;chosen=spot;
        }
        return chosen;
    }
}
