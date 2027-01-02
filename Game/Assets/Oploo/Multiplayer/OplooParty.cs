using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;
using UnityEngine;
using Task=System.Threading.Tasks.Task;

// One listen server owns membership and match transitions. The LAN option
// bypasses cloud sign-in but uses the same messages and simulation.
internal sealed partial class OplooParty
{
    internal sealed class Member
    {
        public ulong id;
        public string ticket;
        public float expires;
        public string name;
        public bool ready,afk,vote;
        public int rank=1,card;
        public float taggedUntil;
        public Vector3 tagPoint;
        public byte tagType;
        public int slot;
        public Vector3 position;
        public float yaw,pitch;
        public int buttons;
        public float inputAt,movedAt;
        // The newest input that counted. A guest never starts over, so this also holds after a reconnect.
        public int inputNumber;
        // Still loading the village. Nothing hurts them until their first input, or this moment.
        public float arriving;
        public double view=-1;
        public NightWatch survivor;
        public Transform model;
        public int kills,revives,health,score,shots;
        public float revive;
        public bool down,outOfPlay,packed,thrown,decoy;
        public bool previousThrown;
        public Vector3 spawn,fragPos,previousPos,lurePos;
        // Seeds left of their mussenvoer; zero while it is in the air.
        public float food;
        // On the bus, `seat` is the position within it.
        public bool riding;
        public Vector3 seat;
        public int respawns,gun,mod,pose,heads,downs,assists,ping;
        public float bleed,reload,melee;
        public byte weaponFlags;
        public bool unarmed;
        public WatchView.PartnerRig rig;
        // How fast the body on screen moves and turns.
        internal Vector3 drift;
        internal float spin;
        // Player against player: the side in a team match, the chosen weapons, the step in gun game.
        public int team,tier,bodyLife;
        internal NightWatch.Kit kit;
        public bool done;
        // 0 for a person. A bot is played by the host, and the number is its skill plus one.
        public int bot;
        public bool Bot=>bot>0;
        internal NightWatch.BotSkill Skill=>(NightWatch.BotSkill)Mathf.Clamp(bot-1,0,NightWatch.BotSkillNames.Length-1);
        internal NightWatch.Bot mind;
        // Who the others shoot at: every player on the host, everyone else on a guest.
        internal NightWatch.Walker body;
        internal void Rest()
        {
            if(model!=null) UnityEngine.Object.Destroy(model.gameObject);
            model=null;rig=null;survivor=null;body=null;mind=null;
            buttons=kills=revives=health=score=shots=respawns=heads=downs=assists=tier=bodyLife=0;
            down=outOfPlay=riding=previousThrown=thrown=decoy=packed=done=false;
            view=-1;revive=bleed=reload=melee=0;
        }
    }
    public readonly List<Member> people=new();
    public struct Chat { public bool announcement; public string name,text; public float time; }
    public readonly List<Chat> chat=new();
    public string status="",nickname="Survivor";
    public bool busy,live,host,playing;
    public int round=1,pvpHealth=NightWatch.PlayerHealth;
    public NightWatch.Difficulty level;
    public NightWatch.Contest mode;
    // What the host chose, and the area that this comes down to for the people who are here.
    public NightWatch.Battleground area,ground=NightWatch.Battleground.House;
    int turn;
    public bool OnlineAvailable=>!string.IsNullOrEmpty(Application.cloudProjectId);
    // The network forgets the number of a guest as soon as it stops, but the way back still needs it.
    ulong mine;
    public Member Local
    {
        get
        {
            if(net==null) return null;
            if(host || net.IsConnectedClient) mine=net.LocalClientId;
            return Find(mine);
        }
    }
    public Action start,closed,reopened;
    // Killer or 255, victim, weapon and headshot.
    public Action<int,int,int,bool> killed;
    public Action<NightWatch.Medal> honoured;
    internal const int Lunge=32768;
    internal const int Edges=527|1024|4096|Lunge;
    public Action<FastBufferReader> snapshot,detail;
    public Action<Vector3,NightWatch.Burn> blast;
    public Action<FastBufferReader> marks;
    // A bot has an id that no connection ever gets.
    const ulong BotIds=1ul<<48;
    public int Ping(ulong id)=>id==0 || id>=BotIds?0:(int)net.NetworkConfig.NetworkTransport.GetCurrentRtt(id);
    NetworkManager net;
    ISession session;
    (int round,NightWatch.Difficulty level,NightWatch.Contest mode) published=(-1,default,default);
    readonly List<Member> reserved=new();
    public Action<Member> returned;
    public Action checkpoint;
    public string matchId;
    string ticket,previousRoom="";
    // Protocol 45 carries the lobby handshake, the sparrow-round frame flags and the kind of a blast.
    // Protocol 46 adds the bus to the snapshots and the seat on it to the player input.
    // Protocol 48: the Klap v/d molenwiek joins the catalogue, and guests work out the flight of what it blows away.
    // Protocol 49: eight more guns in the catalogue.
    // Protocol 50: the room carries its difficulty.
    // Protocol 51: the room carries its mode, and players can fight each other.
    // Protocol 52: eight more guns in the catalogue.
    // Protocol 53: the snapshots carry the giant.
    // Protocol 54: hell mussen that fly, and mussenvoer that is eaten.
    // Protocol 56: the room carries the area for matches between players.
    // Protocol 57: players choose their own class, and throw flashbangs and smoke.
    // Protocol 58: medals and assists between players.
    // Protocol 59: the room says which players are bots.
    // Protocol 62: a 3x scope and a variable scope. 60 and 61 are taken by other work.
    // Protocol 63: the zombie farmer, his pigs and the push that throws a player back.
    // Protocol 64: the gun in the Pack-a-Punch, and hands that are empty meanwhile.
    // Protocol 67 carries spectator weapon state and shared pickup and nest notices.
    // Protocol 68 adds a second live grenade and distinguishes match notices from player chat.
    // Protocol 70 carries the third stop and route distance.
    // Protocol 71: the attacks and the ring of the giant run faster, which guests work out themselves.
    // Protocol 72: numbered input, snapshots that name their match and large ones in pieces.
    // Protocol 73: blood names the shooter, and wall marks carry more kinds of surface.
    // Protocol 74: side quests, player cards and gloves.
    // Protocol 75: the garage holds a place for the weapon box and the church a bell rope, which shifts the site indices.
    // It is also the first version with all of the work above together.
    // Protocol 76: the dead climb through real windows in the windmill, and there is new cover there and on the Blauwstraat.
    // Protocol 69 shifts supply site indices for the garage and hall wall buys.
    // Change the release independently so incompatible players can still receive
    // a human-readable refusal.
    internal Version build;
    internal Version required;
    internal bool versionUnknown;
    internal bool Mismatch=>required!=null || versionUnknown;
    internal bool attemptedOnline;
    internal int rejected;
    const string VersionReason="Oploo requires ";
    internal void ClearMismatch(){required=null;versionUnknown=false;status="";}
    void RefuseVersion(ulong id)
    {
        rejected++;
        net.DisconnectClient(id,VersionReason+build);
    }
    bool announced,wasOnline;
    float retryUntil;
    float retryAt;
    internal void AutoRetry(bool inLobby)
    {
        if(!inLobby || live || Migrating || Mismatch){retryAt=0;return;}
        if(retryAt==0 || !CanRetry || Time.realtimeSinceStartup<retryAt) return;
        retryAt=0;
        Retry();
    }
    internal void LostHost(string message)
    {
        // The connection of the host itself died. The others go on with the last copy, which keeps a seat.
        if(host && playing && !Migrating && Local!=null && Time.realtimeSinceStartup<homeUntil && !people[0].survivor.Finished)
        {
            backupToken=homeToken;
            MoveRoom(homeCode,-1,true);
            return;
        }
        bool reconnect=playing && !host && !Migrating && (!OplooSave.Scripted || testHostLoss);
        if(reconnect && backupCode!=null && Local?.survivor!=null && !Local.survivor.Finished)
        {
            MoveRoom(backupCode,backupSeat,true);
            return;
        }
        Leave(message);
        if(reconnect){retryAt=Time.realtimeSinceStartup+2;status="Connection lost. Reconnecting...";}
    }
    public bool CanRetry=>!live && !busy && previousRoom!="" && Time.realtimeSinceStartup<retryUntil;
    public void Retry()=>Connect(false,wasOnline,previousRoom);
    void ExpireSeats()
    {
        float now=Time.realtimeSinceStartup;
        reserved.RemoveAll(m=>m.expires<=now);
    }
    float deadline,frameDeadline,restartAt;
    internal ushort testProxyPort;
    // Tests in different lanes run beside each other on one PC without finding each other's rooms.
    static readonly int lane=TestLane();
    static ushort Port=>(ushort)(28964+2*lane);
    const string Channel="oploo1";
    public Member Find(ulong id)
    {
        foreach(var p in people) if(p.id==id) return p;
        return null;
    }
    static string Address()
    {
        foreach(var ip in Dns.GetHostAddresses(Dns.GetHostName()))
            if(ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                return ip.ToString();
        return "127.0.0.1";
    }
    // A guest names the room to join: its session id online, its address on the same network.
    public void Connect(bool create,bool online,string entry="")=>Connect(create,online,entry,0);
    async void Connect(bool create,bool online,string entry,float originalDeadline)
    {
        if(busy || live) return;
        busy=true;
        if(!Migrating){transfer="";resume=null;transferTicket=null;}
        ClearMismatch();
        build??=new Version(Application.version);
        attemptedOnline=online;
        host=create;
        StopScan();
        bool retry=!create && entry==previousRoom && wasOnline==online && Time.realtimeSinceStartup<retryUntil;
        if(!retry){ticket=string.IsNullOrEmpty(transferTicket)?Guid.NewGuid().ToString("N"):transferTicket;retryUntil=0;}
        if(create){matchId=Guid.NewGuid().ToString("N");previousRoom="";}
        status=create?"Creating room...":"Joining room...";
        try
        {
            nickname=Clean(nickname);
            string address="";
            if(!online)
            {
                if(create) address=Address();
                else
                {
                    if(!IPAddress.TryParse(entry,out var ip) || ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork)
                        throw new FormatException("Pick a room from the list.");
                    address=ip.ToString();
                }
            }
            else
            {
                if(!OnlineAvailable) throw new FormatException("Online rooms require a linked Unity project.");
                await EnsureOnline();
            }
            var go=new GameObject("Oploo co-op");
            net=go.AddComponent<NetworkManager>();
            var transport=go.AddComponent<UnityTransport>();
            net.NetworkConfig=new NetworkConfig{NetworkTransport=transport,EnableSceneManagement=false,
                AutoSpawnPlayerPrefabClientSide=false,TickRate=30,ProtocolVersion=76,ConnectionApproval=!online};
            if(!online)
            {
                if(host) net.ConnectionApprovalCallback=(request,response)=>{
                    // During a match the ticket decides who gets in. A returning guest's dead connection
                    // may still count here, so leave room for it until the transport times out.
                    response.Approved=net.ConnectedClientsIds.Count<(playing?16:8);
                    response.CreatePlayerObject=false;
                    response.Pending=false;
                    if(!response.Approved) response.Reason="Room full.";
                };
                // Keep initial joins and Relay on their normal timeouts. During
                // LAN recovery send several probes before using the backup.
                if(retry && Migrating) transport.ConnectTimeoutMS=500;
                if(!create && OplooSave.Scripted && testProxyPort!=0)
                    transport.SetConnectionData("127.0.0.1",testProxyPort);
                else transport.SetConnectionData(create?"127.0.0.1":address,Port,"0.0.0.0");
                if(!(create?net.StartHost():net.StartClient())) throw new InvalidOperationException("Network unavailable");
                if(create) StartBeacon();
            }
            else
            {
                if(create)
                {
                    // Public so the room shows up in the list, which is how players find it.
                    session=await MultiplayerService.Instance.CreateSessionAsync(
                        new SessionOptions{Name=Clean(nickname),MaxPlayers=8,IsPrivate=Probe!=null,
                            SessionProperties=RoomDetails()}.WithRelayNetwork());
                    published=(round,level,mode);
                }
                else
                {
                    try
                    {
                        session=await MultiplayerService.Instance.JoinSessionByIdAsync(entry);
                    }
                    catch(SessionException) when(retry)
                    {
                        session=await MultiplayerService.Instance.ReconnectToSessionAsync(entry);
                    }
                }
            }
            net.CustomMessagingManager.RegisterNamedMessageHandler(Channel,Receive);
            net.OnClientDisconnectCallback+=Disconnected;
            if(!host){previousRoom=entry;wasOnline=online;}
            live=true;announced=false;
            bool fastRetry=retry && Migrating && !online;
            float now=Time.realtimeSinceStartup;
            deadline=originalDeadline>0?originalDeadline:now+(fastRetry?5:15);
            restartAt=!online && !create && originalDeadline==0?now+(fastRetry?2.5f:6):0;
            if(host) people.Add(new Member{id=0,name=nickname,ready=true,rank=(int)OplooSave.Current.Rank,card=OplooSave.Current.CardCode});
            status=host?"Waiting for teammates...":"Connecting to host...";
            busy=false;
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Co-op connection: "+ex.GetType().Name+" "+ex.Message);
            busy=false;
            string reason=ex is FormatException?ex.Message:"Connection failed. Check your network.";
            if(ex is SessionException failure)
            {
                if(failure.Error==SessionError.SessionNotFound) reason="That room has closed.";
                if(failure.Error==SessionError.RateLimitExceeded) reason="Too many attempts. Wait a minute and retry.";
                if(failure.Message.IndexOf("full",StringComparison.OrdinalIgnoreCase)>=0) reason="Room full. All eight seats are taken.";
            }
            Leave(reason);
        }
    }
    System.Threading.Tasks.Task signingIn;
    // The room list and a button press can both ask for this, so they share one attempt.
    System.Threading.Tasks.Task EnsureOnline()
    {
        if(signingIn==null || signingIn.IsCompleted) signingIn=SignIn();
        return signingIn;
    }
    async System.Threading.Tasks.Task SignIn()
    {
        if(UnityServices.State!=ServicesInitializationState.Initialized)
        {
            var args=Environment.GetCommandLineArgs();
            int test=Array.IndexOf(args,"-oplooSquadTest");
            if(test<0) test=Array.IndexOf(args,"-oplooPresence");
            string profile=test>=0?"oplootest"+args[test+1]:"oploo";
            await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(profile));
        }
        if(!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }
    static int TestLane()
    {
        var args=Environment.GetCommandLineArgs();
        int at=Array.IndexOf(args,"-oplooLane");
        return OplooSave.Scripted && at>=0 && at+1<args.Length && int.TryParse(args[at+1],out int value)?Mathf.Clamp(value,0,50):0;
    }
    static string Clean(string value)
    {
        var b=new StringBuilder();
        foreach(char c in value) if(b.Length<16 && (char.IsLetterOrDigit(c) || c==' ' || c=='_')) b.Append(c);
        return b.ToString().Trim().Length==0?"Survivor":b.ToString().Trim();
    }
    public void Pump()
    {
        if(!live || busy) return;
        if(!net.IsListening){LostHost("Connection closed.");return;}
        AnswerQueries();
        if(host && playing && !Migrating && people.Count>0 && people[0].survivor.Finished && people.TrueForAll(m=>m.Bot || m.vote))
        {
            Reopen();
            foreach(var m in people) m.ready=true;
            if(people.Count==1 && mode==NightWatch.Contest.Zombies)
            {
                playing=true;
                start?.Invoke();
            }
            else Launch();
            return;
        }
        if(host && playing)
        {
            ExpireSeats();
            RefreshBackup();
            if(!Migrating && people.Count==1 && reserved.Count==0 && mode!=NightWatch.Contest.Zombies) Reopen();
        }
        // Keep checking even when gameplay input is paused. Allow extra
        // time for the first frame and leave completed matches alone.
        if(!host && playing && !Migrating && Time.realtimeSinceStartup>frameDeadline &&
            Local?.survivor!=null && !Local.survivor.Finished)
        {
            LostHost("Host stopped responding.");
            return;
        }
        if(host || Local!=null) return;
        if(Time.realtimeSinceStartup>deadline)
        {
            versionUnknown=announced;
            Leave("Host did not respond.");return;
        }
        if(announced) return;
        if(!net.IsConnectedClient)
        {
            if(restartAt>0 && Time.realtimeSinceStartup>=restartAt) RestartLanHandshake();
            return;
        }
        announced=true;
        // Legacy hosts ignore this new request rather than admitting an unchecked player.
        using var w=Packet(8);
        w.WriteValueSafe(build.Major);w.WriteValueSafe(build.Minor);w.WriteValueSafe(build.Build);
        deadline=Time.realtimeSinceStartup+8;
        w.WriteValueSafe(nickname);w.WriteValueSafe(ticket);w.WriteValueSafe((int)OplooSave.Current.Rank);w.WriteValueSafe(OplooSave.Current.CardCode);
        Send(0,w);
    }
    // A lost connection approval can leave the transport exchanging
    // heartbeats without admitting the client. Start once with a fresh
    // transport, before sending a seat ticket, within the original timeout.
    async void RestartLanHandshake()
    {
        busy=true;
        status="Retrying connection...";
        net.OnClientDisconnectCallback-=Disconnected;
        await StopNetwork();
        await Task.Yield();
        live=busy=false;
        if(!Application.exitCancellationToken.IsCancellationRequested)
            Connect(false,false,previousRoom,deadline);
    }

    internal void InterruptTestConnection()
    {
        if(host && OplooSave.Scripted) net.DisconnectClient(people.Find(m=>m.slot==1).id);
    }
    // Scripted check: the connection of the host dies under it, as it does without internet.
    internal void CutTestHost(){if(host && OplooSave.Scripted) net.Shutdown();}
    // Scripted check: the host misses one drop, as it does until the transport times out.
    internal bool missNextDrop;
    internal int takeovers;
    void Disconnected(ulong id)
    {
        if(!live) return;
        if(missNextDrop && host && OplooSave.Scripted){missNextDrop=false;return;}
        if(!host)
        {
            if(id==net.LocalClientId || !net.IsConnectedClient)
            {
                string reason=net.DisconnectReason??"";
                if(!playing && reason.StartsWith(VersionReason,StringComparison.Ordinal) &&
                    Version.TryParse(reason.Substring(VersionReason.Length),out var version) &&
                    version.Build>=0 && version.Revision<0 && version!=build) required=version;
                LostHost("Disconnected from host. "+reason);
            }
            return;
        }
        // The network reports the host itself last, once it has stopped. The host still needs its own
        // seat to find the match back, which the next Pump does.
        if(id==0) return;
        var p=Find(id);
        if(p==null) return;
        if(p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);
        people.Remove(p);
        // They are on their way to the next host.
        if(Migrating) return;
        if(playing && !people[0].survivor.Finished) Reserve(p);
        if(playing && people.Count>0) people[0].survivor.Players=people.Count;
        if(playing && people.Count==1 && reserved.Count==0 && mode!=NightWatch.Contest.Zombies){Reopen();return;}
        Roster();
    }
    void Reserve(Member p)
    {
        p.expires=Time.realtimeSinceStartup+120;
        p.buttons=0;p.revive=0;
        reserved.Add(p);
    }
    // A listen server cannot move its transport. Advertise the successor with a
    // unique room tag so the other guests can follow even across relay changes.
    string transfer="";
    public bool Migrating {get; private set;}
    public async void LeaveRoom()
    {
        if(busy || Migrating) return;
        var next=people.Find(p=>p.id!=0 && !p.Bot);
        if(host && live && next!=null)
        {
            Migrating=true;
            SendTransfer(next);
            // Everyone hangs up once they know where to go. A slow connection needs longer for that.
            float until=Time.realtimeSinceStartup+4;
            while(people.Exists(p=>p.id!=0 && !p.Bot) && Time.realtimeSinceStartup<until && net!=null && net.IsListening &&
                !Application.exitCancellationToken.IsCancellationRequested) await Task.Yield();
            Migrating=false;
        }
        Leave("",true);
    }
    async void MoveRoom(string key,int seat,bool recover=false)
    {
        Migrating=true;
        bool create=Local.slot==seat,online=attemptedOnline;
        int team=Local.team;
        string token=recover?backupToken:transferTicket;
        var continuation=create && !string.IsNullOrEmpty(token)?
            JsonUtility.FromJson<NightWatch.MatchCopy>(recover?backupJson:incoming.ToString()):null;
        incoming.Clear();
        var bots=people.FindAll(p=>p.Bot);
        var history=chat.ToArray();
        // Leave the network callback before shutting down its manager.
        await Task.Yield();
        if(live) Leave();
        Application.runInBackground=true;
        while(busy) await Task.Yield();
        await Task.Delay(recover?(online?2000:500):1300);
        if(recover && CanRetry && !Application.exitCancellationToken.IsCancellationRequested)
        {
            // A dropped guest should reclaim its seat before starting a replacement room.
            Retry();
            while(busy || live && Local==null) await Task.Yield();
            if(live || Mismatch)
            {
                Migrating=false;
                return;
            }
            await Task.Yield();
        }
        retryUntil=0;
        transferTicket=token;
        if(Application.exitCancellationToken.IsCancellationRequested) return;
        if(create)
        {
            transfer=key;
            resume=continuation;
            // The old host may still hold the port for a few seconds when it runs on the same PC.
            float giveUp=Time.realtimeSinceStartup+8;
            do
            {
                Connect(true,online);
                while(busy) await Task.Yield();
                if(live || online) break;
                await Task.Delay(500);
            }
            while(Time.realtimeSinceStartup<giveUp && !Application.exitCancellationToken.IsCancellationRequested);
            if(live)
            {
                Local.team=team;
                if(resume!=null) Local.slot=seat;
                foreach(var bot in bots)
                {
                    bot.Rest();
                    bot.id=BotIds+botCount++;
                    bot.ready=true;
                    people.Add(bot);
                }
                Roster();
                if(resume!=null)
                {
                    // Nobody has to wait for the old host, and who is late finds their seat kept.
                    int expected=resume.seats.FindAll(s=>!s.host).Count;
                    float deadline=Time.realtimeSinceStartup+(online?30:20);
                    while(live && people.FindAll(p=>resume.seats.Exists(s=>s.slot==p.slot && !s.host)).Count<expected && Time.realtimeSinceStartup<deadline) await Task.Yield();
                    if(live && (mode==NightWatch.Contest.Zombies || people.Count>=2) && (mode!=NightWatch.Contest.Teams || people.Exists(m=>m.team!=Local.team)))
                    {
                        matchId=resume.match;
                        ground=(NightWatch.Battleground)resume.field;
                        // The missing players start along with the rest, so that their seats are complete.
                        var missing=new List<Member>();
                        foreach(var kept in resume.seats)
                            if(!people.Exists(p=>p.slot==kept.slot))
                                missing.Add(new Member{id=BotIds+botCount++,slot=kept.slot,team=kept.team,name=kept.name,ticket=kept.token,ready=true});
                        people.AddRange(missing);
                        playing=true;
                        start?.Invoke();
                        foreach(var p in missing)
                        {
                            if(p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);
                            p.model=null;p.rig=null;
                            people.Remove(p);
                            Reserve(p);
                        }
                        people[0].survivor.Players=people.Count;
                        Roster();
                    }
                    else if(live) status="Too few players returned to resume.";
                    resume=null;
                }
            }
        }
        else
        {
            float until=Time.realtimeSinceStartup+(recover?75:45);
            while(!live && Time.realtimeSinceStartup<until)
            {
                if(Application.exitCancellationToken.IsCancellationRequested) return;
                Scan(online);
                var room=rooms.Find(r=>r.transfer==key);
                if(!string.IsNullOrEmpty(room.id))
                {
                    Connect(false,online,room.id);
                    while(busy || live && Local==null) await Task.Yield();
                }
                await Task.Delay(100);
            }
            if(live && Local.team!=team) SwitchTeam();
        }
        transferTicket=null;
        if(live) chat.InsertRange(0,history);
        else status="Could not transfer the room. Check the room list.";
        Migrating=false;
    }
    public async void Leave(string reason="",bool drainGuests=false)
    {
        if(busy) return;
        if(playing)
        {
            checkpoint?.Invoke();
            if(!host) retryUntil=Time.realtimeSinceStartup+120;
            homeUntil=0;
        }
        ClearBackup();
        reserved.Clear();
        StopBeacon();Forget();chat.Clear();
        live=playing=false;
        busy=true;
        status=reason;
        foreach(var p in people) if(p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);
        people.Clear();
        closed?.Invoke();
        if(net!=null) net.OnClientDisconnectCallback-=Disconnected;
        if(session!=null)
        {
            try
            {
                // Transport disconnects arrive before the service finishes removing guests.
                // Let their leave requests complete before deleting the empty room.
                if(drainGuests && host)
                {
                    float deadline=Time.realtimeSinceStartup+2;
                    while(session.PlayerCount>1 && Time.realtimeSinceStartup<deadline && !Application.exitCancellationToken.IsCancellationRequested)
                        await System.Threading.Tasks.Task.Yield();
                }
                if(host && session.IsHost) await session.AsHost().DeleteAsync();
                else await session.LeaveAsync();
            }
            catch(SessionException e) when(e.Error==SessionError.SessionNotFound || e.Error==SessionError.SessionDeleted) {}
            catch(Exception e){Debug.LogWarning("Unable to close online room: "+e.Message);}
            session=null;
        }
        await StopNetwork();
        host=busy=false;
    }
    async Task StopNetwork()
    {
        if(net==null) return;
        if(net.IsListening && !net.ShutdownInProgress) net.Shutdown();
        while(net!=null && net.ShutdownInProgress) await Task.Yield();
        if(net!=null) UnityEngine.Object.Destroy(net.gameObject);
        net=null;
    }
    // A team match needs somebody on both sides.
    public bool Lopsided=>mode==NightWatch.Contest.Teams && !(people.Exists(p=>p.team==0) && people.Exists(p=>p.team==1));
    public bool CanStart=>host && live && !playing && people.Count>=2 && !Lopsided && people.TrueForAll(p=>p.ready);
    int SmallTeam()
    {
        int lead=0;
        foreach(var p in people) lead+=p.team==0?1:-1;
        return lead>0?1:0;
    }
    public void SwitchTeam()
    {
        if(!live || playing || Local==null) return;
        if(!host){using var w=Packet(13);Send(0,w);return;}
        Local.team=1-Local.team;
        Roster();
    }
    int FreeSlot()
    {
        int slot=0;
        while(people.Exists(p=>p.slot==slot) || reserved.Exists(p=>p.slot==slot)) slot++;
        return slot;
    }
    ulong botCount;
    // The next bot is as good as the one that was chosen last.
    NightWatch.BotSkill botSkill=NightWatch.BotSkill.Normal;
    bool Arranging=>host && live && !playing;
    public void AddBot()
    {
        if(!Arranging || people.Count>=8) return;
        var names=NightWatch.BotNames;
        int pick=UnityEngine.Random.Range(0,names.Length);
        while(people.Exists(p=>p.name=="Bot "+names[pick])) pick=(pick+1)%names.Length;
        people.Add(new Member{id=BotIds+botCount++,name="Bot "+names[pick],slot=FreeSlot(),team=SmallTeam(),ready=true,bot=(int)botSkill+1});
        Roster();
    }
    public void RemoveBot(Member p)
    {
        if(!Arranging || p==null || !p.Bot) return;
        people.Remove(p);
        Roster();
    }
    public void StepSkill(Member p)
    {
        if(!Arranging || p==null || !p.Bot) return;
        p.bot=p.bot%NightWatch.BotSkillNames.Length+1;
        botSkill=p.Skill;
        Roster();
    }
    public void SwitchBot(Member p)
    {
        if(!Arranging || p==null || !p.Bot) return;
        p.team=1-p.team;
        Roster();
    }
    public void SendKit(NightWatch.Kit kit)
    {
        using var w=Packet(11);
        static byte Place(NightWatch.Gear gun)=>(byte)Array.IndexOf(NightWatch.Catalogue,gun);
        w.WriteValueSafe(Place(kit.Main));w.WriteValueSafe((byte)kit.MainMod);
        w.WriteValueSafe(Place(kit.Side));w.WriteValueSafe((byte)kit.SideMod);
        w.WriteValueSafe((byte)kit.First);w.WriteValueSafe((byte)kit.Second);w.WriteValueSafe((byte)kit.Perks);
        Send(0,w);
    }
    public void SendKill(int killer,int victim,int weapon,bool head)
    {
        using var w=Packet(12);
        w.WriteValueSafe((byte)killer);w.WriteValueSafe((byte)victim);w.WriteValueSafe((byte)weapon);w.WriteValueSafe(head);
        foreach(var p in people) if(p.id!=0) Send(p.id,w);
    }
    public void SendMedal(ulong id,NightWatch.Medal medal)
    {
        using var w=Packet(14);
        w.WriteValueSafe((byte)medal);
        Send(id,w);
    }
    // After a match the same people can play again in the same room.
    public void Reopen()
    {
        if(!host || !live || !playing) return;
        checkpoint?.Invoke();
        playing=false;
        chat.RemoveAll(line=>line.announcement);
        turn++;
        reserved.Clear();
        matchId=Guid.NewGuid().ToString("N");
        foreach(var p in people){p.Rest();p.vote=false;p.taggedUntil=0;p.ready=p.id==0 || p.Bot;}
        status="Waiting for teammates...";
        reopened?.Invoke();
        Roster();
    }
    public void Rename()
    {
        if(!live || playing || Local==null) return;
        nickname=Clean(nickname);
        if(nickname==Local.name) return;
        if(host){Local.name=nickname;Roster();return;}
        using var w=Packet(15);
        w.WriteValueSafe(nickname);
        Send(0,w);
    }
    public void Ready()
    {
        if(!live || playing || host || Local==null) return;
        using var w=Packet(2);w.WriteValueSafe(!Local.ready);Send(0,w);
    }
    public void Launch()
    {
        if(!CanStart) return;
        Settle();
        playing=true;
        // The service must accept returning connections. Gameplay admission is checked by ticket.
        start?.Invoke();
        Roster();
    }
    // For the row in the room: "Church", or "Automatic: Church" when the host leaves it open.
    public string AreaName=>(area==NightWatch.Battleground.Auto?"Automatic: ":"")+NightWatch.ArenaOf(ground).Name;
    public void StepArea(int way)
    {
        if(!host || playing) return;
        area=(NightWatch.Battleground)(((int)area+way+NightWatch.GroundCount)%NightWatch.GroundCount);
        Roster();
    }
    void Settle(){if(host && !playing) ground=NightWatch.PickGround(area,people.Count,turn);}
    public void Roster()
    {
        if(!playing || backupRoster.Count!=people.Count || !backupRoster.TrueForAll(people.Contains))
            ClearBackup();
        Settle();
        if(host && session!=null && published!=(round,level,mode)){published=(round,level,mode);PublishRoom();}
        using var w=Packet(3);
        w.WriteValueSafe(playing);w.WriteValueSafe(round);w.WriteValueSafe((sbyte)level);w.WriteValueSafe((byte)mode);w.WriteValueSafe((byte)area);w.WriteValueSafe((byte)ground);w.WriteValueSafe(matchId);w.WriteValueSafe(people.Count);
        foreach(var p in people)
        {
            w.WriteValueSafe(p.id);w.WriteValueSafe(p.slot);w.WriteValueSafe(p.name);w.WriteValueSafe(p.ready);w.WriteValueSafe(p.position);w.WriteValueSafe(p.respawns);w.WriteValueSafe((byte)p.team);w.WriteValueSafe((byte)p.bot);w.WriteValueSafe(p.afk);w.WriteValueSafe(p.rank);w.WriteValueSafe(p.card);
        }
        w.WriteValueSafe((byte)pvpHealth);
        foreach(var p in people) if(p.id!=0) Send(p.id,w);
    }
    Dictionary<string,SessionProperty> RoomDetails()=>new(){
        ["transfer"]=new SessionProperty(transfer==""?"-":transfer),
        ["v"]=new SessionProperty(Application.version),
        ["round"]=new SessionProperty(round.ToString()),
        ["level"]=new SessionProperty(NightWatch.LevelName(level)),
        ["mode"]=new SessionProperty(mode==NightWatch.Contest.Zombies?"":NightWatch.ContestNames[(int)mode])};
    async void PublishRoom()
    {
        try
        {
            if(session==null || !session.IsHost) return;
            var hostSession=session.AsHost();
            hostSession.SetProperties(RoomDetails());
            await hostSession.SavePropertiesAsync();
        }
        catch(Exception e){Debug.LogWarning("Room details: "+e.Message);}
    }
    internal static void Arrive(Member p)
    {
        p.inputAt=p.movedAt=Time.realtimeSinceStartup;
        p.arriving=p.inputAt+20;
    }
    // Text chat: clients send to the host, the host relays to everyone else.
    public void Say(string text)=>SendChat(Local,text,false);
    internal void SayAs(Member author,string text)=>SendChat(author,text,true);
    void SendChat(Member author,string text,bool announcement)
    {
        text=CleanLine(text,120);
        if(!live || text.Length==0 || announcement && !playing) return;
        var line=new Chat{announcement=announcement,name=author?.name??Clean(nickname),text=text,time=Time.unscaledTime};
        PushChat(line);
        using var w=Packet(9);
        w.WriteValueSafe(line.name);w.WriteValueSafe(line.text);w.WriteValueSafe(announcement);
        if(host){foreach(var m in people) if(m.id!=0) Send(m.id,w);}
        else Send(0,w);
    }
    static string CleanLine(string value,int max)
    {
        if(string.IsNullOrEmpty(value)) return "";
        var text=new System.Text.StringBuilder(max);
        foreach(char c in value.Trim())
        {
            if(text.Length>=max) break;
            if(!char.IsControl(c)) text.Append(c);
        }
        return text.ToString().Trim();
    }
    void PushChat(Chat line)
    {
        if(line.text.Length==0) return;
        chat.Add(line);
        if(chat.Count>40) chat.RemoveAt(0);
    }
    public static FastBufferWriter Packet(byte kind)
    {
        var w=new FastBufferWriter(1200,Allocator.Temp,8192);
        w.WriteValueSafe(kind);
        return w;
    }
    public void Send(ulong id,FastBufferWriter w,bool frame=false)
    {
        // Nothing to send with once the connection has died.
        if(id>=BotIds || net.CustomMessagingManager==null) return;
        bool fits=w.Length<=Datagram;
        // One lost packet may not hold up the frames after it, so large ones go out in loose pieces.
        if(frame && !fits){SendPieces(id,w);return;}
        net.CustomMessagingManager.SendNamedMessage(Channel,id,w,frame?NetworkDelivery.UnreliableSequenced:
            fits?NetworkDelivery.ReliableSequenced:NetworkDelivery.ReliableFragmentedSequenced);
    }
    // What fits in one packet next to the headers.
    const int Datagram=1230,Piece=1100,MostPieces=8;
    ushort cutNumber,joinNumber;
    int joined,joinedBytes;
    byte[] pieces;
    void SendPieces(ulong id,FastBufferWriter w)
    {
        byte[] whole=w.ToArray();
        int count=(whole.Length+Piece-1)/Piece;
        cutNumber++;
        for(int i=0;i<count;i++)
        {
            int size=Math.Min(Piece,whole.Length-i*Piece);
            using var part=Packet(20);
            part.WriteValueSafe(cutNumber);part.WriteValueSafe((byte)i);part.WriteValueSafe((byte)count);part.WriteValueSafe((ushort)size);
            part.WriteBytesSafe(whole,size,i*Piece);
            net.CustomMessagingManager.SendNamedMessage(Channel,id,part,NetworkDelivery.UnreliableSequenced);
        }
    }
    // The pieces arrive in order or not at all. With one missing, the next frame takes over.
    void ReceivePiece(ulong sender,FastBufferReader r)
    {
        r.ReadValueSafe(out ushort number);r.ReadValueSafe(out byte index);r.ReadValueSafe(out byte count);r.ReadValueSafe(out ushort size);
        if(size>Piece || count>MostPieces || index>=count) return;
        if(index==0){joinNumber=number;joined=joinedBytes=0;}
        else if(number!=joinNumber || index!=joined) return;
        pieces??=new byte[Piece*MostPieces];
        r.ReadBytesSafe(ref pieces,size,joinedBytes);
        joined++;joinedBytes+=size;
        if(joined<count) return;
        joined=MostPieces;
        using var whole=new FastBufferReader(pieces,Allocator.Temp,joinedBytes);
        Receive(sender,whole);
    }
    // Snapshots of an earlier match can still be on their way when the next one starts.
    internal ushort MatchTag
    {
        get
        {
            if(!Guid.TryParse(matchId,out var id)) return 0;
            var bytes=id.ToByteArray();
            return (ushort)(bytes[0]|bytes[1]<<8);
        }
    }
    void Receive(ulong sender,FastBufferReader r)
    {
        if(!live || !host && sender!=0) return;
        r.ReadValueSafe(out byte kind);
        if(kind==17){ReadSignal(sender,r);return;}
        if(kind==20 && !host){ReceivePiece(sender,r);return;}
        if(kind==19 && !host){ReceiveBackup(r);return;}
        if(kind==18){ReceiveTransfer(sender,r);return;}
        if(host)
        {
            var p=Find(sender);
            if(kind==1 && p==null){RefuseVersion(sender);return;}
            if(kind==8 && p==null)
            {
                if(!r.TryBeginRead(12)){net.DisconnectClient(sender);return;}
                r.ReadValueSafe(out int major);r.ReadValueSafe(out int minor);r.ReadValueSafe(out int patch);
                if(major!=build.Major || minor!=build.Minor || patch!=build.Build)
                {RefuseVersion(sender);return;}
                r.ReadValueSafe(out string title);r.ReadValueSafe(out string key);
                r.ReadValueSafe(out int rank);rank=Mathf.Clamp(rank,1,99999);r.ReadValueSafe(out int card);
                if(playing)
                {
                    ExpireSeats();
                    // A guest can return before the transport notices the old connection is dead.
                    // The private ticket proves it is the same player, so free the seat now.
                    var stale=people.Find(m=>m.id!=0 && m.ticket==key);
                    if(stale!=null && !people[0].survivor.Finished)
                    {
                        takeovers++;missNextDrop=false;
                        ulong old=stale.id;
                        Disconnected(old);
                        if(net.ConnectedClients.ContainsKey(old)) net.DisconnectClient(old);
                    }
                    var seat=reserved.Find(m=>m.ticket==key);
                    if(seat==null && mode==NightWatch.Contest.Zombies && !people[0].survivor.Finished &&
                        people.Count+reserved.Count<8 && Guid.TryParseExact(key,"N",out _))
                        seat=new Member{name=Clean(title),slot=FreeSlot(),ticket=key,ready=true};
                    if(seat==null || people[0].survivor.Finished){net.DisconnectClient(sender,"No reserved seat for this player.");return;}
                    reserved.Remove(seat);
                    seat.rank=rank;seat.card=card;seat.id=sender;Arrive(seat);
                    people.Add(seat);
                    returned(seat);
                    Roster();
                    return;
                }
                bool known=Guid.TryParseExact(key,"N",out _) && !people.Exists(m=>m.ticket==key);
                if(resume!=null)
                {
                    var saved=resume.seats.Find(m=>m.token==key);
                    if(!known || saved==null || people.Exists(m=>m.slot==saved.slot)){net.DisconnectClient(sender);return;}
                    people.Add(new Member{id=sender,rank=rank,card=card,name=Clean(title),slot=saved.slot,ticket=key,team=saved.team,ready=true});
                    Roster();
                    return;
                }
                // A person goes before a bot.
                if(known && people.Count>=8) people.Remove(people.FindLast(m=>m.Bot));
                if(people.Count>=8 || !known){net.DisconnectClient(sender);return;}
                people.Add(new Member{id=sender,rank=rank,card=card,name=Clean(title),slot=FreeSlot(),ticket=key,team=SmallTeam()});
                Roster();
            }
            else if(kind==9 && p!=null)
            {
                r.ReadValueSafe(out string ignored);r.ReadValueSafe(out string text);
                text=CleanLine(text,120);
                if(text.Length==0) return;
                var line=new Chat{name=p.name,text=text,time=Time.unscaledTime};
                PushChat(line);
                using var relay=Packet(9);
                relay.WriteValueSafe(line.name);relay.WriteValueSafe(line.text);relay.WriteValueSafe(false);
                foreach(var m in people) if(m.id!=sender && m.id!=0) Send(m.id,relay);
            }
            else if(kind==15 && !playing && p!=null)
            {
                r.ReadValueSafe(out string requested);
                p.name=Clean(requested);
                Roster();
            }
            else if(kind==2 && !playing && p!=null){r.ReadValueSafe(out p.ready);Roster();}
            else if(kind==13 && !playing && p!=null){p.team=1-p.team;Roster();}
            else if(kind==11 && playing && p!=null)
            {
                if(!r.TryBeginRead(7)) return;
                static NightWatch.Gear Named(byte place)=>place<NightWatch.Catalogue.Length?NightWatch.Catalogue[place]:null;
                r.ReadValueSafe(out byte main);r.ReadValueSafe(out byte mainMod);
                r.ReadValueSafe(out byte side);r.ReadValueSafe(out byte sideMod);
                r.ReadValueSafe(out byte first);r.ReadValueSafe(out byte second);r.ReadValueSafe(out byte perks);
                // The host checks it, so nobody can bring what the class page does not offer.
                if(p.survivor.Versus) people[0].survivor.ChooseKit(p,new NightWatch.Kit{Main=Named(main),MainMod=(NightWatch.Mod)mainMod,
                    Side=Named(side),SideMod=(NightWatch.Mod)sideMod,First=(NightWatch.Throw)first,Second=(NightWatch.Throw)second,Perks=perks});
            }
            else if(kind==4 && playing && p!=null)
            {
                r.ReadValueSafe(out int number);
                r.ReadValueSafe(out Vector3 pos);r.ReadValueSafe(out float yaw);r.ReadValueSafe(out float pitch);r.ReadValueSafe(out int keys);
                r.ReadValueSafe(out ushort life);
                double view=-1;
                if(r.Position<r.Length) r.ReadValueSafe(out view);
                if(p.survivor.Out || life!=p.respawns) return;
                if(r.Position<r.Length)
                {
                    r.ReadValueSafe(out bool riding);
                    if(riding)
                    {
                        r.ReadValueSafe(out Vector3 seat);
                        if(!Shuttle.Inside(seat)) return;
                        pos=p.survivor.bus.Now.World(seat);
                    }
                }
                if(!float.IsFinite(yaw) || !float.IsFinite(pitch) || !(pos.sqrMagnitude<100000)) return;
                float now=Time.realtimeSinceStartup;
                p.arriving=0;
                if(number<=p.inputNumber)
                {
                    // A click that had to be sent again arrives after newer input. It still counts, and
                    // goes where it was aimed, but the player does not step back.
                    if((keys&Edges)==0) return;
                    p.yaw=yaw;p.pitch=Mathf.Clamp(pitch,-85,66);
                    p.buttons|=keys&Edges;
                    p.view=double.IsFinite(view)?view:-1;
                    return;
                }
                p.inputNumber=number;
                // Nobody gets a head start.
                if(p.survivor.Waiting) pos=p.position;
                // Measured from the last step that counted, so a walk through a gap in the connection is made up.
                if((pos-p.position).magnitude<=.55f+9*Mathf.Clamp(now-p.movedAt,0,3)){p.position=pos;p.movedAt=now;}
                p.yaw=yaw;p.pitch=Mathf.Clamp(pitch,-85,66);
                p.buttons=(p.buttons&Edges)|keys;p.inputAt=now;
                p.view=double.IsFinite(view)?view:-1;
            }
            return;
        }
        if(kind==16 && Local!=null && !Migrating)
        {
            r.ReadValueSafe(out string key);
            r.ReadValueSafe(out byte seat);
            r.ReadValueSafe(out transferTicket);
            MoveRoom(key,seat);
            return;
        }
        if(kind==9)
        {
            r.ReadValueSafe(out string name);r.ReadValueSafe(out string text);
            r.ReadValueSafe(out bool announcement);
            if(announcement && !playing) return;
            PushChat(new Chat{announcement=announcement,name=Clean(name),text=CleanLine(text,120),time=Time.unscaledTime});
            return;
        }
        if(kind==6 && playing){detail?.Invoke(r);return;}
        if(kind==7 && playing){r.ReadValueSafe(out Vector3 point);r.ReadValueSafe(out byte burn);blast?.Invoke(point,(NightWatch.Burn)burn);return;}
        if(kind==12 && playing)
        {
            r.ReadValueSafe(out byte killer);r.ReadValueSafe(out byte victim);r.ReadValueSafe(out byte weapon);r.ReadValueSafe(out bool head);
            killed?.Invoke(killer,victim,weapon,head);
            return;
        }
        if(kind==14 && playing)
        {
            r.ReadValueSafe(out byte medal);
            if(medal<NightWatch.MedalNames.Length) honoured?.Invoke((NightWatch.Medal)medal);
            return;
        }
        if(kind==10 && playing){marks?.Invoke(r);return;}
        if(kind==5 && playing)
        {
            snapshot?.Invoke(r);
            frameDeadline=Time.realtimeSinceStartup+8;
            return;
        }
        if(kind!=3) return;
        r.ReadValueSafe(out bool play);r.ReadValueSafe(out round);
        r.ReadValueSafe(out sbyte hardness);level=(NightWatch.Difficulty)Mathf.Clamp(hardness,-1,0);
        r.ReadValueSafe(out byte contest);mode=(NightWatch.Contest)Mathf.Min(contest,NightWatch.ContestNames.Length-1);
        r.ReadValueSafe(out byte chosen);area=(NightWatch.Battleground)Mathf.Min(chosen,NightWatch.GroundCount-1);
        r.ReadValueSafe(out byte field);ground=(NightWatch.Battleground)Mathf.Clamp(field,1,NightWatch.GroundCount-1);
        if(playing && !play) checkpoint?.Invoke();
        string backupMatch=matchId;
        r.ReadValueSafe(out matchId);r.ReadValueSafe(out int count);
        // The host took everyone back to the room.
        bool reopen=playing && !play;
        if(reopen){chat.RemoveAll(line=>line.announcement);playing=false;retryUntil=0;foreach(var p in people){p.Rest();p.vote=false;p.taggedUntil=0;}}
        var members=new List<Member>();
        for(int i=0;i<count;i++)
        {
            r.ReadValueSafe(out ulong id);
            var p=Find(id)??new Member{id=id};
            r.ReadValueSafe(out p.slot);r.ReadValueSafe(out p.name);r.ReadValueSafe(out p.ready);
            r.ReadValueSafe(out Vector3 position);r.ReadValueSafe(out int life);r.ReadValueSafe(out byte side);p.team=side&1;r.ReadValueSafe(out byte bot);p.bot=bot;r.ReadValueSafe(out p.afk);r.ReadValueSafe(out p.rank);r.ReadValueSafe(out p.card);
            if(!playing || Find(id)==null){p.position=position;p.respawns=life;}
            members.Add(p);
        }
        foreach(var p in people) if(!members.Contains(p) && p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);
        if(playing) foreach(var p in members) if(Find(p.id)==null) returned(p);
        pvpHealth=NightWatch.PlayerHealth;
        if(r.Position<r.Length){r.ReadValueSafe(out byte hp);if(hp is 150 or 200) pvpHealth=hp;}
        if(!play || matchId!=backupMatch || people.Count!=members.Count || !people.TrueForAll(members.Contains))
            ClearBackup();
        people.Clear();people.AddRange(members);
        status="Connected";
        if(reopen) reopened?.Invoke();
        if(play && !playing){playing=true;frameDeadline=Time.realtimeSinceStartup+15;start?.Invoke();}
    }
}
