using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Unity.Services.Multiplayer;
using UnityEngine;

// The room list keeps itself up to date. Online rooms come from the session service.
// On the same network, a player looking for rooms calls out and every waiting host answers.
internal sealed partial class OplooParty
{
    internal struct Room
    {
        // What to join: the session id online, the host's address on the same network.
        public string id;
        public string key,transfer,name,version,level,mode,round;
        public int open;
        internal float seen;
    }
    public readonly List<Room> rooms=new();
    public bool roomsLoaded;
    public string listError="";
    const int DiscoveryPort=28965;
    const string Query="oploo?",Answer="oploo!";
    // The service allows one query a second for each player. Five leaves plenty of room,
    // also for two games on one PC, which sign in as the same player.
    const float OnlineEvery=5,LimitedEvery=20,LanEvery=2,LanForget=5;
    UdpClient finder,beacon;
    bool listOnline,querying;
    int onlineCount=-1;
    bool partialCount;
    public string Population=>!OnlineAvailable?"":onlineCount<0?"Online count unavailable":
        $"{onlineCount}{(partialCount?"+":"")} online in public rooms";
    public void CountPlayers()
    {
        if(OnlineAvailable && !busy && !querying && Time.realtimeSinceStartup>=nextOnline) QueryOnline();
    }
    float nextOnline,nextLan;
    string hostKey="";

    // Call every frame while the list is on screen.
    float refreshAfter;
    public bool Refreshing=>querying;
    public bool CanRefresh=>!busy && !live && !querying && Time.realtimeSinceStartup>=refreshAfter;
    public void RefreshRooms(bool online)
    {
        if(!CanRefresh) return;
        refreshAfter=Time.realtimeSinceStartup+2;
        if(online) nextOnline=0;
        else nextLan=0;
        Scan(online);
    }
    public void Scan(bool online)
    {
        if(busy || live) return;
        if(online!=listOnline) Forget();
        listOnline=online;
        if(!online) ScanNetwork();
        else if(OnlineAvailable && !querying && Time.realtimeSinceStartup>=nextOnline) QueryOnline();
    }
    public void StopScan()
    {
        finder?.Close();finder=null;
    }
    void Forget()
    {
        StopScan();
        rooms.Clear();roomsLoaded=false;listError="";nextLan=0;
    }

    async void QueryOnline()
    {
        querying=true;
        nextOnline=Time.realtimeSinceStartup+OnlineEvery;
        refreshAfter=Time.realtimeSinceStartup+2;
        try
        {
            await EnsureOnline();
            var result=await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions{Count=100});
            int population=0;
            foreach(var info in result.Sessions)
                if(info!=null && info.MaxPlayers==8 && info.Properties!=null &&
                    info.Properties.TryGetValue("v",out var version) && Version.TryParse(version?.Value,out _))
                    population+=info.MaxPlayers-info.AvailableSlots;
            onlineCount=population;
            partialCount=result.Sessions.Count==100;
            // The player may have hosted, joined or switched lists while this was on its way.
            if(!busy && !live && listOnline)
            {
                var found=new List<Room>();
                foreach(var info in result.Sessions)
                {
                    if(info==null || info.MaxPlayers!=8 || info.IsLocked || info.AvailableSlots<=0) continue;
                    string Read(string key)=>info.Properties!=null && info.Properties.TryGetValue(key,out var p) && p!=null?p.Value??"":"";
                    if(!Version.TryParse(Read("v"),out _)) continue;
                    found.Add(new Room{id=info.Id,key=info.Id,transfer=Read("transfer"),name=info.Name,version=Read("v"),
                        level=Read("level"),mode=Read("mode"),round=Read("round"),open=info.AvailableSlots});
                }
                Show(found);
                roomsLoaded=true;listError="";
            }
        }
        catch(Exception ex)
        {
            onlineCount=-1;
            Debug.LogWarning("Room list: "+ex.Message);
            bool limited=ex is SessionException failure && failure.Error==SessionError.RateLimitExceeded;
            if(limited) refreshAfter=nextOnline=Time.realtimeSinceStartup+LimitedEvery;
            if(listOnline) listError=limited?"The room service is busy. Trying again shortly.":"Could not load public rooms. Check your connection.";
        }
        querying=false;
    }

    // Rooms keep their places while the list updates, so a row does not move from under the
    // mouse. New rooms go at the end, and rooms on another game version after the rest.
    void Show(List<Room> found)
    {
        var next=new List<Room>();
        foreach(var old in rooms)
        {
            int at=found.FindIndex(r=>r.key==old.key);
            if(at<0) continue;
            next.Add(found[at]);found.RemoveAt(at);
        }
        found.Sort((a,b)=>b.open.CompareTo(a.open));
        next.AddRange(found);
        rooms.Clear();
        foreach(var r in next) if(r.version==Application.version) rooms.Add(r);
        foreach(var r in next) if(r.version!=Application.version) rooms.Add(r);
    }

    void ScanNetwork()
    {
        float now=Time.realtimeSinceStartup;
        try
        {
            if(finder==null)
            {
                finder=new UdpClient(0){EnableBroadcast=true};
                nextLan=0;
            }
            if(now>=nextLan)
            {
                // The first answers need a moment, so only the second round can say there is nothing.
                if(nextLan>0) roomsLoaded=true;
                nextLan=now+LanEvery;
                var query=Encoding.UTF8.GetBytes(Query);
                foreach(var target in Targets())
                {
                    try{finder.Send(query,query.Length,new IPEndPoint(target,DiscoveryPort));}
                    catch(SocketException){}
                }
                listError="";
            }
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Room list: "+ex.Message);
            listError="Could not search this network.";
            StopScan();
            return;
        }
        var found=new List<Room>(rooms);
        found.RemoveAll(r=>now-r.seen>LanForget);
        for(int i=0;i<32 && Next(finder,out var text,out var from);i++)
        {
            var f=text.Split('|');
            if(f.Length!=9 || f[0]!=Answer || !Version.TryParse(f[2],out _) || !int.TryParse(f[4],out int open) || open<=0) continue;
            var room=new Room{key=f[1],id=from.Address.ToString(),version=f[2],name=Clean(f[3]),open=Mathf.Min(open,7),
                round=f[5],level=f[6],mode=f[7],transfer=f[8],seen=now};
            int at=found.FindIndex(r=>r.key==room.key);
            if(at<0) found.Add(room);
            else
            {
                // A host on this PC answers twice. Keep the address that was heard first.
                room.id=found[at].id;
                found[at]=room;
            }
            roomsLoaded=true;
        }
        Show(found);
    }
    // Windows sends a plain broadcast out of one adapter only, so name each network too.
    static List<IPAddress> Targets()
    {
        var list=new List<IPAddress>{IPAddress.Broadcast,IPAddress.Loopback};
        try
        {
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if(adapter.OperationalStatus!=OperationalStatus.Up || adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
                foreach(var entry in adapter.GetIPProperties().UnicastAddresses)
                {
                    if(entry.Address.AddressFamily!=AddressFamily.InterNetwork || entry.IPv4Mask==null) continue;
                    var ip=entry.Address.GetAddressBytes();var mask=entry.IPv4Mask.GetAddressBytes();
                    for(int i=0;i<4;i++) ip[i]|=(byte)~mask[i];
                    list.Add(new IPAddress(ip));
                }
            }
        }
        catch(Exception){}
        return list;
    }
    static bool Next(UdpClient socket,out string text,out IPEndPoint from)
    {
        text="";from=new IPEndPoint(IPAddress.Any,0);
        try
        {
            if(socket.Available<=0) return false;
            var data=socket.Receive(ref from);
            if(data.Length<=200) text=Encoding.UTF8.GetString(data);
            return true;
        }
        catch(SocketException){return false;}
    }

    void StartBeacon()
    {
        hostKey=Guid.NewGuid().ToString("N");
        try
        {
            beacon=new UdpClient();
            beacon.Client.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);
            beacon.Client.Bind(new IPEndPoint(IPAddress.Any,DiscoveryPort));
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Room beacon: "+ex.Message);
            StopBeacon();
        }
    }
    void StopBeacon()
    {
        beacon?.Close();beacon=null;
    }
    // A host answers while the room is waiting and has a free seat.
    void AnswerQueries()
    {
        if(beacon==null) return;
        for(int i=0;i<16 && Next(beacon,out var text,out var from);i++)
        {
            if(text!=Query || playing && (mode!=NightWatch.Contest.Zombies || people[0].survivor.Finished) || people.Count+reserved.Count>=8) continue;
            var reply=Encoding.UTF8.GetBytes(string.Join("|",Answer,hostKey,Application.version,Clean(nickname),(8-people.Count-reserved.Count).ToString(),
                (playing?people[0].survivor.Round:round).ToString(),NightWatch.LevelName(level),mode==NightWatch.Contest.Zombies?"":NightWatch.ContestNames[(int)mode],transfer));
            try{beacon.Send(reply,reply.Length,from);}
            catch(SocketException){}
        }
    }
}
