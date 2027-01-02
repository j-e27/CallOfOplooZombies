using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

internal sealed partial class OplooParty
{
    // One locked seat per client, independent of sessions, transport and room membership.
    string PresenceName=>OplooSave.Scripted?"OplooProbe"+Probe:"OplooPresence1";
    internal string Probe;
    const int Slots=4;
    internal sealed class Peer
    {
        public string id,name,activity,version,key,entry,invite="";
        public int round,runs;
        public long kills,heads,rank,zombies,versus,kdaKills,deaths,assists;
        public bool combatStats;
        public SaveData.Card card;
        public bool unread,muted,here;
        public float invited;
        public readonly List<string> lines=new();
        public string Tag=>name+"  #"+id.Substring(0,Math.Min(5,id.Length));
        public bool Invited=>invite!="" && Time.realtimeSinceStartup<invited+90;
        public void Add(string line)
        {
            if(lines.Count>=16) lines.RemoveAt(0);
            lines.Add(line);
        }
    }

    public readonly List<Peer> players=new();
    // Only the latest public scores are cached. Never retain messages, invites or lobby keys.
    [Serializable]
    internal sealed class Score
    {
        public string id,name;
        public long round,level,kills,zombies,versus,kdaKills,deaths,assists;
        public bool combat;
        internal double Value(int category)=>category switch {
            0=>round,1=>kills,2=>level,3=>combat?zombies:-1,4=>combat?versus:-1,
            _=>combat && (kdaKills>0 || assists>0 || deaths>0)?((double)kdaKills+assists)/Math.Max(1,deaths):-1
        };
    }
    [Serializable] sealed class Scores {public List<Score> entries=new();}
    Scores history;
    const string ScoreKey="Oploo.PublicScores.1";
    internal List<Score> Standings
    {
        get
        {
            if(history==null)
            {
                history=new Scores();
                if(!OplooSave.Scripted && PlayerPrefs.HasKey(ScoreKey))
                {
                    try {JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(ScoreKey),history);}
                    catch(ArgumentException){history=new Scores();}
                }
                history.entries??=new();
                history.entries.RemoveAll(s=>s==null || string.IsNullOrEmpty(s.id) || string.IsNullOrEmpty(s.name));
            }
            return history.entries;
        }
    }
    void RememberScores()
    {
        if(OplooSave.Scripted) return;
        var entries=Standings;
        bool changed=entries.RemoveAll(s=>s.id==MyId)>0;
        foreach(var p in players)
        {
            int at=entries.FindIndex(s=>s.id==p.id);
            var prior=at<0?null:entries[at];
            if(prior!=null && prior.name==p.Tag && prior.round==p.round && prior.level==p.rank &&
                prior.kills==p.kills && prior.combat==p.combatStats && prior.zombies==p.zombies &&
                prior.versus==p.versus && prior.kdaKills==p.kdaKills && prior.deaths==p.deaths && prior.assists==p.assists) continue;
            if(at>=0) entries.RemoveAt(at);
            entries.Add(new Score{id=p.id,name=p.Tag,round=p.round,level=p.rank,kills=p.kills,
                combat=p.combatStats,zombies=p.zombies,versus=p.versus,kdaKills=p.kdaKills,deaths=p.deaths,assists=p.assists});
            changed=true;
        }
        if(!changed) return;
        if(entries.Count>1000) entries.RemoveRange(0,entries.Count-1000);
        PlayerPrefs.SetString(ScoreKey,JsonUtility.ToJson(history));
    }
    readonly Dictionary<string,Peer> contacts=new();
    readonly HashSet<string> received=new();
    readonly float[] sentAt=new float[Slots];
    RSACryptoServiceProvider inbox;
    string presenceId,publicKey,lastProfile,activity;
    bool sendingPresence,readingPresence,closing,posting;
    float heartbeatAt,countAt,postAt;
    int onlineCount=-1,sequence;
    public string socialStatus="";
    string MyId=>presenceId==null?"":AuthenticationService.Instance.PlayerId;
    public bool PopulationLoading=>onlineCount<0 && (readingPresence || sendingPresence || countAt==0 && (heartbeatAt==0 || presenceId!=null));
    public string Population=>!OnlineAvailable?"":PopulationLoading?"Players online":onlineCount<0?"Count unavailable":$"{onlineCount} online";
    public bool Unread=>players.Exists(p=>p.unread || p.Invited);
    public string InviteRoom=>live && attemptedOnline && session!=null && !busy && people.Count+reserved.Count<8 &&
        (!playing || mode==NightWatch.Contest.Zombies) ? session.Id : "";

    string Profile()
    {
        var save=OplooSave.Current;
        return string.Join("|",Clean(nickname),activity,Application.version,Math.Max(save.highestRound,save.coopRound),save.totalRuns,
            save.Kills,save.headshots+save.coopHeads+save.versusHeadshots,save.TotalLevel);
    }
    static DataObject Public(string value)=>new(DataObject.VisibilityOptions.Public,value);
    public void Presence(string state)
    {
        if(closing || !OnlineAvailable) return;
        activity=state;
        float now=Time.realtimeSinceStartup;
        if(!sendingPresence && !posting && now>=heartbeatAt) Heartbeat();
        if(presenceId!=null && !readingPresence && !querying && now>=countAt && now>=queryAfter) ReadPopulation();
    }

    async void Heartbeat()
    {
        sendingPresence=true;
        try
        {
            await EnsureOnline();
            if(closing) return;
            var service=LobbyService.Instance;
            string profile=Profile();
            var d=OplooSave.Current;
            string combat=string.Join("|",d.ZombieKills,d.versusKills,d.kdaKills,d.versusDeaths,d.versusAssists);
            string card=d.CardCode.ToString();
            string snapshot=profile+"|"+combat+"|"+card;
            if(presenceId==null)
            {
                if(inbox==null)
                {
                    var keys=await Task.Run(()=>{
                        var rsa=new RSACryptoServiceProvider(2048){PersistKeyInCsp=false};
                        return (rsa,Convert.ToBase64String(rsa.ExportParameters(false).Modulus));
                    });
                    if(closing){keys.Item1.Dispose();return;}
                    (inbox,publicKey)=keys;
                }
                var entry=await service.CreateLobbyAsync(PresenceName,1,new CreateLobbyOptions{IsLocked=true,
                    Data=new(){["profile"]=Public(profile),["combat"]=Public(combat),["card"]=Public(card),["key"]=Public(publicKey)}});
                presenceId=entry.Id;
                if(closing) StopPresence();
            }
            else if(snapshot!=lastProfile)
                await service.UpdateLobbyAsync(presenceId,new UpdateLobbyOptions{Data=new(){["profile"]=Public(profile),["combat"]=Public(combat),["card"]=Public(card)}});
            else await service.SendHeartbeatPingAsync(presenceId);
            lastProfile=snapshot;
            heartbeatAt=Time.realtimeSinceStartup+10;
        }
        catch(Exception ex)
        {
            if(ex is LobbyServiceException e && e.Reason==LobbyExceptionReason.LobbyNotFound) presenceId=null;
            if(presenceId==null) ClearPlayers();
            onlineCount=-1;
            heartbeatAt=Time.realtimeSinceStartup+(presenceId==null?20:6);
            Debug.LogWarning("Presence: "+ex.Message);
        }
        finally {sendingPresence=false;}
    }

    public async void StopPresence()
    {
        closing=true;
        inbox?.Dispose();
        inbox=null;
        if(presenceId==null) return;
        var id=presenceId;
        presenceId=null;
        try {await LobbyService.Instance.DeleteLobbyAsync(id);}
        catch(Exception ex){Debug.LogWarning("Presence cleanup: "+ex.Message);}
    }

    void ClearPlayers()
    {
        foreach(var peer in players) peer.here=false;
        players.Clear();
    }

    async void ReadPopulation()
    {
        readingPresence=true;
        try
        {
            var found=new Dictionary<string,Lobby>();
            var options=new QueryLobbiesOptions{Count=100,SampleResults=false,
                Filters=new(){new(QueryFilter.FieldOptions.Name,PresenceName,QueryFilter.OpOptions.EQ)}};
            while(!closing)
            {
                queryAfter=Time.realtimeSinceStartup+1.2f;
                var page=await LobbyService.Instance.QueryLobbiesAsync(options);
                foreach(var entry in page.Results)
                    if(entry.MaxPlayers==1 && entry.IsLocked && !string.IsNullOrEmpty(entry.HostId) &&
                        (!found.TryGetValue(entry.HostId,out var prior) || prior.Created<entry.Created))
                        found[entry.HostId]=entry;
                if(page.Results.Count<options.Count || string.IsNullOrEmpty(page.ContinuationToken)) break;
                options.ContinuationToken=page.ContinuationToken;
                await Task.Delay(1200);
            }
            if(closing) return;
            found.Remove(MyId);
            onlineCount=1+found.Count;
            ClearPlayers();
            var active=new HashSet<string>();
            foreach(var entry in found.Values) ReadEntry(entry,active);
            RememberScores();
            received.IntersectWith(active);
            players.Sort((a,b)=>string.CompareOrdinal(a.Tag,b.Tag));
            countAt=Time.realtimeSinceStartup+OnlineEvery;
        }
        catch(Exception ex)
        {
            onlineCount=-1;
            ClearPlayers();
            countAt=Time.realtimeSinceStartup+LimitedEvery;
            Debug.LogWarning("Online count: "+ex.Message);
        }
        finally {readingPresence=false;}
    }

    void ReadEntry(Lobby entry,HashSet<string> active)
    {
        string Read(string field)=>entry.Data!=null && entry.Data.TryGetValue(field,out var data)?data?.Value??"":"";
        var fields=Read("profile").Split('|');
        if(fields.Length!=8) return;
        if(!contacts.TryGetValue(entry.HostId,out var p)) contacts[entry.HostId]=p=new Peer{id=entry.HostId};
        if(p.entry!=entry.Id) p.invite="";
        p.here=true;
        p.entry=entry.Id;
        p.key=Read("key");
        p.name=Clean(fields[0]);
        p.activity=Clean(fields[1]);
        p.version=Version.TryParse(fields[2],out var version)?version.ToString():"Unknown";
        int.TryParse(fields[3],out p.round);
        int.TryParse(fields[4],out p.runs);
        long.TryParse(fields[5],out p.kills);
        long.TryParse(fields[6],out p.heads);
        long.TryParse(fields[7],out p.rank);
        p.card=new SaveData.Card(int.TryParse(Read("card"),out int code)?code:0);
        // The original eight-field profile stays readable by older clients.
        var combat=Read("combat").Split('|');
        p.combatStats=combat.Length==5 && long.TryParse(combat[0],out p.zombies) &&
            long.TryParse(combat[1],out p.versus) && long.TryParse(combat[2],out p.kdaKills) &&
            long.TryParse(combat[3],out p.deaths) && long.TryParse(combat[4],out p.assists) &&
            p.zombies>=0 && p.versus>=0 && p.kdaKills>=0 && p.kdaKills<=p.versus && p.deaths>=0 && p.assists>=0;
        players.Add(p);
        var notes=new List<(int order,string body)>();
        for(int i=0;i<Slots;i++)
        {
            var parts=Read("note"+i).Split('|');
            if(parts.Length!=3 || parts[0]!=presenceId || !int.TryParse(parts[1],out int order)) continue;
            string token=p.entry+"|"+order;
            active.Add(token);
            if(!received.Add(token) || p.muted) continue;
            try
            {
                // Check the sender against the service-owned lobby ID, so another
                // account cannot repost ciphertext under a different name.
                var text=Encoding.UTF8.GetString(inbox.Decrypt(Convert.FromBase64String(parts[2]),true));
                string prefix=token+"|";
                if(text.StartsWith(prefix,StringComparison.Ordinal)) notes.Add((order,text.Substring(prefix.Length)));
            }
            catch(FormatException){}
            catch(CryptographicException){}
        }
        notes.Sort((a,b)=>a.order.CompareTo(b.order));
        foreach(var note in notes)
        {
            if(note.body.Length<2) continue;
            var value=note.body.Substring(1);
            if(note.body[0]=='I' && value.Length<=64 && value==CleanId(value))
            {
                p.invite=value;
                p.invited=Time.realtimeSinceStartup;
                p.Add("Game invite received");
            }
            else if(note.body[0]=='M') p.Add(p.name+"   "+CleanMessage(value));
            else continue;
            p.unread=true;
        }
    }

    static string CleanId(string value)=>new string(Array.FindAll(value.ToCharArray(),c=>char.IsLetterOrDigit(c) || c=='-'));
    static string CleanMessage(string value)=>new string(Array.FindAll(value.ToCharArray(),c=>!char.IsControl(c) && c!='<' && c!='>')).Trim();

    // Public discovery carries only sealed envelopes. The private key lives for this run.
    public async Task<bool> Send(Peer p,string value,bool invite)
    {
        socialStatus="";
        if(posting || Time.realtimeSinceStartup<postAt){socialStatus="Wait a moment before sending again.";return false;}
        if(!p.here || p.muted || closing || presenceId==null){socialStatus="Player unavailable.";return false;}
        value=CleanMessage(value);
        if(value.Length==0) return false;
        if(Encoding.UTF8.GetByteCount(value)>144){socialStatus="Shorten your message.";return false;}
        posting=true;
        try
        {
            int number=++sequence,slot=number%Slots;
            if(sentAt[slot]>0 && Time.realtimeSinceStartup-sentAt[slot]<12)
            {socialStatus="Please wait a few seconds.";return false;}
            using var rsa=new RSACryptoServiceProvider{PersistKeyInCsp=false};
            var modulus=Convert.FromBase64String(p.key);
            if(modulus.Length!=256) throw new FormatException("Invalid contact key");
            rsa.ImportParameters(new RSAParameters{Modulus=modulus,Exponent=new byte[]{1,0,1}});
            var bytes=Encoding.UTF8.GetBytes(presenceId+"|"+number+"|"+(invite?"I":"M")+value);
            string envelope=p.entry+"|"+number+"|"+Convert.ToBase64String(rsa.Encrypt(bytes,true));
            await LobbyService.Instance.UpdateLobbyAsync(presenceId,new UpdateLobbyOptions{Data=new(){["note"+slot]=Public(envelope)}});
            sentAt[slot]=Time.realtimeSinceStartup;
            postAt=Time.realtimeSinceStartup+2;
            p.Add(invite?"Game invite sent":"You   "+value);
            return true;
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Message: "+ex.Message);
            socialStatus="Could not send. Try again shortly.";
            return false;
        }
        finally {posting=false;}
    }
}
