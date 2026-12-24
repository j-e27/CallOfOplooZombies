using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    enum Page { Home, Solo, Party, Custom, Settings, Stats, Confirm }
    Page page;
    int tab, roundChoice, startingRound=1;
    int sensitivity=PlayerPrefsDefault;
    const int PlayerPrefsDefault=7,LookMin=2,LookMax=30;
    bool draggingLook,showFps;
    int draggingOption=-1;
    // Every slider on the settings pages shares one track.
    const float TrackWidth=196;
    float trackLeft;
    static int SliderValue(float offset)=>Mathf.RoundToInt(OffTrack(offset/TrackWidth,LookMin,PlayerPrefsDefault,LookMax));
    static readonly int[] Starts={1,3,5,10,15};
    bool preRound,unlimitedMoney;
    const int KeysTab=1;
    static readonly string[] Tabs={"Look and aim","Keys","Display","Audio","HUD"};

    void LoadLook()
    {
        sensitivity=Mathf.Clamp(PlayerPrefs.GetInt("Oploo.Look",PlayerPrefsDefault),LookMin,LookMax);
    }
    void ChangeLook(int change,bool reset=false)
    {
        sensitivity=reset?PlayerPrefsDefault:Mathf.Clamp(sensitivity+change,LookMin,LookMax);
        PlayerPrefs.SetInt("Oploo.Look",sensitivity);
        if(!draggingLook) PlayerPrefs.Save();
    }
    void LoadDisplaySettings()
    {
        showFps=PlayerPrefs.GetInt("Oploo.ShowFps",0)!=0;
    }
    void ToggleShowFps()
    {
        showFps=!showFps;
        PlayerPrefs.SetInt("Oploo.ShowFps",showFps?1:0);
        PlayerPrefs.Save();
    }

    enum Item { None, Primary, Secondary, Custom, Settings, Stats, Fullscreen, Quit, Back, Previous, Next, Start,
        Slider, Reset, Tab0, Tab1, Tab2, Tab3, Tab4, Binding, ResetRecords, ShowFps, Party, HostRoom, JoinRoom, Nick, Invite, Ready, CopyCode, Rejoin, UpdateGame, Confirm, Cancel, Option, Solo, NetworkLan, NetworkOnline, RefreshRooms, Room, Money, RoundPick, Chat }
    readonly List<(Rect bounds,Item item,int index)> targets=new();
    Vector2 pointer;
    (Item item,int index) heardTarget;
    // Registers a clickable area and says whether it is the one under the mouse or in focus.
    bool Hot(Item item,float x,float y,float width,float height,int index=-1)
    {
        if(listening>=0) return false;
        Rect bounds=new(x,y,width,height);
        targets.Add((bounds,item,index));
        if(!((focus>=0?focus==targets.Count-1:bounds.Contains(pointer)) || item==Item.Slider && draggingLook ||
            item==Item.Option && draggingOption>=0 && draggingOption==index)) return false;
        if(uiSound && hover && heardTarget!=(item,index)) uiSound.PlayOneShot(hover,Value(Pref.Menu)*.01f);
        heardTarget=(item,index);
        return true;
    }
    // Selected things turn into a white direction sign with blue lettering, everywhere.
    void Selected(float x,float y,float w,float h,float radius=9)
        =>overlay.Round(x,y,w,h,radius,Theme.Chalk);

    void MenuButton(Item item,float x,float y,string title,bool primary)=>MenuButton(item,x,y,title,primary,Theme.Chalk);
    void MenuButton(Item item,float x,float y,string title,bool primary,Color tint)
    {
        bool over=Hot(item,x,y,MenuWidth,58);
        if(over) Selected(x,y,MenuWidth,58);
        else overlay.Round(x,y,MenuWidth,58,9,primary?Theme.Sign:Theme.Fade(Theme.Panel,.8f));
        var ink=over?Theme.SignInk:tint;
        Caption(x+22,y-1,MenuWidth-80,58,title,28,ink);
        if(over || primary) overlay.Arrow(x+MenuWidth-34,y+29,20,ink);
    }
    void SmallButton(Item item,float x,float y,string title)
    {
        bool over=Hot(item,x,y,124,42);
        if(over) Selected(x,y,124,42,7);
        Caption(x,y-1,124,42,title,19,over?Theme.SignInk:Theme.Chalk,true);
    }
    // Buttons inside a page. Danger is for the ones that destroy something.
    void Choice(Item item,float x,float y,float w,float h,string title,bool primary=false,bool danger=false,int index=-1)
    {
        bool over=Hot(item,x,y,w,h,index);
        if(over) Selected(x,y,w,h);
        else overlay.Round(x,y,w,h,9,primary?Theme.Sign:danger?new Color(.5f,.07f,.05f):Theme.Track);
        Caption(x+8,y-1,w-16,h,title,20,over?Theme.SignInk:Theme.Chalk,true);
    }
    // Shown while an action has to wait, so the button does not vanish or do nothing.
    void Unavailable(float x,float y,float w,float h,string title)
    {
        overlay.Round(x,y,w,h,9,Theme.Fade(Theme.Track,.5f));
        Caption(x+8,y-1,w-16,h,title,20,Theme.Fade(Theme.Haze,.4f),true);
    }
    void Switcher(float right,float cy,bool on)
    {
        overlay.Round(right-46,cy-12,46,24,12,on?Gold:new Color(.3f,.34f,.4f));
        overlay.Round(right-(on?22:44),cy-10,20,20,10,on?Theme.Night:Theme.Chalk);
    }
    (Item item,int index) At(Vector2 point)
    {
        foreach(var target in targets)
            if(target.bounds.Contains(point)) return (target.item,target.index);
        return (Item.None,-1);
    }
    // Scripted checks click where a button is drawn rather than at a remembered position.
    Vector2 Centre(Item item)
    {
        foreach(var target in targets) if(target.item==item) return target.bounds.center;
        return new Vector2(-1,-1);
    }
    void SelectTab(int value)
    {
        ResetFocus();
        tab=(value+Tabs.Length)%Tabs.Length;
        notice="";
    }

    void Activate(Item item,int index=-1)
    {
        if(uiSound && click) uiSound.PlayOneShot(click,Value(Pref.Menu)*.01f);
        if(item==Item.Cancel){page=returnPage; ResetFocus();return;}
        if(item==Item.Confirm){ConfirmAction();return;}
        // Clicking left of the middle of a value lowers it, anywhere else raises it.
        if(item==Item.Option)
        {
            bool lower=pointer.x>=trackLeft && pointer.x<trackLeft+TrackWidth*.5f;
            AdjustOption(index,focus<0 && lower?-1:1);
            return;
        }
        if(item==Item.Party || item==Item.Rejoin && page==Page.Home)
        {
            page=Page.Party;typing=Item.None;
            if(item==Item.Rejoin){PartyAction(item);return;}
            // Online players land on the public room list straight away.
            if(online && party.OnlineAvailable && !party.live){Application.runInBackground=true;party.Browse();}
            return;
        }
        if(page==Page.Party){PartyAction(item,index);return;}
        if(item==Item.Quit || item==Item.ResetRecords || item==Item.Secondary && (party.playing || paused && mode==Mode.Survive) ||
           item==Item.Reset && tab==KeysTab)
        { Ask(item);return; }
        switch(item)
        {
            case Item.Solo:
                page=focusPage=Page.Solo;
                ResetFocus();
                focus=0;
                break;
            case Item.Primary:
                if(squadMenu) CloseSquadMenu();
                else if(paused) SetPaused(false);
                else {if(mode==Mode.Menu){startingRound=1;preRound=false;unlimitedMoney=false;} Switch(Mode.Survive);}
                break;
            case Item.Secondary: Switch(mode==Mode.Menu?Mode.Walk:Mode.Menu);break;
            case Item.Custom: page=Page.Custom;break;
            case Item.Settings: page=Page.Settings;SelectTab(0);break;
            case Item.Stats: page=Page.Stats;break;
            case Item.Fullscreen: SetDisplay(!Screen.fullScreen);break;
            case Item.ShowFps: ToggleShowFps();break;
            case Item.Back: page=page==Page.Custom?Page.Solo:Page.Home;notice="";break;
            case Item.Previous: roundChoice=(roundChoice+Starts.Length-1)%Starts.Length;break;
            case Item.Next: roundChoice=(roundChoice+1)%Starts.Length;break;
            case Item.Start: startingRound=Starts[roundChoice];preRound=startingRound>1;Switch(Mode.Survive);break;
            case Item.RoundPick: roundChoice=index;break;
            case Item.Money: unlimitedMoney=!unlimitedMoney;break;
            case Item.Tab0: case Item.Tab1: case Item.Tab2: case Item.Tab3: case Item.Tab4:
                SelectTab((int)item-(int)Item.Tab0);break;
            case Item.Reset:
                if(tab==0) ChangeLook(0,true);
                ResetOptions(tab);
                break;
            case Item.Binding: listening=index;notice="";break;
        }
    }

    string recordNotice="";
    float recordNoticeUntil;
    bool RecordNoticeActive=>!string.IsNullOrEmpty(recordNotice) && Time.unscaledTime<recordNoticeUntil;

    // The mouse in the coordinates of whatever is on the screen now.
    float drawnScale=1;
    void ReadPointer(Mouse mouse)
    {
        pointer=mouse.position.ReadValue()/drawnScale;
        pointer.y=view.pixelHeight/drawnScale-pointer.y;
        if(!mouse.leftButton.isPressed) dragText=false;
    }
    void MenuInput(Keyboard key)
    {
        if(listening>=0){Listen(key);return;}
        bool enter=!key.leftAltKey.isPressed && !key.rightAltKey.isPressed &&
                   (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame);
        var mouse=Mouse.current;
        ReadPointer(mouse);
        // Arrow keys move the text cursor while you type, and the menu focus otherwise.
        if(EditKeys(key)) return;
        if(Navigate(key,enter,mouse)) return;
        if(mouse.leftButton.wasPressedThisFrame)
        {
            var hit=At(pointer);
            if(hit.item==Item.Slider) draggingLook=true;
            else if(hit.item==Item.Option && Ranged(hit.index) && pointer.x>=trackLeft-12) draggingOption=hit.index;
            else if(hit.item!=Item.None)
            {
                Activate(hit.item,hit.index);
                if((hit.item==Item.Nick || hit.item==Item.Invite) && typing==hit.item && CanType) PressText();
                suppressClick=true;
                return;
            }
            else typing=Item.None;
        }
        if(draggingLook || draggingOption>=0)
        {
            if(draggingLook)
            {
                int value=SliderValue(pointer.x-trackLeft);
                if(value!=sensitivity) ChangeLook(value-sensitivity);
            }
            else SlideOption(draggingOption,(pointer.x-trackLeft)/TrackWidth);
            if(mouse.leftButton.isPressed && !key.escapeKey.wasPressedThisFrame) return;
            draggingLook=false;draggingOption=-1;
            PlayerPrefs.Save();
        }
        if(page==Page.Confirm){if(key.escapeKey.wasPressedThisFrame) Activate(Item.Cancel);return;}
        if(squadMenu && page==Page.Home){
            if(key.escapeKey.wasPressedThisFrame) CloseSquadMenu();
            return;
        }
        if(page==Page.Party){PartyKeys(key,enter);return;}
        if(page==Page.Home)
        {
            if(mode==Mode.Menu && key.pKey.wasPressedThisFrame) Activate(Item.Party);
            else if(key.kKey.wasPressedThisFrame) Activate(Item.Settings);
            else if(mode==Mode.Menu && enter || paused && key.escapeKey.wasPressedThisFrame ||
                    mode==Mode.Survive && watch.Finished && key.rKey.wasPressedThisFrame) Activate(mode==Mode.Menu?Item.Solo:Item.Primary);
            else if(mode==Mode.Menu?key.vKey.wasPressedThisFrame:key.tabKey.wasPressedThisFrame) Activate(Item.Secondary);
            else if(key.sKey.wasPressedThisFrame && (mode==Mode.Menu || paused || mode==Mode.Survive && watch.Finished)) Activate(Item.Stats);
            return;
        }
        if(key.escapeKey.wasPressedThisFrame){Activate(Item.Back);return;}
        if(page==Page.Solo){
            if(enter) Activate(Item.Primary);
            else if(key.cKey.wasPressedThisFrame) Activate(Item.Custom);
            else if(key.vKey.wasPressedThisFrame) Activate(Item.Secondary);
            return;
        }
        if(page==Page.Stats)
        {
            if(key.rKey.wasPressedThisFrame) Activate(Item.ResetRecords);
            return;
        }
        int dir=(key.rightArrowKey.wasPressedThisFrame?1:0)-(key.leftArrowKey.wasPressedThisFrame?1:0);
        if(page==Page.Custom)
        {
            if(dir!=0) Activate(dir<0?Item.Previous:Item.Next);
            if(enter) Activate(Item.Start);
            else if(key.uKey.wasPressedThisFrame) Activate(Item.Money);
            return;
        }
        if(key.tabKey.wasPressedThisFrame) dir=1;
        // On the Settings pages the arrows only adjust the selected row; Tab still changes tabs.
        if(dir!=0 && (page!=Page.Settings || key.tabKey.wasPressedThisFrame)) SelectTab(tab+dir);
        if(key.rKey.wasPressedThisFrame) Activate(Item.Reset);
    }

    // Pages share one frame: a sign with the page's name, content, and a footer row.
    float footer;
    void DrawPage(float w,float h)
    {
        float pw=Mathf.Min(1180,w-.148f*w),x=(w-pw)*.5f,y=h*.5f-338;
        footer=h*.5f+286;
        if(page==Page.Confirm){DrawConfirm(w,h);return;}
        string title=page switch{Page.Solo=>"Singleplayer",Page.Custom=>"Custom match",Page.Stats=>"Stats",Page.Settings=>"Settings",_=>party.live?"Your room":"Multiplayer"};
        overlay.Sign(x,y,overlay.SignWidth(title,66),66,title);
        y+=92;
        switch(page)
        {
            case Page.Solo: SoloPage(x,y);break;
            case Page.Custom: CustomPage(x,y,pw);break;
            case Page.Stats: DrawRecordsPage(x,y,pw);break;
            case Page.Settings: SettingsPage(x,y,pw);break;
            default: PartyPage(x,y,pw);break;
        }
        bool room=page==Page.Party && party.live;
        if(page==Page.Party && party.busy) Unavailable(x,footer,120,46,"Back");
        else PageButton(Item.Back,x,room?170:120,room?"Leave room":"Back");
    }
    void PageButton(Item item,float x,float w,string title)=>Choice(item,x,footer,w,46,title);

    void SoloPage(float x,float y)
    {
        void Way(Item item,string title,string detail,bool primary)
        {
            MenuButton(item,x,y,title,primary);
            Caption(x+MenuWidth+28,y,460,58,detail,19,Theme.Haze);
            y+=70;
        }
        y+=16;
        Way(Item.Primary,"Start match",$"Round 1 in the house, with a pistol and {NightWatch.StartingPoints(1):N0} points.",true);
        Way(Item.Custom,"Custom match","Pick your starting round, or play with unlimited money.",false);
        Way(Item.Secondary,"Explore Oploo","Walk the village without zombies.",false);
    }

    Texture2D housePhoto;
    void CustomPage(float x,float y,float pw)
    {
        float left=pw*.5f-12,rx=x+left+24,rw=pw-left-24;
        overlay.Round(x,y,left,412,12,Theme.Panel);
        Caption(x+24,y+18,left-48,32,"Starting round",21,Theme.Chalk);
        float cell=(left-48-4*8)/5;
        for(int i=0;i<Starts.Length;i++)
        {
            float cx=x+24+i*(cell+8);
            bool over=Hot(Item.RoundPick,cx,y+58,cell,62,i),on=roundChoice==i;
            if(over) Selected(cx,y+58,cell,62);
            else overlay.Round(cx,y+58,cell,62,9,on?Theme.Sign:Theme.Track);
            Caption(cx,y+57,cell,62,Starts[i].ToString(),30,over?Theme.SignInk:Theme.Chalk,true);
            if(on) overlay.Round(cx+cell*.5f-12,y+126,24,4,2,Gold);
        }
        int round=Starts[roundChoice];
        Caption(x+24,y+140,left-48,28,round>1?$"You get {NightWatch.StartingPoints(round):N0} points and {NightWatch.StartingBuyTime(round):0} seconds to spend them.":"A normal game from the beginning.",18,Theme.Haze);
        Fill(x+24,y+188,left-48,1,Theme.Line);
        if(Hot(Item.Money,x+12,y+200,left-24,76)) overlay.Round(x+12,y+200,left-24,76,9,Theme.Fade(Theme.Sign,.8f));
        Caption(x+24,y+206,left-120,34,"Unlimited money",21,Theme.Chalk);
        Caption(x+24,y+238,left-120,28,"You never run out of points.",18,Theme.Haze);
        Switcher(x+left-24,y+238,unlimitedMoney);
        Choice(Item.Start,x+24,y+326,left-48,62,"Start match",true);
        overlay.Round(rx,y,rw,412,12,Theme.Panel);
        if(!housePhoto) housePhoto=Resources.Load<Texture2D>("HouseAtNight");
        overlay.Photo(housePhoto,rx+12,y+12,rw-24,(rw-24)*.56f);
        Caption(rx+24,y+rw*.56f+8,rw-48,34,"House on the Grotestraat",21,Theme.Chalk);
        Caption(rx+24,y+rw*.56f+40,rw-48,26,"You start in this house.",16,Theme.Haze);
    }

    void SettingsPage(float x,float y,float pw)
    {
        float gap=6,tw=(pw-gap*(Tabs.Length-1))/Tabs.Length;
        for(int i=0;i<Tabs.Length;i++)
        {
            float a=x+i*(tw+gap);
            bool over=Hot((Item)((int)Item.Tab0+i),a,y,tw,46),on=tab==i;
            if(over) Selected(a,y,tw,46);
            else overlay.Round(a,y,tw,46,9,on?Theme.Sign:Theme.Track);
            Caption(a+4,y-1,tw-8,46,Tabs[i],19,over?Theme.SignInk:on?Theme.Chalk:Theme.Haze,true);
        }
        y+=62;
        if(tab==KeysTab) KeysPage(x,y,pw);
        else OptionsPage(x,y,pw);
        PageButton(Item.Reset,x+pw-220,220,tab==KeysTab?"Reset all keys":"Reset this page");
    }

    void KeysPage(float x,float y,float pw)
    {
        const float Row=44;
        float cw=(pw-32)/3;
        // Exploration-only actions are hidden while a survival match is running.
        bool survival=mode==Mode.Survive;
        string[] titles={"Movement","Combat","Map and exploring"};
        for(int c=0;c<3;c++)
        {
            float cx=x+c*(cw+16),top=y+42;
            overlay.Round(cx,y,cw,450,12,Theme.Panel);
            Caption(cx+16,y+6,cw-32,34,titles[c],21,Theme.Chalk);
            for(int i=First[c+1];i<Last[c+1];i++)
            {
                if(survival && (i==(int)Bind.Labels || i==(int)Bind.Light)) continue;
                bool active=listening==i,over=Hot(Item.Binding,cx+6,top,cw-12,Row-2,i);
                if(over || active) overlay.Round(cx+6,top,cw-12,Row-2,8,Theme.Fade(Theme.Sign,.85f));
                string key=active?"Press a key":KeyName((Bind)i);
                float cap=overlay.KeyWidth(key,28);
                Caption(cx+16,top-1,cw-cap-38,Row-2,Names[i],18,Theme.Chalk);
                overlay.Key(cx+cw-16-cap,top+6,28,key,active);
                top+=Row;
            }
            if(c<2) continue;
            top+=8;
            Caption(cx+16,top,cw-32,30,"These keys are fixed",18,Theme.Haze);
            top+=34;
            foreach(var (name,key) in new[]{("Pause","Esc"),("Scoreboard","Tab"),("Chat","Enter"),("Swap weapon","Wheel"),("Fullscreen","F11")})
            {
                Caption(cx+16,top-1,cw-120,34,name,18,Theme.Haze);
                overlay.Key(cx+cw-16-overlay.KeyWidth(key,24),top+4,24,key);
                top+=36;
            }
        }
        string hint=listening>=0?"Press the new key or mouse button. Esc keeps the current one.":"Click an action to change its key.";
        Caption(x+140,footer,pw-380,46,notice!=""?notice:hint,18,notice!=""?Gold:Theme.Haze,true);
    }
}
