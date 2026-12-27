using System.Collections.Generic;
using UnityEngine;

// The ruined second floor of the starting house: walkers, hell mussen and bots have to get up there,
// and come down again by the stair or through the broken corner.
public sealed partial class NightWatch
{
    internal static bool VerifyUpstairs(WatchView view,NightWatch current)
    {
        const float dt=1f/60;
        var room=new Vector3(14,Upstairs.Level,-20);
        var garden=new Vector3(24,.08f,-25);
        var street=new Vector3(4,.08f,-29);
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
        var foot=new Vector3(10.03f,.08f,Upstairs.StairZ);
        w.Points=StairCost;
        bool purchased=w.Use(Site.Stairs,foot,Vector3.right) && w.StairsOpen && w.Points==0;
        view.DrawStairLock(w);
        Physics.SyncTransforms();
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
        // Nobody goes through the boards while the street is closed.
        bool closed=true;
        for(int i=0;i<60*25;i++)
        {
            Quiet();
            w.Tick(dt,garden,Vector3.forward,false);
            foreach(var e in w.active) closed&=e.plunge<=0;
        }
        foreach(var e in w.active) closed&=e.position.y<.3f;
        Chase(room,45);
        w.StreetOpen=true;
        int jumps=0;
        w.active.ForEach(e=>e.plunge=0);
        for(int i=0;i<60*8;i++)
        {
            Quiet();
            w.Tick(dt,street,Vector3.forward,false);
            foreach(var e in w.active) if(e.plunge>0) jumps++;
        }
        var fell=Chase(street,14);
        var again=Chase(room,45);
        var down=Chase(below,30);
        bool horde=closed && jumps>0 && up.first>0 && up.there==12 && fell.first>=0 && fell.there==12 && again.there==12 && down.first>0 && down.there==12;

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
        float inside=Attack(room),hole=Attack(new Vector3(10.2f,Upstairs.Level,-26.3f));
        bool birds=Roofed(room) && inside>0 && hole>0;

        var people=BotSquad(1,2,BotSkill.Normal);
        w=new NightWatch(new HousePaths());
        w.Reset(1,true);
        w.StairsOpen=w.StreetOpen=true;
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
        float climbed=Follow(corner,25),jumped=Follow(new Vector3(1,.08f,-27),25);
        // What is for sale up here can be reached and bought.
        var shopper=new NightWatch(new HousePaths());
        shopper.Reset();
        shopper.Points=StairCost+Prices[0]+Wall(Site.UpperWall).Price;
        bool shops=purchased && shopper.Use(Site.Stairs,foot,Vector3.right);
        foreach(var (site,at) in new[]{(Site.Oranje,MachineApproach(Site.Oranje)),(Site.UpperWall,new Vector3(10.7f,Upstairs.Level,-24.4f))})
        {
            shopper.paths.Track(at);
            shops&=shopper.paths.Connected(new Vector3(14,.08f,-18.5f)) && HousePaths.WalkerClear(at) &&
                shopper.Use(site,at,(Sites[(int)site]-at-Vector3.up*1.52f).normalized);
        }
        shops&=shopper.Points==0 && shopper.Has(0);
        bool bots=climbed<9 && jumped<9;
        float emptied=Emptied(out int left);
        view.DrawStairLock(current);
        Physics.SyncTransforms();
        bool ok=clear && horde && birds && bots && shops && left==0;
        Debug.Log($"Upstairs clear={clear} up={up.first:F1}s/{up.there} corner={fell.first:F1}s/{fell.there} again={again.there} down={down.first:F1}s/{down.there} closed={closed} jumps={jumps} shops={shops} "+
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
        bool smooth=true;
        foreach(int rate in new[]{30,60,144})
        {
            float rise=0,drop=0;
            for(int i=0;i<rate*3 && transform.position.x>10.9f;i++)
            {
                float y=transform.position.y;
                Walk(Vector3.left,false,1f/rate);
                rise=Mathf.Max(rise,transform.position.y-y);
                drop=Mathf.Max(drop,y-transform.position.y);
            }
            smooth &= transform.position.x<=10.9f && transform.position.y<.2f && rise<.025f && drop<3.6f/rate+.035f;
            Debug.Log($"House descent {rate}Hz rise={rise:F3} drop={drop:F3} at={transform.position} smooth={smooth}");
            Until(Vector3.right,p=>p.x>16.4f);
        }
        // Along the railing to the corner. The boards hold until the street is open.
        Until(Vector3.back,p=>p.z< -18);
        Until(Vector3.left,p=>p.x<13.4f);
        Until(Vector3.back,p=>p.z< -25.7f);
        watchView.TryRuinBoards(true);
        Until(Vector3.left,p=>p.x<8);
        var held=transform.position;
        watchView.TryRuinBoards(false);
        Until(Vector3.left,p=>p.x<7.9f);
        for(int i=0;i<60;i++) Walk(Vector3.zero,false,1f/60);
        var land=transform.position;
        bool ok=smooth && top.x>16.3f && top.y>3.1f && top.y<3.4f && held.x>9.4f && held.y>3.1f && land.x<8 && land.y<.35f && body.isGrounded;
        Debug.Log($"House climb top={top} held={held} landed={land} passed={ok}");
        return ok;
    }
}
