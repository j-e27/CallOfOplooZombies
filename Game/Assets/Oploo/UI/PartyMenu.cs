using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    readonly OplooParty party=new();
    float copiedUntil;
    string joinCode="";
    bool online,browsingRooms,chatting;
    string chatText="";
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
        party.marks=ReadMarks;
        party.closed=()=>{
            Application.runInBackground=previousBackground;
            if(mode==Mode.Survive) Switch(Mode.Menu);
            page=Page.Party;browsingRooms=online;chatting=false;chatText="";
            if(online && party.OnlineAvailable) party.Browse();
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
        if(chatting){if(chatText.Length<120 && !char.IsControl(c)) chatText+=c;return;}
        if(page!=Page.Party || party.live || party.busy || char.IsControl(c)) return;
        if(typing==Item.Nick && party.nickname.Length<16 && (char.IsLetterOrDigit(c) || c==' ' || c=='_')) party.nickname+=c;
        if(typing==Item.Invite && joinCode.Length<40 && (char.IsLetterOrDigit(c) || c=='.' || c=='-')) joinCode+=char.ToUpperInvariant(c);
    }
    // Enter opens the chat line; while typing, movement and weapon input are muted.
    bool HandleChat(Keyboard key)
    {
        if(!chatting)
        {
            if(!(key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame)) return false;
            if(paused || squadMenu || map.Visible || listening>=0) return false;
            if(page!=Page.Home && page!=Page.Party) return false;
            chatting=true;chatText="";typing=Item.None;
            return true;
        }
        if(key.escapeKey.wasPressedThisFrame){chatting=false;chatText="";return true;}
        if(key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame)
        {
            if(chatText.Trim().Length>0) party.Say(chatText);
            chatting=false;chatText="";return true;
        }
        if(key.backspaceKey.wasPressedThisFrame && chatText.Length>0) chatText=chatText[..^1];
        if(mode==Mode.Survive && page==Page.Home && party.playing && !watch.Finished) SquadFrame(false,false,false,0);
        return true;
    }
    void ChatHud(float w,float h)
    {
        if(!party.live) return;
        float now=Time.unscaledTime;
        float y=h-172;
        int first=Mathf.Max(0,party.chat.Count-5);
        for(int i=party.chat.Count-1;i>=first;i--)
        {
            var c=party.chat[i];
            float age=now-c.time;
            if(age>10 && !chatting) continue;
            float a=Mathf.Clamp01(1-(age-8)/2);
            Caption(24,y,760,26,c.name+":  "+c.text,17,new Color(1,1,1,.25f+.75f*a));
            y-=26;
        }
        if(chatting)
        {
            Fill(24,h-128,620,40,new Color(.02f,.02f,.02f,.78f));
            Fill(24,h-88,620,2,Gold);
            Caption(34,h-128,600,40,"SAY  /  "+(chatText.Length>0?chatText:"...")+"|",19,Gold);
            Caption(660,h-128,320,40,"Enter send   /   Esc cancel",16,Mist);
        }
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
        if(enter && typing==Item.Nick){typing=Item.Invite;return;}
        if(enter && typing==Item.Invite) PartyAction(Item.JoinRoom);
    }
    void PartyAction(Item item,int index=-1)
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
            else if(online && party.OnlineAvailable && !browsingRooms){browsingRooms=true;party.status="";party.Browse();}
            else {page=Page.Home;party.status="";}
            return;
        }
        if(!party.live && online)
        {
            if(item==Item.BrowseRooms){browsingRooms=true;Application.runInBackground=true;party.Browse();return;}
            if(item==Item.JoinRoom && browsingRooms){browsingRooms=false;joinCode="";typing=Item.Nick;return;}
            if(item==Item.RefreshRooms){party.Browse();return;}
            if(item==Item.Room)
            {
                if(index>=0 && index<party.rooms.Count)
                {
                    Application.runInBackground=true;
                    PlayerPrefs.SetString("Oploo.Nickname",party.nickname);
                    browsingRooms=false;party.status="";
                    party.JoinPublic(index);
                }
                return;
            }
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
            browsingRooms=false;
            party.Retry();
            return;
        }
        if(item==Item.NetworkLan && online){online=false;browsingRooms=false;joinCode="";party.status="";}
        if(item==Item.NetworkOnline && !online)
        {
            if(party.OnlineAvailable){online=true;browsingRooms=true;joinCode="";party.status="";Application.runInBackground=true;party.Browse();}
            else party.status="Online rooms require a linked Unity project.";
        }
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
        if(!party.live && online && browsingRooms){RoomsPage(x,y);return;}
        Caption(x+18,y,600,56,"MULTIPLAYER",42,Mist);
        string network=online?"ONLINE":"LAN";
        Caption(x+670,y,260,56,network+"    /    "+(party.live?party.people.Count+" of 8":"2-8 players"),18,Gold);
        Fill(x,y+72,932,1,new Color(1,.86f,.69f,.32f));
        if(!party.live)
        {
            float half=460;
            bool localHot=Hot(Item.NetworkLan,x,y+85,half,48);
            bool onlineHot=Hot(Item.NetworkOnline,x+half,y+85,half,48);
            Fill(x,y+85,920,48,new Color(.06f,.055f,.05f,.94f));
            float activeX=online?x+half+2:x+2;
            Fill(activeX,y+87,half-4,44,new Color(.46f,.15f,.055f,.94f));
            Fill(activeX,y+131,half-4,3,Gold);
            Caption(x,y+85,half,48,"LOCAL (LAN)",20,online?(localHot?Color.white:Mist):Color.white,true);
            Caption(x+half,y+85,half,48,"ONLINE",20,online?Color.white:party.OnlineAvailable?(onlineHot?Color.white:Mist):new Color(1,1,1,.3f),true);
            Caption(x,y+156,230,45,"PLAYER NAME",17,Mist);
            Caption(x,y+225,230,45,"ROOM CODE",17,Mist);
            Fill(x+236,y+205,687,1,typing==Item.Nick?Gold:Mist);
            Fill(x+236,y+274,687,1,typing==Item.Invite?Gold:Mist);
            Choice(Item.Nick,x+236,y+153,687,52,party.nickname+(typing==Item.Nick?"|":""),21,typing==Item.Nick?Gold:Mist);
            Choice(Item.Invite,x+236,y+222,687,52,joinCode+(typing==Item.Invite?"|":""),21,typing==Item.Invite?Gold:Mist);
            if(party.CanRetry) Choice(Item.Rejoin,x,y+288,920,52,"REJOIN LAST MATCH",21,Gold,true);
            else Caption(x,y+293,910,37,online?"Enter a room code from a friend.":"Host a room or paste a friend's code with Ctrl + V.",18,Mist);
            if(online)
            {
                overlay.Wash(x,y+360,442,61,new Color(.7f,.13f,.06f),180,262);
                Choice(Item.JoinRoom,x,y+360,442,61,"JOIN ROOM",21,Color.white,true);
                Choice(Item.BrowseRooms,x+463,y+360,462,61,"BACK TO PUBLIC ROOMS",20,Gold,true);
            }
            else
            {
                overlay.Wash(x,y+360,442,61,new Color(.7f,.13f,.06f),180,262);
                Choice(Item.HostRoom,x,y+360,442,61,"HOST ROOM",21,Color.white,true);
                Choice(Item.JoinRoom,x+463,y+360,462,61,"JOIN WITH CODE",21,Gold,true);
            }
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
        Caption(x,y+500,925,45,party.CanStart?"Everyone ready":party.status,18,Gold);
        if(!party.busy) Choice(Item.Back,x,y+545,210,55,party.live?"Leave room":"Back",19,Gold);
    }
    void RoomsPage(float x,float y)
    {
        Caption(x+18,y,600,56,"PUBLIC ROOMS",42,Mist);
        Caption(x+670,y,260,56,"ONLINE    /    v"+Application.version,18,Gold);
        Fill(x,y+72,932,1,new Color(1,.86f,.69f,.32f));
        if(party.rooms.Count==0)
            Caption(x+14,y+150,900,48,party.busy?"Looking for public rooms...":party.roomsLoaded?"No public rooms right now. Host one or join with a code.":"Select Refresh to look for public rooms.",20,Mist);
        int rows=Mathf.Min(5,party.rooms.Count);
        for(int i=0;i<rows;i++)
        {
            var info=party.rooms[i];
            float row=y+136+i*54;
            Fill(x,row,925,50,new Color(.055f,.06f,.065f,.94f));
            bool over=Hot(Item.Room,x,row,925,50,i);
            string roundText=info.Properties.TryGetValue("round",out var r)&&r!=null&&!string.IsNullOrEmpty(r.Value)?"ROUND "+r.Value:"";
            Caption(x+16,row,520,50,info.Name,21,over?Color.white:Mist);
            Caption(x+540,row,180,50,(8-info.AvailableSlots)+" / 8",19,Mist);
            Caption(x+720,row,190,50,roundText,18,Mist);
        }
        overlay.Wash(x,y+416,300,55,new Color(.7f,.13f,.06f),180,260);
        Choice(Item.HostRoom,x,y+416,300,55,"HOST PUBLIC ROOM",20,Color.white,true);
        Choice(Item.RefreshRooms,x+310,y+416,300,55,party.busy?"REFRESHING...":"REFRESH",20,Gold,true);
        Choice(Item.JoinRoom,x+620,y+416,300,55,"JOIN WITH CODE",20,Gold,true);
        if(!(party.rooms.Count==0 && party.status.StartsWith("No public rooms"))) Caption(x,y+486,925,45,party.status,18,Gold);
        if(party.CanRetry) Choice(Item.Rejoin,x+310,y+545,610,55,"REJOIN LAST MATCH",21,Gold,true);
        if(!party.busy) Choice(Item.Back,x,y+545,210,55,"Back",19,Gold);
    }
}
