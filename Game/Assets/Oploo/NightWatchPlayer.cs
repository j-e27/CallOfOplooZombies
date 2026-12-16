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
        ringRequested=false;
        accumulated=stride=0;
        cameraDistance=0;
        pitch=mode==Mode.Survive?13:9;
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
            if(key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame) Switch(Mode.Survive);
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

    bool ringRequested;
    void Advance(bool ring)
    {
        ringRequested|=ring;
        accumulated+=Mathf.Min(.15f,Time.deltaTime);
        while(accumulated>=TickTime)
        {
            watch.Tick(TickTime,transform.position,ringRequested);
            ringRequested=false;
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
            bool won=!menu && watch.State==NightWatch.Phase.Won;
            float x=w*.5f-338,y=h*.5f-192;
            Fill(0,0,w,h,new Color(0,.02f,.04f,.47f));
            Fill(x,y,676,384,Ink);
            Fill(x,y,676,5,Aqua);
            Caption(x+40,y+31,600,28,"OPLOO     /     NORTH BRABANT                                   SOLO",18,Aqua);
            Caption(x+38,y+74,610,68,menu?"Call of Oploo Zombies":paused?"Paused":won?"Dawn breaks":"Overrun",48,Color.white);
            Caption(x+40,y+149,600,34,menu?"Hold House and the garden for five rounds.":$"Round {watch.Round} of 5     /     {watch.Cleared} zombies cleared",23,Mist);
            Caption(x+40,y+187,615,32,"Space rings the bell. Its pulse clears nearby zombies.",20,Mist);
            Fill(x+40,y+248,595,57,Aqua);
            Caption(x+55,y+248,560,57,menu?"ENTER     Start survival":paused?"ESC     Resume":"R     Play again",24,Ink);
            Caption(x+40,y+322,600,32,menu?"V     Explore the village                         F10     Quit":"TAB     Main menu                                    F10     Quit",19,Color.white);
        }
        else
        {
            if(watch.Hurt>.75f) Fill(0,0,w,h,new Color(.84f,.07f,.03f,(watch.Hurt-.75f)*.65f));
            Fill(22,22,313,125,Ink);
            Caption(40,31,280,34,$"ROUND  {watch.Round} / 5",25,Aqua);
            Caption(40,71,272,25,$"HEALTH   {watch.Health}       /       LEFT   {watch.Remaining}",17,Color.white);
            Fill(42,110,270,10,Color.gray);
            Fill(42,110,2.7f*watch.Health,10,watch.Health<=40?Ember:Aqua);
            float charge=1-watch.Cooldown/NightWatch.Recharge;
            Fill(w/2-182,h-115,364,68,Ink);
            Caption(w/2-180,h-110,360,38,watch.Cooldown<=0?"SPACE   /   RING BELL":$"RECHARGING   {watch.Cooldown:0.0}s",20,Color.white,true);
            Fill(w/2-154,h-66,308,6,Color.gray);
            Fill(w/2-154,h-66,308*charge,6,Aqua);
            Caption(0,h-40,w,33,"WASD   Move      Shift   Sprint      Mouse   Look      Esc   Pause      M   Map      Tab   Menu",16,Color.white,true);
            if(watch.State!=NightWatch.Phase.Wave)
            {
                Fill(w/2-235,65,470,69,Ink);
                Caption(w/2-235,65,470,69,(watch.State==NightWatch.Phase.Ready?"Get ready":"Next round")+"   /   "+Mathf.CeilToInt(watch.Timer),25,Aqua,true);
            }
            int near=0;
            foreach(var e in watch.Enemies)
            {
                Vector3 local=transform.InverseTransformPoint(e.position);
                float d=local.magnitude;
                if(d>10) continue;
                if(d<=NightWatch.Radius) near++;
                var dir=new Vector2(local.x,-local.z).normalized;
                Fill(w/2+dir.x*100-5,h/2+dir.y*85-5,10,10,d<=NightWatch.Radius?Ember:Mist);
            }
            if(near>0)
            {
                Fill(w/2-113,h-156,226,34,Ink);
                Caption(w/2-113,h-156,226,34,$"{near} IN RANGE",18,Ember,true);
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
            watch.Tick(TickTime,start,false);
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
        for(tick=0;tick<15000 && !watch.Finished;tick++)
        {
            float x=transform.position.x;
            float nearest=float.MaxValue, threat=0;
            foreach(var e in watch.Enemies)
            {
                float d=Vector3.Distance(e.position,transform.position);
                if(d<nearest){nearest=d;threat=e.position.x;}
            }
            bool dodge=nearest<4 && watch.Cooldown>0;
            float goal=furthest<37?38:dodge?(threat<x?40:11):31;
            if(Mathf.Abs(goal-x)>.12f) Walk(goal>x?Vector3.back:Vector3.forward,dodge || furthest<37,TickTime);
            furthest=Mathf.Max(furthest,transform.position.x);
            watch.Tick(TickTime,transform.position,nearest<2.1f);
            if(tick%30==0) watchView.Draw(watch);
        }
        Debug.Log($"Survival test {watch.State} round={watch.Round} cleared={watch.Cleared} health={watch.Health} ticks={tick} furthest={furthest}");
        ok &= furthest>37;
        ok &= watch.State==NightWatch.Phase.Won && watch.Cleared==40;
        Switch(Mode.Walk);
        ok &= mode==Mode.Walk && (transform.position-start).sqrMagnitude<.01f;
        Debug.Log($"Survival passed={ok}");
        Application.Quit(ok?0:1);
    }
}
