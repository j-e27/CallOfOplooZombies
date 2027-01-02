using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    readonly OplooParty party=new();
    bool online,chatting,creatingRoom;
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
        Application.wantsToQuit+=CanCloseParty;
        party.start=BeginSquad;
        party.checkpoint=SaveSquad;
        party.returned=RejoinPartner;
        party.reopened=BackToRoom;
        party.killed=NoteKill;
        party.honoured=NoteMedal;
        party.snapshot=ReadFrame;
        party.detail=r=>{watch.ReadDetails(r,party);watchView.ReadFair(r);};
        party.blast=(point,burn)=>watchView.BlastAt(point,burn);
        party.marks=ReadMarks;
        party.pingSound=()=>watchView?.PingCue();
        party.closed=()=>{
            Application.runInBackground=previousBackground;
            if(mode==Mode.Survive) Switch(Mode.Menu);
            page=Page.Party;chatting=false;chatText="";
        };
    }
    bool CanCloseParty()
    {
        if(OplooSave.Scripted || !party.live || !party.host || !party.people.Exists(p=>p.id!=0 && !p.Bot)) return true;
        if(!closingParty) CloseParty();
        return false;
    }
    bool closingParty;
    async void CloseParty()
    {
        closingParty=true;
        party.LeaveRoom();
        while(party.Migrating || party.busy) await System.Threading.Tasks.Task.Yield();
        Application.Quit();
    }
    void OnDestroy()
    {
        Application.wantsToQuit-=CanCloseParty;
        if(textKeys!=null) textKeys.onTextInput-=PartyChar;
        party.StopPresence();
        party.closed=null;
        party.StopScan();
        if(party.live) party.Leave();
    }
    Rect chatBox;
    bool chatFreedMouse;
    void OpenChat()
    {
        chatting=true;
        EditText(Item.None);
        // During a match the mouse aims, so lend it to the chat line for a moment.
        chatFreedMouse=Cursor.lockState==CursorLockMode.Locked;
        if(chatFreedMouse) Cursor.lockState=CursorLockMode.None;
    }
    void CloseChat(bool clear=true)
    {
        chatting=dragText=pressText=false;
        if(clear) chatText="";
        if(chatFreedMouse && party.playing && !watch.Finished) Cursor.lockState=CursorLockMode.Locked;
        chatFreedMouse=false;
    }
    // Enter opens the chat line; while typing, movement and weapon input are muted.
    bool HandleChat(Keyboard key)
    {
        if(typing==Item.Nick && page==Page.Party) return false;
        if(!chatting)
        {
            if(!(key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame)) return false;
            if(paused || squadMenu || map.Visible || listening>=0) return false;
            if(page!=Page.Home && page!=Page.Party) return false;
            OpenChat();
            return true;
        }
        var mouse=Mouse.current;
        ReadPointer(mouse);
        if(mouse.leftButton.wasPressedThisFrame)
        {
            if(chatBox.Contains(pointer)){PressText();suppressClick=true;}
            // In the lobby a click elsewhere leaves the line and does what it points at.
            else if(!party.playing){CloseChat(false);return false;}
        }
        if(key.escapeKey.wasPressedThisFrame){CloseChat();return true;}
        if(key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame)
        {
            if(chatText.Trim().Length>0) party.Say(chatText);
            CloseChat();return true;
        }
        EditKeys(key);
        if(mode==Mode.Survive && page==Page.Home && party.playing && !watch.Finished) SquadFrame(false,false,false,0);
        return true;
    }
    void ChatHud(float w,float h)
    {
        if(!party.live) return;
        float now=Time.unscaledTime;
        // The lobby draws its own chat; in a match it sits above the perks and round tally.
        if(page!=Page.Home) return;
        float x=48,y=h-(chatting?316:276);
        int first=Mathf.Max(0,party.chat.Count-5);
        for(int i=party.chat.Count-1;i>=first;i--)
        {
            var c=party.chat[i];
            if(c.announcement && watch.Finished) continue;
            float age=now-c.time;
            if(age>10 && !chatting) continue;
            float a=chatting?1:Mathf.Clamp01(1-(age-8)/2);
            Caption(x,y,560,26,c.name+":  "+c.text,18,Theme.Fade(Theme.Chalk,a));
            y-=26;
        }
        if(chatting) ChatBox(x,h-284,560);
    }
    void ChatBox(float x,float y,float w)
    {
        chatBox=new Rect(x,y,w,42);
        overlay.Board(x,y,w,42,Theme.Coal);
        EditLine(x+14,y-1,w-232,42,18);
        overlay.Right(x+w-14,y-1,42,"Enter sends, Esc cancels",16,Theme.Haze);
    }
    void FinishNickname()
    {
        if(typing==Item.Nick && party.live)
        {
            party.Rename();
            if(!OplooSave.Scripted) PlayerPrefs.SetString("Oploo.Nickname",party.nickname);
        }
        typing=Item.None;
    }
    void PartyKeys(Keyboard key,bool enter)
    {
        if(key.escapeKey.wasPressedThisFrame){PartyAction(Item.Back);return;}
        if(party.busy || party.Mismatch) return;
        if(party.live)
        {
            if(key.kKey.wasPressedThisFrame) PartyAction(Item.Settings);
            else if(enter) PartyAction(Item.Ready);
            return;
        }
        if(key.tabKey.wasPressedThisFrame) EditText(Item.Nick);
        if(enter && typing==Item.Nick) EditText(Item.None);
    }
    int roomPage,roomPages=1;
    void TurnRooms(int delta)
    {
        int next=Mathf.Clamp(roomPage+delta,0,roomPages-1);
        if(next==roomPage) return;
        roomPage=next;
        ResetFocus();
    }
    void PartyAction(Item item,int index=-1)
    {
        if(item==Item.Nick)
        {
            if(CanType && typing!=item) EditText(item);
            return;
        }
        if(party.busy || creatingRoom) return;
        FinishNickname();
        if(party.Mismatch)
        {
            if(item==Item.UpdateGame && party.required>party.build) StartRoomUpdate();
            if(item==Item.Back) party.ClearMismatch();
            return;
        }
        if(item==Item.Back)
        {
            // Confirm before moving the room to another host.
            if(party.live && party.host && party.people.Exists(p=>p.id!=0 && !p.Bot)) Ask(Item.Secondary);
            else if(party.live) party.Leave();
            else {page=Page.Home;party.status="";}
            return;
        }
        if(!party.live && item==Item.RoomMode){roomMode=(roomMode+1)%(NightWatch.ContestNames.Length+1);roomPage=0;return;}
        if(!party.live && item==Item.Joinable){joinableOnly=!joinableOnly;roomPage=0;return;}
        if(!party.live && item==Item.RoomPage){TurnRooms(index);return;}
        if(!party.live && item==Item.RefreshRooms){if(!online || party.OnlineAvailable) party.RefreshRooms(online);return;}
        if(item is Item.NetworkOnline or Item.NetworkLan) roomPage=0;
        if(!party.live && item==Item.Room)
        {
            if(index>=0 && index<party.rooms.Count && party.rooms[index].open>0)
            {
                Application.runInBackground=true;
                if(!OplooSave.Scripted) PlayerPrefs.SetString("Oploo.Nickname",party.nickname);
                party.status="";
                party.Connect(false,online,party.rooms[index].id);
            }
            return;
        }
        if(party.live)
        {
            if(item==Item.Settings){CloseChat(false);page=Page.Settings;SelectTab(0);return;}
            if(BotAction(item,index)) return;
            if(item==Item.Chat) OpenChat();
            if(item==Item.Ready){if(party.host) party.Launch();else party.Ready();}
            if((item==Item.Next || item==Item.Previous) && party.host)
            {
                int roundChoice=(System.Array.IndexOf(Starts,party.round)+(item==Item.Next?1:Starts.Length-1))%Starts.Length;
                party.round=Starts[roundChoice];
                party.Roster();
            }
            if(item==Item.Contest && party.host)
            {
                int modes=NightWatch.ContestNames.Length;
                party.mode=(NightWatch.Contest)(((int)party.mode+index+modes)%modes);
                party.Roster();
            }
            if(item==Item.Area && party.host) party.StepArea(index);
            if(item==Item.MatchHealth && party.host)
            {
                party.pvpHealth=100+50*((party.pvpHealth/50-2+index+3)%3);
                party.Roster();
            }
            if(item==Item.Team) party.SwitchTeam();
            if(item==Item.Level && party.host)
            {
                SetDifficulty(index);
                party.level=difficulty;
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
        if(item==Item.NetworkLan && online){online=false;party.status="";}
        if(item==Item.NetworkOnline && !online)
        {
            if(party.OnlineAvailable){online=true;party.status="";}
            else party.status="Online rooms require a linked Unity project.";
        }
        if(item!=Item.HostRoom) return;
        Application.runInBackground=true;
        if(!OplooSave.Scripted) PlayerPrefs.SetString("Oploo.Nickname",party.nickname);
        party.level=difficulty;
        StartCoroutine(CreateRoom());
    }
    System.Collections.IEnumerator CreateRoom(OplooParty.Peer invite=null)
    {
        creatingRoom=true;
        party.StopScan();
        ResetFocus();
        // Present the room before sign-in or starting the network transport.
        yield return null;
        party.Connect(true,online);
        while(party.busy) yield return null;
        creatingRoom=false;
        if(invite!=null && party.InviteRoom!="")
        {
            var task=party.Send(invite,party.InviteRoom,true);
            while(!task.IsCompleted) yield return null;
            party.status=task.Result?"Invited "+invite.name:party.socialStatus;
        }
        ResetFocus();
    }
    void PartyPage(float x,float y,float pw)
    {
        if(party.Migrating) Caption(x,y+100,pw,48,"Changing hosts...",24,Gold);
        else if(party.Mismatch) VersionPanel(x,y,pw);
        else if(party.live || creatingRoom) LobbyPage(x,y,pw);
        else JoinPage(x,y,pw);
    }

    void Field(Item item,float x,float y,float w,string label,string value,string hint)
    {
        bool active=typing==item && CanType,over=Hot(item,x,y+26,w,50);
        Caption(x,y-4,w,28,label,18,Theme.Haze);
        overlay.Board(x,y+26,w,50,active?Theme.Chalk:over?Theme.Haze:Theme.Slate);
        overlay.Board(x+2,y+28,w-4,46,new Color(.035f,.05f,.08f));
        bool blank=value.Length==0;
        if(active) EditLine(x+16,y+25,w-32,50,22);
        else Caption(x+16,y+25,w-32,50,blank?hint:value,blank?18:22,blank?Theme.Fade(Theme.Haze,.75f):Theme.Chalk);
    }

    // Name, host and the room list on one page, so joining never takes a detour.
    void JoinPage(float x,float y,float pw)
    {
        float left=Mathf.Max(360,pw*.36f),rx=x+left+24,rw=pw-left-24;
        float top=y-78,tabs=x+pw-300;
        OnlineButton(tabs-20,top);
        for(int i=0;i<2;i++)
        {
            bool on=online==(i==0),over=Hot(i==0?Item.NetworkOnline:Item.NetworkLan,tabs+i*152,top,148,46);
            if(over) Selected(tabs+i*152,top,148,46);
            else overlay.Board(tabs+i*152,top,148,46,on?Theme.Red:Theme.Slate);
            if(on) Fill(tabs+i*152+58,top+49,32,3,Theme.Chalk);
            Caption(tabs+i*152,top-1,148,46,i==0?"Online":"Same network",19,over?Theme.Coal:on?Theme.Chalk:Theme.Haze,true);
        }
        if(party.CanRetry)
        {
            overlay.Board(x,y,pw,70,Theme.Coal);
            Fill(x+10,y+12,6,46,Gold);
            Caption(x+24,y+7,pw-300,32,"You dropped out of a match",21,Theme.Chalk);
            Caption(x+24,y+35,pw-300,26,"Your place is kept for a short while.",17,Theme.Haze);
            Choice(Item.Rejoin,x+pw-222,y+11,210,48,"Rejoin match",true);
            y+=82;
        }
        float tall=footer-24-y;
        overlay.Board(x,y,left,Mathf.Min(tall,online?368:418),Theme.Coal);
        Field(Item.Nick,x+24,y+20,left-48,"Your name",party.nickname,"Survivor");
        if(party.busy) Unavailable(x+24,y+114,left-48,52,"Create a room");
        else Choice(Item.HostRoom,x+24,y+114,left-48,52,"Create a room",true);
        Fill(x+24,y+188,left-48,1,Theme.Line);
        Caption(x+24,y+198,left-48,32,"Filter rooms",20,Theme.Haze);
        Choice(Item.RoomMode,x+24,y+236,left-48,46,(roomMode==0?"All modes":NightWatch.ContestNames[roomMode-1])+"   \u00bb");
        Choice(Item.Joinable,x+24,y+294,left-48,46,joinableOnly?"Joinable only   /   On":"Joinable only   /   Off",joinableOnly);
        if(!online) Caption(x+24,y+350,left-48,44,"Same network   /   v"+Application.version,17,Theme.Haze);

        overlay.Board(rx,y,rw,tall,Theme.Coal);
        RoomList(rx,y,rw,tall);
        Caption(x+140,footer,pw-140,46,party.status,18,Gold);
    }
    int roomMode;
    bool joinableOnly;
    readonly System.Collections.Generic.List<int> visibleRooms=new();
    void RoomList(float x,float y,float w,float h)
    {
        visibleRooms.Clear();
        // Keep discovery order within each group. Joins still use the original room index.
        for(int pass=0;pass<(joinableOnly?1:2);pass++)
            for(int i=0;i<party.rooms.Count;i++)
            {
                var room=party.rooms[i];
                bool available=room.open>0 && room.version==Application.version;
                if(available!=(pass==0)) continue;
                string modeName=string.IsNullOrEmpty(room.mode)?"Zombies":room.mode;
                if(roomMode==0 || string.Equals(modeName,NightWatch.ContestNames[roomMode-1],System.StringComparison.OrdinalIgnoreCase)) visibleRooms.Add(i);
            }
        int count=visibleRooms.Count;
        int rows=Mathf.Max(1,Mathf.FloorToInt((h-144)/56));
        roomPages=Mathf.Max(1,(count+rows-1)/rows);
        roomPage=Mathf.Clamp(roomPage,0,roomPages-1);
        string title=online?"Public rooms":"Local rooms";
        Caption(x+24,y+12,w-178,44,count>0?$"{title}  ({count})":title,23,Theme.Chalk);
        // Keep a stable focus slot while the discovery request is in flight.
        bool canRefresh=party.CanRefresh && (!online || party.OnlineAvailable);
        bool refreshOver=Hot(Item.RefreshRooms,x+w-138,y+12,120,40);
        if(refreshOver) Selected(x+w-138,y+12,120,40);
        else overlay.Board(x+w-138,y+12,120,40,Theme.Slate);
        if(party.Refreshing) overlay.Spinner(x+w-76,y+32,12,Time.unscaledTime);
        else Caption(x+w-138,y+12,120,40,"Refresh",18,refreshOver?Theme.Coal:canRefresh?Theme.Chalk:Theme.Haze,true);
        Fill(x+22,y+62,w-44,1,Theme.Line);
        if(count==0)
        {
            if(party.rooms.Count>0)
            {
                Caption(x+20,y+h*.45f,w-40,46,"No rooms match your filters",21,Theme.Chalk,true);
                return;
            }
            bool error=party.listError.Length>0;
            if(!party.roomsLoaded && !error) overlay.Spinner(x+w*.5f,y+h*.38f,22,Time.unscaledTime*.8f);
            Caption(x+20,y+h*.5f,w-40,36,error?"Room search unavailable":party.roomsLoaded?online?"No public rooms yet":"No rooms on this network":"Looking for rooms...",22,Theme.Chalk,true);
            Caption(x+20,y+h*.5f+44,w-40,64,error?party.listError:party.roomsLoaded?"Create a room or wait for the list to update.":"Checking for open places",18,error?Gold:Theme.Haze,true);
            return;
        }
        int first=roomPage*rows;
        int last=Mathf.Min(count,first+rows);
        for(int i=first;i<last;i++)
        {
            var info=party.rooms[visibleRooms[i]];
            float row=y+72+(i-first)*56;
            bool over=Hot(Item.Room,x+12,row,w-24,52,visibleRooms[i]);
            if(over) Selected(x+12,row,w-24,52);
            else overlay.Board(x+12,row,w-24,52,Theme.Fade(Theme.Slate,.6f));
            var ink=over?Theme.Coal:Theme.Chalk;
            int inside=8-info.open;
            string round=!string.IsNullOrEmpty(info.round) && info.round!="1"?"Starts at round "+info.round:"";
            if(!string.IsNullOrEmpty(info.level)) round=round==""?info.level:info.level+", round "+info.round;
            if(!string.IsNullOrEmpty(info.mode)) round=info.mode;
            // Picking a room on another version offers the update, or says the host needs it.
            bool other=info.version!=Application.version;
            Fitted(x+28,row-1,w*.35f,52,info.name,21,ink);
            if(other) round=over?$"v{info.version} / Yours {Application.version}":"Different version";
            else if(info.open<=0) round="Room full";
            Fitted(x+w*.42f,row-1,w*.34f,52,round,17,over?ink:other?Gold:Theme.Haze);
            overlay.Right(x+w-60,row-1,52,inside+" of 8",18,ink);
            if(other || info.open<=0)
            {
                overlay.Frame(x+w-42,row+16,12,12,3,ink);
                Fill(x+w-45,row+23,18,14,ink);
            }
            else overlay.Arrow(x+w-36,row+26,16,ink);
        }
        float bottom=y+h-56;
        if(roomPages>1)
        {
            if(roomPage>0) Choice(Item.RoomPage,x+16,bottom,104,40,"Previous",index:-1);
            if(last<count) Choice(Item.RoomPage,x+w-120,bottom,104,40,"Next",index:1);
            Caption(x+124,bottom,w-248,40,$"Page {roomPage+1} of {roomPages}",18,Theme.Haze,true);
        }
        else Caption(x+16,bottom,w-32,40,"Select a room to join",17,Theme.Haze,true);
        if(party.listError.Length>0) Caption(x+12,y+h-20,w-24,24,party.listError,15,Gold,true);
    }

    void LobbyPage(float x,float y,float pw)
    {
        float side=Mathf.Max(320,pw*.32f),left=pw-side-24,rx=x+left+24;
        // Eight places: who is here, and room for who is not.
        float cw=(left-12)/2,ch=84;
        for(int i=0;i<8;i++)
        {
            float cx=x+i%2*(cw+12),cy=y+i/2*(ch+12);
            if(i>=party.people.Count)
            {
                if(i>party.people.Count) break;
                if(creatingRoom)
                {
                    overlay.Board(cx,cy,cw,ch,Theme.Coal);
                    Caption(cx+24,cy+18,cw-48,48,i==0?party.nickname+" (you)":"Open place",19,i==0?Gold:Theme.Haze);
                }
                else OpenSeat(cx,cy,cw,ch,i);
                continue;
            }
            var p=party.people[i];
            var c=Tint(p);
            overlay.Board(cx,cy,cw,ch,p==party.Local?Theme.Slate:Theme.Coal);
            bool teams=party.mode==NightWatch.Contest.Teams;
            float name=cx+(teams?72:36);
            if(teams)
            {
                bool over=BotSign(p,i,cx+12,cy+17,48,50);
                overlay.Board(cx+12,cy+17,48,50,over?Theme.Chalk:SignOf(p.team));
                overlay.TeamIcon(over?1-p.team:p.team,cx+36,cy+42,40,over?Theme.Coal:InkOf(p.team));
            }
            else Fill(cx+14,cy+16,8,ch-32,c);
            float room=cx+cw-16-name-BotSeat(p,i,cx,cy,cw,ch);
            var card=new SaveData.Card(p.card);
            float badge=p.Bot?0:Mathf.Min(room*.34f,card.Prestige>0?96:74);
            if(!p.Bot)
            {
                overlay.Emblem(card.Emblem,name+15,cy+29,30,card.Prestige>0?Gold:Theme.Bone);
                name+=38;room-=38;
            }
            Fitted(name,cy+12,room-badge,34,p.name+(p==party.Local?" (you)":""),23,Theme.Chalk);
            if(!p.Bot)
            {
                var shade=SaveData.Colours[Mathf.Min(3,p.rank/5)];
                float badgeLeft=name+room-badge;
                overlay.Board(badgeLeft,cy+15,badge,27,Theme.Fade(Theme.Night,.8f));
                Fill(badgeLeft,cy+15,3,27,shade);
                Caption(badgeLeft+3,cy+15,badge-3,27,(card.Prestige>0?SaveData.Roman[card.Prestige]+" / ":"")+$"LV {p.rank}",16,shade,true);
            }
            string state=p.afk?"AFK":SeatNote(p),full=teams?state+", "+NightWatch.TeamNames[p.team]:p.Bot?state:state+" · "+SaveData.Titles[card.Title].Name;
            // Without room for both, the sign in front already tells the team.
            Caption(name,cy+44,room,26,overlay.Measure(full,18)>room-4?state:full,18,p.id==0 || p.Bot?Theme.Haze:p.ready?Theme.Good:Gold);
        }
        overlay.Board(rx,y,side,504,Theme.Coal);
        string hosted=(party.people.Find(p=>p.id==0)?.name??party.nickname)+"'s room";
        Fitted(rx+24,y+6,side-48,38,hosted,24,Theme.Chalk);
        if(creatingRoom)
        {
            Caption(rx+24,y+136,side-48,52,"Creating room...",24,Gold,true);
            Caption(rx+24,y+196,side-48,42,online?"Online":"Same network",18,Theme.Haze,true);
            Unavailable(rx+24,y+426,side-48,58,"Start match");
            return;
        }
        Field(Item.Nick,rx+24,y+48,side-48,"Your name",party.nickname,"Survivor");
        Fill(rx+24,y+132,side-48,1,Theme.Line);
        Stepper(Item.Contest,rx+24,y+140,side-48,NightWatch.ContestNames[(int)party.mode],21);
        if(party.mode!=NightWatch.Contest.Zombies) ContestRoom(rx+24,y+188,side-48);
        else
        {
            Caption(rx+24,y+240,side-180,48,"Starting round",19,Theme.Chalk);
            if(party.host)
            {
                for(int way=0;way<2;way++)
                {
                    float bx=rx+side-24-(way==0?136:44);
                    bool over=Hot(way==0?Item.Previous:Item.Next,bx,y+242,44,44);
                    if(over) Selected(bx,y+242,44,44);
                    else overlay.Board(bx,y+242,44,44,Theme.Slate);
                    overlay.Arrow(bx+22,y+264,16,over?Theme.Coal:Theme.Chalk,way==0);
                }
                Caption(rx+side-24-92,y+240,48,46,party.round.ToString(),24,Gold,true);
            }
            else overlay.Right(rx+side-24,y+240,46,party.round.ToString(),24,Gold);
            Caption(rx+24,y+292,side-180,36,"Difficulty",19,Theme.Chalk);
            if(party.host) Options(Item.Level,rx+24,y+330,side-48,NightWatch.LevelNames,(int)party.level+1);
            else
            {
                overlay.Right(rx+side-24,y+292,36,NightWatch.LevelName(party.level),24,Gold);
                overlay.Paragraph(rx+24,y+330,side-48,52,NightWatch.LevelNotes[(int)party.level+1],17,Theme.Haze);
            }
        }
        bool ready=party.Local?.ready==true;
        if(!party.host) Choice(Item.Ready,rx+24,y+426,side-48,58,ready?"Ready   /   Cancel":"I'm ready",!ready);
        else if(party.CanStart) Choice(Item.Ready,rx+24,y+426,side-48,58,"Start match",true);
        else Unavailable(rx+24,y+426,side-48,58,"Start match");
        Fitted(rx+24,y+388,side-48,32,LobbyHint(ready),17,party.CanStart?Theme.Good:Theme.Haze);
        // Chat has its own strip here instead of floating over the player list.
        float cy2=y+4*(ch+12)+8;
        for(int i=Mathf.Max(0,party.chat.Count-2);i<party.chat.Count;i++)
        {
            Caption(x+4,cy2,left,26,party.chat[i].name+":  "+party.chat[i].text,18,Theme.Chalk);
            cy2+=27;
        }
        if(chatting) ChatBox(x,footer-54,left);
        else
        {
            bool over=Hot(Item.Chat,x,footer-54,left,42);
            overlay.Board(x,footer-54,left,42,over?Theme.Haze:Theme.Slate);
            overlay.Board(x+2,footer-52,left-4,38,new Color(.035f,.05f,.08f));
            float cap=overlay.Key(x+12,footer-45,24,"Enter");
            Caption(x+cap+24,footer-55,left-cap-40,42,chatText.Length>0?chatText:"Chat with the room",17,chatText.Length>0?Theme.Chalk:Theme.Haze);
        }
        OnlineButton(x+pw,y-78);
        if(!party.busy) Choice(Item.Settings,x+186,footer,152,46,"Settings");
        if(party.mode is NightWatch.Contest.Teams or NightWatch.Contest.Everyone && !party.busy) Choice(Item.Classes,rx+24,y+350,side-48,36,"Edit classes");
        if(party.busy) Caption(x,footer,pw,46,party.status,18,Gold);
    }
    // What the mode is about, how it ends and, in a team match, which side you are on.
    void ContestRoom(float x,float y,float w)
    {
        var mode=party.mode;
        Stepper(Item.Area,x,y,w,party.AreaName,17);
        Stepper(Item.MatchHealth,x,y+48,w,$"Health   {party.pvpHealth} HP",18);
        // Keep the team control clear of the host's start button.
        int goal=NightWatch.ScoreLimit(mode,party.people.Count),minutes=NightWatch.MatchMinutes(mode);
        Caption(x,y+94,w,26,mode==NightWatch.Contest.GunGame?$"{goal} guns, {minutes} min":$"First to {goal} kills, {minutes} min",17,Theme.Haze);
        if(mode==NightWatch.Contest.Teams && party.Local!=null)
            Choice(Item.Team,x,y+121,w,36,"Switch to "+NightWatch.TeamNames[1-party.Local.team]);
        else overlay.Paragraph(x,y+120,w,38,mode==NightWatch.Contest.GunGame?"Knife kills set victims back one gun.":"Everyone for themselves.",16,Theme.Chalk);
    }
    // One choice of the room. The host gets an arrow on either side, guests only read it.
    void Stepper(Item item,float x,float y,float w,string title,int size)
    {
        overlay.Board(x,y,w,44,Theme.Fade(Theme.Slate,.5f));
        Caption(x+46,y-1,w-92,44,title,size,Gold,true);
        if(!party.host) return;
        for(int way=0;way<2;way++)
        {
            float bx=way==0?x:x+w-44;
            bool over=Hot(item,bx,y,44,44,way*2-1);
            if(over) Selected(bx,y,44,44);
            else overlay.Board(bx,y,44,44,Theme.Slate);
            overlay.Arrow(bx+22,y+22,16,over?Theme.Coal:Theme.Chalk,way==0);
        }
    }
    string LobbyHint(bool ready)
    {
        if(!party.host) return ready?"Waiting for the host to start.":"Tell the host you are ready.";
        if(party.people.Count<2) return "Wait for friends or add a bot to start.";
        foreach(var p in party.people) if(!p.ready) return $"Waiting for {p.name}";
        if(party.Lopsided) return "Both teams need a player.";
        return "Everyone is ready.";
    }
}
