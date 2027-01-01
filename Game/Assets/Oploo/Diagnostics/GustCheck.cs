using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// The Klap v/d molenwiek over a real connection: the guest fires one gust, and both screens show the bodies fly.
// Meanwhile the host's weapon box rolls, and the guest sees it land on the same weapon.
public partial class VillageWalk
{
    const int GustCrowd=6,BoxPrize=17;

    // Follows every body from where it fell to where it lies.
    sealed class FlightLog
    {
        readonly Dictionary<NightWatch.Walker,Vector3> from=new();
        readonly Dictionary<NightWatch.Walker,float> far=new(),top=new();
        internal int Bodies=>from.Count;
        internal void Observe(NightWatch watch)
        {
            foreach(var e in watch.Fallen)
            {
                if(!from.ContainsKey(e)){from[e]=e.position;far[e]=top[e]=0;}
                var d=e.position-from[e];
                top[e]=Mathf.Max(top[e],d.y);
                d.y=0;
                far[e]=Mathf.Max(far[e],d.magnitude);
            }
        }
        internal int Flown
        {
            get{int n=0;foreach(var e in from.Keys) if(far[e]>1.5f && top[e]>.3f) n++;return n;}
        }
        public override string ToString()
        {
            float a=0,b=0;
            foreach(var e in from.Keys){a+=far[e];b=Mathf.Max(b,top[e]);}
            return $"bodies={Bodies} flown={Flown} average={a/Mathf.Max(1,Bodies):F1} m top={b:F1} m";
        }
    }

    IEnumerator GustTest(bool capture)
    {
        yield return null;
        bool ok=false;
        if(party.host) yield return GustHost(capture,r=>ok=r);
        else yield return GustGuest(capture,r=>ok=r);
        Debug.Log($"Gust test seat={(party.host?0:1)} passed={ok}");
        if(party.live) party.Leave();
        while(party.busy) yield return null;
        yield return null;
        Application.Quit(ok?0:1);
    }

    IEnumerator GustHost(bool capture,System.Action<bool> done)
    {
        var guest=party.people.Find(m=>m.slot==1);
        watch.TestOpenRoads();
        watch.TestCalm();
        var post=Shuttle.Posts[1]+watch.bus.Now.Turn(new Vector3(.75f,0,-1.1f));
        post.y=.08f;
        // Look for the most open place and direction around the bus stop, so that new scenery does not
        // stand in the way of the six.
        var spot=post;
        float best=0,course=0;
        for(int place=0;place<49;place++)
        {
            var from=post+new Vector3(place%7-3,0,place/7-3)*2;
            for(int i=0;i<24;i++)
            {
                var way=Quaternion.Euler(0,i*15,0)*Vector3.forward;
                var across=Vector3.Cross(Vector3.up,way);
                if(!HousePaths.WalkerClear(from) || !HousePaths.WalkerClear(from-way*2.2f-across*1.6f)) continue;
                float free=14;
                foreach(float side in new[]{-1.4f,0,1.4f})
                {
                    var eye=from+Vector3.up*.9f+across*side;
                    if(Physics.CheckSphere(eye,.3f,1,QueryTriggerInteraction.Ignore)) free=0;
                    else if(Physics.SphereCast(eye,.3f,way,out var hit,14,1,QueryTriggerInteraction.Ignore))
                        free=Mathf.Min(free,hit.distance);
                }
                if(free>best){best=free;course=i*15;spot=from;}
            }
        }
        var ahead=Quaternion.Euler(0,course,0)*Vector3.forward;
        var right=Vector3.Cross(Vector3.up,ahead);
        body.enabled=false;
        transform.position=spot-ahead*2.2f-right*1.6f+Vector3.up*.1f;
        body.enabled=true;
        yaw=course;
        transform.rotation=Quaternion.Euler(0,yaw,0);
        guest.position=spot+Vector3.up*.07f;
        guest.respawns++;
        var gun=System.Array.Find(NightWatch.Catalogue,g=>g.Class==NightWatch.WeaponClass.Wind);
        guest.survivor.SimulateLoadout(gun,false,false,false);
        watch.TestRoll(NightWatch.Catalogue[BoxPrize]);
        var crowd=new List<NightWatch.Walker>();
        var log=new FlightLog();
        int cleared=guest.survivor.Cleared,own=watch.Cleared,points=0;
        float began=Time.realtimeSinceStartup,shotAt=0;
        bool photo=false;
        while(party.playing && Time.realtimeSinceStartup-began<25)
        {
            float now=Time.realtimeSinceStartup;
            SquadFrame(false,false,false,0);
            watch.TestGuard();
            if(crowd.Count==0 && now-began>2)
            {
                for(int i=0;i<GustCrowd;i++)
                    crowd.Add(watch.TestWalker(spot+ahead*(3.2f+i/3*1.4f)+right*((i%3-1)*.9f)));
                points=guest.survivor.Points;
            }
            // Dazed, so that they wait for the gust.
            foreach(var e in crowd) if(e.hp>0){e.stagger=99;e.heading=-ahead;}
            log.Observe(watch);
            if(shotAt==0 && guest.survivor.Shots>0) shotAt=now;
            if(capture && !photo && shotAt>0 && now-shotAt>.25f)
            {
                photo=true;
                menuPreview=true;
                LateUpdate();
                watchView.HideHands();
                view.transform.position=spot-ahead*2.4f-right*2.2f+Vector3.up*1.9f;
                view.transform.LookAt(spot+ahead*4+Vector3.up);
                Capture("GustPartner.png",1280,720);
                menuPreview=false;
            }
            // The guest leaves once it has seen enough.
            if(shotAt>0 && now-shotAt>2.2f && !party.people.Contains(guest)) break;
            yield return null;
        }
        int kills=guest.survivor.Cleared-cleared,paid=guest.survivor.Points-points;
        Debug.Log($"Gust host open={best:F1} m kills={kills}/{GustCrowd} points={paid} ammo={guest.survivor.Ammo} {log}");
        done(kills==GustCrowd && paid==300 && watch.Cleared==own && log.Bodies==GustCrowd && log.Flown==GustCrowd);
    }

    IEnumerator GustGuest(bool capture,System.Action<bool> done)
    {
        var log=new FlightLog();
        float limit=Time.realtimeSinceStartup+22,seenAt=0,shotAt=0;
        bool held=false,photo=false,landed=false;
        var rolled=new HashSet<int>();
        while(party.playing && Time.realtimeSinceStartup<limit)
        {
            // Both the numbers from the host and what stands in the box on this screen.
            int shown=watchView.BoxWeapon(watch);
            if(shown>0 && watch.OfferTime>NightWatch.BoxWait) rolled.Add(shown);
            if(watch.OfferTime>0 && watch.OfferTime<NightWatch.BoxWait-.2f) landed=shown==BoxPrize;
            float now=Time.realtimeSinceStartup;
            int keys=0;
            if(shotAt==0 && watch.Enemies.Count==GustCrowd)
            {
                if(seenAt==0) seenAt=now;
                var middle=Vector3.zero;
                foreach(var e in watch.Enemies) middle+=e.position/GustCrowd;
                var aim=middle+Vector3.up*1.1f-(transform.position+Vector3.up*1.52f);
                yaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
                pitch=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
                held=NightWatch.Catalogue[watch.GunSlot].Class==NightWatch.WeaponClass.Wind;
                if(now-seenAt>1.2f){shotAt=now;keys=1;}
            }
            transform.rotation=Quaternion.Euler(0,yaw,0);
            Walk(Vector3.zero,false,Time.deltaTime);
            SquadFrame(false,false,false,keys);
            if(shotAt>0) log.Observe(watch);
            if(capture && !photo && log.Bodies>0 && now-shotAt>.3f)
            {
                photo=true;
                menuPreview=true;
                LateUpdate();
                Capture("GustGuest.png",1280,720);
                menuPreview=false;
            }
            if(shotAt>0 && now-shotAt>3 && (landed || now-shotAt>8)) break;
            yield return null;
        }
        bool box=rolled.Count>8 && landed;
        Debug.Log($"Box roll on the guest weapons={rolled.Count} landed={landed} passed={box}");
        Debug.Log($"Gust guest gun={held} enemies={watch.Enemies.Count} kills={watch.Cleared} {log}");
        done(box && held && watch.Enemies.Count==0 && watch.Cleared==GustCrowd && log.Bodies==GustCrowd && log.Flown==GustCrowd);
    }
}
