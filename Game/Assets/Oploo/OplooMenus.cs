using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    enum Page { Home, Custom, Settings, Stats }
    Page page;
    int tab, roundChoice, startingRound=1;
    int sensitivity=PlayerPrefsDefault;
    const int PlayerPrefsDefault=12;
    bool draggingLook,showFps;
    const float TrackStart=353,TrackWidth=412;
    static int SliderValue(float offset)=>Mathf.RoundToInt(Mathf.Lerp(2,30,offset/TrackWidth));
    static readonly int[] Starts={1,3,5,10};
    static readonly string[] Tabs={"LOOK","MOVEMENT","SURVIVAL","INTERFACE","DISPLAY"};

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
        Slider, Reset, Tab0, Tab1, Tab2, Tab3, Tab4, Binding, ResetRecords, ShowFps }
    readonly System.Collections.Generic.List<(Rect bounds,Item item,int index)> targets=new();
    Vector2 pointer;
    bool Hot(Item item,float x,float y,float width,float height,int index=-1)
    {
        if(listening>=0) return false;
        Rect bounds=new(x,y,width,height);
        targets.Add((bounds,item,index));
        if(!bounds.Contains(pointer) && !(item==Item.Slider && draggingLook)) return false;
        overlay.Panel(x,y,width,height,new Color(.87f,.32f,.063f,.4f),true);
        Fill(x,y,4,height,Gold);
        overlay.Frame(x,y,width,height,1,new Color(1,.82f,.52f,.5f));
        return true;
    }
    void Choice(Item item,float x,float y,float w,float h,string title,int size,Color colour,bool center=false)
    {
        bool over=Hot(item,x,y,w,h);
        Caption(x+(center?0:14),y,w,h,title,size,over?Color.white:colour,center);
    }
    (Item item,int index) At(Vector2 point)
    {
        foreach(var target in targets)
            if(target.bounds.Contains(point)) return (target.item,target.index);
        return (Item.None,-1);
    }
    void SelectTab(int value)
    {
        tab=(value+Tabs.Length)%Tabs.Length;
        notice="";
    }

    void Activate(Item item,int index=-1)
    {
        switch(item)
        {
            case Item.Primary:
                if(paused) SetPaused(false);
                else {if(mode==Mode.Menu) startingRound=1; Switch(Mode.Survive);}
                break;
            case Item.Secondary: Switch(mode==Mode.Menu?Mode.Walk:Mode.Menu);break;
            case Item.Custom: page=Page.Custom;break;
            case Item.Settings: page=Page.Settings;SelectTab(0);break;
            case Item.Stats: page=Page.Stats;break;
            case Item.Fullscreen: SetDisplay(!Screen.fullScreen);break;
            case Item.ShowFps: ToggleShowFps();break;
            case Item.Quit: Application.Quit();break;
            case Item.Back: page=Page.Home;notice="";break;
            case Item.Previous: roundChoice=(roundChoice+Starts.Length-1)%Starts.Length;break;
            case Item.Next: roundChoice=(roundChoice+1)%Starts.Length;break;
            case Item.Start: startingRound=Starts[roundChoice];Switch(Mode.Survive);break;
            case Item.Tab0: case Item.Tab1: case Item.Tab2: case Item.Tab3: case Item.Tab4:
                SelectTab((int)item-(int)Item.Tab0);break;
            case Item.Reset:
                if(tab==0) ChangeLook(0,reset:true);
                else if(tab!=4) {Defaults.CopyTo(bindings,0);SaveBindings();notice="Default bindings restored";}
                break;
            case Item.Binding: listening=index;notice="";break;
            case Item.ResetRecords:
                OplooSave.Reset();
                recordNotice="Records cleared";
                recordNoticeUntil=Time.unscaledTime+2.5f;
                break;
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
        if(page==Page.Home)
        {
            if(key.kKey.wasPressedThisFrame) Activate(Item.Settings);
            else if(mode==Mode.Menu && enter || paused && key.escapeKey.wasPressedThisFrame ||
                    mode==Mode.Survive && watch.Finished && key.rKey.wasPressedThisFrame) Activate(Item.Primary);
            else if(mode==Mode.Menu?key.vKey.wasPressedThisFrame:key.tabKey.wasPressedThisFrame) Activate(Item.Secondary);
            else if(mode==Mode.Menu && key.cKey.wasPressedThisFrame) Activate(Item.Custom);
            else if(key.sKey.wasPressedThisFrame && (mode==Mode.Menu || paused || mode==Mode.Survive && watch.Finished)) Activate(Item.Stats);
            return;
        }
        if(key.escapeKey.wasPressedThisFrame){Activate(Item.Back);return;}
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
            return;
        }
        if(key.tabKey.wasPressedThisFrame) dir=1;
        if(dir!=0) SelectTab(tab+dir);
        if(key.rKey.wasPressedThisFrame) Activate(Item.Reset);
        else if(tab==0)
        {
            if(key.upArrowKey.wasPressedThisFrame) ChangeLook(1);
            else if(key.downArrowKey.wasPressedThisFrame) ChangeLook(-1);
        }
    }

    void DrawPage(float w,float h)
    {
        float x=w*.5f-466,y=h*.5f-300;
        Fill(0,0,w,h,new Color(.017f,.021f,.024f,.93f));
        Fill(x,y+4,4,46,Ember);
        Caption(x+16,y,900,59,page==Page.Custom?"CUSTOM MATCH":page==Page.Stats?"RECORDS":"SETTINGS",46,Mist);
        Caption(x+685,y+10,265,36,"OPLOO    /    LOCAL",17,Gold);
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
            Caption(x,y+107,400,34,"ENDLESS SURVIVAL",21,Gold);
            Caption(x,y+148,415,36,"One player    /    House and garden",18,Mist);
            Fill(x,y+209,440,62,Ink);
            Caption(x+16,y+209,190,62,"STARTING ROUND",19,Mist);
            Choice(Item.Previous,x+210,y+209,58,62,"<",28,Gold,true);
            Fill(x+272,y+218,76,44,new Color(.11f,.095f,.08f,.92f));
            Caption(x+272,y+209,76,62,Starts[roundChoice].ToString(),26,Color.white,true);
            Choice(Item.Next,x+352,y+209,58,62,">",28,Gold,true);
            Caption(x,y+282,430,33,"Use the arrows to change the opening round",17,Mist);
            overlay.Panel(x,y+345,440,62,new Color(.66f,.156f,.06f),true);
            Fill(x,y+345,4,62,Gold);
            Choice(Item.Start,x,y+345,440,62,"START MATCH",23,Color.white);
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
            Choice((Item)((int)Item.Tab0+i),a,y+92,width,57,Tabs[i],19,tab==i?Gold:Mist,true);
        }
        Fill(x,y+157,932,1,new Color(.34f,.3f,.26f,.55f));
        if(tab==0)
        {
            Fill(x,y+176,932,84,Ink);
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
            Caption(x+24,y+276,880,40,"Drag the slider or click the track to adjust both axes.",18,Mist);
            Choice(Item.Reset,x+646,y+545,286,55,"Reset look",19,Gold,true);
        }
        else if(tab==4)
        {
            Fill(x,y+176,932,84,Ink);
            bool over=Hot(Item.Fullscreen,x,y+176,932,84);
            Caption(x+24,y+176,420,84,"Window mode",23,over?Color.white:Mist);
            Fill(x+618,y+194,240,48,new Color(.09f,.075f,.06f,.94f));
            overlay.Frame(x+618,y+194,240,48,1,new Color(1,.69f,.32f,.3f));
            Caption(x+618,y+194,240,48,Screen.fullScreen?"Borderless fullscreen":"Windowed",19,Gold,true);
            Fill(x,y+270,932,84,Ink);
            bool overFps=Hot(Item.ShowFps,x,y+270,932,84);
            Caption(x+24,y+270,420,84,"Show FPS",23,overFps?Color.white:Mist);
            Fill(x+618,y+288,240,48,new Color(.09f,.075f,.06f,.94f));
            overlay.Frame(x+618,y+288,240,48,1,new Color(1,.69f,.32f,.3f));
            Caption(x+618,y+288,240,48,showFps?"On":"Off",19,showFps?Gold:Mist,true);
            Caption(x+24,y+366,880,40,"Click a row to switch window mode or toggle the FPS counter.",18,Mist);
        }
        else
        {
            float spacing=tab==2?42:54, height=tab==2?40:52;
            float chipY=(height-32)*.5f;
            // Exploration-only actions are hidden while a survival match is running.
            bool survival=mode==Mode.Survive;
            int rowIndex=0;
            for(int i=First[tab];i<Last[tab];i++)
            {
                if(survival && (i==(int)Bind.Labels || i==(int)Bind.Light)) continue;
                float row=y+157+rowIndex*spacing;
                if(rowIndex%2==0) Fill(x,row,932,height,Ink);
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
                    Fill(x+603,row+chipY,230,32,new Color(.1f,.085f,.07f,.86f));
                    overlay.Frame(x+603,row+chipY,230,32,1,new Color(1,.69f,.32f,over?.6f:.24f));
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
