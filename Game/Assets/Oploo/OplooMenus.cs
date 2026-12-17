using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    enum Page { Home, Custom, Settings, Stats }
    Page page;
    int tab, roundChoice, startingRound=1;
    int sensitivity=PlayerPrefsDefault;
    const int PlayerPrefsDefault=12;
    bool draggingLook;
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

    enum Item { None, Primary, Secondary, Custom, Settings, Stats, Fullscreen, Quit, Back, Previous, Next, Start,
        Slider, Reset, Tab0, Tab1, Tab2, Tab3, Tab4, Binding, ResetRecords }
    readonly System.Collections.Generic.List<(Rect bounds,Item item,int index)> targets=new();
    Vector2 pointer;
    bool Hot(Item item,float x,float y,float width,float height,int index=-1)
    {
        if(listening>=0) return false;
        Rect bounds=new(x,y,width,height);
        targets.Add((bounds,item,index));
        if(!bounds.Contains(pointer) && !(item==Item.Slider && draggingLook)) return false;
        overlay.Panel(x,y,width,height,new Color(.87f,.32f,.063f,.47f),true);
        Fill(x,y,4,height,Gold);
        return true;
    }
    void Choice(Item item,float x,float y,float w,float h,string title,int size,Color colour,bool center=false)
    {
        bool over=Hot(item,x,y,w,h);
        Caption(x+(center?0:10),y,w,h,title,size,over?Color.white:colour,center);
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
            else if((mode==Mode.Menu || paused && !watch.Finished) && key.rKey.wasPressedThisFrame) Activate(Item.ResetRecords);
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
        Fill(0,0,w,h,new Color(.017f,.021f,.024f,.91f));
        Caption(x,y,900,59,page==Page.Custom?"CUSTOM MATCH":page==Page.Stats?"RECORDS":"SETTINGS",46,Mist);
        Caption(x+669,y+10,265,36,"OPLOO    /    LOCAL",17,Gold);
        Fill(x,y+74,932,1,new Color(.4f,.35f,.3f));
        Choice(Item.Back,x,y+545,210,55,"ESC    Back",19,Gold);
        if(page==Page.Stats)
        {
            DrawRecordsPage(x,y);
            return;
        }
        if(page==Page.Custom)
        {
            Caption(x,y+107,400,34,"ENDLESS SURVIVAL",21,Gold);
            Caption(x,y+148,415,36,"One player    /    House and garden",18,Mist);
            Fill(x,y+209,424,62,Ink);
            Caption(x+14,y+209,225,62,"STARTING ROUND",19,Mist);
            Choice(Item.Previous,x+242,y+209,70,62,"<",28,Gold,true);
            Caption(x+306,y+209,56,62,Starts[roundChoice].ToString(),25,Color.white,true);
            Choice(Item.Next,x+356,y+209,68,62,">",28,Gold,true);
            Caption(x,y+282,430,33,"Left or right to change the opening round",17,Mist);
            overlay.Panel(x,y+345,423,62,new Color(.66f,.156f,.06f),true);
            Choice(Item.Start,x,y+345,423,62,"ENTER    START MATCH",23,Color.white);
            Fill(x+482,y+106,450,318,Ink);
            overlay.Photo(map.aerial,x+488,y+112,438,250);
            Caption(x+498,y+367,403,48,"HOUSE    /    GROTESTRAAT",19,Mist);
            Caption(x+488,y+430,450,30,"PDOK 2026    /    North up",15,Gold);
            Caption(x,y+481,880,37,"Start with full health and the starting sidearm. Retry keeps your chosen round.",18,Mist);
            return;
        }
        for(int i=0;i<Tabs.Length;i++)
        {
            float width=932f/Tabs.Length, a=x+width*i;
            if(tab==i) Fill(a,y+149,width-2,3,Gold);
            Choice((Item)((int)Item.Tab0+i),a,y+92,width,57,Tabs[i],19,tab==i?Gold:Mist,true);
        }
        if(tab==0)
        {
            Caption(x+26,y+176,400,64,"Mouse sensitivity",23,Mist);
            Hot(Item.Slider,x+TrackStart-12,y+180,TrackWidth+24,56);
            float filled=TrackWidth*Mathf.InverseLerp(2,30,sensitivity);
            Fill(x+TrackStart,y+205,TrackWidth,6,new Color(.34f,.31f,.28f));
            Fill(x+TrackStart,y+205,filled,6,Gold);
            Fill(x+TrackStart+filled-7,y+193,14,30,draggingLook?Color.white:Gold);
            Caption(x+791,y+176,106,64,sensitivity.ToString(),25,Color.white,true);
            Caption(x+26,y+246,880,45,"Drag the slider or use Up / Down to adjust both axes.",18,Mist);
            Choice(Item.Reset,x+674,y+545,259,55,"R    Reset look",19,Gold,true);
        }
        else if(tab==4)
        {
            Fill(x,y+176,932,64,Ink);
            bool over=Hot(Item.Fullscreen,x,y+176,932,64);
            Caption(x+24,y+176,420,64,"Window mode",23,over?Color.white:Mist);
            Caption(x+534,y+176,368,64,Screen.fullScreen?"Borderless fullscreen":"Windowed",20,Gold,true);
            Caption(x+24,y+246,880,45,"Click the row or press F11 to switch modes.",18,Mist);
        }
        else
        {
            for(int i=First[tab];i<Last[tab];i++)
            {
                float row=y+157+(i-First[tab])*(tab==2?40:55);
                float height=tab==2?39:54;
                if((i-First[tab])%2==0) Fill(x,row,932,height,Ink);
                bool over=Hot(Item.Binding,x,row,932,height,i);
                if(listening==i) Fill(x,row,932,height,new Color(.51f,.17f,.035f,.88f));
                Caption(x+24,row,460,height,Names[i],21,over?Color.white:Mist);
                Caption(x+534,row,368,height,listening==i?"Press a key or mouse button":KeyName((Bind)i),20,Gold,true);
            }
            if(tab==3) Caption(x+24,y+350,900,44,"Fixed   /   Esc  Pause     Tab  Menu     F10  Quit",17,Mist);
            if(tab==2) Caption(x+24,y+439,900,29,"Mouse wheel   Swap weapon       R   Retry after defeat",17,Mist);
            string hint=listening>=0?"Esc cancels binding": "Click an action to change its key or mouse button.";
            Caption(x+24,y+468,895,32,hint,18,Mist);
            Caption(x+24,y+501,895,32,notice,17,Gold);
            Choice(Item.Reset,x+644,y+545,288,55,"R    Reset all bindings",18,Gold,true);
        }
        Caption(x+235,y+545,420,55,"Left / right    Change tab",17,Mist,true);
    }
}
