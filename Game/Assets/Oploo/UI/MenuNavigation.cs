using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    Page returnPage,focusPage;
    Item pending;
    int focus=-1;
    bool padMenu;
    bool OnRoundControl=>focus>=0 && focus<targets.Count && targets[focus].item is Item.RoundTrack or Item.Previous or Item.Next;
    bool squadMenu;
    float menuAt;
    AudioSource uiSound;

    (Item item,int index) restoreTarget;
    void Restore(Item item,int index)
    {
        ResetFocus();
        focusPage=page;
        restoreTarget=(item,index);
    }

    // Prefer a neighbour in the same lane, then the nearest diagonal.
    void MoveFocus(int horizontal,int vertical)
    {
        if(focus<0){focus=0;return;}
        var from=targets[focus].bounds;
        float best=float.PositiveInfinity;
        int next=focus;
        for(int i=0;i<targets.Count;i++)
        {
            var to=targets[i].bounds;
            var delta=to.center-from.center;
            float along=vertical!=0?vertical*delta.y:horizontal*delta.x;
            if(along<=1) continue;
            float across=vertical!=0?Mathf.Abs(delta.x):Mathf.Abs(delta.y);
            float gap=across-(vertical!=0?to.width+from.width:to.height+from.height)*.5f;
            float distance=along+across*.4f+Mathf.Max(0,gap)*3;
            if(gap>0) distance+=1200;
            if(distance>=best) continue;
            best=distance;
            next=i;
        }
        focus=next;
    }

    void ResetFocus()
    {
        focus=-1;
        restoreTarget=default;
        targets.Clear();
        retained=default;
        heardTarget=default;
        menuAt=Time.unscaledTime;
    }
    void Ask(Item action)
    {
        if(page==Page.Confirm) return;
        returnPage=page;
        pending=action;
        page=Page.Confirm;
        ResetFocus();
        focus=0;
        focusPage=page;
    }
    void ConfirmAction()
    {
        if(page!=Page.Confirm) return;
        page=returnPage;
        ResetFocus();
        switch(pending)
        {
            case Item.LowerQuality:
                StoreOption((int)Pref.Quality,Mathf.Max(1,Value(Pref.Quality)-1));
                PlayerPrefs.Save();
                break;
            case Item.ResetRecords:
                OplooSave.Reset();
                GloveRig.Dress();
                currentReport=lastReport=null;
                if(mode==Mode.Survive && !watch.Finished) BeginReport();
                careerTab=0;recordNotice="Career cleared";
                recordNoticeUntil=Time.unscaledTime+3;
                break;
            case Item.Prestige: EnterPrestige();break;
            case Item.ResetGraphics: ResetCustomGraphics();break;
            case Item.Reset:
                if(tab!=KeysTab)
                {
                    if(tab==0) ChangeLook(0,true);
                    ResetOptions(tab);
                    break;
                }
                Defaults.CopyTo(bindings,0);
                SaveBindings();
                notice="Default bindings restored";
                break;
            case Item.NewRun:
                if(ForgetSolo()) Activate(Item.Primary);
                break;
            case Item.PassHost: if(party.CanPass) party.LeaveRoom();break;
            case Item.Secondary:
                if(party.playing && party.host) party.Reopen();
                else if(party.playing) party.Leave("Left the match.");
                else if(party.live) party.LeaveRoom();
                else if(!SavingSolo || SaveSolo()) Switch(Mode.Menu);
                break;
            case Item.Quit: Application.Quit();break;
        }
    }
    void DrawConfirm(float w,float h)
    {
        if(pending==Item.LowerQuality)
        {
            float left=(w-660)*.5f,top=(h-260)*.5f;
            int current=Value(Pref.Quality);
            string lower=GraphicsLevel.All[current-1].Name;
            overlay.Board(left,top,660,260,Theme.Panel);
            Caption(left+32,top+22,596,48,"Lower graphics quality?",34,Theme.Chalk);
            Caption(left+32,top+78,596,32,$"You averaged {slowFps} FPS on {GraphicsLevel.All[current].Name} this match.",21,Gold);
            Caption(left+32,top+112,596,32,$"We recommend {lower} for smoother play.",20,Theme.Chalk);
            Choice(Item.Cancel,left+32,top+174,282,56,"Keep current");
            Choice(Item.Confirm,left+346,top+174,282,56,"Apply "+lower,true);
            return;
        }
        string action=pending switch {
            Item.Prestige=>"Enter prestige "+SaveData.Roman[Mathf.Min(SaveData.MaxPrestige,OplooSave.Current.prestige+1)],
            Item.ResetGraphics=>"Reset custom graphics",
            Item.ResetRecords=>"Reset career", Item.Reset=>tab==KeysTab?"Reset all keys":"Reset this page",
            Item.NewRun=>"Replace saved run", Item.Secondary when SavingSolo=>"Save and leave",
            Item.PassHost=>"Transfer and leave", Item.Quit=>"Quit game", _=>party.live && !party.playing?"Leave room":party.playing && party.host?"End match":"Leave match"};
        string detail=pending switch {
            Item.Prestige=>"Your level starts again at 1. Stats, records, camos, weapon levels and rewards stay. You cannot undo this.",
            Item.NewRun=>"Your saved Survival run will be replaced. Career progress will stay intact.",
            Item.Secondary when SavingSolo=>"Continue this run from Singleplayer next time.",
            Item.PassHost=>"The other players reconnect to a new host and continue the match.",
            Item.ResetRecords=>"Permanently erase all XP, levels, stats, records, challenges, camo progress and finishes on this PC.",
            Item.ResetGraphics=>"Clear your overrides and use the "+presets[Value(Pref.Base)]+" preset as the base? Display settings stay the same.",
            Item.Reset when tab==DisplayTab=>"Restore the default display settings? Your saved Custom setup stays available.",
            Item.Reset=>tab==KeysTab?"Every action goes back to its original key.":"Restore the defaults for "+Tabs[tab]+"? Other pages stay as they are.",
            _ when party.live && !party.playing=>"Another player will host the room. The others will reconnect automatically.",
            _ when party.playing && party.host=>"This ends the match and returns everyone to the same room.",
            _ when party.playing && watch.Versus=>"You leave the others. You can rejoin for a short while.",
            _ when party.playing=>"You leave your squad. You can rejoin for a short while.",
            _ when paused && mode==Mode.Survive=>"This ends your current run.",
            _=>"See you next time."};
        const float Width=640,Height=250;
        float x=(w-Width)*.5f,y=(h-Height)*.5f;
        overlay.Board(x,y,Width,Height,new Color(.045f,.06f,.092f,.98f));
        Caption(x+32,y+26,Width-64,52,action+"?",40,Theme.Chalk);
        Caption(x+32,y+82,Width-64,54,detail,20,Theme.Haze);
        Choice(Item.Cancel,x+32,y+164,280,56,pending==Item.Quit || pending==Item.Secondary?"Stay":"Cancel");
        Choice(Item.Confirm,x+328,y+164,280,56,action,pending==Item.Prestige,pending!=Item.Prestige);
    }
    void CloseSquadMenu()
    {
        squadMenu=false;
        page=Page.Home;
        ResetFocus();
        Cursor.lockState=watch.Finished?CursorLockMode.None:CursorLockMode.Locked;
    }
    void SquadMenu(float w,float h)
    {
        MenuShade(w,h);
        float x=MenuLeft(w),y=h*.5f-262;
        overlay.GameName(x,y-12,.43f);
        Caption(x-2,y+82,700,100,!watch.Finished?"Match menu":watch.Versus?"Match over":"Game over",80,Theme.Chalk);
        Caption(x,y+194,640,34,watch.Finished?watch.Versus?Verdict():$"Your squad fell in round {watch.Round}.":"The game keeps running. Your survivor is still out there.",20,watch.Finished?Theme.Haze:Gold);
        float row=y+262;
        MenuButton(Item.Primary,x,row,watch.Finished?"View results":"Back to the match",true);
        MenuButton(Item.Secondary,x,row+66,party.host?"Return everyone to room":"Leave match",false,party.host?new Color(1,.61f,.54f):Theme.Chalk);
        SmallButton(Item.Settings,x,row+144,"Settings");
        SmallButton(Item.Stats,x+134,row+144,"Profile");
        if(watch.Versus && !watch.Finished && watch.Mode!=NightWatch.Contest.GunGame) SmallButton(Item.Classes,x+268,row+144,"Classes");
        if(!watch.Finished && party.CanPass) MenuButton(Item.PassHost,x,row+214,"Transfer host and leave",false);
        if(party.playing && !watch.Finished && !watch.Out) SquadHud(w,h);
    }

    bool Navigate(Keyboard key,bool enter,Mouse mouse)
    {
        var pad=Gamepad.current;
        if(mouse.delta.ReadValue().sqrMagnitude>0 || mouse.leftButton.wasPressedThisFrame || key.anyKey.wasPressedThisFrame) padMenu=false;
        if(pad!=null && (pad.dpad.ReadValue()!=Vector2.zero || pad.buttonSouth.wasPressedThisFrame ||
            pad.buttonEast.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame)) padMenu=true;
        if(mouse.delta.ReadValue().sqrMagnitude>0 || mouse.leftButton.wasPressedThisFrame) focus=-1;
        if(pad?.buttonEast.wasPressedThisFrame==true){
            if(page==Page.Confirm) Activate(Item.Cancel);
            else if(page!=Page.Home) Activate(Item.Back);
            else if(squadMenu) CloseSquadMenu();
            else if(paused) SetPaused(false);
            return true;
        }
        int step=(key.downArrowKey.wasPressedThisFrame || pad?.dpad.down.wasPressedThisFrame==true?1:0)
                -(key.upArrowKey.wasPressedThisFrame || pad?.dpad.up.wasPressedThisFrame==true?1:0);
        int side=(key.rightArrowKey.wasPressedThisFrame || pad?.dpad.right.wasPressedThisFrame==true?1:0)
                -(key.leftArrowKey.wasPressedThisFrame || pad?.dpad.left.wasPressedThisFrame==true?1:0);
        if(page==Page.Settings && (pad?.rightShoulder.wasPressedThisFrame==true || pad?.leftShoulder.wasPressedThisFrame==true)){
            SelectTab(tab+(pad.rightShoulder.wasPressedThisFrame?1:-1));return true;
        }
        if(targets.Count==0) return false;
        if(focus>=targets.Count) focus=-1;
        if(page==Page.Settings && focus<0 && side!=0)
        {
            var hovered=At(pointer);
            if(hovered.item==Item.Option){AdjustOption(hovered.index,side);return true;}
        }
        if(focus>=0 && side!=0){
            var t=targets[focus];
            if(t.item==Item.Slider){ChangeLook(side);return true;}
            if(t.item==Item.Option){AdjustOption(t.index,side);return true;}
        }
        // The difficulty row is shorter than the other rows of choices, so it has its own end.
        if(page==Page.Custom && side!=0 && focus>=0 && targets[focus].item==Item.Level)
        {
            int at=targets[focus].index;
            focus+=Mathf.Clamp(at+side,0,NightWatch.LevelNames.Length-1)-at;
            return true;
        }
        if(page==Page.Custom && side!=0)
        {
            // A horizontal press edits only the focused control.
            if(focus>=0 && targets[focus].item is Item.Sparrows or Item.Level) focus+=Mathf.Clamp(targets[focus].index+side,0,2)-targets[focus].index;
            else if(OnRoundControl) StepRound(side);
            else if(focus>=0 && targets[focus].item==Item.Rule) Activate(Item.Rule,targets[focus].index);
            return true;
        }
        if((page==Page.Stats && careerTab==4 || page==Page.Classes && classCamo>0 || page==Page.Report && reportReward>=0)
            && (pad?.rightShoulder.wasPressedThisFrame==true || pad?.leftShoulder.wasPressedThisFrame==true))
        {
            camoPage=(camoPage+(pad.rightShoulder.wasPressedThisFrame?1:5))%6;
            Restore(Item.Paint,4+6*camoPage);
            return true;
        }
        if((step!=0 || side!=0) && page is Page.Classes or Page.Stats or Page.Report or Page.Party or Page.Solo)
        {
            if(typing==Item.ClassName) EndClassName();
            typing=Item.None;
            MoveFocus(side,step);
            return true;
        }
        if(step==0 && page!=Page.Settings) step=side;
        // The settings tabs sit side by side, so left and right walk along them.
        if(step==0 && page==Page.Settings && focus>=0 && focus<Tabs.Length) step=side;
        if(step!=0){
            if(typing==Item.ClassName) EndClassName();
            typing=Item.None;
            focus=focus<0?(step>0?0:targets.Count-1):(focus+step+targets.Count)%targets.Count;
            return true;
        }
        if((enter && focus>=0) || pad?.buttonSouth.wasPressedThisFrame==true){
            if(focus<0){focus=0;return true;}
            var t=targets[focus];
            Activate(t.item,t.index);
            return true;
        }
        return false;
    }
}
