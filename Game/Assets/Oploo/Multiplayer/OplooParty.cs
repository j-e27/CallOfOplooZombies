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

// One listen server owns membership and match transitions. The LAN option
// bypasses cloud sign-in but uses the same messages and simulation.
internal sealed class OplooParty
{
    internal sealed class Member
    {
        public ulong id;
        public string ticket;
        public float expires;
        public string name;
        public bool ready;
        public int slot;
        public Vector3 position;
        public float yaw,pitch;
        public int buttons;
        public float inputAt;
        public double view=-1;
        public NightWatch survivor;
        public Transform model;
        public int kills,revives,health,score,shots;
        public float revive;
        public bool down,outOfPlay,packed,thrown,decoy;
        public Vector3 spawn,fragPos,lurePos;
        // Seeds left of their mussenvoer; zero while it is in the air.
        public float food;
        // On the bus, `seat` is the position within it.
        public bool riding;
        public Vector3 seat;
        public int respawns,gun,mod,pose,heads,downs,assists,ping;
        public float bleed,reload,melee;
        public bool unarmed;
        public WatchView.PartnerRig rig;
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
            down=outOfPlay=riding=thrown=decoy=packed=done=false;
            view=-1;revive=bleed=reload=melee=0;
        }
    }
    public readonly List<Member> people=new();
    public readonly List<ISessionInfo> rooms=new();
    public struct Chat { public string name,text; public float time; }
    public readonly List<Chat> chat=new();
    public bool roomsLoaded;
    public string status="",code="",nickname="Survivor";
    public bool busy,browsing,live,host,playing;
    public int round=1;
    public NightWatch.Difficulty level;
    public NightWatch.Contest mode;
    // What the host chose, and the area that this comes down to for the people who are here.
    public NightWatch.Battleground area,ground=NightWatch.Battleground.House;
    int turn;
    public bool OnlineAvailable=>!string.IsNullOrEmpty(Application.cloudProjectId);
    public Member Local=>net==null?null:Find(net.LocalClientId);
    public Action start,closed,reopened;
    // Killer or 255, victim, weapon and headshot.
    public Action<int,int,int,bool> killed;
    public Action<NightWatch.Medal> honoured;
    internal const int Edges=527|1024|4096;
    public Action<FastBufferReader> snapshot,detail;
    public Action<Vector3,NightWatch.Burn> blast;
    public Action<FastBufferReader> marks;
    // A bot has an id that no connection ever gets.
    const ulong BotIds=1ul<<48;
    public int Ping(ulong id)=>id==0 || id>=BotIds?0:(int)net.NetworkConfig.NetworkTransport.GetCurrentRtt(id);
    NetworkManager net;
    ISession session;
    string joinById="";
    (int round,NightWatch.Difficulty level,NightWatch.Contest mode) published=(-1,default,default);
    readonly List<Member> reserved=new();
    public Action<Member> returned;
    public Action checkpoint;
    public string matchId;
    string ticket,previousRoom="",previousSession="";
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
    // Change the release independently so incompatible players can still receive
    // a human-readable refusal.
    internal Version build;
    internal Version required;
    internal bool versionUnknown;
    internal bool Mismatch=>required!=null || versionUnknown;
    internal string attemptedCode;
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
    public bool CanRetry=>!live && !busy && previousRoom!="" && Time.realtimeSinceStartup<retryUntil;
    public void Retry()=>Connect(false,wasOnline,previousRoom);
    void ExpireSeats()
    {
        float now=Time.realtimeSinceStartup;
        reserved.RemoveAll(m=>m.expires<=now);
    }
    float deadline;
    const ushort Port=28964;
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
    public async void Connect(bool create,bool online,string entry)
    {
        if(busy || live) return;
        busy=true;
        ClearMismatch();
        build??=new Version(Application.version);
        attemptedCode=entry.Trim();
        attemptedOnline=online;
        string viaId=joinById;joinById="";
        host=create;
        bool retry=!create && (entry==previousRoom || online && entry==previousSession) && wasOnline==online && Time.realtimeSinceStartup<retryUntil;
        if(!retry){ticket=Guid.NewGuid().ToString("N");retryUntil=0;}
        if(create){matchId=Guid.NewGuid().ToString("N");previousRoom="";}
        status=create?"Creating room...":"Joining room...";
        try
        {
            nickname=Clean(nickname);
            string pin="",address="";
            if(!online)
            {
                if(create)
                {
                    address=Address();
                    pin=Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();
                    code=address+"-"+pin;
                }
                else
                {
                    var pair=entry.Trim().Split('-');
                    if(pair.Length!=2 || !IPAddress.TryParse(pair[0],out var ip) || ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork || pair[1].Length!=8)
                        throw new FormatException("Enter the full LAN code, including the address.");
                    address=ip.ToString();pin=pair[1].ToUpperInvariant();
                    code=entry;
                }
            }
            else
            {
                if(!OnlineAvailable) throw new FormatException("Online rooms require a linked Unity project.");
                if(!create && viaId=="" && (string.IsNullOrWhiteSpace(entry) || entry.Contains("-")))
                    throw new FormatException("Enter an online room code, or choose Same network to use a LAN code.");
                await EnsureOnline();
            }
            var go=new GameObject("Oploo co-op");
            net=go.AddComponent<NetworkManager>();
            var transport=go.AddComponent<UnityTransport>();
            net.NetworkConfig=new NetworkConfig{NetworkTransport=transport,EnableSceneManagement=false,
                AutoSpawnPlayerPrefabClientSide=false,TickRate=30,ProtocolVersion=64,ConnectionApproval=!online};
            if(!online)
            {
                net.NetworkConfig.ConnectionData=Encoding.ASCII.GetBytes(pin);
                if(host) net.ConnectionApprovalCallback=(request,response)=>{
                    // During a match the ticket decides who gets in. A returning guest's dead connection
                    // may still count here, so leave room for it until the transport times out.
                    response.Approved=net.ConnectedClientsIds.Count<(playing?16:8) && Encoding.ASCII.GetString(request.Payload)==pin;
                    response.CreatePlayerObject=false;
                    response.Pending=false;
                    if(!response.Approved) response.Reason="Code incorrect or room full.";
                };
                transport.SetConnectionData(create?"127.0.0.1":address,Port,"0.0.0.0");
                if(!(create?net.StartHost():net.StartClient())) throw new InvalidOperationException("Network unavailable");
            }
            else
            {
                if(create)
                {
                    // Public so the room shows up in the browser; the invite code still works.
                    session=await MultiplayerService.Instance.CreateSessionAsync(
                        new SessionOptions{Name=Clean(nickname),MaxPlayers=8,IsPrivate=false,
                            SessionProperties=RoomDetails()}.WithRelayNetwork());
                    published=(round,level,mode);
                }
                else
                {
                    try
                    {
                        session=viaId!=""?await MultiplayerService.Instance.JoinSessionByIdAsync(viaId):
                            await MultiplayerService.Instance.JoinSessionByCodeAsync(entry.Trim().ToUpperInvariant());
                    }
                    catch(SessionException) when(retry && !string.IsNullOrEmpty(previousSession))
                    {
                        session=await MultiplayerService.Instance.ReconnectToSessionAsync(previousSession);
                    }
                }
                code=session.Code;
            }
            net.CustomMessagingManager.RegisterNamedMessageHandler(Channel,Receive);
            net.OnClientDisconnectCallback+=Disconnected;
            // A room picked from the browser arrives as a session id. Keep its code, which
            // still works after this player has left the session.
            if(!host){previousRoom=online?session.Code:entry;wasOnline=online;previousSession=session?.Id;}
            live=true;announced=false;
            deadline=Time.realtimeSinceStartup+15;
            if(host) people.Add(new Member{id=0,name=nickname,ready=true});
            status=host?"Waiting for teammates...":"Connecting to host...";
            busy=false;
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Co-op connection: "+ex.GetType().Name+" "+ex.Message);
            busy=false;
            string reason=ex is FormatException?ex.Message:"Connection failed. Check the code and network.";
            if(ex is SessionException failure)
            {
                if(failure.Error==SessionError.SessionNotFound) reason="Room not found. Check the code.";
                if(failure.Error==SessionError.RateLimitExceeded) reason="Too many attempts. Wait a minute and retry.";
                if(failure.Message.IndexOf("full",StringComparison.OrdinalIgnoreCase)>=0) reason="Room full. All eight seats are taken.";
            }
            Leave(reason);
        }
    }
    System.Threading.Tasks.Task EnsureOnline()
    {
        if(UnityServices.State!=ServicesInitializationState.Initialized)
        {
            var args=Environment.GetCommandLineArgs();
            int test=Array.IndexOf(args,"-oplooSquadTest");
            string profile=test>=0?"oplootest"+args[test+1]:"oploo";
            return InitializeThenSignIn(profile);
        }
        return AuthenticationService.Instance.IsSignedIn?System.Threading.Tasks.Task.CompletedTask:AuthenticationService.Instance.SignInAnonymouslyAsync();
    }
    async System.Threading.Tasks.Task InitializeThenSignIn(string profile)
    {
        await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(profile));
        if(!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }
    // Public room browser: sessions on the same game version with a free seat.
    public async void Browse()
    {
        if(busy || live) return;
        if(!OnlineAvailable){status="Online rooms require a linked Unity project.";return;}
        busy=browsing=true;
        status="Looking for public rooms...";
        rooms.Clear();
        try
        {
            await EnsureOnline();
            var result=await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions{Count=60});
            foreach(var info in result.Sessions)
            {
                if(info==null || info.MaxPlayers!=8 || info.IsLocked || info.AvailableSlots<=0) continue;
                if(!info.Properties.TryGetValue("v",out var version) || version==null || version.Value!=Application.version) continue;
                rooms.Add(info);
            }
            rooms.Sort((a,b)=>b.AvailableSlots!=a.AvailableSlots?b.AvailableSlots.CompareTo(a.AvailableSlots):b.LastUpdated.CompareTo(a.LastUpdated));
            roomsLoaded=true;
            status=rooms.Count==0?"No public rooms right now. Host one or join with a code.":"";
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Room browser: "+ex.Message);
            status="Could not load public rooms. Check your connection.";
        }
        busy=browsing=false;
    }
    public void JoinPublic(int index)
    {
        if(busy || live || index<0 || index>=rooms.Count) return;
        joinById=rooms[index].Id;
        Connect(false,true,rooms[index].Id);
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
        if(!net.IsListening){Leave("Connection closed.");return;}
        if(host && playing)
        {
            ExpireSeats();
            if(people.Count==1 && reserved.Count==0) Leave("Rejoin window closed.",true);
        }
        if(host || Local!=null) return;
        if(Time.realtimeSinceStartup>deadline)
        {
            versionUnknown=announced;
            Leave("Host did not respond. Check the room code.");return;
        }
        if(announced || !net.IsConnectedClient) return;
        announced=true;
        // Legacy hosts ignore this new request rather than admitting an unchecked player.
        using var w=Packet(8);
        w.WriteValueSafe(build.Major);w.WriteValueSafe(build.Minor);w.WriteValueSafe(build.Build);
        deadline=Time.realtimeSinceStartup+8;
        w.WriteValueSafe(nickname);w.WriteValueSafe(ticket);
        Send(0,w);
    }
    internal void InterruptTestConnection()
    {
        if(host && OplooSave.Scripted) net.DisconnectClient(people.Find(m=>m.slot==1).id);
    }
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
                Leave("Disconnected from host. "+reason);
            }
            return;
        }
        var p=Find(id);
        if(p==null) return;
        if(p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);
        people.Remove(p);
        if(playing && !people[0].survivor.Finished)
        {
            p.expires=Time.realtimeSinceStartup+120;
            p.buttons=0;p.revive=0;
            reserved.Add(p);
        }
        if(playing && people.Count>0) people[0].survivor.Players=people.Count;
        if(playing && people.Count==1 && reserved.Count==0){Leave("Last teammate left.",drainGuests:true);return;}
        Roster();
    }
    public async void Leave(string reason="",bool drainGuests=false)
    {
        if(busy) return;
        if(playing)
        {
            checkpoint?.Invoke();
            if(!host) retryUntil=Time.realtimeSinceStartup+120;
        }
        reserved.Clear();
        rooms.Clear();roomsLoaded=false;chat.Clear();
        live=playing=false;
        busy=true;
        status=reason;
        foreach(var p in people) if(p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);
        people.Clear();
        code="";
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
        if(net!=null)
        {
            if(net.IsListening && !net.ShutdownInProgress) net.Shutdown();
            while(net!=null && net.ShutdownInProgress) await System.Threading.Tasks.Task.Yield();
            if(net!=null) UnityEngine.Object.Destroy(net.gameObject);
            net=null;
        }
        host=busy=false;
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
        int slot=1;
        while(people.Exists(p=>p.slot==slot)) slot++;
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
    // After a match the same people can play again without a new code.
    public void Reopen()
    {
        if(!host || !live || !playing) return;
        playing=false;
        turn++;
        reserved.Clear();
        matchId=Guid.NewGuid().ToString("N");
        foreach(var p in people){p.Rest();p.ready=p.id==0 || p.Bot;}
        status="Waiting for teammates...";
        reopened?.Invoke();
        Roster();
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
        Settle();
        if(host && session!=null && published!=(round,level,mode)){published=(round,level,mode);PublishRoom();}
        using var w=Packet(3);
        w.WriteValueSafe(playing);w.WriteValueSafe(round);w.WriteValueSafe((sbyte)level);w.WriteValueSafe((byte)mode);w.WriteValueSafe((byte)area);w.WriteValueSafe((byte)ground);w.WriteValueSafe(matchId);w.WriteValueSafe(people.Count);
        foreach(var p in people)
        {
            w.WriteValueSafe(p.id);w.WriteValueSafe(p.slot);w.WriteValueSafe(p.name);w.WriteValueSafe(p.ready);w.WriteValueSafe(p.position);w.WriteValueSafe(p.respawns);w.WriteValueSafe((byte)p.team);w.WriteValueSafe((byte)p.bot);
        }
        foreach(var p in people) if(p.id!=0) Send(p.id,w);
    }
    Dictionary<string,SessionProperty> RoomDetails()=>new(){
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
    // Text chat: clients send to the host, the host relays to everyone else.
    public void Say(string text)
    {
        text=CleanLine(text,120);
        if(!live || text.Length==0) return;
        var line=new Chat{name=Local?.name??Clean(nickname),text=text,time=Time.unscaledTime};
        PushChat(line);
        using var w=Packet(9);
        w.WriteValueSafe(line.name);w.WriteValueSafe(line.text);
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
        if(id>=BotIds) return;
        net.CustomMessagingManager.SendNamedMessage(Channel,id,w,frame?
            NetworkDelivery.UnreliableSequenced:NetworkDelivery.ReliableSequenced);
    }
    void Receive(ulong sender,FastBufferReader r)
    {
        if(!live || !host && sender!=0) return;
        r.ReadValueSafe(out byte kind);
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
                    if(seat==null || people[0].survivor.Finished){net.DisconnectClient(sender,"No reserved seat for this player.");return;}
                    reserved.Remove(seat);
                    seat.id=sender;seat.inputAt=Time.realtimeSinceStartup;
                    people.Add(seat);
                    returned(seat);
                    Roster();
                    return;
                }
                bool known=Guid.TryParseExact(key,"N",out _) && !people.Exists(m=>m.ticket==key);
                // A person goes before a bot.
                if(known && people.Count>=8) people.Remove(people.FindLast(m=>m.Bot));
                if(people.Count>=8 || !known){net.DisconnectClient(sender);return;}
                people.Add(new Member{id=sender,name=Clean(title),slot=FreeSlot(),ticket=key,team=SmallTeam()});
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
                relay.WriteValueSafe(line.name);relay.WriteValueSafe(line.text);
                foreach(var m in people) if(m.id!=sender && m.id!=0) Send(m.id,relay);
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
                // Nobody gets a head start.
                if(p.survivor.Waiting) pos=p.position;
                if((pos-p.position).magnitude<=.55f+9*Mathf.Clamp(now-p.inputAt,0,1))
                    p.position=pos;
                p.yaw=yaw;p.pitch=Mathf.Clamp(pitch,-85,66);
                p.buttons=(p.buttons&Edges)|keys;p.inputAt=now;
                p.view=double.IsFinite(view)?view:-1;
            }
            return;
        }
        if(kind==9)
        {
            r.ReadValueSafe(out string name);r.ReadValueSafe(out string text);
            PushChat(new Chat{name=Clean(name),text=CleanLine(text,120),time=Time.unscaledTime});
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
        if(kind==5 && playing){snapshot?.Invoke(r);return;}
        if(kind!=3) return;
        r.ReadValueSafe(out bool play);r.ReadValueSafe(out round);
        r.ReadValueSafe(out sbyte hardness);level=(NightWatch.Difficulty)Mathf.Clamp(hardness,-1,0);
        r.ReadValueSafe(out byte contest);mode=(NightWatch.Contest)Mathf.Min(contest,NightWatch.ContestNames.Length-1);
        r.ReadValueSafe(out byte chosen);area=(NightWatch.Battleground)Mathf.Min(chosen,NightWatch.GroundCount-1);
        r.ReadValueSafe(out byte field);ground=(NightWatch.Battleground)Mathf.Clamp(field,1,NightWatch.GroundCount-1);
        r.ReadValueSafe(out matchId);r.ReadValueSafe(out int count);
        // The host took everyone back to the room.
        bool reopen=playing && !play;
        if(reopen){playing=false;retryUntil=0;foreach(var p in people) p.Rest();}
        var members=new List<Member>();
        for(int i=0;i<count;i++)
        {
            r.ReadValueSafe(out ulong id);
            var p=Find(id)??new Member{id=id};
            r.ReadValueSafe(out p.slot);r.ReadValueSafe(out p.name);r.ReadValueSafe(out p.ready);
            r.ReadValueSafe(out Vector3 position);r.ReadValueSafe(out int life);r.ReadValueSafe(out byte side);p.team=side&1;r.ReadValueSafe(out byte bot);p.bot=bot;
            if(!playing || Find(id)==null){p.position=position;p.respawns=life;}
            members.Add(p);
        }
        foreach(var p in people) if(!members.Contains(p) && p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);
        if(playing) foreach(var p in members) if(Find(p.id)==null) returned(p);
        people.Clear();people.AddRange(members);
        status="Connected";
        if(reopen) reopened?.Invoke();
        if(play && !playing){playing=true;start?.Invoke();}
    }
}
