using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    enum Page { Home, Solo, Party, Custom, Settings, Stats, Report, Confirm, Classes, Players }
    Page page;
    int tab, startingRound=1;
    int sensitivity=PlayerPrefsDefault;
    const int PlayerPrefsDefault=12,LookMin=2,LookMax=30;
    bool draggingLook,showFps;
    int draggingOption=-1;
    // Every slider on the settings pages shares one track.
    const float TrackWidth=196;
    float trackLeft;
    static int SliderValue(float offset)=>Mathf.RoundToInt(OffTrack(offset/TrackWidth,LookMin,PlayerPrefsDefault,LookMax));
    static readonly int[] Starts={1,3,5,10,15};
    bool preRound;
    // What the custom match page shows, and what the running match uses.
    int customRound=1;
    NightWatch.MatchRules custom=NightWatch.MatchRules.Default,rules=NightWatch.MatchRules.Default;
    // One choice for singleplayer, custom matches and rooms you host.
    NightWatch.Difficulty difficulty;
    static NightWatch.MatchRules PlainRules(NightWatch.Difficulty level)
    {
        var plain=NightWatch.MatchRules.Default;
        plain.Level=level;
        return plain;
    }
    void LoadDifficulty()
    {
        // Scripted checks always play the normal game.
        if(!OplooSave.Scripted) difficulty=(NightWatch.Difficulty)Mathf.Clamp(PlayerPrefs.GetInt("Oploo.Difficulty",0),-1,0);
    }
    void SetDifficulty(int index)
    {
        difficulty=(NightWatch.Difficulty)(index-1);
        if(OplooSave.Scripted) return;
        PlayerPrefs.SetInt("Oploo.Difficulty",(int)difficulty);
        PlayerPrefs.Save();
    }
    bool draggingRound;
    float roundLeft,roundWidth=1;
    void StepRound(int change)=>customRound=Mathf.Clamp(customRound+change,1,NightWatch.LastStart);
    void SlideRound(float offset)
        =>customRound=Mathf.RoundToInt(Mathf.Lerp(1,NightWatch.LastStart,offset/roundWidth));
    const int KeysTab=1,DisplayTab=2;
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

    enum Item { None, ReportTab, HistoryPick, HistoryTurn, RewardKind, RewardPick, Prestige, DiaryDay, NewCamo, ContinueRun, NewRun, BoardSort, BoardPage, ProfilePlayer, ProfilePage, CamoMode, WeaponType, WeaponGroup, Closest, RoomMode, Joinable, Reward, Primary, Secondary, Custom, Settings, Stats, Fullscreen, Quit, Back, Previous, Next, Start,
        Slider, Reset, Tab0, Tab1, Tab2, Tab3, Tab4, Customize, ResetGraphics, Binding, ResetRecords, Report, RewardPage, ShowFps, Party, RoomPage, RefreshRooms, HostRoom, Nick, Ready, Rejoin, UpdateGame, PassHost, Rematch, Career, CamoGun, CamoPage, Paint, WeaponPage, LowerQuality, Confirm, Cancel, Option, Solo, NetworkLan, NetworkOnline, Room, Rule, Sparrows, Level, RoundTrack, Chat, Contest, Team, Area, MatchHealth,
        Players, Profile, Invite, JoinInvite, Direct, SendDirect, Mute, Proceed, CancelInvite, Dismiss,
        AddBot, DropBot, BotSkill, BotTeam,
        Classes, ClassPick, ClassName, ClassReset, ClassUndo, ClassCamo, ClassGun, ClassTake, ClassMain, ClassSide, ClassFirst, ClassSecond, ClassPerk, ClassRack }
    readonly List<(Rect bounds,Item item,int index)> targets=new();
    Vector2 pointer;
    bool menuIdle;
    (Item item,int index) retained;
    (Item item,int index) heardTarget;
    // Registers a clickable area and says whether it is the one under the mouse or in focus.
    bool Hot(Item item,float x,float y,float width,float height,int index=-1)
    {
        if(listening>=0 || ChoosingWeaponType && item is not (Item.WeaponType or Item.WeaponGroup)) return false;
        Rect bounds=new(x,y,width,height);
        targets.Add((bounds,item,index));
        if(restoreTarget==(item,index)){focus=targets.Count-1;restoreTarget=default;}
        if(!((focus>=0?focus==targets.Count-1:bounds.Contains(pointer) || retained==(item,index)) || item==Item.Slider && draggingLook || item==Item.RoundTrack && draggingRound ||
            item==Item.Option && draggingOption>=0 && draggingOption==index)) return false;
        if(uiSound && hover && heardTarget!=(item,index)) uiSound.PlayOneShot(hover,Value(Pref.Menu)*.01f);
        heardTarget=(item,index);
        return true;
    }
    void Selected(float x,float y,float w,float h)
        =>overlay.Panel(x,y,w,h,Theme.Bone);

    void ActionBar(float x,float y,float width,string title,bool active,Color tint)
    {
        overlay.Slant(x-4,y,width,58,8,active?Theme.Red:Theme.Slate);
        overlay.MenuLabel(x+18,y-1,width-70,58,title,32,active?Color.white:tint);
        if(active) overlay.MenuLabel(x+width-39,y-2,34,58,"»",32,Color.white);
    }
    void MenuButton(Item item,float x,float y,string title,bool primary)=>MenuButton(item,x,y,title,primary,Theme.Bone);
    void MenuButton(Item item,float x,float y,string title,bool primary,Color tint)
    {
        bool over=Hot(item,x,y,MenuWidth,58);
        ActionBar(x,y,MenuWidth,title.ToUpperInvariant(),over || primary && menuIdle,tint);
    }
    void SmallButton(Item item,float x,float y,string title)
    {
        bool over=Hot(item,x,y,124,42);
        if(over) Selected(x,y,124,42);
        else if(item!=Item.Quit) overlay.Board(x,y,124,42,Theme.Fade(Theme.Slate,.64f));
        Caption(x,y-1,124,42,title,19,over?Theme.Coal:item==Item.Quit?Theme.Haze:Theme.Chalk,true);
        if(item==Item.Stats && OplooSave.Current.NewGun>=0) UnlockDot(x+114,y+8);
    }
    // Buttons inside a page. Danger is for the ones that destroy something.
    void Choice(Item item,float x,float y,float w,float h,string title,bool primary=false,bool danger=false,int index=-1)
    {
        bool over=Hot(item,x,y,w,h,index);
        if(over) Selected(x,y,w,h);
        else if(primary) overlay.Plaque(x,y,w,h,Theme.Red,Theme.Chalk);
        else overlay.Board(x,y,w,h,danger?new Color(.5f,.07f,.05f):Theme.Slate);
        Caption(x+8,y-1,w-16,h,title,20,over?Theme.Coal:Theme.Chalk,true);
    }
    // Shown while an action has to wait, so the button does not vanish or do nothing.
    void Unavailable(float x,float y,float w,float h,string title)
    {
        overlay.Board(x,y,w,h,Theme.Fade(Theme.Slate,.5f));
        Caption(x+8,y-1,w-16,h,title,20,Theme.Fade(Theme.Haze,.4f),true);
    }
    void Switcher(float right,float cy,bool on)
    {
        overlay.Right(right-65,cy-18,36,on?"On":"Off",18,on?Theme.Chalk:Theme.Haze);
        Fill(right-54,cy-13,54,26,on?Theme.Good:new Color(.32f,.36f,.42f));
        Fill(right-(on?25:51),cy-10,22,20,on?Theme.Night:Theme.Chalk);
    }
    // The handle of a slider.
    void Knob(float cx,float cy)
    {
        Fill(cx-8,cy-14,16,28,Theme.Night);
        Fill(cx-6,cy-12,12,24,Theme.Chalk);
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

    void Activate(Item item,int index=-1,int optionDirection=1)
    {
        if(uiSound && click) uiSound.PlayOneShot(click,Value(Pref.Menu)*.01f);
        if(ChoosingWeaponType)
        {
            if(item==Item.WeaponGroup && index!=weaponType){weaponType=index;weaponPage=0;}
            weaponFilterOpen=false;
            Restore(Item.WeaponType,-1);
            return;
        }
        if(item==Item.Players){OpenPlayers();return;}
        if(page==Page.Players){PlayersAction(item,index);return;}
        if(item==Item.Cancel){page=returnPage; ResetFocus();return;}
        if(item==Item.Report && lastReport!=null)
        {
            reportReward=-1;
            reportTab=0;
            reportReturn=page;
            page=Page.Report;
            rewardPage=0;
            ResetFocus();
            return;
        }
        if(page==Page.Report && item==Item.Reward)
        {
            var reward=lastReport.Unlocks[index];
            reportReward=index;
            camoGun=reward.gun;
            camoPage=SaveData.FinishPage(reward.finish);
            Restore(Item.Paint,reward.finish);
            return;
        }
        if(page==Page.Report && reportReward>=0 && item is Item.Back or Item.Career)
        {
            Restore(Item.Reward,reportReward);
            reportReward=-1;
            return;
        }
        if(page==Page.Report && reportReward<0)
        {
            if(item==Item.Back){page=reportReturn;ResetFocus();}
            if(item==Item.ReportTab){reportTab=index;Restore(Item.ReportTab,index);}
            if(item==Item.RewardPage)
            {
                int pages=(lastReport.Unlocks.Count+RewardRows-1)/RewardRows;
                rewardPage=(rewardPage+index+pages)%pages;
            }
            return;
        }
        if(page==Page.Stats && item==Item.Back && careerTab==7 && historyPick>=0)
        {
            Restore(Item.HistoryPick,historyPick);
            historyPick=-1;
            return;
        }
        if(page==Page.Stats && item==Item.Back && careerTab is 7 or 8 or 9)
        {
            int from=careerTab;
            careerTab=from==7?0:from==8?3:1;
            Restore(Item.Career,from);
            return;
        }
        if(item==Item.HistoryPick){historyPick=index;ResetFocus();return;}
        if(item==Item.HistoryTurn){historyPage+=index;return;}
        if(item is Item.RewardKind or Item.RewardPick){RewardAction(item,index);return;}
        if(item==Item.DiaryDay){diaryDay=index;return;}
        if(item==Item.Prestige){Ask(item);return;}
        if(page==Page.Stats && item==Item.Back && careerTab is 4 or 5)
        {
            careerTab=careerTab==5?0:2;
            if(careerTab==2) Restore(Item.CamoGun,camoGun);
            else Restore(Item.Career,5);
            return;
        }
        if(item==Item.BoardSort){boardCategory=index;boardPage=0;return;}
        if(item==Item.BoardPage){boardPage+=index;return;}
        if(item==Item.ProfilePlayer)
        {
            profilePeer=index<0?null:profileRows[index];
            return;
        }
        if(item==Item.ProfilePage){profilePage+=index;return;}
        if(item==Item.Career)
        {
            if(careerTab==4 && index==2) Restore(Item.CamoGun,camoGun);
            else Restore(Item.Career,index);
            careerTab=index;
            historyPage=0;historyPick=-1;
            return;
        }
        if(item==Item.Closest){closestFirst=!closestFirst;weaponPage=0;return;}
        if(item==Item.WeaponType)
        {
            weaponFilterOpen=true;
            Restore(Item.WeaponGroup,weaponType);
            return;
        }
        if(item==Item.WeaponPage){weaponPage=(weaponPage+index+WeaponPages)%WeaponPages;return;}
        if(item==Item.NewCamo)
        {
            int gun=OplooSave.Current.NewGun;
            if(gun>=0){weaponType=0;closestFirst=false;weaponPage=gun/RowsPerPage;Activate(Item.CamoGun,gun);}
            return;
        }
        if(item==Item.CamoGun)
        {
            camoGun=index;
            int finish=OplooSave.Current.FinishFor(index);
            camoPage=SaveData.FinishPage(finish);
            if(page==Page.Stats)
            {
                careerTab=4;
                int goal=NextPattern(index).goal;
                if(goal>=0){camoPage=goal/6;finish=goal+4;}
            }
            int fresh=OplooSave.Current.progress[index].FirstNew;
            if(fresh>0)
            {
                camoPage=SaveData.FinishPage(fresh);
                Restore(Item.CamoMode,camoPage<4?0:camoPage);
            }
            else Restore(Item.Paint,finish);
            return;
        }
        if(item==Item.CamoMode){camoPage=index;Restore(Item.CamoMode,index);return;}
        if(item==Item.CamoPage){camoPage=index;return;}
        if(item==Item.Paint)
        {
            var profile=OplooSave.Current;
            if(!profile.CanEquip(camoGun,index)) return;
            profile.progress[camoGun].paint=index;
            OplooSave.Save();
            return;
        }
        if(item==Item.PassHost){Ask(item);return;}
        if(item==Item.Rematch){party.Signal(4,Vector3.zero);return;}
        if(item==Item.Confirm){ConfirmAction();return;}
        if(item==Item.Customize)
        {
            StoreOption((int)Pref.Quality,CustomQuality);
            PlayerPrefs.Save();
            // The first custom control replaces the button in the focus order.
            return;
        }
        if(item==Item.ResetGraphics){Ask(item);return;}
        if(item==Item.Option){AdjustOption(index,optionDirection);return;}
        if(item==Item.Party || item==Item.Rejoin && page==Page.Home)
        {
            page=Page.Party;typing=Item.None;
            if(item==Item.Rejoin){PartyAction(item);return;}
            return;
        }
        if(item==Item.Classes){OpenClasses();return;}
        if(page==Page.Classes){ClassAction(item,index);return;}
        if(page==Page.Party){PartyAction(item,index);return;}
        if(item==Item.Quit || item==Item.ResetRecords || item==Item.Secondary && (party.playing || paused && mode==Mode.Survive) ||
           item==Item.Reset)
        { Ask(item);return; }
        switch(item)
        {
            case Item.Solo:
                ReadSolo();
                page=focusPage=Page.Solo;soloPreview=checkpoint!=null?Item.ContinueRun:Item.Primary;
                ResetFocus();
                focus=0;
                break;
            case Item.ContinueRun:
                if(checkpoint==null) return;
                resuming=checkpoint;
                customRun=false;startingRound=1;preRound=false;rules=PlainRules(checkpoint.level);
                Switch(Mode.Survive);
                break;
            case Item.NewRun: Ask(Item.NewRun);break;
            case Item.Primary:
                if(mode==Mode.Menu && page==Page.Solo && checkpoint!=null){Ask(Item.NewRun);return;}
                if(squadMenu) CloseSquadMenu();
                else if(party.playing){if(watch.Finished) party.Reopen();}
                else if(paused) SetPaused(false);
                else {if(mode==Mode.Menu){customRun=false;startingRound=1;preRound=false;rules=PlainRules(difficulty);} Switch(Mode.Survive);}
                break;
            case Item.Secondary: Switch(mode==Mode.Menu?Mode.Walk:Mode.Menu);break;
            case Item.Custom: page=Page.Custom;break;
            case Item.Settings: page=Page.Settings;SelectTab(0);break;
            case Item.Stats: weaponFilterOpen=false;profilePeer=null;profilePage=0;careerTab=3;page=Page.Stats;break;
            case Item.Fullscreen: SetDisplay(!Screen.fullScreen);break;
            case Item.ShowFps: ToggleShowFps();break;
            case Item.Back: page=page==Page.Custom?Page.Solo:page==Page.Settings && party.live && !party.playing?Page.Party:Page.Home;notice="";break;
            case Item.Previous: StepRound(-1);break;
            case Item.Next: StepRound(1);break;
            case Item.Start: customRun=true;startingRound=customRound;rules=custom;rules.Level=difficulty;preRound=startingRound>1;Switch(Mode.Survive);break;
            case Item.Sparrows: custom.Sparrows=(NightWatch.SparrowRule)index;break;
            case Item.Level: SetDifficulty(index);break;
            case Item.Rule:
                if(index==0) custom.Money=!custom.Money;
                else if(index==1) custom.Health=!custom.Health;
                else if(index==2) custom.NoReloads=!custom.NoReloads;
                else custom.Ammo=!custom.Ammo;
                break;
            case Item.Tab0: case Item.Tab1: case Item.Tab2: case Item.Tab3: case Item.Tab4:
                SelectTab((int)item-(int)Item.Tab0);break;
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
        if(page==Page.Players && typing==Item.Direct)
        {
            if(enter){SendDirect();return;}
            if(key.escapeKey.wasPressedThisFrame){typing=Item.None;return;}
        }
        if(page==Page.Party && party.live && typing==Item.Nick)
        {
            if(key.escapeKey.wasPressedThisFrame){party.nickname=party.Local.name;typing=Item.None;return;}
            if(enter){FinishNickname();return;}
            if(!mouse.leftButton.wasPressedThisFrame) return;
            if(At(pointer).item!=Item.Nick) FinishNickname();
        }
        // Holding an arrow key runs through the rounds. Navigate handles the rows of choices.
        if(page==Page.Custom && OnRoundControl)
        {
            int way=(Tap(key.rightArrowKey)?1:0)-(Tap(key.leftArrowKey)?1:0);
            if(way!=0){StepRound(way);return;}
        }
        if(page==Page.Party && !party.live && !party.busy && !party.Mismatch && typing==Item.None)
        {
            float wheel=mouse.scroll.ReadValue().y;
            if(wheel!=0 || key.pageDownKey.wasPressedThisFrame || key.pageUpKey.wasPressedThisFrame)
            {
                TurnRooms(wheel<0 || key.pageDownKey.wasPressedThisFrame?1:-1);
                return;
            }
        }
        if(Navigate(key,enter,mouse)) return;
        if(mouse.leftButton.wasPressedThisFrame)
        {
            var hit=At(pointer);
            if(ChoosingWeaponType){Activate(hit.item,hit.index);return;}
            if(hit.item==Item.Slider) draggingLook=true;
            else if(hit.item==Item.RoundTrack) draggingRound=true;
            else if(hit.item==Item.Option && Ranged(hit.index) && pointer.x>=trackLeft-12) draggingOption=hit.index;
            else if(hit.item!=Item.None)
            {
                Activate(hit.item,hit.index,hit.item==Item.Option?OptionClick(hit.index,pointer.x):1);
                if(hit.item is Item.Nick or Item.ClassName or Item.Direct && typing==hit.item && CanType) PressText();
                suppressClick=true;
                return;
            }
            else if(typing==Item.ClassName) EndClassName();
            else typing=Item.None;
        }
        if(draggingLook || draggingOption>=0 || draggingRound)
        {
            if(draggingRound) SlideRound(pointer.x-roundLeft);
            else if(draggingLook)
            {
                int value=SliderValue(pointer.x-trackLeft);
                if(value!=sensitivity) ChangeLook(value-sensitivity);
            }
            else SlideOption(draggingOption,(pointer.x-trackLeft)/TrackWidth);
            if(mouse.leftButton.isPressed && !key.escapeKey.wasPressedThisFrame) return;
            draggingLook=draggingRound=false;draggingOption=-1;
            PlayerPrefs.Save();
        }
        if(page==Page.Confirm){if(key.escapeKey.wasPressedThisFrame) Activate(Item.Cancel);return;}
        if(squadMenu && page==Page.Home){
            if(key.escapeKey.wasPressedThisFrame) CloseSquadMenu();
            return;
        }
        if(page==Page.Party){PartyKeys(key,enter);return;}
        if(page==Page.Classes)
        {
            // The first Escape or Enter only ends typing.
            if(typing==Item.ClassName){if(enter || key.escapeKey.wasPressedThisFrame) EndClassName();}
            else if(key.escapeKey.wasPressedThisFrame) Activate(Item.Back);
            return;
        }
        if(page==Page.Home)
        {
            if(mode==Mode.Menu && key.pKey.wasPressedThisFrame) Activate(Item.Party);
            else if(key.kKey.wasPressedThisFrame) Activate(Item.Settings);
            else if(mode==Mode.Menu && enter || paused && key.escapeKey.wasPressedThisFrame ||
                    mode==Mode.Survive && watch.Finished && key.rKey.wasPressedThisFrame) Activate(mode==Mode.Menu?Item.Solo:Item.Primary);
            else if(mode==Mode.Menu?key.vKey.wasPressedThisFrame:mode!=Mode.Walk && key.tabKey.wasPressedThisFrame) Activate(Item.Secondary);
            else if(key.sKey.wasPressedThisFrame && (mode==Mode.Menu || paused || mode==Mode.Survive && watch.Finished)) Activate(Item.Stats);
            return;
        }
        if(key.escapeKey.wasPressedThisFrame){Activate(Item.Back);return;}
        if(page==Page.Report) return;
        if(page==Page.Solo){
            if(enter) Activate(checkpoint!=null?Item.ContinueRun:Item.Primary);
            else if(key.cKey.wasPressedThisFrame) Activate(Item.Custom);
            return;
        }
        if(page==Page.Stats)
        {
            if(careerTab==5 && key.rKey.wasPressedThisFrame) Activate(Item.ResetRecords);
            return;
        }
        if(page==Page.Custom)
        {
            if(enter) Activate(Item.Start);
            else if(key.uKey.wasPressedThisFrame) Activate(Item.Rule,0);
            return;
        }
        int dir=(key.rightArrowKey.wasPressedThisFrame?1:0)-(key.leftArrowKey.wasPressedThisFrame?1:0);
        if(key.tabKey.wasPressedThisFrame) dir=1;
        // On the Settings pages the arrows only adjust the selected row; Tab still changes tabs.
        if(dir!=0 && (page!=Page.Settings || key.tabKey.wasPressedThisFrame)) SelectTab(tab+dir);
        if(key.rKey.wasPressedThisFrame) Activate(Item.Reset);
    }

    // Pages share one frame: a sign with the page's name, content, and a footer row.
    float footer;
    int reportReward=-1;
    void DrawPage(float w,float h)
    {
        float pw=Mathf.Min(1180,w-.148f*w),x=(w-pw)*.5f,y=h*.5f-338;
        footer=h*.5f+286;
        if(page==Page.Confirm){DrawConfirm(w,h);return;}
        string title=page switch{Page.Players=>"Online players",Page.Solo=>"Singleplayer",Page.Custom=>"Custom Game",Page.Report=>"After-action report",Page.Stats=>"Profile",Page.Settings=>"Settings",Page.Classes=>classCamo>0?"Weapon camos":"Classes",_=>party.live || creatingRoom?"Your room":"Multiplayer"};
        if(!(page==Page.Report && reportReward>=0 || page==Page.Stats && careerTab==4 && !RecordNoticeActive || page==Page.Classes && classCamo>0))
        {
            overlay.Slant(x+5,y,overlay.Measure(title.ToUpperInvariant(),46)+52,66,9,Theme.Red);
            overlay.MenuLabel(x+26,y-2,560,66,title.ToUpperInvariant(),46,Theme.Bone);
        }
        y+=92;
        switch(page)
        {
            case Page.Players: PlayersPage(x,y,pw);break;
            case Page.Solo: SoloPage(x,y,pw);break;
            case Page.Custom: CustomPage(x,y,pw);break;
            case Page.Report:
                if(reportReward<0 && lastReport?.record!=null)
                    for(int i=0;i<2;i++) Choice(Item.ReportTab,x+pw-372+i*190,y-80,182,46,i==0?"Rewards":"Statistics",reportTab==i,index:i);
                if(reportReward>=0) CamoPanel(x,y,pw,OplooSave.Current);
                else ReportPanel(x,y,pw);
                break;
            case Page.Stats:
                if(careerTab==0) Choice(Item.Career,x+pw-476,y-80,208,46,"Manage profile",index:5);
                if(careerTab==0) Choice(Item.Career,x+pw-476-196,y-80,188,46,"Match history",index:7);
                if(careerTab==1) Choice(Item.Career,x+pw-(lastReport==null?250:518),y-80,250,46,$"Side quests   /   Diary {OplooSave.Current.Pages} of {Diary.Count}",index:9);
                if(careerTab==3) Choice(Item.Career,x+pw-(lastReport==null?208:476),y-80,208,46,"Customise card",index:8);
                if(lastReport!=null && careerTab is not (4 or 7 or 8 or 9)) Choice(Item.Report,x+pw-252,y-80,252,46,"Last match report");
                DrawRecordsPage(x,y,pw);break;
            case Page.Settings: SettingsPage(x,y,pw);break;
            case Page.Classes: ClassesPage(x,y,pw);break;
            default: PartyPage(x,y,pw);break;
        }
        if(padMenu && (page is Page.Solo or Page.Custom or Page.Settings) && !(page==Page.Settings && tab==KeysTab) && !RecordNoticeActive)
            Caption(x+130,footer,pw-370,46,page==Page.Settings?"D-pad   Adjust     LB / RB   Tabs     B   Back":"D-pad   Move     A   Select     B   Back",17,Theme.Haze,true);
        bool room=page==Page.Party && party.live;
        if(page==Page.Party && (party.busy || creatingRoom)) Unavailable(x,footer,120,46,"Back");
        else PageButton(Item.Back,x,room?170:120,room?"Leave room":"Back");
    }
    void PageButton(Item item,float x,float w,string title)=>Choice(item,x,footer,w,46,title);

    Texture2D duskPhoto;
    Item soloPreview=Item.Primary;
    void SoloPage(float x,float y,float pw)
    {
        void Way(Item item,string title,int row)
        {
            MenuButton(item,x,y+row*70,title,row==0);
            if(targets.Count>0 && (focus>=0?focus==targets.Count-1:targets[^1].bounds.Contains(pointer))) soloPreview=item;
        }
        bool saved=checkpoint!=null;
        if(saved) Way(Item.ContinueRun,"Continue",0);
        Way(saved?Item.NewRun:Item.Primary,saved?"New Game":"Play survival",saved?1:0);
        Way(Item.Custom,"Custom Game",saved?2:1);
        bool resume=saved && soloPreview==Item.ContinueRun;
        float rx=x+MenuWidth+36,rw=pw-MenuWidth-36;
        bool customMode=soloPreview==Item.Custom;
        if(!housePhoto) housePhoto=Resources.Load<Texture2D>("HouseAtNight");
        if(!duskPhoto) duskPhoto=Resources.Load<Texture2D>("MenuDusk");
        overlay.Board(rx,y,rw,392,Theme.Coal);
        overlay.Photo(customMode?duskPhoto:housePhoto,rx+10,y+10,rw-20,250);
        Caption(rx+24,y+273,rw-48,36,customMode?"Custom Game":resume?$"Continue   /   Round {checkpoint.match.round}":"Survival",26,Theme.Chalk);
        overlay.Paragraph(rx+24,y+317,rw-48,64,customMode?"Choose your starting round and customize the rules.":
            resume?$"{NightWatch.LevelNames[(int)checkpoint.level+1]}   /   {checkpoint.match.seats[0].kills:N0} kills   /   {checkpoint.match.seats[0].points:N0} points":
            $"Survive as long as you can. Start round 1 in the house with a pistol and {NightWatch.StartingPoints(1):N0} points.",19,Theme.Haze);
        if(saved) y+=70;
        Fill(x,y+164,MenuWidth,1,Theme.Line);
        Caption(x,y+184,MenuWidth,32,saved?"New game difficulty":"Survival difficulty",21,Theme.Chalk);
        Options(Item.Level,x,y+228,MenuWidth,NightWatch.LevelNames,(int)difficulty+1);
        Caption(x,y+286,MenuWidth,44,NightWatch.LevelNotes[(int)difficulty+1],18,Theme.Haze);
    }
    // Three choices side by side, with the chosen one marked.
    void Options(Item item,float x,float y,float width,string[] names,int chosen)
    {
        float cell=(width-8*(names.Length-1))/names.Length;
        for(int i=0;i<names.Length;i++)
        {
            float cx=x+i*(cell+8);
            bool over=Hot(item,cx,y,cell,44,i),on=chosen==i;
            if(over) Selected(cx,y,cell,44);
            else overlay.Board(cx,y,cell,44,on?Theme.Red:Theme.Slate);
            Caption(cx+6,y-1,cell-12,44,names[i],19,over?Theme.Coal:on?Theme.Chalk:Theme.Haze,true);
            if(on) Fill(cx+cell*.5f-12,y+48,24,4,Gold);
        }
    }

    static readonly string[] Packs={"Off","Normal","Every round"};
    Texture2D housePhoto;
    void CustomPage(float x,float y,float pw)
    {
        float left=pw*.5f-12,rx=x+left+24,rw=pw-left-24;
        const float Tall=512;
        overlay.Board(x,y,left,Tall,Theme.Coal);
        // The round: a slider for the big steps, buttons and arrow keys for the small ones.
        Caption(x+24,y+16,left-250,44,"Starting round",21,Theme.Chalk);
        for(int side=-1;side<=1;side+=2)
        {
            float bx=side<0?x+left-196:x+left-68;
            bool over=Hot(side<0?Item.Previous:Item.Next,bx,y+16,44,44);
            if(over) Selected(bx,y+16,44,44);
            else overlay.Board(bx,y+16,44,44,Theme.Slate);
            overlay.Arrow(bx+22,y+38,17,over?Theme.Coal:Theme.Chalk,side<0);
        }
        Caption(x+left-152,y+14,84,46,customRound.ToString(),36,Gold,true);
        roundLeft=x+36;roundWidth=left-72;
        if(Hot(Item.RoundTrack,x+12,y+68,left-24,36)) overlay.Board(x+12,y+68,left-24,36,Theme.Fade(Theme.Red,.8f));
        float reach=roundWidth*Mathf.InverseLerp(1,NightWatch.LastStart,customRound);
        Fill(roundLeft,y+83,roundWidth,6,Theme.Slate);
        Fill(roundLeft,y+83,Mathf.Max(6,reach),6,Gold);
        Knob(roundLeft+reach,y+86);
        string shopping=$"{NightWatch.StartingBuyTime(customRound):0} seconds";
        Caption(x+24,y+106,left-48,26,customRound==1?"Start from the beginning.":
            custom.Money?$"You get {shopping} to go shopping first.":
            $"You get {NightWatch.StartingPoints(customRound):N0} points and {shopping} to spend them.",17,Theme.Haze);
        Fill(x+24,y+142,left-48,1,Theme.Line);

        Caption(x+24,y+150,left-48,32,"Hell mussen",21,Theme.Chalk);
        Options(Item.Sparrows,x+24,y+186,left-48,Packs,(int)custom.Sparrows);
        Fill(x+24,y+250,left-48,1,Theme.Line);

        Caption(x+24,y+256,left-48,28,"Player rules",19,Theme.Haze);
        float row=y+282;
        void Rule(int index,string title,string detail,bool on)
        {
            if(Hot(Item.Rule,x+12,row,left-24,55,index)) overlay.Board(x+12,row,left-24,58,Theme.Fade(Theme.Red,.8f));
            Caption(x+24,row+3,left-154,30,title,21,Theme.Chalk);
            Caption(x+24,row+30,left-154,24,detail,16,Theme.Haze);
            Switcher(x+left-24,row+29,on);
            row+=56;
        }
        Rule(0,"Unlimited money","You never run out of points.",custom.Money);
        Rule(1,"Unlimited health","Nothing can hurt you.",custom.Health);
        Rule(2,"No reloads","Fire until your ammo runs out.",custom.NoReloads);
        Rule(3,"Unlimited ammo","Your spare ammo never runs out.",custom.Ammo);

        overlay.Board(rx,y,rw,Tall,Theme.Coal);
        if(!housePhoto) housePhoto=Resources.Load<Texture2D>("HouseAtNight");
        overlay.Photo(housePhoto,rx+12,y+12,rw-24,268);
        Caption(rx+24,y+288,rw-48,32,"Difficulty",21,Theme.Chalk);
        Options(Item.Level,rx+24,y+324,rw-48,NightWatch.LevelNames,(int)difficulty+1);
        Caption(rx+24,y+384,rw-48,28,NightWatch.LevelNotes[(int)difficulty+1],17,Theme.Haze);
        Choice(Item.Start,rx+24,y+Tall-86,rw-48,62,"Start game",true);
    }

    void SettingsPage(float x,float y,float pw)
    {
        float gap=6,tw=(pw-gap*(Tabs.Length-1))/Tabs.Length;
        for(int i=0;i<Tabs.Length;i++)
        {
            float a=x+i*(tw+gap);
            bool over=Hot((Item)((int)Item.Tab0+i),a,y,tw,46),on=tab==i;
            if(over) Selected(a,y,tw,46);
            else overlay.Board(a,y,tw,46,on?Theme.Red:Theme.Slate);
            Caption(a+4,y-1,tw-8,46,Tabs[i],19,over?Theme.Coal:on?Theme.Chalk:Theme.Haze,true);
        }
        y+=62;
        if(tab==KeysTab) KeysPage(x,y,pw);
        else if(tab==DisplayTab) DisplayPage(x,y,pw);
        else OptionsPage(x,y,pw);
        PageButton(Item.Reset,x+pw-220,220,tab==KeysTab?"Reset all keys":tab==DisplayTab?"Reset display":"Reset this page");
    }

    void KeysPage(float x,float y,float pw)
    {
        const float Row=40;
        float cw=(pw-32)/3;
        bool walk=mode==Mode.Walk,playing=mode==Mode.Survive;
        bool versus=playing && watch.Versus,ladder=versus && watch.Mode==NightWatch.Contest.GunGame;
        bool Visible(Bind action)=>action switch {
            Bind.Crouch=>!walk,
            Bind.Labels or Bind.Light or Bind.Player=>!playing,
            Bind.Ping=>!walk && (!playing || party.playing && (!versus || watch.Mode==NightWatch.Contest.Teams)),
            Bind.Map=>!party.playing,
            Bind.Repair=>!versus,
            Bind.Interact or Bind.Swap or Bind.Frag or Bind.Decoy=>!ladder,
            Bind.Reload=>!playing || !watch.Rules.NoReloads,
            _=>true};
        if(walk) cw=(pw-16)/2;
        string[] titles={"Movement","Combat",party.playing?"Match controls":playing?"Map":"Map and exploring"};
        for(int c=0;c<3;c++)
        {
            if(walk && c==1) continue;
            float cx=x+(walk && c==2?1:c)*(cw+16),top=y+42;
            overlay.Board(cx,y,cw,450,Theme.Coal);
            Caption(cx+16,y+6,cw-32,34,titles[c],21,Theme.Chalk);
            for(int i=First[c+1];i<Last[c+1];i++)
            {
                if(!Visible((Bind)i)) continue;
                if(i==(int)Bind.AltMelee) continue;
                if(i==(int)Bind.Melee)
                {
                    float right=cx+cw-12;
                    for(int slot=i+1;slot>=i;slot--)
                    {
                        bool waiting=listening==slot;
                        string label=waiting?"...":(SharedBinding(slot)?"!  ":"")+KeyName((Bind)slot);
                        float width=overlay.KeyWidth(label,26)+12;
                        right-=width;
                        bool hover=Hot(Item.Binding,right,top,width,Row-2,slot);
                        if(SharedBinding(slot)) overlay.Board(right,top,width,Row-2,new Color(.55f,.09f,.07f));
                        else if(hover || waiting) overlay.Board(right,top,width,Row-2,waiting?Theme.Red:Theme.Slate);
                        overlay.Key(right+6,top+5,26,label,waiting);
                    }
                    Caption(cx+16,top-1,right-cx-18,Row-2,Names[i],18,Theme.Chalk);
                    top+=Row;
                    continue;
                }
                bool active=listening==i,over=Hot(Item.Binding,cx+6,top,cw-12,Row-2,i);
                bool shared=SharedBinding(i);
                if(over) overlay.Frame(cx+4,top-2,cw-8,Row+2,2,Theme.Chalk);
                if(over || active || shared)
                    overlay.Board(cx+6,top,cw-12,Row-2,shared?new Color(over?.72f:.49f,.09f,.07f):active?Theme.Red:Theme.Slate);
                string key=active?"Listening...":(shared?"!  ":"")+KeyName((Bind)i);
                float cap=overlay.KeyWidth(key,28);
                Caption(cx+16,top-1,cw-cap-38,Row-2,Names[i],18,Theme.Chalk);
                overlay.Key(cx+cw-16-cap,top+4,28,key,active);
                top+=Row;
            }
            if(c<2) continue;
            top+=8;
            Fill(cx+16,top-4,cw-32,1,Theme.Line);
            Caption(cx+16,top,cw-32,30,"Fixed controls",18,Theme.Haze);
            top+=34;
            foreach(var (name,key) in new[]{("Pause","Esc"),("Scoreboard","Tab"),("Chat","Enter"),("Swap weapon","Wheel"),("Fullscreen","F11")})
            {
                if((key=="Tab" || key=="Enter") && mode!=Mode.Menu && !party.playing) continue;
                if(key=="Wheel" && (walk || ladder)) continue;
                Caption(cx+16,top-1,cw-120,34,key=="Esc" && party.playing?"Match menu":name,18,Theme.Haze);
                overlay.Key(cx+cw-16-overlay.KeyWidth(key,24),top+4,24,key);
                top+=36;
            }
        }
        var target=focus>=0 && focus<targets.Count?(targets[focus].item,targets[focus].index):At(pointer);
        if(listening<0 && target.item==Item.Binding && SharedBinding(target.index))
        {
            int other=System.Array.IndexOf(bindings,bindings[target.index]);
            if(other==target.index) other=System.Array.LastIndexOf(bindings,bindings[target.index]);
            Fitted(x+140,footer,pw-380,46,"!   Also triggers "+Names[other],18,Gold);
            return;
        }
        string hint=listening>=0?"Press the new key or mouse button. Esc keeps the current one.":"Select an action to change its key.";
        Caption(x+140,footer,pw-380,46,notice!=""?notice:hint,18,notice!=""?Gold:Theme.Haze,true);
    }
}
