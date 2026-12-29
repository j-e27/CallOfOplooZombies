using UnityEngine;
using System.Collections;

public sealed partial class NightWatch
{
    internal void TestUnshield()=>shield=0;
    internal void TestSmoke(Vector3 point)=>Clouds.Add(new Cloud{id=200,point=point,age=3});
    internal void TestDaze(float seconds)=>Dazed=seconds;
    internal System.Collections.Generic.IEnumerable<Vector3> TestPlaces{get{foreach(var p in spawns) yield return p.at;}}
    internal bool TestInside(Vector3 p)=>VillageBoundary.Inside(Area.Outline,p.x,p.z);
    // Leaves one kill to go for this player, so a test does not have to play a whole match.
    internal void TestMatchPoint(OplooParty.Member p)
    {
        TeamScore[p.team]=Limit-1;
        p.survivor.Cleared=Limit-1;
        p.tier=Ladder.Length-1;
        if(Mode==Contest.GunGame) p.survivor.Arm();
    }
}

// All three modes over a real connection, one after the other in the same room. Seat 1 shoots the host
// twice in each: once for a normal kill and respawn, once to win.
public partial class VillageWalk
{
    IEnumerator VersusTest(int size,bool capture)
    {
        bool ok=true;
        float until=Time.realtimeSinceStartup+240;
        for(int mode=1;mode<=3 && ok;mode++)
        {
            bool passed=false;
            if(party.host) yield return VersusHost((NightWatch.Contest)mode,size,capture,r=>passed=r);
            else yield return VersusGuest((NightWatch.Contest)mode,capture,r=>passed=r);
            Debug.Log($"Versus test mode={(NightWatch.Contest)mode} slot={party.Local?.slot} passed={passed}");
            ok&=passed && Time.realtimeSinceStartup<until;
        }
        Debug.Log($"Versus test finished passed={ok}");
        // The guests leave first, so nobody sees a lost connection as a failure.
        if(party.host && ok) yield return new WaitForSecondsRealtime(3);
        if(party.live) party.Leave();
        while(party.busy) yield return null;
        yield return null;
        Application.Quit(ok?0:1);
    }
    void VersusShot(string name)
    {
        menuPreview=true;
        LateUpdate();
        Capture("Versus"+name+".png",1280,720);
        menuPreview=false;
    }
    bool Seen(OplooParty.Member p)=>spotted[p.slot].at>0;
    // The most open direction from a place in the street.
    static Vector3 OpenWay(Vector3 spot,out float free)
    {
        free=0;
        var chosen=Vector3.forward;
        for(int i=0;i<24;i++)
        {
            var way=Quaternion.Euler(0,i*15,0)*Vector3.forward;
            float reach=Physics.SphereCast(spot+Vector3.up*.9f,.4f,way,out var hit,14,1,QueryTriggerInteraction.Ignore)?hit.distance:14;
            if(reach>free){free=reach;chosen=way;}
        }
        return chosen;
    }

    IEnumerator VersusHost(NightWatch.Contest contest,int size,bool capture,System.Action<bool> done)
    {
        float limit=Time.realtimeSinceStartup+70;
        kit=1; // A distinct weapon for the guest to recover.
        party.mode=contest;
        party.pvpHealth=contest==NightWatch.Contest.Teams?150:contest==NightWatch.Contest.Everyone?200:100;
        // Another area for each mode. The host's choice has to hold on every screen.
        party.area=contest switch {
            NightWatch.Contest.Teams=>NightWatch.Battleground.Mill,NightWatch.Contest.Everyone=>NightWatch.Battleground.Graves,_=>NightWatch.Battleground.Church};
        party.Roster();
        bool lobby=false,settings=false;
        while(!party.playing && party.live && Time.realtimeSinceStartup<limit)
        {
            party.Pump();
            if(party.people.Count==size && party.CanStart)
            {
                page=Page.Party;
                Activate(Item.Settings);
                settings=party.live && page==Page.Settings;
                Activate(Item.Back);
                settings &= page==Page.Party && party.CanStart;
                if(capture){VersusShot("Lobby"+contest);
                    if(contest==NightWatch.Contest.Teams)
                    {
                        Activate(Item.Classes);VersusShot("Classes");
                        Activate(Item.ClassGun,1);VersusShot("Guns");
                        Activate(Item.Back);
                        Activate(Item.ClassGun,2);VersusShot("Pistols");
                        Activate(Item.Back);
                        // The attachments have to show on both guns.
                        var bare=classes[kit].Copy();
                        classes[kit].MainMod=NightWatch.Mod.Scope;classes[kit].SideMod=NightWatch.Mod.Barrel;
                        VersusShot("Fitted");
                        classes[kit]=bare;Activate(Item.Back);
                    }
                    page=Page.Home;}
                lobby=settings;
                party.Launch();
            }
            yield return null;
        }
        if(!party.playing){done(false);yield break;}
        var guest=party.people.Find(m=>m.slot==1);
        var spot=Vector3.zero;
        var way=Vector3.forward;
        float free=0;
        // The place to come back with the longest clear view.
        foreach(var at in watch.TestPlaces)
        {
            var view=OpenWay(at,out float room);
            if(room<=free) continue;
            free=room;spot=at;way=view;
        }
        bool inside=watch.Field==party.area;
        // Side by side on one line of fire, the shooter at the far end.
        void Place(OplooParty.Member p,Vector3 at)
        {
            p.position=at;p.respawns++;
            p.survivor.TestUnshield();
        }
        void FaceOff()
        {
            Place(party.Local,spot);
            PlaceAfterRespawn(party.Local);
            Place(guest,spot+way*Mathf.Min(8,free-1));
            yaw=Quaternion.LookRotation(way).eulerAngles.y;
        }
        float started=Time.realtimeSinceStartup,placed=0,died=0,ended=0;
        int stage=0,deaths=0;
        bool replayed=false,final=false;
        bool fallen=false,frozen=true,point=false,respawned=false,board=false,seen=false,firstPerson=false;
        var begin=transform.position;
        while(party.playing && Time.realtimeSinceStartup<limit)
        {
            float now=Time.realtimeSinceStartup;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            if(!watch.Finished)
            {
                Stance(watch.Down,Time.deltaTime);
                Walk(Vector3.zero,false,Time.deltaTime);
                // Fire held from the start: the countdown has to stop it.
                SquadFrame(false,false,false,watch.Waiting?1|16:0);
            }
            if(watch.Waiting)
            {
                frozen&=watch.Shots==0 && guest.survivor.Shots==0;
                if(capture && stage==0 && now-started>2){stage=1;VersusShot("Countdown"+contest);}
            }
            else if(stage<2){foreach(var p in party.people) inside&=watch.TestInside(p.position);stage=2;FaceOff();placed=now;}
            else if(stage==2)
            {
                if(capture && now-placed>.6f && placed>0 && !watch.Out){placed=-1;watchView.Draw(watch);
                    foreach(var medal in new[]{NightWatch.Medal.Triple,NightWatch.Medal.Five,NightWatch.Medal.Revenge,NightWatch.Medal.Assist}) NoteMedal(medal);
                    for(int i=0;i<medals.Count;i++) medals[i]=(medals[i].medal,medals[i].at-.5f);
                    VersusShot("Live"+contest);
                    medals.Clear();
                    if(contest==NightWatch.Contest.Everyone)
                    {
                        watch.TestSmoke(spot+way*5);
                        watchView.Draw(watch);VersusShot("Smoke");
                        watch.TestDaze(1.1f);
                        VersusShot("Flash");
                        watch.TestDaze(0);
                    }}
                if(watch.Out){stage=3;deaths++;died=now;// In an area full of players somebody else can run into the line of fire first.
                    point=guest.survivor.Cleared>=1 && WatchingKiller(guest);
                    if(contest!=NightWatch.Contest.GunGame) Place(guest,spot+way*1.35f);
                    // Whoever fired is on the minimap. Without captures nothing has drawn it.
                    seen=Seen(guest) && (!capture || chart!=null && chart.Picture && chart.Open(spot));}
            }
            else if(stage==3)
            {
                replayed |= replayEye!=null && replayEye.shots<guest.shots;
                fallen |= films[party.Local].actor.rig?.Fallen==true;
                firstPerson |= spectating==guest && spectatorGun!=null && spectatorGun.Current==NightWatch.Catalogue[watch.lethalWeapon] &&
                    replayEye!=null && replayProgress>=1 && spectatorGun.Shots==replayEye.shots && AimBlend>.99f;
                if(capture && died>0 && now-died>2.83f && watch.Out)
                {
                    died=-1;
                    VersusShot("Death"+contest);
                    // The killer's sights normally cover the fallen player.
                    watchView.HideHands();
                    var eye=view.transform;
                    var position=eye.position;
                    var rotation=eye.rotation;
                    float fov=view.fieldOfView;
                    view.fieldOfView=58;
                    eye.position=spot+Vector3.up*2.7f+Vector3.Cross(way,Vector3.up)*1.25f;
                    eye.LookAt(spot-way*.75f);
                    Capture("VersusBody"+contest+".png",1280,720);
                    eye.SetPositionAndRotation(position,rotation);
                    view.fieldOfView=fov;
                }
                if(!watch.Out)
                {
                    respawned=!party.Local.model.gameObject.activeSelf && watch.Health==party.pvpHealth && (transform.position-spot).magnitude>2;
                    watch.TestMatchPoint(guest);
                    stage=4;
                    FaceOff();
                }
            }
            if(watch.Finished)
            {
                if(PlayKillcam())
                {
                    if(!final && capture) VersusShot("Final"+contest);
                    final|=spectating==guest;
                    yield return null;
                    continue;
                }
                if(ended==0) ended=now;
                if(capture && !board && now-ended>.3f){board=true;VersusShot("Board"+contest);}
                if(now-ended>2) break;
            }
            yield return null;
        }
        int result=party.playing?watch.Outcome(party.Local,party.people):0;
        bool ok=replayed && final && !party.Local.model.gameObject.activeSelf && lobby && fallen && firstPerson && inside && frozen && point && seen && respawned && watch.Finished && result==-1 && party.people.Count==size;
        Debug.Log($"Versus host mode={contest} replay={replayed} final={final} settings={settings} fallen={fallen} firstPerson={firstPerson} area={watch.Field} inside={inside} open={free:F1} frozen={frozen} point={point} minimap={seen} respawned={respawned} finished={watch.Finished} result={result} kills={guest.survivor?.Cleared} stage={stage}");
        if(party.playing && watch.Finished) party.Reopen();
        ok&=party.live && !party.playing && mode==Mode.Menu && page==Page.Party;
        done(ok);
    }

    IEnumerator VersusGuest(NightWatch.Contest contest,bool capture,System.Action<bool> done)
    {
        float limit=Time.realtimeSinceStartup+70;
        while(!party.playing && party.live && Time.realtimeSinceStartup<limit)
        {
            party.Pump();
            if(party.Local!=null && !party.Local.ready){party.Ready();yield return new WaitForSecondsRealtime(.4f);}
            yield return null;
        }
        bool started=party.playing && party.pvpHealth==(contest==NightWatch.Contest.Teams?150:contest==NightWatch.Contest.Everyone?200:100) && watch.Mode==contest && watch.Waiting && watch.Field==party.area && watch.Field!=NightWatch.Battleground.Auto;
        bool shooter=party.Local?.slot==1,shot=false,board=false,thrown=false,flew=false,spotOk=true,praised=false;
        int most=0,result=0;
        float swing=0,aimed=0;
        bool final=false,drops=false,attempted=false,picked=false;
        bool carried=false,aligned=false,fallen=false;
        kit=0;
        while(party.live && party.playing && Time.realtimeSinceStartup<limit)
        {
            party.Pump();
            int keys=0;
            var target=party.people.Find(m=>m.slot==0);
            bool near=target?.model!=null && !target.outOfPlay && (target.model.position-transform.position).magnitude<12;
            aimed=near && !watch.Waiting?aimed+Time.deltaTime:0;
            if(shooter && near)
            {
                var to=target.model.position+Vector3.up*1.1f-(transform.position+Vector3.up*1.52f);
                yaw=Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg;
                pitch=-Mathf.Atan2(to.y,new Vector2(to.x,to.z).magnitude)*Mathf.Rad2Deg;
                keys=32;
                // A click now and then, because pistols fire once for each. The host gets a photo first.
                if(!thrown && aimed>.9f){thrown=true;keys|=4096;}
                if(aimed>1.2f && (swing-=Time.deltaTime)<=0){keys|=1;swing=.2f;}
            }
            // Stay on the sights after the kill to exercise the other player's respawn view.
            if(shooter && target?.outOfPlay==true)
            {
                keys=32;
                if(!attempted && watch.NearbyGun(transform.position)>=0)
                {
                    if(capture) VersusShot("Pickup"+contest);
                    attempted=true;keys|=4;
                }
                picked|=attempted && watch.Current==classes[1].Main && watch.Fitted==classes[1].MainMod;
            }
            transform.rotation=Quaternion.Euler(0,yaw,0);
            if(!watch.Finished)
            {
                Stance(watch.Down,Time.deltaTime);
                Walk(Vector3.zero,false,Time.deltaTime);
                // Simulate the carry delay left over from sprinting on a non-host client.
                if(shooter && aimed>0 && !carried){watch.CarryWeapon(.16f);carried=true;}
                SquadFrame(false,false,(keys&32)!=0,keys);
                if(shooter && aimed>.6f && aimed<1.2f && watch.ReadyIn==0 && AimBlend>.99f && watchView.AimAngle<6f)
                    aligned=true;
            }
            if(target?.outOfPlay==true)
            {
                fallen |= target.rig.Fallen;
                drops |= watch.drops.Count>0;
            }
            most=Mathf.Max(most,watch.Cleared);
            flew|=watch.Cans.Count>0;
            praised|=medals.Exists(m=>m.medal==NightWatch.Medal.FirstBlood);
            if(capture && shooter && !shot && aimed>.8f){shot=true;VersusShot("Guest"+contest);}
            if(watch.Finished)
            {
                if(result==0)
                {
                    result=watch.Outcome(party.Local,party.people);
                    // The guest who fired is only marked for enemies, not for teammates. The host holds the trigger
                    // during the countdown and may get a shot off when it ends, so it does not count here.
                    foreach(var p in party.people) if(p!=party.Local && p.slot!=0) spotOk&=Seen(p)==(p.slot==1 && !Mate(p));
                }
                if(PlayKillcam()){final|=spectating?.slot==1;yield return null;continue;}
                if(capture && shooter && !board){board=true;VersusShot("GuestBoard"+contest);}
            }
            yield return null;
        }
        // The host brings everyone back to the room, and the connection stays up.
        bool back=party.live && !party.playing && mode==Mode.Menu && page==Page.Party;
        int wanted=shooter || contest==NightWatch.Contest.Teams && party.Local?.team==1?1:-1;
        // The class of the guest reached the host, and its flashbang came back over the connection.
        bool tossed=!shooter || flew==(contest!=NightWatch.Contest.GunGame);
        Debug.Log($"Versus guest mode={contest} final={final} drops={drops} picked={picked} aligned={aligned} fallen={fallen} started={started} tossed={tossed} minimap={spotOk} medal={praised} kills={most} result={result} wanted={wanted} back={back}");
        done(final && (!shooter || picked==drops) && drops==(contest!=NightWatch.Contest.GunGame) && started && back && tossed && spotOk && praised==shooter && (!shooter || most>=2 && aligned && fallen) && result==wanted);
    }
}

public sealed partial class WatchView
{
    internal float AimAngle=>Quaternion.Angle(blaster.localRotation,Quaternion.identity);
}
