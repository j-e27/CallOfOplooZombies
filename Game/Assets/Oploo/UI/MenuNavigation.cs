using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    Page returnPage,focusPage;
    Item pending;
    int focus=-1;
    bool squadMenu;
    float menuAt;
    AudioSource uiSound;

    void ResetFocus()
    {
        focus=-1;
        targets.Clear();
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
            case Item.ResetRecords:
                OplooSave.Reset();
                recordNotice="Stats cleared";
                recordNoticeUntil=Time.unscaledTime+3;
                break;
            case Item.Reset:
                Defaults.CopyTo(bindings,0);
                SaveBindings();
                notice="Default bindings restored";
                break;
            case Item.Secondary:
                if(party.playing) party.Leave("Left the match.");
                else Switch(Mode.Menu);
                break;
            case Item.Quit: Application.Quit();break;
        }
    }
    void DrawConfirm(float x,float y)
    {
        string action=pending switch {
            Item.ResetRecords=>"Reset stats", Item.Reset=>"Reset controls",
            Item.Quit=>"Quit game", _=>party.playing && party.host?"End match":"Leave match"};
        string detail=pending switch {
            Item.ResetRecords=>"All Singleplayer and Multiplayer stats on this PC will be erased.",
            Item.Reset=>"This replaces all custom keyboard and mouse bindings.",
            _ when party.playing && party.host=>"You are hosting. This will end the match for everyone.",
            _ when party.playing=>"You will disconnect from the current match.",
            _ when paused && mode==Mode.Survive=>"Your current run will end.",
            _=>"Return to the desktop?"};
        Fill(0,0,x*2+932,y*2+600,new Color(0,0,0,.78f));
        Fill(x+66,y+146,800,308,new Color(.052f,.06f,.07f));
        Fill(x+66,y+146,800,4,Ember);
        Caption(x+106,y+177,720,70,action.ToUpperInvariant()+"?",43,Mist);
        Caption(x+106,y+255,720,40,detail,20,Mist);
        Choice(Item.Cancel,x+106,y+351,345,60,"Cancel",21,Gold,true);
        Choice(Item.Confirm,x+481,y+351,345,60,action,21,new Color(1,.48f,.36f),true);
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
        float x=w/2-268,y=h/2-190;
        Fill(0,0,w,h,new Color(0,0,0,.68f));
        Fill(x-32,y-25,600,430,Ink);
        Caption(x,y,536,58,"MULTIPLAYER",44,Mist);
        Caption(x,y+64,536,38,watch.Finished?"Match complete":"Match in progress   /   You are still in play",19,Gold);
        overlay.Wash(x,y+123,536,60,Ember,210,326);
        Choice(Item.Primary,x,y+123,536,60,watch.Finished?"View results":"Return to match",22,Color.white);
        Choice(Item.Settings,x,y+194,536,54,"Settings",20,Mist);
        Choice(Item.Stats,x,y+258,536,54,"Stats",20,Mist);
        Choice(Item.Secondary,x,y+322,536,54,party.host?"End match for everyone":"Leave match",20,Gold);
    }

    bool Navigate(Keyboard key,bool enter,Mouse mouse)
    {
        var pad=Gamepad.current;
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
        if(focus>=0 && side!=0){
            var t=targets[focus];
            if(t.item==Item.Slider){ChangeLook(side);return true;}
            if(t.item==Item.Option){AdjustOption(t.index,side);return true;}
        }
        if(step==0 && page!=Page.Settings && page!=Page.Custom) step=side;
        if(step!=0){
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
