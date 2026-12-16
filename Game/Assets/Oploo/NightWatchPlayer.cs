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
        SetLight(mode==Mode.Survive);
        Cursor.lockState=mode==Mode.Menu?CursorLockMode.None:CursorLockMode.Locked;
        if(mode==Mode.Survive)
        {
            watch??=new NightWatch(new HousePaths());
            watch.Reset();
            watchView.Draw(watch);
        }
    }

    bool HandleMode(Keyboard key)
    {
        if(mode==Mode.Menu)
        {
            if(!key.leftAltKey.isPressed && !key.rightAltKey.isPressed &&
               (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame)) Switch(Mode.Survive);
            else if(key.vKey.wasPressedThisFrame) Switch(Mode.Walk);
            return true;
        }
        if(key.tabKey.wasPressedThisFrame){Switch(Mode.Menu);return true;}
        if(mode==Mode.Walk) return false;
        if(watch.Finished)
        {
            if(key.rKey.wasPressedThisFrame) Switch(Mode.Survive);
            return true;
        }
        if(key.escapeKey.wasPressedThisFrame || key.mKey.wasPressedThisFrame)
        {
            paused=!paused;
            map.Show(paused && key.mKey.wasPressedThisFrame);
            Cursor.lockState=paused?CursorLockMode.None:CursorLockMode.Locked;
            return true;
        }
        return paused;
    }

    bool fireRequested,reloadRequested;
    void Advance(bool fire,bool reload,bool upgrade)
    {
        if(upgrade) watch.Upgrade();
        fireRequested|=fire;
        reloadRequested|=reload;
        accumulated+=Mathf.Min(.15f,Time.deltaTime);
        while(accumulated>=TickTime)
        {
            watch.Tick(TickTime,transform.position,Quaternion.Euler(pitch,yaw,0)*Vector3.forward,fireRequested,reloadRequested);
            fireRequested=reloadRequested=false;
            accumulated-=TickTime;
        }
        watchView.Draw(watch);
        if(watch.Finished) Cursor.lockState=CursorLockMode.None;
    }

    static readonly Color Ink=new(.035f,.06f,.075f,.92f);
    static readonly Color Aqua=new(.37f,.96f,.82f);
    static readonly Color Ember=new(1,.49f,.31f);
    static readonly Color Mist=new(.81f,.86f,.86f);
    GUIStyle type;
    static void Fill(float x,float y,float width,float height,Color colour)
    {
        GUI.color=colour;
        GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);
        GUI.color=Color.white;
    }
    void Caption(float x,float y,float w,float h,string label,int size,Color colour,bool centre=false)
    {
        type??=new GUIStyle(GUI.skin.label);
        type.wordWrap=false;
        type.padding=new RectOffset();
        type.fontSize=size;
        type.fontStyle=FontStyle.Bold;
        type.alignment=centre?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        type.normal.textColor=colour;
        GUI.Label(new Rect(x,y,w,h),label,type);
    }

    void WatchHud()
    {
        if(map.Visible || Event.current.type!=EventType.Repaint) return;
        var old=GUI.matrix;
        float scale=Mathf.Min(Screen.width/1080f,Screen.height/800f);
        float w=Screen.width/scale,h=Screen.height/scale;
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        if(mode==Mode.Menu || paused || watch.Finished)
        {
            bool menu=mode==Mode.Menu;
            float x=w*.5f-338,y=h*.5f-192;
            Fill(0,0,w,h,new Color(0,.02f,.04f,.47f));
            Fill(x,y,676,384,Ink);
            Fill(x,y,676,5,Aqua);
            Caption(x+40,y+31,600,28,"OPLOO     /     NORTH BRABANT                                   SOLO",18,Aqua);
            Caption(x+38,y+74,610,68,menu?"Call of Oploo Zombies":paused?"Paused":"Overrun",48,Color.white);
            Caption(x+40,y+149,600,34,menu?"Survive as many rounds as you can.":$"Round {watch.Round}     /     {watch.Cleared} zombies cleared",23,Mist);
            Caption(x+40,y+187,615,32,"Left click to fire    /    R to reload    /    E to upgrade",20,Mist);
            Fill(x+40,y+248,595,57,Aqua);
            Caption(x+55,y+248,560,57,menu?"ENTER     Start survival":paused?"ESC     Resume":"R     Play again",24,Ink);
            Caption(x+40,y+322,260,32,menu?"V    Explore the village":"TAB    Main menu",18,Color.white);
            Caption(x+303,y+322,210,32,"F11    Fullscreen",18,Color.white);
            Caption(x+524,y+322,126,32,"F10    Quit",18,Color.white);
        }
        else
        {
            if(watch.Hurt>.75f) Fill(0,0,w,h,new Color(.84f,.07f,.03f,(watch.Hurt-.75f)*.65f));
            Fill(24,24,264,94,Ink);
            Fill(24,24,4,94,Ember);
            Caption(44,30,146,34,$"ROUND  {watch.Round}",21,Ember);
            Caption(188,30,96,34,watch.State==NightWatch.Phase.Wave?$"{watch.Remaining} LEFT":"READY",16,Mist);
            Caption(44,64,125,32,$"HP  {watch.Health}",18,Color.white);
            Caption(153,64,130,32,$"{watch.Points} PTS",17,Aqua);
            Fill(44,99,220,5,Color.gray);
            Fill(44,99,2.2f*watch.Health,5,watch.Health<=40?Ember:Aqua);
            Fill(w-274,h-116,250,92,Ink);
            Caption(w-254,h-110,216,42,watch.Reload>0?"RELOADING":$"ARC   {watch.Ammo} / {watch.Capacity}",24,Color.white);
            Caption(w-254,h-68,232,34,watch.Capacity==24?"MAX CAPACITY":"E    +4 CAPACITY   750",16,watch.Points>=750?Aqua:Mist);
            if(watch.Reload>0) Fill(w-274,h-28,250*(1-watch.Reload/1.35f),4,Aqua);
            float x0=w/2,y0=h/2;
            var colour=watch.Hit>0?Ember:Color.white;
            float gap=watch.Hit>0?10:5;
            for(int i=-1;i<=1;i+=2)
            {
                Fill(x0+i*(gap+4)-4,y0-1,8,2,colour);
                Fill(x0-1,y0+i*(gap+4)-4,2,8,colour);
            }
            if(watch.State!=NightWatch.Phase.Wave)
            {
                Fill(w/2-170,36,340,56,Ink);
                Caption(w/2-170,36,340,56,(watch.State==NightWatch.Phase.Ready?"Get ready":"Next round")+"   /   "+Mathf.CeilToInt(watch.Timer),22,Aqua,true);
            }
            foreach(var e in watch.Enemies)
            {
                Vector3 local=transform.InverseTransformPoint(e.position);
                if(local.magnitude>5 || local.z>Mathf.Abs(local.x)) continue;
                var dir=new Vector2(local.x,-local.z).normalized;
                Fill(x0+dir.x*100-4,y0+dir.y*85-4,8,8,Ember);
            }
        }
        GUI.matrix=old;
    }

    IEnumerator VerifySurvival()
    {
        yield return null;
        Switch(Mode.Survive);
        transform.rotation=Quaternion.identity;
        for(int i=0;i<150;i++) Walk(Vector3.left,false,TickTime);
        var street=transform.position;
        Switch(Mode.Survive);
        transform.rotation=Quaternion.identity;
        for(int i=0;i<400 && transform.position.x<39.47f;i++) Walk(Vector3.right,true,TickTime);
        for(int i=0;i<210;i++) Walk(Vector3.back,false,TickTime);
        var gate=transform.position;
        bool ok=street.x>8.6f && street.x<9.3f && gate.z> -28.1f && gate.z< -27;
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
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture("Watch.png");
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
            if(watch.Capacity==12) watch.Upgrade();
            watch.Tick(TickTime,transform.position,aim,aim!=Vector3.zero);
            if(tick%30==0) watchView.Draw(watch);
        }
        Debug.Log($"Survival test {watch.State} round={watch.Round} cleared={watch.Cleared} health={watch.Health} ticks={tick} furthest={furthest}");
        ok &= furthest>37;
        ok &= watch.Round==6 && watch.Cleared==40 && watch.Capacity==16;
        Switch(Mode.Walk);
        ok &= mode==Mode.Walk && (transform.position-start).sqrMagnitude<.01f;
        Debug.Log($"Survival passed={ok}");
        Application.Quit(ok?0:1);
    }
}
