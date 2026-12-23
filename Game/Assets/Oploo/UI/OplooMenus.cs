using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    enum Page { Home, Solo, Party, Custom, Settings, Stats, Confirm }
    Page page;
    int tab, roundChoice, startingRound=1;
    int sensitivity=PlayerPrefsDefault;
    const int PlayerPrefsDefault=9;
    bool draggingLook,showFps;
    const float TrackStart=353,TrackWidth=412;
    static int SliderValue(float offset)=>Mathf.RoundToInt(Mathf.Lerp(2,30,offset/TrackWidth));
    static readonly int[] Starts={1,3,5,10,15};
    bool preRound,unlimitedMoney;
    static readonly string[] Tabs={"LOOK","MOVEMENT","COMBAT","INTERFACE","DISPLAY","AUDIO"};

    void LoadLook()
    {
        sensitivity=Mathf.Clamp(PlayerPrefs.GetInt("Oploo.Look",PlayerPrefsDefault),2,30);
    }
    void ChangeLook(int change,bool reset=false)
    {
        sensitivity=reset?PlayerPrefsDefault:Mathf.Clamp(sensitivity+change,2,30);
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
        Slider, Reset, Tab0, Tab1, Tab2, Tab3, Tab4, Binding, ResetRecords, ShowFps, Party, HostRoom, JoinRoom, Nick, Invite, Network, Ready, CopyCode, Rejoin, UpdateGame, Confirm, Cancel, Option, Tab5, Solo, NetworkLan, NetworkOnline, BrowseRooms, RefreshRooms, Room, Money }
    readonly System.Collections.Generic.List<(Rect bounds,Item item,int index)> targets=new();
    Vector2 pointer;
    (Item item,int index) heardTarget;
    bool Hot(Item item,float x,float y,float width,float height,int index=-1)
    {
        if(listening>=0) return false;
        Rect bounds=new(x,y,width,height);
        targets.Add((bounds,item,index));
        if(!(focus>=0?focus==targets.Count-1:bounds.Contains(pointer)) && !(item==Item.Slider && draggingLook)) return false;
        overlay.Wash(x,y,width,height,new Color(.88f,.28f,.06f,.34f),width*.27f,width*.73f);
        Fill(x,y+5,3,height-10,Gold);
        if(uiSound && hover && heardTarget!=(item,index)) uiSound.PlayOneShot(hover,Value(Pref.Menu)*.01f);
        heardTarget=(item,index);
        return true;
    }
    void Choice(Item item,float x,float y,float w,float h,string title,int size,Color colour,bool center=false)
    {
        bool over=Hot(item,x,y,w,h);
        Caption(x+(center?0:14),y,center?w:w-20,h,title,size,over?Color.white:colour,center);
    }
    (Item item,int index) At(Vector2 point)
    {
        foreach(var target in targets)
            if(target.bounds.Contains(point)) return (target.item,target.index);
        return (Item.None,-1);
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
        // Clicking the left chevron side of the value cell lowers it, the right side raises it.
        if(item==Item.Option)
        {
            float mid=optionCellLeft+optionCellWidth*.5f;
            bool cell=pointer.x>=optionCellLeft && pointer.x<=optionCellLeft+optionCellWidth;
            AdjustOption(index,cell && pointer.x<mid?-1:1);
            return;
        }
        if(item==Item.Party)
        {
            page=Page.Party;typing=Item.None;
            // Online players land on the public room list straight away.
            if(online && party.OnlineAvailable && !party.live){browsingRooms=true;Application.runInBackground=true;party.Browse();}
            return;
        }
        if(page==Page.Party){PartyAction(item,index);return;}
        if(item==Item.Quit || item==Item.ResetRecords || item==Item.Secondary && (party.playing || paused && mode==Mode.Survive) ||
           item==Item.Reset && tab>0 && tab<4)
        { Ask(item);return; }
        if(item==Item.Tab5){SelectTab(5);return;}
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
            case Item.Money: unlimitedMoney=!unlimitedMoney;break;
            case Item.Tab0: case Item.Tab1: case Item.Tab2: case Item.Tab3: case Item.Tab4:
                SelectTab((int)item-(int)Item.Tab0);break;
            case Item.Reset:
                if(tab==0) ResetLook();
                break;
            case Item.Binding: listening=index;notice="";break;
        }
    }

    string recordNotice="";
    float recordNoticeUntil;
    bool RecordNoticeActive=>!string.IsNullOrEmpty(recordNotice) && Time.unscaledTime<recordNoticeUntil;

    void MenuInput(Keyboard key)
    {
        if(listening>=0){Listen(key);return;}
        bool enter=!key.leftAltKey.isPressed && !key.rightAltKey.isPressed &&
                   (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame);
        var mouse=Mouse.current;
        float scale=Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f);
        pointer=mouse.position.ReadValue()/scale;
        pointer.y=view.pixelHeight/scale-pointer.y;
        if(Navigate(key,enter,mouse)) return;
        if(mouse.leftButton.wasPressedThisFrame)
        {
            var hit=At(pointer);
            if(hit.item==Item.Slider) draggingLook=true;
            else if(hit.item!=Item.None)
            {
                Activate(hit.item,hit.index);
                suppressClick=true;
                return;
            }
        }
        if(draggingLook)
        {
            int value=SliderValue(pointer.x-(view.pixelWidth/scale*.5f-466)-TrackStart);
            if(value!=sensitivity) ChangeLook(value-sensitivity);
            if(mouse.leftButton.isPressed && !key.escapeKey.wasPressedThisFrame) return;
            draggingLook=false;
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
            else if(mode==Mode.Menu && key.cKey.wasPressedThisFrame) Activate(Item.Custom);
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
        if(tab<4 && key.rKey.wasPressedThisFrame) Activate(Item.Reset);
        else if(tab==0)
        {
            if(key.upArrowKey.wasPressedThisFrame) ChangeLook(1);
            else if(key.downArrowKey.wasPressedThisFrame) ChangeLook(-1);
        }
    }

    void DrawPage(float w,float h)
    {
        float x=w*.5f-466,y=h*.5f-300;
        if(page==Page.Solo){
            overlay.Wash(0,0,w,h,new Color(.028f,.024f,.02f,.94f),w*.46f,w*.34f);
            float left=w*.074f,top=h*.5f-210;
            Caption(left,top,540,36,"CALL OF OPLOO   /   ZOMBIES",18,Gold);
            Caption(left,top+40,590,87,"SINGLEPLAYER",70,Mist);
            overlay.Wash(left,top+166,490,62,new Color(.7f,.13f,.06f),190,300);
            Choice(Item.Primary,left,top+166,490,62,"START MATCH",25,Color.white);
            Choice(Item.Custom,left,top+239,490,57,"Custom match",23,Mist);
            Choice(Item.Secondary,left,top+303,490,57,"Explore Oploo",23,Mist);
            Fill(left,top+380,366,1,new Color(1,1,1,.26f));
            Choice(Item.Back,left,top+395,190,49,"Back",19,Gold);
            return;
        }
        if(page==Page.Confirm){DrawConfirm(x,y);return;}
        if(page==Page.Party){PartyPage(x,y);return;}
        Fill(0,0,w,h,new Color(.017f,.021f,.024f,.93f));
        Fill(x,y+4,4,46,Ember);
        Caption(x+16,y,900,59,page==Page.Custom?"CUSTOM MATCH":page==Page.Stats?"STATS":"SETTINGS",46,Mist);
        Fill(x,y+74,932,1,new Color(.4f,.35f,.3f));
        Fill(x,y+77,932,1,new Color(0,0,0,.45f));
        Choice(Item.Back,x,y+545,210,55,"Back",19,Gold);
        if(page==Page.Stats)
        {
            DrawRecordsPage(x,y);
            return;
        }
        if(page==Page.Custom)
        {
            Caption(x,y+107,400,34,"SINGLEPLAYER   /   ENDLESS",21,Gold);
            Caption(x,y+148,415,36,"One player    /    House and garden",18,Mist);
            Fill(x,y+204,440,56,Ink);
            Caption(x+16,y+204,190,56,"STARTING ROUND",19,Mist);
            Choice(Item.Previous,x+210,y+204,58,56,"<",28,Gold,true);
            Fill(x+272,y+214,76,36,new Color(.11f,.095f,.08f,.92f));
            Caption(x+272,y+204,76,56,Starts[roundChoice].ToString(),26,Color.white,true);
            Choice(Item.Next,x+352,y+204,58,56,">",28,Gold,true);
            Fill(x,y+268,440,56,Ink);
            Choice(Item.Money,x,y+268,440,56,unlimitedMoney?"UNLIMITED MONEY    ON":"UNLIMITED MONEY    OFF    (click or U)",19,unlimitedMoney?Gold:Mist);
            Caption(x,y+330,440,26,Starts[roundChoice]>1?$"{NightWatch.StartingPoints(Starts[roundChoice]):N0} starting points  /  {NightWatch.StartingBuyTime(Starts[roundChoice]):0} s to buy first":"Use the arrows to change the opening round",17,Starts[roundChoice]>1?Gold:Mist);
            overlay.Wash(x,y+364,440,62,new Color(.66f,.156f,.06f),174,266);
            Fill(x,y+364,4,62,Gold);
            Choice(Item.Start,x,y+364,440,62,"START MATCH",23,Color.white);
            Fill(x+464,y+106,468,338,Ink);
            overlay.Photo(map.aerial,x+472,y+112,452,254);
            Caption(x+478,y+374,440,44,"HOUSE    /    GROTESTRAAT",19,Mist);
            Fill(x+472,y+422,452,1,new Color(.4f,.35f,.3f));
            Caption(x+472,y+428,452,28,"PDOK 2026    /    North up",15,Gold);
            Caption(x,y+481,900,37,"Start with full health and the starting sidearm. Retry keeps your chosen round.",18,Mist);
            return;
        }
        for(int i=0;i<Tabs.Length;i++)
        {
            float width=932f/Tabs.Length, a=x+width*i;
            if(tab==i) Fill(a,y+150,width-2,4,Gold);
            Choice(i==5?Item.Tab5:(Item)((int)Item.Tab0+i),a,y+92,width,57,Tabs[i],17,tab==i?Gold:Mist,true);
        }
        Fill(x,y+157,932,1,new Color(.34f,.3f,.26f,.55f));
        if(tab==0)
        {
            Fill(x,y+260,932,1,new Color(1,1,1,.16f));
            Caption(x+24,y+176,400,84,"Mouse sensitivity",23,Mist);
            Hot(Item.Slider,x+TrackStart-14,y+190,TrackWidth+28,56);
            float filled=TrackWidth*Mathf.InverseLerp(2,30,sensitivity);
            Fill(x+TrackStart,y+222,TrackWidth,7,new Color(.34f,.31f,.28f));
            Fill(x+TrackStart,y+224,TrackWidth,3,new Color(.13f,.115f,.1f));
            Fill(x+TrackStart,y+222,filled,7,Gold);
            Fill(x+TrackStart+filled-8,y+207,16,37,draggingLook?Color.white:Gold);
            Fill(x+791,y+190,106,56,new Color(.09f,.075f,.06f,.94f));
            overlay.Frame(x+791,y+190,106,56,1,new Color(1,.69f,.32f,.3f));
            Caption(x+791,y+190,106,56,sensitivity.ToString(),27,Color.white,true);
            Caption(x+24,y+276,880,40,"Drag the slider or use left and right when selected.",18,Mist);
            OptionRows(x,y,0);
            Choice(Item.Reset,x+646,y+545,286,55,"Reset look",19,Gold,true);
        }
        else if(tab>=4)
        {
            OptionRows(x,y,tab);
        }
        else
        {
            float spacing=tab==2?32:tab==1?36:54, height=spacing-1;
            float chipY=(height-32)*.5f;
            // Exploration-only actions are hidden while a survival match is running.
            bool survival=mode==Mode.Survive;
            int rowIndex=0;
            for(int i=First[tab];i<Last[tab];i++)
            {
                if(survival && (i==(int)Bind.Labels || i==(int)Bind.Light)) continue;
                float row=y+157+rowIndex*spacing;
                Fill(x,row+height,932,1,new Color(1,1,1,.1f));
                bool over=Hot(Item.Binding,x,row,932,height,i);
                bool active=listening==i;
                if(active) Fill(x,row,932,height,new Color(.51f,.17f,.035f,.88f));
                Caption(x+24,row,460,height,Names[i],21,over||active?Color.white:Mist);
                if(active)
                {
                    Fill(x+603,row+chipY,230,32,new Color(.66f,.24f,.06f,.92f));
                    Caption(x+603,row+chipY,230,32,"Press a key or mouse button",17,Color.white,true);
                }
                else
                {
                    Caption(x+603,row+chipY,230,32,KeyName((Bind)i),19,Gold,true);
                }
                rowIndex++;
            }
            if(tab==3) Caption(x+24,y+453,900,26,"Pause, menu and fullscreen keys are fixed",16,Mist);
            if(tab==2) Caption(x+24,y+453,900,24,"Mouse wheel   Swap weapon",15,Mist);
            string hint=listening>=0?"Choose the new input, or cancel to keep the current one":"Click an action to change its key or mouse button.";
            Caption(x+24,y+480,895,28,hint,18,Mist);
            Caption(x+24,y+508,895,26,notice,16,Gold);
            Choice(Item.Reset,x+646,y+545,286,55,"Reset all bindings",18,Gold,true);
        }
    }
}
