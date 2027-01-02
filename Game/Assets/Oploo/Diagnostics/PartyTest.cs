using UnityEngine;
using System.Collections;

public sealed partial class NightWatch
{
    internal void StageTransfer(bool boss)
    {
        if(boss)
        {
            Round=Giant.FirstRound;
            StreetOpen=MillOpen=Powered=giant.Open=true;
            paths.SetMill(true);paths.SetSouth(true);
            giant.Wake(Round,squad.Count);
            giant.Pretend(Giant.Act.Hunt,1,Giant.Home,30,true);
            giant.Wound(giant.max*2/3);
            summoned=7;
            return;
        }
        foreach(var m in squad) ChooseKit(m,Kits[2]);
        foreach(var m in squad)
        {
            var s=m.survivor;
            s.State=Phase.Wave;s.Shots=12+m.slot;s.Assists=2;s.Streak=3;
            s.Frags=1;
        }
        Timer=245;TeamScore[0]=9;TeamScore[1]=7;
    }

    internal void ExerciseTransfer(bool boss)
    {
        if(boss)
        {
            // Give the resumed giant a target just outside melee range.
            standing.Clear();
            standing.Add((this,Giant.Home+Vector3.forward*6));
            for(int i=0;i<60;i++) giant.Tick(1f/60,standing,(_,_)=>{},(_,_)=>{});
            WoundGiant(100,false,giant.now.position,false);
        }
        else
        {
            var shooter=squad.Find(m=>m.slot==1);
            var victim=squad.Find(m=>m.slot==2);
            shooter.survivor.Wound(victim,200,false,KnifeKill);
        }
    }

    internal bool CheckTransfer(bool boss,int size,OplooParty party)
    {
        if(boss)
        {
            int hp=Giant.Health+(size-1)*Giant.HealthPerPlayer;
            bool routes=!party.host || giant.GroundCells>0 && giant.GroundClear(Giant.Home) && giant.woken==1 && summoned==7;
            Debug.Log($"Transfer giant hp={giant.hp}/{giant.max} broken={giant.now.broken} routes={routes} wave={Round}");
            return routes && giant.Fighting && giant.Open && giant.now.broken && giant.max==hp && giant.hp==hp-hp*2/3 &&
                giant.nextRound==Giant.FirstRound+Giant.RestRounds && Powered && MillOpen && Round==Giant.FirstRound;
        }
        bool kit=Current==Kits[2].Main && FirstThrow==Throw.Flash && SecondThrow==Throw.Smoke && Tough && Swift && Frags==1;
        bool stats=Shots==12+party.Local.slot && (party.host?Assists==2 && Streak==3:party.Local.assists==2);
        Debug.Log($"Transfer teams score={TeamScore[0]}-{TeamScore[1]} hp={MaxHealth} timer={Timer} kit={kit} stats={stats} slot={party.Local.slot}");
        return Mode==Contest.Teams && !party.Lopsided && party.people.TrueForAll(p=>p.team==p.slot%2) &&
            TeamScore[0]==9 && TeamScore[1]==7 && MaxHealth==200 && Timer>220 && Timer<=245 && State==Phase.Wave && kit && stats;
    }
}

public partial class VillageWalk
{
    bool testScores;
    int testGlass;
    // The host shoots out the windows at the back of the house. Everyone else has to see the same holes.
    void BreakTestGlass(){if(party.host) Glazing.Blast(new(6.4f,1,-20),4.8f);}
    // Gives the older holes a moment to arrive, because those come a few at a time.
    IEnumerator CompareGlass(int wanted)
    {
        float until=Time.realtimeSinceStartup+4;
        while(party.playing && Glazing.Broken!=wanted && Time.realtimeSinceStartup<until)
        {
            party.Pump();
            if(party.playing && !party.Migrating) SquadFrame(false,false,false,0);
            yield return null;
        }
        testGlass=Glazing.Broken;
    }
    // A host keeps its match running while the others still compare theirs.
    IEnumerator KeepPlaying(float seconds)
    {
        float until=Time.realtimeSinceStartup+seconds;
        while(Time.realtimeSinceStartup<until)
        {
            party.Pump();
            if(party.playing && !party.Migrating) SquadFrame(false,false,false,0);
            yield return null;
        }
    }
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
        int proxy=System.Array.IndexOf(args,"-oplooTestProxy");
        if(!server && !internet && proxy>=0) party.testProxyPort=ushort.Parse(args[proxy+1]);
        bool mismatch=System.Array.IndexOf(args,"-oplooVersionTest")>=0;
        bool oldHost=System.Array.IndexOf(args,"-oplooOldHost")>=0;
        var current=new System.Version(Application.version);
        var prior=new System.Version(current.Major,current.Minor,current.Build-1);
        if(mismatch && server==oldHost) party.build=prior;
        // Guests join from the room list. The host can be made to miss the drop.
        bool lateDrop=System.Array.IndexOf(args,"-oplooLateDrop")>=0,dropArmed=false;
        float deadline=Time.realtimeSinceStartup+100;
        string joined="";
        if(server && !mismatch)
        {
            online=internet;
            page=Page.Party;
            PartyAction(Item.HostRoom);
            while(creatingRoom && Time.realtimeSinceStartup<deadline) yield return null;
        }
        else if(server) party.Connect(true,internet);
        else
        {
            int room=-1;
            float listUntil=Time.realtimeSinceStartup+30;
            while(room<0 && Time.realtimeSinceStartup<listUntil)
            {
                party.Scan(internet);
                room=party.rooms.FindIndex(r=>r.name=="Test0");
                yield return null;
            }
            Debug.Log($"Room list found={room>=0}");
            if(room>=0) joined=party.rooms[room].id;
            party.Connect(false,internet,joined);
        }
        while(party.busy && Time.realtimeSinceStartup<deadline) yield return null;
        if(server && party.live) Debug.Log("Host room ready");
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
                (party.required>party.build)==!oldHost;
            pass &= ReadRoom("100|online",101,out var web) && web && ReadRoom("100|lan|127.0.0.1-ABCD1234",110,out web) && !web &&
                !ReadRoom("100|online",1001,out _);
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
        if(System.Array.IndexOf(args,"-oplooBotTest")>=0)
        {
            yield return BotTest(System.Array.IndexOf(args,"-oplooSquadCapture")>=0);
            yield break;
        }
        if(System.Array.IndexOf(args,"-oplooVersusTest")>=0)
        {
            // The rooms start and stop their own matches here.
            yield return VersusTest(size,System.Array.IndexOf(args,"-oplooSquadCapture")>=0);
            yield break;
        }
        bool boss=System.Array.IndexOf(args,"-oplooBossTransfer")>=0;
        bool teams=System.Array.IndexOf(args,"-oplooTeamTransfer")>=0;
        if(teams && size!=3)
        {
            Debug.LogError("Team transfer test requires three players.");
            Application.Quit(1);yield break;
        }
        if(server && teams){party.mode=NightWatch.Contest.Teams;party.pvpHealth=200;party.Roster();}
        bool midWave=System.Array.IndexOf(args,"-oplooJoinTest")>=0;
        if(midWave && server)
        {
            party.AddBot();
            party.Launch();
            BreakTestGlass();
        }
        int wholeGlass=Glazing.Broken;
        bool readied=false;
        float fullAt=0;
        while(Time.realtimeSinceStartup<deadline && !party.playing && party.live)
        {
            party.Pump();
            if(server && party.people.Count==size && party.CanStart)
            {
                if(fullAt==0){Debug.Log("Roster ready "+size);fullAt=Time.realtimeSinceStartup;}
                if(Time.realtimeSinceStartup-fullAt>(size==8?13:1))
                {
                    party.Launch();
                    if(boss || teams) watch.StageTransfer(boss);
                }
            }
            if(!server && !readied && party.Local!=null){party.Ready();readied=true;}
            yield return null;
        }
        if(midWave)
        {
            deadline=Time.realtimeSinceStartup+35;
            bool joinedWave=false;
            while(party.playing && Time.realtimeSinceStartup<deadline)
            {
                party.Pump();
                if(!party.playing) break;
                SquadFrame(false,false,false,0);
                if(party.people.Count==3 && (server?party.chat.Exists(c=>c.text=="Received first wave"):framesReceived>5))
                {
                    joinedWave=party.Local!=null && (server?party.people[2].survivor!=null:watch.Health>0);
                    if(!server && joinedWave) party.Say("Received first wave");
                    break;
                }
                yield return null;
            }
            // The one who joined late sees the windows that were broken before.
            yield return CompareGlass(-1);
            bool sameGlass=testGlass>wholeGlass || server;
            joinedWave&=sameGlass;
            Debug.Log($"Join in progress seat={seat} passed={joinedWave} frames={framesReceived} hp={watch.Health} windows={testGlass}");
            yield return new WaitForSecondsRealtime(server?4:1);
            if(party.live) party.Leave();
            while(party.busy) yield return null;
            Application.Quit(joinedWave?0:1);yield break;
        }
        if(!party.playing || party.people.Count!=size)
        {
            bool refused=seat==8 && !readied && !party.live && party.status.ToLowerInvariant().Contains("room full");
            Debug.Log($"Admission seat={seat} refused={refused} reason={party.status}");
            Application.Quit(refused?0:1);yield break;
        }
        // The host loses its connection and comes back to the match that the others went on with.
        bool comeback=System.Array.IndexOf(args,"-oplooHostReturn")>=0;
        party.testHostLoss=comeback || System.Array.IndexOf(args,"-oplooHostLoss")>=0;
        if(boss || teams || party.testHostLoss || System.Array.IndexOf(args,"-oplooLiveTransfer")>=0)
        {
            string original=party.matchId;
            int startGlass=Glazing.Broken;
            BreakTestGlass();
            float until=Time.realtimeSinceStartup+(server?6:3);
            while(Time.realtimeSinceStartup<until)
            {
                party.Pump();
                SquadFrame(false,false,false,0);
                if(!server && party.Local.taggedUntil==0) party.Signal(0,transform.position);
                yield return null;
            }
            bool staged=!(boss || teams) || watch.CheckTransfer(boss,size,party);
            int wave=watch.Round;
            int glass=Glazing.Broken;
            bool pinged=party.people.Exists(m=>m.taggedUntil>0);
            int owned=watch.Points,place=party.Local.slot;
            if(server && comeback) party.CutTestHost();
            else if(server && party.testHostLoss) party.Leave();
            else if(server) party.LeaveRoom();
            deadline=Time.realtimeSinceStartup+85;
            bool resumed=false,moved=false;
            int previousFrames=framesReceived;
            float lastUpdate=frameAt;
            while(Time.realtimeSinceStartup<deadline)
            {
                party.Pump();
                moved|=party.Migrating;
                if(!server && !party.Migrating && party.playing && party.people.Count==size && framesReceived!=previousFrames)
                {
                    previousFrames=framesReceived;
                    lastUpdate=frameAt;
                }
                if(!party.Migrating && !party.busy && (comeback?party.playing && party.people.Count==size && party.matchId==original && party.Local!=null &&
                    (server?!party.host:moved):server?!party.live:
                    party.playing && party.people.Count==size-1 && party.matchId==original && party.Local!=null))
                {
                    if(!server || comeback)
                    {
                        SquadFrame(false,false,false,0);
                        if(!party.host && framesReceived==0){yield return null;continue;}
                    }
                    resumed=staged && (server && !comeback || watch.Points==owned && party.Local.slot==place && watch.Round==wave && watch.Health>0 &&
                        (!(boss || teams) || watch.CheckTransfer(boss,size,party)));
                    break;
                }
                // The new host plays on while the old one is on its way back.
                if(comeback && party.host && party.playing && !party.Migrating && !server) SquadFrame(false,false,false,0);
                yield return null;
            }
            float gap=Time.realtimeSinceStartup-lastUpdate;
            if(resumed && !server && (boss || teams))
            {
                float start=Time.realtimeSinceStartup;
                bool acted=false;
                var victim=party.people.Find(m=>m.slot==2);
                int life=victim?.respawns??0;
                while(party.playing && Time.realtimeSinceStartup-start<5)
                {
                    party.Pump();
                    if(!party.playing || party.Migrating) break;
                    if(party.host && !acted && Time.realtimeSinceStartup-start>1)
                    {
                        watch.ExerciseTransfer(boss);
                        acted=true;
                    }
                    SquadFrame(false,false,false,0);
                    yield return null;
                }
                int hp=Giant.Health+(size-1)*Giant.HealthPerPlayer;
                resumed=party.playing && (boss?
                    watch.giant.hp==hp-hp*2/3-100 && Vector3.Distance(watch.giant.now.position,Giant.Home)>.2f:
                    watch.TeamScore[0]==9 && watch.TeamScore[1]==8 && victim.respawns>life && victim.health==200);
                Debug.Log($"After transfer seat={seat} bossHp={watch.giant.hp} moved={Vector3.Distance(watch.giant.now.position,Giant.Home):F2} score={watch.TeamScore[0]}-{watch.TeamScore[1]} life={life}->{victim?.respawns} hp={victim?.health} passed={resumed}");
            }
            if(resumed && (!server || comeback))
            {
                yield return CompareGlass(glass);
                resumed=glass>startGlass && testGlass==glass;
                Debug.Log($"Windows after the change {startGlass}->{glass}->{testGlass} same={resumed}");
            }
            Debug.Log($"Live transfer seat={seat} ping={pinged} resumed={resumed} host={party.host} gapSeconds={gap:F2}");
            yield return KeepPlaying(party.host?6:2);
            if(party.live) party.Leave();
            while(party.busy) yield return null;
            Application.Quit(resumed && pinged?0:1);yield break;
        }
        if(System.Array.IndexOf(args,"-oplooTransferTest")>=0)
        {
            deadline=Time.realtimeSinceStartup+45;
            yield return new WaitForSecondsRealtime(1);
            if(server){squadMenu=true;Activate(Item.Secondary);Activate(Item.Confirm);}
            while(party.playing && Time.realtimeSinceStartup<deadline){party.Pump();yield return null;}
            bool backInRoom=party.live && !party.playing && party.people.Count==size;
            if(server)
            {
                yield return new WaitForSecondsRealtime(2);
                party.AddBot();
                Activate(Item.Back);
                Activate(Item.Confirm);
            }
            bool pass=false;
            while(Time.realtimeSinceStartup<deadline)
            {
                party.Pump();
                pass=!party.Migrating && !party.busy && (server?!party.live:
                    party.live && party.Local!=null && !party.playing && party.people.Count==size && party.people.Exists(p=>p.Bot) &&
                    party.people[0].name!="Test0" && party.Local.name=="Test"+seat);
                if(pass) break;
                yield return null;
            }
            pass &= backInRoom;
            Debug.Log($"Transfer seat={seat} backInRoom={backInRoom} host={party.host} passed={pass} {party.status}");
            yield return new WaitForSecondsRealtime(2);
            if(party.live) party.Leave();
            while(party.busy) yield return null;
            Application.Quit(pass?0:1);yield break;
        }
        if(System.Array.IndexOf(args,"-oplooRideTest")>=0)
        {
            yield return RideTest(System.Array.IndexOf(args,"-oplooSquadCapture")>=0);
            yield break;
        }
        if(System.Array.IndexOf(args,"-oplooGustTest")>=0)
        {
            yield return GustTest(System.Array.IndexOf(args,"-oplooSquadCapture")>=0);
            yield break;
        }
        float began=Time.realtimeSinceStartup;
        int seen=0;
        bool exitDamaged=false,grenade=false,thrown=false,photo=false,observed=false;
        float decoyAge=0;
        bool capture=System.Array.IndexOf(args,"-oplooSquadCapture")>=0;
        bool expired=false,returned=false,tossed=false,kit=false,sidearm=false,forced=false;
        bool sent=false,shot=false,down=false,revived=false,advanced=false;
        int helperShots=-1;
        bool blocked=true;
        bool returning=party.Local.slot==1,rejoined=!returning,kicked=false;
        bool interrupt=System.Array.IndexOf(args,"-oplooKickTest")>=0;
        party.testHostLoss=interrupt;
        // Seat 7 leaves early to test departures. Everyone else stays for two sparrow rounds,
        // and seat 1 reconnects during the first of them.
        int firstGlass=Glazing.Broken;
        bool glassShot=false;
        bool roundTwo=false,sparrowReturn=!returning,partnerLeft=false;
        int sparrowStage=0;
        float sparrowStageAt=0,sparrowsDoneAt=0;
        var sparrows=new SparrowAudit();
        bool tagged=false,busTagged=false,receivedBus=false;
        int cues=0;
        var cue=party.pingSound;
        party.pingSound=()=>{cues++;cue?.Invoke();};
        var wall=NightWatch.Sites[(int)NightWatch.Site.HouseWall];
        var machine=NightWatch.Sites[(int)NightWatch.Site.Cabinet];
        float roundTwoAt=0,partnerAt=0,hostUpAt=0;
        bool partnerFell=false;
        int takeovers=party.takeovers;
        // Most runs are done long before this. A bad connection can take all of it.
        float duration=server?107:seat==7?22:105;
        while(party.playing && Time.realtimeSinceStartup-began<duration)
        {
            bool fire=!sent && Time.realtimeSinceStartup-began>1;
            sent|=fire;
            if(size==2 && !tagged && Time.realtimeSinceStartup-began>1)
            {
                party.Signal((byte)(server?2:3),server?wall:machine);
                tagged=true;
            }
            if(size==2 && !server && !busTagged && Time.realtimeSinceStartup-began>3)
            {
                party.Signal(3,BusMarker);
                busTagged=true;
            }
            receivedBus|=party.people.Exists(m=>m.tagPoint==BusMarker && m.tagType==3);
            if(server && !down && Time.realtimeSinceStartup-began>2) watch.TestDown();
            float elapsed=Time.realtimeSinceStartup-began;
            if(server && size==2)
            {
                // The match is over when both are down, so nothing may hurt seat 1 before the host is up.
                var mate=party.people.Find(m=>m.slot==1);
                if(mate!=null && !revived) mate.survivor.Shelter();
                if(revived && hostUpAt==0)
                {
                    hostUpAt=elapsed;
                    Debug.Log($"Host up again at {elapsed:F2}s");
                }
                if(mate!=null && mate.down && !partnerFell)
                {
                    partnerFell=true;
                    Debug.Log($"Seat 1 down at {elapsed:F2}s host up={revived}");
                }
            }
            if(!glassShot && elapsed>4){glassShot=true;BreakTestGlass();}
            if(lateDrop && server && !dropArmed && elapsed>6){dropArmed=true;party.missNextDrop=true;}
            if(interrupt && server && !kicked && elapsed>9.2f)
            {
                kicked=true;
                party.InterruptTestConnection();
            }
            bool midSparrows=returning && rejoined && !sparrowReturn && watch.SparrowRound && watch.State==NightWatch.Phase.Wave;
            if(returning && !rejoined && elapsed>8 && expired || midSparrows)
            {
                string match=party.matchId;
                int kills=watch.Cleared,points=watch.Points,shots=watch.ConfirmedShots;
                if(interrupt && !midSparrows)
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
                bool automatic=interrupt && !midSparrows;
                if(!automatic) party.Retry();
                float timeout=Time.realtimeSinceStartup+20;
                while((party.Migrating || party.busy || automatic && party.CanRetry ||
                    party.live && (!party.playing || framesReceived==0)) && Time.realtimeSinceStartup<timeout)
                {
                    party.Pump();
                    // Scripted players run without VillageWalk.Update.
                    if(automatic) party.AutoRetry(true);
                    yield return null;
                }
                bool restored=party.playing && party.Local?.slot==1 && party.matchId==match && framesReceived>0 &&
                    watch.Cleared==kills && watch.Points==points && watch.ConfirmedShots==shots;
                if(midSparrows) sparrowReturn=restored;else rejoined=restored;
                Debug.Log($"Rejoined seat={seat} sparrows={midSparrows} restored={restored} kills={kills}>{watch.Cleared} points={points}>{watch.Points} shots={shots}>{watch.ConfirmedShots} status={party.status}");
                if(!restored) break;
            }
            if(!party.playing) break;
            // The host advances at most .15 simulation seconds per frame. Wait for
            // the decoy snapshot and its hand animation before pressing frag once.
            if(kit) decoyAge+=Mathf.Min(.15f,Time.deltaTime);
            bool launch=party.Local.slot==1 && decoyAge>.7f && !thrown;
            if(launch) Debug.Log($"Guest frag input at {elapsed:F2}s, decoy confirmed {decoyAge:F2}s ago");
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
            if(watch.Round==2 && !roundTwo){roundTwo=true;roundTwoAt=elapsed;}
            if(server && roundTwo)
            {
                watch.TestGuard();
                var partner=party.people.Find(m=>m.slot==1);
                // On a bad connection seat 1 can take long to come back. It has to see this round too.
                // It can also be back before the host noticed that it was gone. Then it takes over its own seat.
                bool gone=partner==null || party.takeovers>takeovers;
                takeovers=party.takeovers;
                if(gone) partnerAt=elapsed;
                if(sparrowStage==0 && elapsed>22.5f && elapsed-Mathf.Max(roundTwoAt,partnerAt)>5)
                {
                    watch.TestSparrowBreak();
                    sparrowStage=1;
                }
                else if(sparrowStage==1 && watch.SparrowRound)
                {
                    // Hold the pack until seat 1 has left, returned and had time to see it.
                    partnerLeft|=gone;
                    if(!partnerLeft || partner==null || watch.Enemies.Count==0) sparrowStageAt=elapsed;
                    else if(elapsed-sparrowStageAt>1.5f)
                    {
                        // A normal clear, so the host rolls the next sparrow round itself.
                        watch.TestRoundClear();
                        sparrowStage=2;sparrowStageAt=elapsed;
                    }
                }
                else if(sparrowStage==2 && watch.State==NightWatch.Phase.Break && elapsed-sparrowStageAt>2)
                {
                    watch.TestSparrowBreak();
                    sparrowStage=3;
                }
            }
            bool toss=party.Local.slot==1 && !tossed && elapsed>1.5f;
            tossed|=toss;
            if(watch.Down && !watch.Out && party.Local.slot==1) fire=true;
            bool helping=seat==1 && party.Find(0)?.revive>.05f && party.Find(0)?.revive<.7f;
            // A burst of lost packets starts a revive over, so seat 1 holds on until the host is up.
            bool holding=elapsed<5 || seat==1 && party.Find(0)?.down==true;
            SquadFrame(fire,false,false,(fire?1:0)|(helping?17:0)|(holding?64:0)|(toss?4096:0)|(launch?1024:0));
            if(server && elapsed>2 && !observed)
            {
                observed=true;
                watchView.TestExitHit(party.people.Find(m=>m.slot==1).survivor);
            }
            // Leaving resets the district of that guest. Check that it is damaged again in every later round,
            // and give a guest who just came back a second to receive it.
            if(watch.Round>=2 && (server || framesReceived>20)) exitDamaged=watchView.TestExitDamaged;
            if(capture && !photo && (server?watch.Round==2 && party.people.Exists(m=>m.slot==1):watch.Out))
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
                    // Compare the same weapon from the same camera, independent of shot timing.
                    var mate=party.people.Find(m=>m.slot==1);
                    var sample=new OplooParty.Member{gun=mate.gun,packed=mate.packed,mod=mate.mod,shots=mate.shots};
                    view.transform.GetPositionAndRotation(out var cameraAt,out var cameraTurn);
                    foreach(int buttons in new[]{32,0})
                    {
                        // Finish the previous camera render before changing the skeleton.
                        yield return null;
                        sample.pose=buttons;
                        for(int i=0;i<30;i++) mate.rig.Draw(sample,1f/30);
                        // Unity skins the arms once per frame, even when Render is called again.
                        yield return null;
                        view.transform.SetPositionAndRotation(cameraAt,cameraTurn);
                        var hand=mate.model.Find("Survivor").GetComponentsInChildren<SkinnedMeshRenderer>()[0].bones[HollowMesh.Hand];
                        Debug.Log($"Partner pose={buttons} hand={hand.position.y:F3} muzzle={mate.rig.Muzzle.y:F3}");
                        Capture(buttons==0?"PartnerIdle.png":"PartnerAim.png",1280,720);
                    }
                    mate.rig.Draw(mate,Time.deltaTime);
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
                if(server && size==2 && first.revive>.02f && first.revive<.9f)
                {
                    int count=party.people.Find(m=>m.slot==1).survivor.Shots;
                    if(helperShots<0) helperShots=count;
                    blocked &= count==helperShots;
                }
                down|=first.down;
                revived|=down && !first.down;
            }
            seen=Mathf.Max(seen,watch.Enemies.Count);
            shot|=watch.Shots>0;
            sparrows.Observe(watch);
            if(sparrows.Passed)
            {
                // The host lingers so every guest receives the second pack.
                if(sparrowsDoneAt==0) sparrowsDoneAt=elapsed;
                if(elapsed-sparrowsDoneAt>(server?4:1)) break;
            }
            yield return null;
        }
        party.pingSound=cue;
        bool signals=size!=2 || cues==3 && receivedBus && SignalTarget(2,wall)==NightWatch.Catalogue[NightWatch.WallGuns[0]].Name &&
            SignalTarget(3,machine)=="Juggernog" && SignalTarget(3,BusMarker)=="Bus" &&
            SignalTarget(3,NightWatch.Sites[(int)NightWatch.Site.Pack])=="Pack-a-Punch";
        Debug.Log($"Team pings cues={cues} bus={receivedBus} passed={signals}");
        bool left=size!=8 || seat==7 || party.people.Count<8;
        if(server)
        {
            bool chatOk=!capture || party.chat.Exists(c=>c.text=="Spectator chat check");
            bool dropOk=!lateDrop || party.takeovers==1;
            Debug.Log($"Return checks chat={chatOk} takeovers={party.takeovers} late={lateDrop} passed={chatOk && dropOk}");
            left&=chatOk && dropOk;
        }
        // Seat 1 came back twice since, with all its windows whole.
        bool windows=seat==7 || Glazing.Broken>firstGlass+1;
        Debug.Log($"Windows {firstGlass}->{Glazing.Broken} passed={windows}");
        Debug.Log($"Extended exit={exitDamaged} grenade={grenade} equipment={kit} pistol={sidearm} spectator={expired} respawn={returned}");
        bool sparrowsOk=seat==7 || sparrows.Passed && sparrowReturn;
        Debug.Log($"Sparrow sync seat={seat} passed={sparrowsOk} skipped={seat==7} rejoined={sparrowReturn} {sparrows}");
        if(server && size==2) Debug.Log($"Revive fire blocked={blocked} shots={helperShots}");
        bool ok=signals && windows && (!server || size!=2 || blocked && helperShots>=0) && sparrowsOk && rejoined && exitDamaged && grenade && kit && sidearm && returned && left && roundTwo && seen>0 && shot && revived && (server || framesReceived>2);
        Debug.Log($"Squad test seat={seat} passed={ok} zombies={seen} shot={shot} revived={revived} wave={watch.Round} snapshots={framesReceived} remaining={party.people.Count}");
        if(party.live) party.Leave();
        while(party.busy) yield return null;
        yield return null;
        Application.Quit(ok?0:1);
    }

    // What one seat saw of two sparrow rounds. The opening sparrow round comes from a fixed
    // seed on every machine, so only the second warning proves that the schedule is shared.
    sealed class SparrowAudit
    {
        int firstWarning,firstPack,secondWarning,secondPack;
        bool rescheduled;
        internal bool Passed=>firstPack>0 && firstWarning==firstPack && rescheduled &&
            secondPack>firstPack && secondWarning==secondPack;
        internal void Observe(NightWatch watch)
        {
            int next=watch.Round+1;
            if(watch.IncomingSparrow)
            {
                if(firstPack==0) firstWarning=next;
                else if(next>firstPack) secondWarning=next;
            }
            if(watch.State==NightWatch.Phase.Break && watch.Round==firstPack)
                rescheduled|=watch.NextSparrowRound>next && !watch.IncomingSparrow;
            if(watch.State!=NightWatch.Phase.Wave || !watch.SparrowRound) return;
            bool pack=false;
            foreach(var e in watch.Enemies) pack|=e.sparrow;
            if(!pack) return;
            if(firstPack==0) firstPack=watch.Round;
            else if(watch.Round>firstPack) secondPack=watch.Round;
        }
        public override string ToString()=>
            $"warned={firstWarning}/{secondWarning} packs={firstPack}/{secondPack} rescheduled={rescheduled}";
    }
}

public sealed partial class NightWatch
{
    internal void TestRoundClear(){active.Clear();pending=0;}
    // Jump to the end of the break before the scheduled sparrow round.
    internal void TestSparrowBreak()
    {
        TestRoundClear();
        SparrowRound=false;
        Round=NextSparrowRound-1;
        State=Phase.Break;
        Timer=4;
    }
    internal void TestGuard()
    {
        foreach(var p in squad) if(!p.survivor.Down) p.survivor.Health=p.survivor.MaxHealth;
    }
    internal void TestBleed(){TestDown();Bleed=1.5f;}
    internal void TestDown()=>StrikePlayer(500);
}
