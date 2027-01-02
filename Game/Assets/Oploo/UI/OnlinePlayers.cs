using UnityEngine;

public partial class VillageWalk
{
    Page socialReturn;
    OplooParty.Peer contact;
    readonly OplooParty.Peer[] shownPeers=new OplooParty.Peer[6];
    int playerPage;
    string direct="",joining="";
    bool confirmingRoom;

    void OnlineButton(float right,float y)
    {
        if(!party.OnlineAvailable || creatingRoom || party.busy) return;
        string label=party.Unread?"New messages":party.Population;
        bool active=Hot(Item.Players,right-240,y,240,40) || party.Unread;
        overlay.Slant(right-240,y,240,40,6,active?Theme.Red:Theme.Slate);
        float offset=party.PopulationLoading && !party.Unread?28:0;
        if(offset>0) overlay.Spinner(right-216,y+20,10,Time.realtimeSinceStartup*.9f);
        int size=23;
        label=label.ToUpperInvariant();
        while(size>14 && overlay.Measure(label,size)>180-offset) size--;
        overlay.MenuLabel(right-222+offset,y-1,190-offset,40,label,size,active?Color.white:Theme.Bone);
        if(active) overlay.MenuLabel(right-32,y-2,28,40,"»",23,Color.white);
    }

    void OpenPlayers()
    {
        FinishNickname();
        socialReturn=page;
        page=Page.Players;
        confirmingRoom=false;
        party.socialStatus="";
        ResetFocus();
    }

    void PlayersPage(float x,float y,float pw)
    {
        float left=310,r=x+left+22,width=pw-left-22;
        overlay.Right(x+pw,y-86,50,party.Population,22,Theme.Chalk);
        overlay.Board(x,y,left,514,Theme.Coal);
        Caption(x+14,y+6,left-28,38,party.nickname+"   (you)",19,Gold);
        int pages=Mathf.Max(1,(party.players.Count+5)/6);
        playerPage=Mathf.Clamp(playerPage,0,pages-1);
        for(int i=0;i<6;i++)
        {
            int at=playerPage*6+i;
            var peer=shownPeers[i]=at<party.players.Count?party.players[at]:null;
            if(peer==null) continue;
            float top=y+50+i*66;
            bool over=Hot(Item.Profile,x+6,top,left-12,62,i);
            overlay.Board(x+6,top,left-12,62,over?Theme.Red:peer==contact?Theme.Slate:Theme.Night);
            Caption(x+18,top+3,left-36,28,peer.Tag,19,Theme.Chalk);
            string state=peer.muted?"Muted":peer.Invited?"Game invite":peer.unread?"New message":peer.activity;
            Caption(x+18,top+29,left-36,26,state,16,peer.Invited || peer.unread?Gold:Theme.Haze);
        }
        if(pages>1)
        {
            Choice(Item.Previous,x+10,y+452,84,44,"Prev");
            Caption(x+96,y+452,118,44,$"{playerPage+1} / {pages}",18,Theme.Chalk,true);
            Choice(Item.Next,x+216,y+452,84,44,"Next");
        }
        overlay.Board(r,y,width,514,Theme.Coal);
        r+=18;width-=36;
        if(contact==null)
        {
            Caption(r,y+30,width,52,party.players.Count==0?"No other players here yet":"Choose a player",30,Theme.Chalk);
            Caption(r,y+96,width,36,"Open a profile to chat or invite someone to play.",18,Theme.Haze);
            Caption(r,y+144,width,36,"Your nickname, activity and career stats are visible online.",17,Theme.Haze);
            return;
        }
        var p=contact;
        p.unread=false;
        Caption(r,y+8,width-126,46,p.Tag,25,Theme.Chalk);
        Choice(Item.Mute,r+width-115,y+12,115,38,p.muted?"Unmute":"Mute");
        Caption(r,y+52,width,28,p.here?$"Level {SaveData.LevelOf(p.rank,p.card.Prestige)}  /  {SaveData.Titles[p.card.Title].Name}     ·     {p.activity}     ·     {p.version}":"Offline",17,Theme.Haze);
        Caption(r,y+86,width,30,$"Best round   {p.round}      Runs   {p.runs}      Kills   {p.kills:N0}      Headshots   {p.heads:N0}",17,Gold);
        if(!p.here || p.muted) confirmingRoom=false;
        if(confirmingRoom)
        {
            Caption(r,y+160,width,42,joining==""?"Create a room and invite?":"Join this player's room?",26,Theme.Chalk);
            Caption(r,y+210,width,38,mode==Mode.Menu?"You will enter the multiplayer lobby.":"This will end your current solo session.",19,Gold);
            Choice(Item.Proceed,r,y+284,210,48,joining==""?"Create and invite":"Join room",true);
            Choice(Item.CancelInvite,r+226,y+284,148,48,"Cancel");
            return;
        }
        if(p.muted || !p.here)
        {
            Caption(r,y+166,width,42,p.muted?"Messages and invites muted for this session.":"This player has gone offline.",19,Theme.Haze);
            return;
        }
        if(p.Invited && !party.live) Caption(r,y+126,220,42,"Game invitation",20,Gold);
        else if(p.version!=Application.version) Unavailable(r,y+126,220,42,"Different version");
        else if(party.live && party.InviteRoom=="") Unavailable(r,y+126,220,42,"Room unavailable");
        else Choice(Item.Invite,r,y+126,220,42,party.live?"Invite to game":"Create and invite");
        if(p.Invited)
        {
            if(!party.live && p.version!=Application.version) Unavailable(r+222,y+126,166,42,"Wrong version");
            else if(!party.live) Choice(Item.JoinInvite,r+232,y+126,150,42,"Join game",true);
            Choice(Item.Dismiss,r+width-130,y+126,130,42,"Dismiss");
        }
        float topLine=y+344;
        for(int i=p.lines.Count-1;i>=0 && topLine>=y+186;i--)
        {
            string line=p.lines[i];
            var rows=new System.Collections.Generic.List<string>();
            while(line.Length>0)
            {
                int n=line.Length;
                while(n>1 && overlay.Measure(line.Substring(0,n),17)>width-6) n--;
                rows.Add(line.Substring(0,n));
                line=line.Substring(n);
            }
            for(int j=rows.Count-1;j>=0 && topLine>=y+186;j--,topLine-=25)
                Caption(r,topLine,width,25,rows[j],17,i==p.lines.Count-1?Theme.Chalk:Theme.Haze);
        }
        Field(Item.Direct,r,y+380,width-110,"Direct message",direct,"Type a message");
        Choice(Item.SendDirect,r+width-100,y+406,100,50,"Send",true);
        Caption(r,y+464,width,34,party.socialStatus!=""?party.socialStatus:"Live chat only. Enter sends.",17,party.socialStatus!=""?Gold:Theme.Haze);
    }

    async void SendDirect()
    {
        var to=contact;
        string text=direct;
        if(to!=null && await party.Send(to,text,false) && to==contact && direct==text)
        {
            direct="";
            if(page==Page.Players && typing==Item.Direct) EditText(Item.Direct);
        }
    }

    void PlayersAction(Item item,int index)
    {
        if(item==Item.Direct){EditText(item);return;}
        if(item==Item.SendDirect){SendDirect();return;}
        typing=Item.None;
        if(item==Item.Back && !confirmingRoom){page=socialReturn;ResetFocus();return;}
        if(item==Item.Next || item==Item.Previous){playerPage+=item==Item.Next?1:-1;return;}
        if(item==Item.Profile)
        {
            contact=shownPeers[index];
            direct=joining=party.socialStatus="";
            confirmingRoom=false;
            ResetFocus();
            return;
        }
        var p=contact;
        if(p==null) return;
        if(item==Item.Mute){p.muted=!p.muted;p.invite="";direct="";}
        if(item==Item.Dismiss) p.invite="";
        if(item==Item.Back || item==Item.CancelInvite){confirmingRoom=false;return;}
        if(!p.here || p.muted || party.busy || p.version!=Application.version) return;
        if(item==Item.Invite && party.live)
        {
            if(party.InviteRoom!="") _=party.Send(p,party.InviteRoom,true);
            return;
        }
        if(party.live) return;
        if(item==Item.Invite || item==Item.JoinInvite)
        {
            joining=item==Item.JoinInvite?p.invite:"";
            confirmingRoom=true;
            ResetFocus();
        }
        if(item!=Item.Proceed || !confirmingRoom) return;
        confirmingRoom=false;
        if(joining!="" && (!p.Invited || p.invite!=joining)){party.socialStatus="This invitation expired.";return;}
        if(mode!=Mode.Menu) Switch(Mode.Menu);
        page=Page.Party;
        online=true;
        Application.runInBackground=true;
        party.status="";
        if(joining!="")
        {
            p.invite="";
            party.Connect(false,true,joining);
        }
        else
        {
            party.mode=NightWatch.Contest.Zombies;
            party.level=difficulty;
            party.round=1;
            StartCoroutine(CreateRoom(p));
        }
    }
}
