using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    readonly OplooParty party=new();
    float copiedUntil;
    string joinCode="";
    bool online;
    Item typing;
    Keyboard textKeys;
    bool previousBackground;
    void SetupParty()
    {
        previousBackground=Application.runInBackground;
        party.nickname=PlayerPrefs.GetString("Oploo.Nickname","Survivor");
        online=party.OnlineAvailable;
        textKeys=Keyboard.current;
        if(textKeys!=null) textKeys.onTextInput+=PartyChar;
        party.start=BeginSquad;
        party.checkpoint=SaveSquad;
        party.returned=RejoinPartner;
        party.snapshot=ReadFrame;
        party.detail=r=>{watch.ReadDetails(r,party);watchView.ReadFair(r);};
        party.blast=point=>watchView.BlastAt(point);
        party.closed=()=>{
            Application.runInBackground=previousBackground;
            if(mode==Mode.Survive) Switch(Mode.Menu);
            page=Page.Party;
        };
    }
    void OnDestroy()
    {
        if(textKeys!=null) textKeys.onTextInput-=PartyChar;
        party.closed=null;
        if(party.live) party.Leave();
    }
    void PartyChar(char c)
    {
        if(page!=Page.Party || party.live || party.busy || char.IsControl(c)) return;
        if(typing==Item.Nick && party.nickname.Length<16 && (char.IsLetterOrDigit(c) || c==' ' || c=='_')) party.nickname+=c;
        if(typing==Item.Invite && joinCode.Length<40 && (char.IsLetterOrDigit(c) || c=='.' || c=='-')) joinCode+=char.ToUpperInvariant(c);
    }
    void PartyKeys(Keyboard key,bool enter)
    {
        if(key.escapeKey.wasPressedThisFrame){PartyAction(Item.Back);return;}
        if(party.busy || party.Mismatch) return;
        if(party.live)
        {
            if(enter) PartyAction(Item.Ready);
            return;
        }
        if(key.tabKey.wasPressedThisFrame) typing=typing==Item.Nick?Item.Invite:Item.Nick;
        if(key.backspaceKey.wasPressedThisFrame)
        {
            if(typing==Item.Nick && party.nickname.Length>0) party.nickname=party.nickname[..^1];
            if(typing==Item.Invite && joinCode.Length>0) joinCode=joinCode[..^1];
        }
        if(key.ctrlKey.isPressed && key.vKey.wasPressedThisFrame)
        {
            typing=Item.Invite;joinCode="";
            foreach(char c in GUIUtility.systemCopyBuffer.Trim()) PartyChar(c);
        }
        if(enter && typing==Item.Invite) PartyAction(Item.JoinRoom);
    }
    void PartyAction(Item item)
    {
        if(party.busy) return;
        typing=Item.None;
        if(party.Mismatch)
        {
            if(item==Item.UpdateGame && party.required>party.build) StartRoomUpdate();
            if(item==Item.Back) party.ClearMismatch();
            return;
        }
        if(item==Item.Back)
        {
            if(party.live) party.Leave();
            else {page=Page.Home;party.status="";}
            return;
        }
        if(party.live)
        {
            if(item==Item.CopyCode)
            {
                GUIUtility.systemCopyBuffer=party.code;
                copiedUntil=Time.unscaledTime+2;
            }
            if(item==Item.Ready){if(party.host) party.Launch();else party.Ready();}
            if(item==Item.Next && party.host)
            {
                roundChoice=(roundChoice+1)%Starts.Length;
                party.round=Starts[roundChoice];
                party.Roster();
            }
            return;
        }
        if(item==Item.Rejoin && party.CanRetry)
        {
            Application.runInBackground=true;
            party.Retry();
            return;
        }
        if(item==Item.Network && party.OnlineAvailable){online=!online;joinCode="";party.status="";}
        if(item==Item.Nick || item==Item.Invite) typing=item;
        if(item!=Item.HostRoom && item!=Item.JoinRoom) return;
        Application.runInBackground=true;
        PlayerPrefs.SetString("Oploo.Nickname",party.nickname);
        party.Connect(item==Item.HostRoom,online,joinCode);
    }
    void PartyPage(float x,float y)
    {
        overlay.Wash(0,0,x*2+932,y*2+600,new Color(.024f,.02f,.02f,.97f),x+871,x+61);
        Fill(x,y+5,5,45,Ember);
        if(party.Mismatch){VersionPanel(x,y);return;}
        Caption(x+18,y,600,56,"MULTIPLAYER",42,Mist);
        string network=online?"ONLINE":"LAN";
        Caption(x+670,y,260,56,network+"    /    "+(party.live?party.people.Count+" of 8":"2-8 players"),18,Gold);
        Fill(x,y+72,932,1,new Color(1,.86f,.69f,.32f));
        if(!party.live)
        {
            Choice(Item.Network,x,y+85,920,48,online?"ONLINE     /     Switch to local network":party.OnlineAvailable?"LOCAL NETWORK     /     Switch to online":"LOCAL NETWORK     /     Join on the same LAN",20,Gold);
            Caption(x,y+156,230,45,"PLAYER NAME",17,Mist);
            Caption(x,y+225,230,45,"ROOM CODE",17,Mist);
            Fill(x+236,y+205,687,1,typing==Item.Nick?Gold:Mist);
            Fill(x+236,y+274,687,1,typing==Item.Invite?Gold:Mist);
            Choice(Item.Nick,x+236,y+153,687,52,party.nickname+(typing==Item.Nick?"|":""),21,typing==Item.Nick?Gold:Mist);
            Choice(Item.Invite,x+236,y+222,687,52,joinCode+(typing==Item.Invite?"|":""),21,typing==Item.Invite?Gold:Mist);
            var stats=OplooSave.Current;
            Caption(x,y+440,925,41,$"Best round {stats.coopRound}      Kills {stats.coopKills}      Headshots {stats.coopHeads}      Revives {stats.coopRevives}",18,Gold);
            if(party.CanRetry) Choice(Item.Rejoin,x,y+288,920,52,"REJOIN LAST MATCH",21,Gold,true);
            else Caption(x,y+293,910,37,"Host a room or paste a friend's code with Ctrl + V.",18,Mist);
            overlay.Wash(x,y+360,442,61,new Color(.7f,.13f,.06f),180,262);
            Choice(Item.HostRoom,x,y+360,442,61,"HOST ROOM",21,Color.white,true);
            Choice(Item.JoinRoom,x+463,y+360,462,61,"JOIN WITH CODE",21,Gold,true);
        }
        else
        {
            Choice(Item.CopyCode,x,y+81,620,48,party.code+(Time.unscaledTime<copiedUntil?"    /    Copied":"    /    Copy"),22,Gold);
            Choice(Item.Next,x+662,y+81,260,48,"Start round   "+party.round+(party.host?"   >":""),19,Mist);
            int i=0;
            foreach(var p in party.people)
            {
                float row=y+142+i++*35;
                Fill(x,row,925,33,Ink);
                Caption(x+14,row,578,33,(p.slot+1)+"    "+p.name+(p==party.Local?"   (you)":""),19,Mist);
                Caption(x+680,row,230,33,p.id==0?"HOST":p.ready?"READY":"WAITING",18,p.ready?Gold:Mist);
            }
            if(!party.host || party.CanStart)
            {
                overlay.Wash(x,y+434,440,55,new Color(.7f,.13f,.06f),180,260);
                Choice(Item.Ready,x,y+434,440,55,party.host?"START MATCH":party.Local?.ready==true?"UNREADY":"READY",20,Color.white,true);
            }
        }
        Caption(x+685,y+558,238,47,"Version "+Application.version,17,Mist);
        Caption(x,y+500,925,45,party.CanStart?"Everyone ready":party.status,18,Gold);
        if(!party.busy) Choice(Item.Back,x,y+558,315,47,party.live?"Leave room":"Back",20,Mist);
    }
}
