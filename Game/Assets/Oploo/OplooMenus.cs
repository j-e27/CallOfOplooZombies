using UnityEngine;
using UnityEngine.InputSystem;

public partial class VillageWalk
{
    enum Page { Home, Custom, Controls }
    Page page;
    int tab, roundChoice, startingRound=1;
    int sensitivity=PlayerPrefsDefault;
    const int PlayerPrefsDefault=12;
    bool invert;
    bool draggingLook;
    const float TrackStart=353,TrackWidth=412;
    static int SliderValue(float offset)=>Mathf.RoundToInt(Mathf.Lerp(2,30,offset/TrackWidth));
    static readonly int[] Starts={1,3,5,10};
    static readonly string[] Tabs={"LOOK","MOVEMENT","SURVIVAL","INTERFACE"};
    static readonly string[][] Keys={
        new[]{"Mouse sensitivity","Invert vertical look"},
        new[]{"Walk","W A S D","Sprint","Left Shift","Look around","Mouse"},
        new[]{"Fire","Left mouse","Aim down sights","Hold right mouse","Reload","R","Upgrade","E","Retry after defeat","R"},
        new[]{"Village map","M","Pause or resume","Esc","Main menu","Tab","Fullscreen","F11","Labels in exploration","H","Change light","T"}
    };

    void LoadLook()
    {
        sensitivity=Mathf.Clamp(PlayerPrefs.GetInt("Oploo.Look",PlayerPrefsDefault),2,30);
        invert=PlayerPrefs.GetInt("Oploo.Invert",0)==1;
    }
    void ChangeLook(int change,bool flip=false,bool reset=false)
    {
        sensitivity=reset?PlayerPrefsDefault:Mathf.Clamp(sensitivity+change,2,30);
        invert=!reset && (invert^flip);
        PlayerPrefs.SetInt("Oploo.Look",sensitivity);
        PlayerPrefs.SetInt("Oploo.Invert",invert?1:0);
        if(!draggingLook) PlayerPrefs.Save();
    }

    void MenuInput(Keyboard key)
    {
        bool enter=!key.leftAltKey.isPressed && !key.rightAltKey.isPressed &&
                   (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame);
        var mouse=Mouse.current;
        float scale=Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f);
        float w=view.pixelWidth/scale,h=view.pixelHeight/scale;
        Vector2 cursor=mouse.position.ReadValue()/scale;
        cursor.y=h-cursor.y;
        bool Click(float x,float y,float width,float height)=>mouse.leftButton.wasPressedThisFrame &&
            new Rect(x,y,width,height).Contains(cursor);
        if(page==Page.Home)
        {
            float x=.074f*w,y=h*.5f-246;
            if(enter || Click(x,y+328,463,61))
            {
                startingRound=1;
                Switch(Mode.Survive);
            }
            else if(key.vKey.wasPressedThisFrame || Click(x,y+397,219,43)) Switch(Mode.Walk);
            else if(key.cKey.wasPressedThisFrame || Click(x+226,y+397,232,43)) page=Page.Custom;
            else if(key.kKey.wasPressedThisFrame || Click(x,y+445,174,50)) page=Page.Controls;
            else if(Click(x+180,y+445,162,50)) SetDisplay(!Screen.fullScreen);
            else if(Click(x+351,y+445,100,50)) Application.Quit();
            return;
        }

        float left=w*.5f-466,top=h*.5f-300;
        if(page==Page.Controls && tab==0 && Click(left+TrackStart-12,top+180,TrackWidth+24,56))
            draggingLook=true;
        if(draggingLook)
        {
            int value=SliderValue(cursor.x-left-TrackStart);
            if(value!=sensitivity) ChangeLook(value-sensitivity);
            if(mouse.leftButton.isPressed && !key.escapeKey.wasPressedThisFrame) return;
            draggingLook=false;
            PlayerPrefs.Save();
        }
        if(key.escapeKey.wasPressedThisFrame || Click(left,top+545,195,55))
        {
            page=Page.Home;
            return;
        }
        int dir=(key.rightArrowKey.wasPressedThisFrame?1:0)-(key.leftArrowKey.wasPressedThisFrame?1:0);
        if(page==Page.Custom)
        {
            if(Click(left+242,top+209,70,62)) dir=-1;
            if(Click(left+356,top+209,68,62)) dir=1;
            roundChoice=(roundChoice+dir+Starts.Length)%Starts.Length;
            if(enter || Click(left,top+345,423,62))
            {
                startingRound=Starts[roundChoice];
                Switch(Mode.Survive);
            }
            return;
        }

        tab=(tab+dir+(key.tabKey.wasPressedThisFrame?1:0)+Tabs.Length)%Tabs.Length;
        for(int i=0;i<Tabs.Length;i++)
            if(Click(left+i*233,top+92,233,61)) tab=i;
        if(tab!=0) return;
        if(key.rKey.wasPressedThisFrame || Click(left+674,top+545,259,55)) ChangeLook(0,reset:true);
        else if(key.iKey.wasPressedThisFrame || Click(left+534,top+246,368,60)) ChangeLook(0,true);
        else if(key.upArrowKey.wasPressedThisFrame) ChangeLook(1);
        else if(key.downArrowKey.wasPressedThisFrame) ChangeLook(-1);
    }

    void DrawPage(float w,float h)
    {
        float x=w*.5f-466,y=h*.5f-300;
        Fill(0,0,w,h,new Color(.017f,.021f,.024f,.91f));
        Caption(x,y,900,59,page==Page.Custom?"CUSTOM MATCH":"CONTROLS",46,Mist);
        Caption(x+669,y+10,265,36,"OPLOO    /    LOCAL",17,Gold);
        Fill(x,y+74,932,1,new Color(.4f,.35f,.3f));
        Caption(x,y+545,210,55,"ESC    Back",19,Gold);
        if(page==Page.Custom)
        {
            Caption(x,y+107,400,34,"ENDLESS SURVIVAL",21,Gold);
            Caption(x,y+148,415,36,"One player    /    House and garden",18,Mist);
            Fill(x,y+209,424,62,Ink);
            Caption(x+14,y+209,225,62,"STARTING ROUND",19,Mist);
            Caption(x+242,y+209,70,62,"<",28,Gold,true);
            Caption(x+306,y+209,56,62,Starts[roundChoice].ToString(),25,Color.white,true);
            Caption(x+356,y+209,68,62,">",28,Gold,true);
            Caption(x,y+282,430,33,"Left or right to change the opening round",17,Mist);
            overlay.Panel(x,y+345,423,62,new Color(.66f,.156f,.06f),true);
            Caption(x+21,y+345,400,62,"ENTER    START MATCH",23,Color.white);
            Fill(x+482,y+106,450,318,Ink);
            overlay.Photo(map.aerial,x+488,y+112,438,250);
            Caption(x+498,y+367,403,48,"HOUSE    /    GROTESTRAAT",19,Mist);
            Caption(x+488,y+430,450,30,"PDOK 2026    /    North up",15,Gold);
            Caption(x,y+481,880,37,"Start with full health and the standard Arc caster. Retry keeps your chosen round.",18,Mist);
            return;
        }
        for(int i=0;i<Tabs.Length;i++)
        {
            float a=x+233*i;
            if(tab==i) Fill(a,y+149,231,3,Gold);
            Caption(a,y+92,233,57,Tabs[i],19,tab==i?Gold:Mist,true);
        }
        if(tab==0)
        {
            Caption(x+26,y+176,400,64,Keys[0][0],23,Mist);
            float filled=TrackWidth*Mathf.InverseLerp(2,30,sensitivity);
            Fill(x+TrackStart,y+205,TrackWidth,6,new Color(.34f,.31f,.28f));
            Fill(x+TrackStart,y+205,filled,6,Gold);
            Fill(x+TrackStart+filled-7,y+193,14,30,draggingLook?Color.white:Gold);
            Caption(x+791,y+176,106,64,sensitivity.ToString(),25,Color.white,true);
            Caption(x+26,y+246,400,60,Keys[0][1],23,Mist);
            Caption(x+534,y+246,368,60,invert?"ON":"OFF",21,Gold,true);
            Caption(x+26,y+331,880,45,"Drag the slider or use Up / Down to adjust both axes.",18,Mist);
            Caption(x+26,y+378,880,40,"I    Invert vertical look",17,Gold);
            Caption(x+674,y+545,259,55,"R    Reset look",19,Gold,true);
        }
        else
        {
            var items=Keys[tab];
            for(int i=0;i<items.Length;i+=2)
            {
                float row=y+173+i*28;
                if(i%4==0) Fill(x,row,932,56,Ink);
                Caption(x+24,row,460,56,items[i],21,Mist);
                Caption(x+534,row,368,56,items[i+1],21,Gold,true);
            }
        }
        Caption(x+235,y+545,420,55,"Left / right    Change tab",17,Mist,true);
    }
}
