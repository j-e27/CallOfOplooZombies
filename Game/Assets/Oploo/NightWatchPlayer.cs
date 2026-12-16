using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public partial class VillageWalk
{
    enum Mode { Menu, Walk, Survive }
    Mode mode;
    NightWatch watch;
    WatchView watchView;
    float accumulated;
    bool paused;
    float normalFov,aimProgress;
    float AimBlend=>Mathf.SmoothStep(0,1,aimProgress);
    void AimView(bool held,float dt)
    {
        aimProgress=Mathf.MoveTowards(aimProgress,held?1:0,dt/.17f);
        view.fieldOfView=Mathf.Lerp(normalFov,normalFov*.68f,AimBlend);
    }
    const float TickTime=1f/60;

    public Vector3 DoorApproach()
    {
        if(mode==Mode.Survive && watchView.DoorVisitor!=Vector3.zero) return watchView.DoorVisitor;
        return transform.position;
    }

    void Switch(Mode destination)
    {
        map.Show(false);
        watchView.Hide();
        mode=destination;
        AimView(false,1);
        page=Page.Home;
        targets.Clear();
        listening=-1;
        hideLabels=paused=false;
        fireRequested=reloadRequested=false;
        accumulated=stride=0;
        view.nearClipPlane=.045f;
        pitch=mode==Mode.Survive?3:9;
        yaw=mode==Mode.Survive?-90:90;
        body.enabled=false;
        transform.SetPositionAndRotation(start,Quaternion.Euler(0,yaw,0));
        body.enabled=true;
        foreach(var joint in limbs) joint.localRotation=Quaternion.identity;
        SetLight(mode!=Mode.Walk);
        Cursor.lockState=mode==Mode.Menu?CursorLockMode.None:CursorLockMode.Locked;
        if(mode==Mode.Survive)
        {
            watch??=new NightWatch(new HousePaths());
            watch.Reset(startingRound);
            watchView.Draw(watch);
        }
    }

    void SetPaused(bool value,bool chart=false)
    {
        paused=value;
        page=Page.Home;
        targets.Clear();
        fireRequested=reloadRequested=false;
        AimView(false,1);
        if(mode==Mode.Survive) watchView.Draw(watch);
        map.Show(value && chart);
        if(chart) map.CloseKey(KeyName(Bind.Map));
        Cursor.lockState=value?CursorLockMode.None:CursorLockMode.Locked;
    }

    bool HandleMode(Keyboard key)
    {
        if(map.Visible)
        {
            if(map.CloseClicked(Mouse.current.position.ReadValue(),Mouse.current.leftButton.wasPressedThisFrame) ||
               key.escapeKey.wasPressedThisFrame || Control(Bind.Map).wasPressedThisFrame)
            {
                SetPaused(false);
                suppressClick=true;
            }
            return true;
        }
        if(mode==Mode.Menu || paused || (mode==Mode.Survive && watch.Finished))
        {
            MenuInput(key);
            return true;
        }
        if(key.tabKey.wasPressedThisFrame){Switch(Mode.Menu);return true;}
        if(key.escapeKey.wasPressedThisFrame || Control(Bind.Map).wasPressedThisFrame)
        {
            SetPaused(true,!key.escapeKey.wasPressedThisFrame);
            return true;
        }
        return false;
    }

    bool fireRequested,reloadRequested;
    void Advance(bool fire,bool reload,bool aim)
    {
        fireRequested|=fire;
        reloadRequested|=reload;
        accumulated+=Mathf.Min(.15f,Time.deltaTime);
        while(accumulated>=TickTime)
        {
            watch.Tick(TickTime,transform.position,Quaternion.Euler(pitch,yaw,0)*Vector3.forward,fireRequested,reloadRequested);
            fireRequested=reloadRequested=false;
            accumulated-=TickTime;
        }
        AimView(aim && watch.Reload<=0 && !watch.Finished,watch.Finished?1:Time.deltaTime);
        watchView.Draw(watch,AimBlend);
        if(watch.Finished) Cursor.lockState=CursorLockMode.None;
    }

    static readonly Color Ink=new(.046f,.039f,.034f,.88f);
    static readonly Color Gold=new(1,.69f,.32f);
    static readonly Color Ember=new(.96f,.245f,.114f);
    static readonly Color Mist=new(.91f,.86f,.76f);
    NightOverlay overlay;
    void Fill(float x,float y,float width,float height,Color colour)
        =>overlay.Panel(x,y,width,height,colour);
    void Caption(float x,float y,float w,float h,string label,int size,Color colour,bool centre=false)
        =>overlay.Label(x,y,w,h,label,size,colour,centre);

    void WatchHud()
    {
        targets.Clear();
        overlay??=new NightOverlay(view);
        bool show=!map.Visible && (paused || mode!=Mode.Walk || !hideLabels);
        overlay.Begin(show);
        if(!show) return;
        float scale=Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f);
        overlay.Scale(scale);
        float w=view.pixelWidth/scale,h=view.pixelHeight/scale;
        if(mode==Mode.Walk && !paused)
        {
            overlay.Panel(24,22,438,53,Ink,true);
            Caption(44,22,417,53,WalkPlace(),19,Gold);
            overlay.Panel(24,h-70,988,48,Ink,true);
            Caption(40,h-70,953,48,$"Esc  Pause     {KeyName(Bind.Map)}  Map     {KeyName(Bind.Labels)}  Labels     {KeyName(Bind.Light)}  Light     {KeyName(Bind.Reload)}  Reset     Tab  Menu     F11  Fullscreen",16,Mist);
            overlay.End();
            return;
        }
        overlay.Panel(0,0,w,h,new Color(.028f,.012f,.008f,.82f),false,true);
        if(page!=Page.Home)
        {
            DrawPage(w,h);
            overlay.End();
            return;
        }
        if(mode==Mode.Menu || paused || watch.Finished)
        {
            bool menu=mode==Mode.Menu,walk=mode==Mode.Walk;
            float x=.074f*w,y=h*.5f-246;
            if(!menu) Fill(0,0,w,h,new Color(.025f,.02f,.017f,.6f));
            overlay.Panel(0,0,w*.66f,h,new Color(.028f,.024f,.02f,.93f),true);
            Fill(x,y,45,4,Ember);
            Caption(x+57,y-14,480,32,"OPLOO     /     NORTH BRABANT",16,Gold);
            Caption(x,y+30,600,74,menu?"CALL OF OPLOO":walk?"EXPLORE OPLOO":"HOUSE   /   ROUND "+watch.Round,menu?56:42,Mist);
            Caption(x-3,y+87,650,115,menu?"ZOMBIES":paused?"PAUSED":"OVERRUN",91,Ember);
            Caption(x,y+219,590,34,menu?"House and garden   /   Solo":walk?WalkPlace():$"{watch.Cleared} cleared     /     {watch.Points} points",22,Mist);
            Caption(x,y+264,590,28,walk?"Open Controls to edit your movement keys.":$"{KeyName(Bind.Fire)}  Fire    {KeyName(Bind.Aim)}  Aim    {KeyName(Bind.Reload)}  Reload",15,Mist);
            overlay.Panel(x,y+328,463,61,new Color(.69f,.155f,.062f),true);
            Fill(x,y+328,4,61,Gold);
            Choice(Item.Primary,x,y+328,463,61,menu?"ENTER     START SURVIVAL":paused?"ESC     RESUME":"R     TRY AGAIN",22,Color.white);
            Choice(Item.Secondary,x,y+402,219,40,menu?"V     Explore Oploo":"TAB     Main menu",19,Mist);
            if(menu) Choice(Item.Custom,x+226,y+402,240,40,"C     Custom match",19,Mist);
            Choice(Item.Controls,x,y+445,174,50,"K    Controls",17,Gold);
            Choice(Item.Fullscreen,x+180,y+445,162,50,"F11    Fullscreen",16,Gold);
            Choice(Item.Quit,x+351,y+445,100,50,"F10    Quit",16,Gold);
        }
        else
        {
            if(watch.Hurt>.68f) overlay.Panel(0,0,w,h,new Color(.81f,.046f,.017f,(watch.Hurt-.68f)*2.1f),false,true);
            overlay.Panel(18,h-106,310,88,new Color(.026f,.012f,.008f,.57f),true);
            overlay.Tally(30,h-99,watch.Round);
            Caption(117,h-102,158,35,$"ROUND  {watch.Round:00}",20,Mist);
            Caption(117,h-71,117,25,watch.State==NightWatch.Phase.Wave?$"{watch.Remaining} LEFT":"READY",15,Gold);
            Caption(30,h-46,76,23,$"HP  {watch.Health}",14,Mist);
            Fill(117,h-37,120,5,new Color(.28f,.22f,.19f));
            Fill(117,h-37,1.2f*watch.Health,5,watch.Health<=40?Ember:Mist);
            overlay.Panel(w-243,h-114,255,91,new Color(.04f,.012f,.01f,.69f),true);
            Caption(w-218,h-109,206,31,$"{watch.Points} PTS",21,Gold);
            Caption(w-218,h-80,210,47,watch.Reload>0?"RELOADING":$"{watch.Ammo:00}  /  {watch.Capacity}",31,Mist);
            if(watch.Reload>0) Fill(w-218,h-25,178*(1-watch.Reload/1.35f),4,Gold);
            float x0=w/2,y0=h/2;
            var colour=watch.Hit>0?Ember:Color.white;
            float gap=watch.Hit>0?10:Mathf.Lerp(5,2,AimBlend);
            for(int i=-1;i<=1;i+=2)
            {
                Fill(x0+i*(gap+4)-4,y0-1,8,2,colour);
                Fill(x0-1,y0+i*(gap+4)-4,2,8,colour);
            }
            if(watch.State!=NightWatch.Phase.Wave)
            {
                Fill(w/2-170,36,340,56,Ink);
                Caption(w/2-170,36,340,56,(watch.State==NightWatch.Phase.Ready?"Get ready":"Next round")+"   /   "+Mathf.CeilToInt(watch.Timer),22,Gold,true);
            }
            foreach(var e in watch.Enemies)
            {
                Vector3 local=transform.InverseTransformPoint(e.position);
                if(local.magnitude>5 || local.z>Mathf.Abs(local.x)) continue;
                var dir=new Vector2(local.x,-local.z).normalized;
                Fill(x0+dir.x*100-4,y0+dir.y*85-4,8,8,Ember);
            }
        }
        overlay.End();
    }

    IEnumerator VerifySurvival()
    {
        yield return null;
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            menuPreview=true;
            Switch(Mode.Menu);
            LateUpdate();
            yield return null;
            Capture("Nightfall.png",1600,900);
            page=Page.Custom;
            Capture("Custom.png",1600,900);
            page=Page.Controls;
            Capture("Controls.png",1600,900);
        }
        startingRound=5;
        Switch(Mode.Survive);
        for(int i=0;i<245;i++) watch.Tick(TickTime,start,Vector3.forward,false);
        bool custom=watch.Round==5 && watch.Remaining==12 && watch.Health==100;
        custom &= SliderValue(-10)==2 && SliderValue(TrackWidth/2)==16 && SliderValue(TrackWidth+10)==30;
        if(menuPreview)
        {
            SetPaused(true);
            LateUpdate();
            var before=watch.Timer;
            pointer=new Vector2(view.pixelWidth/Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f)*.074f+60,
                view.pixelHeight/Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f)*.5f+220);
            var button=At(pointer);
            custom &= button.item==Item.Controls;
            Activate(button.item);
            Activate(Item.Tab1);
            Capture("Bindings.png",1600,900);
            int original=bindings[0];
            Activate(Item.Binding,0);
            custom &= !Assign(bindings[1],false) && !Assign((int)Key.Escape,false);
            int replacement=System.Array.Find(Defaults,b=>System.Array.IndexOf(bindings,b)<0);
            if(replacement==0) replacement=(int)Key.P;
            if(System.Array.IndexOf(bindings,replacement)<0)
                custom &= Assign(replacement,false) && bindings[0]==replacement;
            bindings[0]=original;
            listening=-1;
            Activate(Item.Back);
            pointer=new Vector2(192,625);
            Capture("Pause.png",1600,900);
            custom &= paused && watch.Timer==before && watch.Round==5;
            Activate(Item.Primary);
            custom &= !paused && watch.Round==5;
        }
        startingRound=1;
        Switch(Mode.Survive);
        transform.rotation=Quaternion.identity;
        for(int i=0;i<150;i++) Walk(Vector3.left,false,TickTime);
        var street=transform.position;
        Switch(Mode.Survive);
        transform.rotation=Quaternion.identity;
        for(int i=0;i<400 && transform.position.x<39.47f;i++) Walk(Vector3.right,true,TickTime);
        for(int i=0;i<210;i++) Walk(Vector3.back,false,TickTime);
        var gate=transform.position;
        bool ok=custom && street.x>8.6f && street.x<9.3f && gate.z> -28.1f && gate.z< -27;
        Debug.Log($"Survival boundaries street={street} gate={gate} passed={ok}");
        Switch(Mode.Survive);
        int tick=0;
        for(;tick<6000 && !watch.Finished;tick++)
        {
            watch.Tick(TickTime,start,Vector3.forward,false);
            if(tick==525)
            {
                watchView.Draw(watch);
                FindAnyObjectByType<PorchDoor>().Swing(DoorApproach(),.5f);
                LateUpdate();
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    Capture("Watch.png",1600,900);
                    Capture("Wide.png",1902,963);
                    AimView(true,.2f);
                    watchView.Draw(watch,AimBlend);
                    ok &= view.fieldOfView<normalFov;
                    Capture("Aim.png",1600,900);
                    AimView(false,.2f);
                    ok &= Mathf.Approximately(view.fieldOfView,normalFov);
                }
            }
        }
        ok &= watch.State==NightWatch.Phase.Lost;
        Debug.Log($"Loss test {watch.State} ticks={tick}");
        Switch(Mode.Survive);
        ok &= watch.Health==100 && watch.Enemies.Count==0 && watch.Round==1;
        float furthest=0;
        for(tick=0;tick<15000 && !watch.Finished && watch.Round<6;tick++)
        {
            if(transform.position.x<37) Walk(Vector3.back,true,TickTime);
            furthest=Mathf.Max(furthest,transform.position.x);
            var eye=transform.position+Vector3.up*1.52f;
            Vector3 aim=Vector3.zero;
            float best=55;
            foreach(var e in watch.Enemies)
            {
                Vector3 p=e.position+Vector3.up*1.55f;
                if(e.age<.65f || (p-eye).magnitude>=best || Physics.Linecast(eye,p,1)) continue;
                aim=(p-eye).normalized;
                best=(p-eye).magnitude;
            }
            watch.Tick(TickTime,transform.position,aim,aim!=Vector3.zero);
            if(tick%30==0) watchView.Draw(watch);
        }
        Debug.Log($"Survival test {watch.State} round={watch.Round} cleared={watch.Cleared} health={watch.Health} ticks={tick} furthest={furthest}");
        ok &= furthest>37;
        ok &= watch.Round==6 && watch.Cleared==40 && watch.Capacity==12 && watch.Points>750;
        Switch(Mode.Walk);
        ok &= mode==Mode.Walk && (transform.position-start).sqrMagnitude<.01f;
        Debug.Log($"Survival passed={ok}");
        Application.Quit(ok?0:1);
    }
}
