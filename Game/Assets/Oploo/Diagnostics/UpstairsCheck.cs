using System.Collections.Generic;
using UnityEngine;

// The ruined second floor of the starting house: walkers, hell mussen and bots have to get up there,
// and come down again by the stair or through the broken corner.
public sealed partial class NightWatch
{
    internal static bool VerifyUpstairs()
    {
        const float dt=1f/60;
        var room=new Vector3(14,Upstairs.Level,-20);
        var garden=new Vector3(24,.08f,-25);
        var below=new Vector3(11.5f,.08f,-21);
        bool clear=HousePaths.WalkerClear(Upstairs.Foot) && HousePaths.WalkerClear(Upstairs.Top) &&
            HousePaths.WalkerClear(Upstairs.Edge) && HousePaths.WalkerClear(Upstairs.Drop) &&
            Footing(room,out float perch).y==Upstairs.Level && perch==0;

        var w=new NightWatch(new HousePaths());
        void Quiet()
        {
            w.spawnTime=999;w.pending=1;
            w.Health=w.MaxHealth;w.Hurt=0;
        }
        w.Reset();
        w.active.Clear();
        for(int i=0;i<12;i++)
            w.active.Add(new Walker{slot=i,position=new Vector3(11.2f+i%4*.8f,.08f,-22.2f+i/4*.8f),heading=Vector3.forward,hp=100000,age=2});
        // How long the first one takes to strike, and how many arrive on the same floor.
        (float first,int there) Chase(Vector3 at,float seconds)
        {
            float first=-1;
            for(int i=0;i<60*seconds;i++)
            {
                Quiet();
                w.Tick(dt,at,Vector3.forward,false);
                if(first<0 && w.Health<w.MaxHealth) first=i*dt;
            }
            int there=0;
            foreach(var e in w.active) if(Mathf.Abs(e.position.y-at.y)<.3f && (e.position-at).magnitude<6) there++;
            return (first,there);
        }
        var up=Chase(room,30);
        var fell=Chase(garden,22);
        var again=Chase(room,45);
        var down=Chase(below,30);
        bool horde=up.first>0 && up.there==12 && fell.first>0 && fell.there==12 && again.there==12 && down.first>0 && down.there==12;

        // Under the ceiling a bird comes in low, under the hole in the roof it can dive.
        float Attack(Vector3 at)
        {
            w.Reset();
            w.active.Clear();
            w.active.Add(new Walker{position=at+new Vector3(9,16,-8),sparrow=true,runner=true,hp=100000,age=1,slot=1,heading=Vector3.back,wingTime=.5f});
            for(int i=0;i<60*75;i++)
            {
                Quiet();
                w.Tick(dt,at,Vector3.forward,false);
                if(w.Health<w.MaxHealth) return i*dt;
            }
            return -1;
        }
        float inside=Attack(room),hole=Attack(new Vector3(18.3f,Upstairs.Level,-26.3f));
        bool birds=Roofed(room) && inside>0 && hole>0;

        var people=BotSquad(1,2,BotSkill.Normal);
        w=new NightWatch(new HousePaths());
        w.Reset(1,true);
        foreach(var p in people)
        {
            p.survivor=p.slot==0?w:w.Partner();
            p.position=p.spawn=new Vector3(12+p.slot*.8f,.08f,-20);
        }
        foreach(var p in people) p.survivor.Team(people);
        // Bots come along with a player.
        float Follow(Vector3 at,float seconds)
        {
            people[0].position=at;
            var best=new[]{99f,99f};
            for(int i=0;i<60*seconds;i++)
            {
                Quiet();
                w.active.Clear();
                w.ThinkBots(dt);
                for(int k=1;k<3;k++) w.GuestStep(people[k],dt);
                w.Tick(dt,at,Vector3.forward,false);
                for(int k=0;k<2;k++) if(Mathf.Abs(people[k+1].position.y-at.y)<.3f) best[k]=Mathf.Min(best[k],(people[k+1].position-at).magnitude);
            }
            return Mathf.Max(best[0],best[1]);
        }
        var corner=new Vector3(10.2f,Upstairs.Level,-26.5f);
        float climbed=Follow(corner,25),jumped=Follow(new Vector3(33,.08f,-24),25);
        bool bots=climbed<9 && jumped<9;
        float emptied=Emptied(out int left);
        bool ok=clear && horde && birds && bots && left==0;
        Debug.Log($"Upstairs clear={clear} up={up.first:F1}s/{up.there} corner={fell.first:F1}s/{fell.there} again={again.there} down={down.first:F1}s/{down.there} "+
            $"mussen inside={inside:F1}s hole={hole:F1}s bots up={climbed:F1}m out={jumped:F1}m crowd down={emptied:F1}s left={left} passed={ok}");
        return ok;
    }

    // A full crowd goes up and down the stair again and again, and turns round at any moment.
    // The longest time until nobody was left upstairs, and how many never came down.
    static float Emptied(out int left)
    {
        const float dt=1f/60;
        float longest=0;
        left=0;
        for(int run=0;run<8;run++)
        {
            var dice=new System.Random(run+1);
            float Roll(float from,float to)=>from+(to-from)*(float)dice.NextDouble();
            var w=new NightWatch(new HousePaths());
            w.Reset(3+run);
            w.StreetOpen=true;
            w.active.Clear();
            for(int i=0;i<ActiveCap;i++)
                w.active.Add(new Walker{slot=i,position=new Vector3(10.6f+i%6*.8f,.08f,-22.6f+i/6*.8f),heading=Vector3.forward,
                    hp=1000000,age=2,runner=dice.Next(2)==0,level=w.Level});
            for(int turn=0;turn<6;turn++)
            {
                bool up=turn%2==0;
                var at=up?new Vector3(Roll(13,18),Upstairs.Level,Roll(-26,-17)):
                    dice.Next(3)==0?new Vector3(Roll(9.8f,12),.08f,Roll(-26,-18)):new Vector3(Roll(-3,4),.08f,Roll(-25,-14));
                float seconds=up?Roll(4,35):40;
                int above=0;
                for(int i=0;i<60*seconds;i++)
                {
                    w.spawnTime=999;w.pending=1;
                    w.Health=w.MaxHealth;w.Hurt=0;
                    w.Tick(dt,at,Vector3.forward,false);
                    if(up) continue;
                    above=0;
                    foreach(var e in w.active) if(e.position.y>.3f) above++;
                    longest=Mathf.Max(longest,above==0?0:i*dt);
                    if(above==0) break;
                }
                if(!up) left+=above;
            }
        }
        return longest;
    }
}

public partial class VillageWalk
{
    // Up the stair and out through the corner, with the steps of a real player.
    bool VerifyHouseClimb()
    {
        void Until(Vector3 way,System.Func<Vector3,bool> done)
        {
            for(int i=0;i<600 && !done(transform.position);i++) Walk(way,false,1f/60);
        }
        body.enabled=false;
        fallSpeed=0;
        transform.SetPositionAndRotation(new Vector3(10.4f,.12f,Upstairs.StairZ),Quaternion.identity);
        body.enabled=true;
        Until(Vector3.right,p=>p.x>16.4f);
        var top=transform.position;
        Until(Vector3.back,p=>p.z< -25.7f);
        Until(Vector3.right,p=>p.x>20.4f);
        for(int i=0;i<60;i++) Walk(Vector3.zero,false,1f/60);
        var land=transform.position;
        bool ok=top.x>16.3f && top.y>3.1f && top.y<3.4f && land.x>20.3f && land.y<.25f && body.isGrounded;
        Debug.Log($"House climb top={top} landed={land} passed={ok}");
        return ok;
    }
}
