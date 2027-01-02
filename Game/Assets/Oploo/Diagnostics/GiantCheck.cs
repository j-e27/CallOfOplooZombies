using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

// Scripted check of Tôntje d'n Reus: the path to his bench, waking him, every attack, both halves
// of the fight, the prize, and that he sits down again.
public partial class VillageWalk
{
    bool VerifyGiant()
    {
        bool graphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        Switch(Mode.Survive);
        watch.Reset(Giant.FirstRound);
        var giant=watch.giant;
        void Place(Vector3 p,float heading=0,float tilt=2)
        {
            body.enabled=false;
            yaw=heading;pitch=tilt;fallSpeed=0;
            transform.SetPositionAndRotation(p,Quaternion.Euler(0,heading,0));
            body.enabled=true;
            Physics.SyncTransforms();
        }
        void Look(Vector3 at)
        {
            var d=at-transform.position-Vector3.up*watch.EyeHeight;
            yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            pitch=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
        }
        void Frame(Vector3 way=default,bool fire=false)
        {
            transform.rotation=Quaternion.Euler(0,yaw,0);
            Walk(transform.InverseTransformDirection(way),true,TickTime);
            watch.Tick(TickTime,TickPosition,Quaternion.Euler(pitch,yaw,0)*Vector3.forward,fire);
            watchView.Draw(watch);
            Physics.SyncTransforms();
        }
        void Shot(string name)
        {
            if(!graphics) return;
            menuPreview=true;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            watchView.Draw(watch);
            LateUpdate();
            Capture(name+".png",1600,900);
        }
        bool Route(params Vector3[] points)
        {
            foreach(var p in points)
            {
                for(int i=0;i<900;i++)
                {
                    var d=p-transform.position;
                    d.y=0;
                    if(d.magnitude<.2f) break;
                    Look(p+Vector3.up*1.6f);
                    Frame(d.normalized);
                }
                if(new Vector2(p.x-transform.position.x,p.z-transform.position.z).magnitude<.4f) continue;
                Debug.Log($"Giant route blocked {transform.position} heading for {p}");
                return false;
            }
            return true;
        }

        watch.TestCalm();
        watch.TestOpenRoads();
        watch.TestPower();
        watch.Grant(20000);
        Physics.SyncTransforms();
        Place(new Vector3(-12,.14f,-72));
        var gap=new Vector3(-10,0,-65);
        bool passage=Route(new Vector3(gap.x,0,-70),gap,new Vector3(gap.x,0,-61));
        Debug.Log($"Mill approach past marquee={passage}");
        Place(new Vector3(-16,.12f,-59));
        Look(new Vector3(-2,1.6f,-62));
        Shot("MarqueeApproach");
        // Walk from the fairground to the shops and back before paying for the meadow.
        var street=new List<Vector3>{new(gap.x,0,-61),gap,new(gap.x,0,-70),new(-12,0,-72),new(-16,0,-74),new(-20,0,-79),
            new(-35,0,-79),
            WatchView.SchoolRoute.Start,WatchView.SchoolRoute.Along(31)};
        float length=0;
        for(int i=5;i<street.Count;i++) length+=Vector3.Distance(street[i-1],street[i]);
        Place(street[0]+Vector3.up*.14f);
        bool Crossing()
        {
            foreach(var p in street)
            {
                for(int i=0;i<600;i++)
                {
                    var d=Vector3.ProjectOnPlane(p-transform.position,Vector3.up);
                    if(d.magnitude<.2f) break;
                    Walk(transform.InverseTransformDirection(d.normalized),true,TickTime);
                }
                if(Vector3.ProjectOnPlane(p-transform.position,Vector3.up).magnitude<.4f) continue;
                Debug.Log($"Grotestraat blocked at {transform.position} heading for {p}");
                return false;
            }
            return true;
        }
        bool outward=Crossing();
        street.Reverse();
        bool back=outward && Crossing();
        Debug.Log($"Grotestraat outbound={outward} return={back} to monument={length:F1}m");
        Place(new(-36,.12f,-67));
        street=new(){new(-36,0,-72),new(-36,0,-79),WatchView.SchoolRoute.Start,WatchView.SchoolRoute.Along(31)};
        bool millPath=Crossing();
        Debug.Log($"Direct mill path={millPath}");
        passage &= back && millPath;
        Place(new Vector3(-28,0,-79)+Vector3.up*.12f);
        Look(WatchView.SchoolRoute.Start);
        Shot("GrotestraatApproach");
        Place(new(-13,.12f,-70));
        Look(new(-23,1,-80));
        Shot("GrotestraatGate");
        // The gate: shut, paid once, open.
        Place(new Vector3(VillageBoundary.WeirX,.15f,-73),180);
        Shot("MeadowGate");
        for(int i=0;i<90;i++) Frame(Vector3.back);
        bool shut=transform.position.z>VillageBoundary.Weir;
        int purse=watch.Points;
        bool gate=LocalAction()==NightWatch.WeirAction && watch.ActivateDefence(NightWatch.WeirAction) &&
            watch.Points==purse-Giant.GateCost && giant.Open;
        watchView.Draw(watch);
        Physics.SyncTransforms();
        bool walked=passage && Route(new Vector3(-12,0,-80),new Vector3(-6,0,-90),new Vector3(-4,0,-103),new Vector3(4,0,-118),new Vector3(12,0,-130),new Vector3(19.2f,0,-134.3f));
        Look(Watermill.BenchEnd+Vector3.up*1.1f);
        Shot("DwarfBench");
        // The horde finds the way too.
        int entries=watch.TestMeadow(transform.position,out int reached);
        Debug.Log($"Giant gate shut={shut} open={gate} walked={walked} at={transform.position} entries={entries} reached={reached}");

        // Waking: not without enough points, not twice.
        walked &= Route(new Vector3(20.2f,0,-135.8f));
        int round=watch.Round;
        purse=watch.Points;
        watch.Grant(Giant.Fee-1-purse);
        bool fee=LocalAction()==NightWatch.WakeAction && !watch.ActivateDefence(NightWatch.WakeAction) && !giant.Awake;
        watch.Grant(purse-Giant.Fee+1);
        fee &= watch.ActivateDefence(NightWatch.WakeAction) && giant.Awake && !watch.ActivateDefence(NightWatch.WakeAction);
        Place(new Vector3(13,.15f,-128));
        int cells=giant.GroundCells;
        float grown=0;
        string[] names={"GiantCracks","GiantGrows","GiantTears","GiantRoars"};
        float[] times={1.0f,2.4f,GiantPose.TearAt+.1f,5.2f};
        for(int i=0,shot=0;i<60*12 && giant.now.act!=Giant.Act.Hunt;i++)
        {
            Look(giant.now.position+Vector3.up*(1+2*Giant.Growth(giant.now)));
            Frame();
            watch.TestHeal();
            grown=Mathf.Max(grown,Giant.Growth(giant.now));
            if(shot<times.Length && giant.now.age>=times[shot]) Shot(names[shot++]);
        }
        bool woke=giant.now.act==Giant.Act.Hunt && grown>.99f && giant.hp==Giant.Health && watch.State==NightWatch.Phase.Wave;
        Debug.Log($"Giant fee={fee} woke={woke} ground={cells} clear={giant.GroundClear(Giant.Home)} hp={giant.hp} phase={watch.State}");

        // Both halves, circling him. Every blow leaves a healthy survivor standing.
        var seen=new HashSet<Giant.Act>();
        var shown=new HashSet<string>();
        int worst=0,hits=0,most=0,stones=giant.bursts;
        float strayed=0,moved=0;
        var was=giant.now.position;
        bool Fight(float seconds)
        {
            for(int i=0;i<seconds*60;i++)
            {
                var d=transform.position-giant.now.position;
                d.y=0;
                var side=Vector3.Cross(Vector3.up,d.normalized)*(i/420%2==0?1:-1);
                // Close, then far, so that he uses everything he has.
                float wanted=i/300%3 switch{0=>4,1=>11,_=>17};
                var way=(side*.6f+d.normalized*Mathf.Clamp((wanted-d.magnitude)*.4f,-1,1)).normalized;
                if(i%240>150) way=default;
                Look(giant.now.position+Vector3.up*3);
                int before=watch.Health;
                Frame(way);
                if(watch.Health<before){worst=Mathf.Max(worst,before-watch.Health);hits++;}
                watch.TestHeal();
                var now=giant.now;
                seen.Add(now.act);
                most=Mathf.Max(most,watch.Enemies.Count);
                moved+=(now.position-was).magnitude;
                if(!giant.GroundClear(now.position)) strayed+=TickTime;
                was=now.position;
                string name="Giant"+now.act+(now.broken?"Broken":"");
                float at=now.act switch{Giant.Act.Slam=>now.broken?GiantPose.PoundAt+.25f:GiantPose.SlamAt+.25f,Giant.Act.Stone=>1.0f,Giant.Act.Charge=>GiantPose.BullAt+.3f,
                    Giant.Act.Dazed=>1,Giant.Act.Stamp=>GiantPose.StampAt+.1f,Giant.Act.Snap=>GiantPose.SnapAt+.08f,Giant.Act.Hunt=>1.2f,_=>99};
                if(now.age>=at && shown.Add(name)) Shot(name);
                if(watch.Finished) return false;
            }
            return true;
        }
        bool lived=Fight(75);
        giant.Wound(giant.hp-giant.max/2);
        lived &= Fight(75);
        bool used=seen.Contains(Giant.Act.Slam) && seen.Contains(Giant.Act.Stone) && seen.Contains(Giant.Act.Charge) &&
            seen.Contains(Giant.Act.Stamp) && seen.Contains(Giant.Act.Snap) && giant.now.broken && giant.bursts>stones;
        Debug.Log($"Giant fight lived={lived} used={string.Join(",",seen)} hits={hits} worst={worst} horde={most} moved={moved:F0} strayed={strayed:F2}s stones={giant.bursts-stones}");

        // Bullets, bolts and the wind gun, from ten metres in the open.
        bool wounds=watch.VerifyGiantWounds(out string report);
        Debug.Log("Giant wounds "+report);

        // The end and the prize.
        int packs=watch.FreePacks;
        purse=watch.Points;
        giant.Wound(giant.hp);
        bool froze=giant.now.act==Giant.Act.Freeze && !giant.Fighting;
        for(int i=0;i<60*7 && giant.Awake;i++)
        {
            Look(giant.now.position+Vector3.up*2);
            Frame();
            watch.TestHeal();
            if(i==(int)(60*1.4f)) Shot("GiantFreezes");
            if(i==(int)(60*3.6f)) Shot("GiantShrinks");
        }
        bool prize=!giant.Awake && watch.FreePacks==packs+1 && watch.Points>=purse+Giant.Prize && giant.nextRound==round+Giant.RestRounds;
        Place(new Vector3(19.2f,.15f,-134.3f));
        Look(Watermill.BenchEnd+Vector3.up*1.1f);
        Frame();
        bool rests=GameObject.Find("Watermolen Tôntje d'n Dwerg")==null && watch.GiantRefusal()!=null;
        Shot("DwarfAgain");
        Debug.Log($"Giant end froze={froze} prize={prize} packs={watch.FreePacks} rests={rests} round={watch.Round}");
        bool sync=VerifyGiantSync() & watch.VerifyGiantPacket() & VerifyGiantScale();
        bool ok=shut && gate && walked && entries==11 && reached==11 && fee && cells>500 && woke && lived && used && hits>0 && worst<=Giant.BenchHurt &&
            strayed<.5f && wounds && froze && prize && rests && sync && VerifyGiantImpact();
        Debug.Log($"Giant passed={ok}");
        menuPreview=graphics;
        watch.Reset();
        Switch(Mode.Survive);
        return ok;
    }

    static bool VerifyGiantImpact()
    {
        var impact=new WatchView.GiantImpact();
        impact.Hit(WatchView.GiantImpact.Strength(1,30));
        bool quiet=impact.Pitch==0;
        impact.Hit(WatchView.GiantImpact.Strength(1,15));
        float halfway=impact.Pitch;
        impact.Hit(WatchView.GiantImpact.Strength(1,2));
        float slam=impact.Pitch;
        impact.Advance(.075f);
        float rebound=impact.Pitch;
        impact.Hit(.2f);
        bool uninterrupted=impact.Pitch==rebound;
        impact.Advance(.35f);
        bool ok=quiet && halfway<0 && Mathf.Approximately(halfway*2,slam) && rebound>0 && uninterrupted && impact.Pitch==0;
        Debug.Log($"Giant impact pitch={slam} rebound={rebound} passed={ok}");
        return ok;
    }

    // Every round he is woken later makes him tougher, stronger and quicker, up to his worst.
    static bool VerifyGiantScale()
    {
        bool ok=true;
        int health=0,blow=0;
        float tempo=0;
        string report="";
        foreach(int round in new[]{Giant.FirstRound,20,Giant.WorstRound,Giant.WorstRound+30})
        {
            var giant=new Giant();
            giant.Wake(round,1);
            int hurt=giant.Force(Giant.BenchHurt);
            float pace=giant.Tempo(Giant.Act.Slam);
            report+=$" {round}:{giant.max}/{hurt}/{pace:F2}";
            ok &= round>Giant.WorstRound?giant.max==health && hurt==blow && pace==tempo:giant.max>health && hurt>blow && pace>tempo;
            // Up to round 20 two blows from full health with Juggernog leave a survivor standing.
            ok &= round>20 || hurt*2<NightWatch.FieldKitHealth;
            health=giant.max;blow=hurt;tempo=pace;
            var squad=new Giant();
            squad.Wake(round,3);
            ok &= squad.max==health*2;
        }
        Debug.Log($"Giant scale round:health/bench/tempo{report} passed={ok}");
        return ok;
    }

    // A guest hears from the host 20 times a second and still sees him walk smoothly.
    static bool VerifyGiantSync()
    {
        const float dt=1f/60;
        var host=new Giant();
        var guest=new Giant();
        double time=0;
        float apart=0,jump=0;
        var last=Vector3.zero;
        for(int i=0;i<600;i++)
        {
            time+=dt;
            host.Pretend(Giant.Act.Hunt,i*dt,new Vector3(i*dt*3,0,0),90,false);
            host.now.travel=i*dt*3;
            host.Record(time);
            if(i%3==0 && i%31!=0) guest.Receive(host.now);
            if(i<20) continue;
            double view=time-.12;
            guest.Show(view,dt);
            apart=Mathf.Max(apart,(guest.now.position-host.At(view).position).magnitude);
            if(i>20) jump=Mathf.Max(jump,(guest.now.position-last).magnitude);
            last=guest.now.position;
        }
        bool ok=apart<.12f && jump<.12f;
        Debug.Log($"Giant sync apart={apart:F3} jump={jump:F3} passed={ok}");
        return ok;
    }
}

public sealed partial class NightWatch
{
    internal void TestPower()=>Powered=true;
    // One packet out and in again, in the busiest moment and asleep.
    internal bool VerifyGiantPacket()
    {
        var keep=giant.now;
        float wave=giant.waveAge,stone=giant.stoneAge;
        bool ok=true;
        foreach(var act in new[]{Giant.Act.Slam,Giant.Act.Bronze})
        {
            var guest=new NightWatch(paths);
            giant.Pretend(act,.8f,new Vector3(12.34f,0,-131.2f),-73,true);
            giant.waveAge=.3f;giant.waveAt=new Vector3(10,0,-130);
            giant.stoneAge=.2f;giant.stoneFrom=new Vector3(9,3,-128);giant.stoneTo=new Vector3(2,0,-120);giant.stoneSpan=1.1f;
            using var w=new FastBufferWriter(256,Unity.Collections.Allocator.Temp);
            WriteGiant(w,this);
            using var r=new FastBufferReader(w,Unity.Collections.Allocator.Temp);
            guest.ReadGiant(r,1);
            guest.giant.Show(1,0);
            var now=guest.giant.now;
            bool same=now.act==act && guest.giant.Open==giant.Open && guest.giant.nextRound==giant.nextRound && guest.FreePacks==FreePacks;
            if(act!=Giant.Act.Bronze)
                same &= now.broken && guest.giant.hp==giant.hp && guest.giant.max==giant.max && Mathf.Abs(now.age-.8f)<.01f && Mathf.Abs(now.yaw+73)<.02f &&
                    (now.position-giant.now.position).magnitude<.02f && (guest.giant.StoneNow-giant.StoneNow).magnitude<.05f && (guest.giant.waveAt-giant.waveAt).magnitude<.02f;
            Debug.Log($"Giant packet act={act} bytes={w.Length} same={same}");
            ok &= same;
        }
        giant.now=keep;giant.waveAge=wave;giant.stoneAge=stone;
        return ok;
    }
    // How many places the horde can come from here, and from how many it can walk to the player.
    internal int TestMeadow(Vector3 player,out int reached)
    {
        reached=0;
        foreach(var from in MeadowEntries)
        {
            var p=from;
            for(int i=0;i<1400 && (p-player).sqrMagnitude>4;i++)
            {
                paths.Track(player);
                var d=paths.Aim(p,player)-p;
                d.y=0;
                p+=Vector3.ClampMagnitude(d,.12f);
            }
            if((p-player).sqrMagnitude<=4) reached++;
            else Debug.Log($"Meadow entry {from} stops at {p}");
        }
        return MeadowEntries.Length;
    }
    internal bool VerifyGiantWounds(out string report)
    {
        var keep=giant.now;
        int hp=giant.hp,max=giant.max;
        giant.hp=giant.max=1000000;
        var stand=new Vector3(4,0,-125);
        giant.Pretend(Giant.Act.Hunt,1,stand,0,true);
        var eye=stand+new Vector3(0,EyeHeight,9);
        active.Clear();
        int Cost(System.Action act){int before=giant.hp;act();return before-giant.hp;}
        giant.Shape(giant.now);
        var face=Giant.Place(giant.now,giant.pose.Face);
        var leg=Giant.Place(giant.now,giant.pose.at[(int)GiantPose.Joint.ShinR]);
        FaceGiant();
        float reach=50;
        bool head=OnGiant(eye,(face-eye).normalized,ref reach,out var zone) && zone==ZoneHit.Head;
        reach=50;
        bool shin=OnGiant(eye,(leg-eye).normalized,ref reach,out zone) && zone!=ZoneHit.Head;
        reach=50;
        bool miss=!OnGiant(eye,(face+Vector3.up*2-eye).normalized,ref reach,out _);
        int plain=Cost(()=>WoundGiant(100,false,leg)),weak=Cost(()=>WoundGiant(100,true,face));
        float instant=Instant;
        Instant=5;
        int doubled=Cost(()=>WoundGiant(100,false,leg));
        Instant=instant;
        int blast=Cost(()=>BlastGiant(leg+Vector3.forward,3,500));
        int gust=Cost(()=>BlowGiant(eye,(face-Vector3.up*2-eye).normalized,14,false));
        int knife=Cost(()=>KnifeGiant(stand+new Vector3(0,EyeHeight,1.6f),Vector3.back,2.1f));
        giant.hp=hp;giant.max=max;giant.now=keep;
        report=$"head={head} shin={shin} miss={miss} plain={plain} weak={weak} instant={doubled} blast={blast} gust={gust} knife={knife}";
        return head && shin && miss && plain==100 && weak==200 && doubled==200 && blast>0 && blast<=500 && gust==GustGiant && knife==MeleeDamage;
    }
}
