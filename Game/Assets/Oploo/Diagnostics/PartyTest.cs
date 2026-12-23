using UnityEngine;
using System.Collections;

public partial class VillageWalk
{
    bool testScores;
    // One instance per seat, with an extra instance testing admission at capacity.
    IEnumerator SquadTest()
    {
        yield return null;
        Switch(Mode.Menu);
        Application.runInBackground=true;
        Application.targetFrameRate=30;
        var args=System.Environment.GetCommandLineArgs();
        int at=System.Array.IndexOf(args,"-oplooSquadTest");
        int seat=int.Parse(args[at+1]),size=int.Parse(args[at+2]);
        bool server=seat==0;
        party.nickname="Test"+seat;
        bool internet=System.Array.IndexOf(args,"-oplooOnline")>=0;
        bool mismatch=System.Array.IndexOf(args,"-oplooVersionTest")>=0;
        bool oldHost=System.Array.IndexOf(args,"-oplooOldHost")>=0;
        var current=new System.Version(Application.version);
        var prior=new System.Version(current.Major,current.Minor,current.Build-1);
        if(mismatch && server==oldHost) party.build=prior;
        // Join from the public room list instead of the code, or return before the host sees the drop.
        bool browse=!server && internet && System.Array.IndexOf(args,"-oplooPublicJoin")>=0;
        bool lateDrop=System.Array.IndexOf(args,"-oplooLateDrop")>=0,dropArmed=false;
        float deadline=Time.realtimeSinceStartup+100;
        if(browse)
        {
            int room=-1;
            float listUntil=Time.realtimeSinceStartup+30;
            while(room<0 && Time.realtimeSinceStartup<listUntil)
            {
                party.Browse();
                while(party.busy) yield return null;
                room=party.rooms.FindIndex(r=>r.Name=="Test0");
                if(room<0) yield return new WaitForSecondsRealtime(3);
            }
            Debug.Log($"Public list found={room>=0}");
            party.JoinPublic(room);
        }
        else party.Connect(server,internet,server?"":args[at+3]);
        while(party.busy && Time.realtimeSinceStartup<deadline) yield return null;
        if(server && party.live) Debug.Log("Host invite "+party.code);
        if(mismatch)
        {
            deadline=Time.realtimeSinceStartup+35;
            while(Time.realtimeSinceStartup<deadline && (party.live || party.busy))
            {
                party.Pump();
                if(server && party.rejected>0) break;
                yield return null;
            }
            bool pass=server?party.rejected==1 && party.people.Count==1:
                !party.live && !party.playing && party.required==(oldHost?prior:current) &&
                (party.required>party.build)==!oldHost && party.attemptedCode==args[at+3];
            pass &= ReadRoom("100|online|A2BC",101,out var web,out var invite) && web && invite=="A2BC" &&
                ReadRoom("100|lan|127.0.0.1-ABCD1234",110,out web,out invite) && !web &&
                !ReadRoom("100|online|A2BC",1001,out _,out _);
            Debug.Log($"Version test host={server} local={party.build} required={party.required} passed={pass}");
            if(server) yield return new WaitForSecondsRealtime(2);
            else if(System.Array.IndexOf(args,"-oplooSquadCapture")>=0)
            {
                menuPreview=true;LateUpdate();Capture(oldHost?"OldHost.png":"UpdateRequired.png",1280,720);
                menuPreview=false;
            }
            if(party.live) party.Leave();
            while(party.busy) yield return null;
            Application.Quit(pass?0:1);yield break;
        }
        bool readied=false;
        float fullAt=0;
        while(Time.realtimeSinceStartup<deadline && !party.playing && party.live)
        {
            party.Pump();
            if(server && party.people.Count==size && party.CanStart)
            {
                if(fullAt==0){Debug.Log("Roster ready "+size);fullAt=Time.realtimeSinceStartup;}
                if(Time.realtimeSinceStartup-fullAt>(size==8?13:1)) party.Launch();
            }
            if(!server && !readied && party.Local!=null){party.Ready();readied=true;}
            yield return null;
        }
        if(!party.playing || party.people.Count!=size)
        {
            bool refused=seat==8 && !readied && !party.live && party.status.ToLowerInvariant().Contains("room full");
            Debug.Log($"Admission seat={seat} refused={refused} reason={party.status}");
            Application.Quit(refused?0:1);yield break;
        }
        float began=Time.realtimeSinceStartup;
        int seen=0;
        bool exitDamaged=false,grenade=false,thrown=false,photo=false,observed=false;
        bool capture=System.Array.IndexOf(args,"-oplooSquadCapture")>=0;
        bool expired=false,returned=false,tossed=false,kit=false,sidearm=false,forced=false;
        bool sent=false,shot=false,down=false,revived=false,advanced=false;
        bool returning=party.Local.slot==1,rejoined=!returning,kicked=false;
        bool interrupt=System.Array.IndexOf(args,"-oplooKickTest")>=0;
        float duration=server?26:seat==7?22:24;
        while(party.playing && Time.realtimeSinceStartup-began<duration)
        {
            bool fire=!sent && Time.realtimeSinceStartup-began>1;
            sent|=fire;
            if(server && !down && Time.realtimeSinceStartup-began>2) watch.TestDown();
            float elapsed=Time.realtimeSinceStartup-began;
            if(lateDrop && server && !dropArmed && elapsed>6){dropArmed=true;party.missNextDrop=true;}
            if(interrupt && server && !kicked && elapsed>9.2f)
            {
                kicked=true;
                party.InterruptTestConnection();
            }
            if(returning && !rejoined && elapsed>8 && expired)
            {
                string match=party.matchId;
                int kills=watch.Cleared,points=watch.Points,shots=watch.Shots;
                if(interrupt)
                {
                    float waitUntil=Time.realtimeSinceStartup+5;
                    while(party.live && Time.realtimeSinceStartup<waitUntil){party.Pump();yield return null;}
                    if(party.live) break;
                }
                else party.Leave("Test reconnect");
                while(party.busy) yield return null;
                yield return new WaitForSecondsRealtime(1.2f);
                if(capture && internet)
                {
                    menuPreview=true;LateUpdate();Capture("RejoinRooms.png",1280,720);
                    menuPreview=false;
                }
                party.Retry();
                float timeout=Time.realtimeSinceStartup+13;
                while((party.busy || party.live && (!party.playing || framesReceived==0)) && Time.realtimeSinceStartup<timeout)
                {
                    party.Pump();
                    yield return null;
                }
                rejoined=party.playing && party.Local?.slot==1 && party.matchId==match && framesReceived>0 &&
                    watch.Cleared==kills && watch.Points==points && watch.Shots==shots;
                Debug.Log($"Rejoined seat={seat} restored={rejoined} status={party.status}");
                if(!rejoined) break;
            }
            if(!party.playing) break;
            bool launch=party.Local.slot==1 && elapsed>2.65f && !thrown;
            thrown|=launch;
            if(server && !forced && revived && elapsed>5)
            {
                party.people.Find(m=>m.slot==1).survivor.TestBleed();
                forced=true;
            }
            if(server && !advanced && expired)
            {
                watch.TestRoundClear();
                advanced=true;
            }
            bool toss=party.Local.slot==1 && !tossed && elapsed>1.5f;
            tossed|=toss;
            if(watch.Down && !watch.Out && party.Local.slot==1) fire=true;
            SquadFrame(fire,false,false,(fire?1:0)|(elapsed<5?64:0)|(toss?4096:0)|(launch?1024:0));
            if(server && elapsed>2 && !observed)
            {
                observed=true;
                watchView.TestExitHit(party.people.Find(m=>m.slot==1).survivor);
            }
            // Leaving the last client resets the district. Check persistence during round two.
            if(watch.Round==2) exitDamaged=watchView.TestExitDamaged;
            if(capture && !photo && (server?watch.Round==2:watch.Out))
            {
                photo=true;
                if(!server) party.Say("Spectator chat check");
                menuPreview=true;
                LateUpdate();
                if(server)
                {
                    bannerAt=-99;
                    watchView.HideHands();
                    var partner=party.people.Find(m=>m.slot==1).model;
                    view.transform.position=partner.position+new Vector3(-2,1.42f,1.45f);
                    view.transform.LookAt(partner.position+Vector3.up*.92f);
                }
                Capture(server?"Partner.png":"Spectator.png",1280,720);
                if(server){
                    testScores=true;Capture("Scores.png",1280,720);testScores=false;
                    squadMenu=true;
                    Capture("MatchMenu.png",1280,720);
                    Activate(Item.Secondary);
                    Capture("EndMatch.png",1280,720);
                    Activate(Item.Cancel);
                    CloseSquadMenu();
                }
                menuPreview=false;
            }
            foreach(var m in party.people) if(m.slot==1)
            {
                grenade|=m.thrown;
                kit|=m.decoy;
                expired|=m.outOfPlay;
                sidearm|=m.down && !m.outOfPlay && m.shots>1;
                returned|=expired && m.respawns>0 && !m.down;
            }
            var first=party.Find(0);
            if(first!=null)
            {
                down|=first.down;
                revived|=down && !first.down;
            }
            seen=Mathf.Max(seen,watch.Enemies.Count);
            shot|=watch.Shots>0;
            yield return null;
        }
        bool left=size!=8 || seat==7 || party.people.Count<8;
        if(server)
        {
            bool chatOk=!capture || party.chat.Exists(c=>c.text=="Spectator chat check");
            bool dropOk=!lateDrop || party.takeovers==1;
            Debug.Log($"Return checks chat={chatOk} takeovers={party.takeovers} late={lateDrop} passed={chatOk && dropOk}");
            left&=chatOk && dropOk;
        }
        Debug.Log($"Extended exit={exitDamaged} grenade={grenade} equipment={kit} pistol={sidearm} spectator={expired} respawn={returned}");
        bool ok=rejoined && exitDamaged && grenade && kit && sidearm && returned && left && watch.Round==2 && seen>0 && shot && revived && (server || framesReceived>2);
        Debug.Log($"Squad test seat={seat} passed={ok} zombies={seen} shot={shot} revived={revived} wave={watch.Round} snapshots={framesReceived} remaining={party.people.Count}");
        if(party.live) party.Leave();
        while(party.busy) yield return null;
        yield return null;
        Application.Quit(ok?0:1);
    }
}

public sealed partial class NightWatch
{
    internal void TestRoundClear(){active.Clear();pending=0;}
    internal void TestBleed(){TestDown();Bleed=1.5f;}
    internal void TestDown()=>StrikePlayer(500);
}
