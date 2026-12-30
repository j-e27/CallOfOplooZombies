using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public partial class VillageWalk
{
    enum Bind { Forward, Back, Left, Right, Sprint, Crouch, Jump, Fire, Aim, Reload, Interact, Swap, Melee, AltMelee, Repair, Frag, Decoy, Ping, Map, Labels, Light, Player }
    const int Lmb=-1, Rmb=-2, Middle=-3, Side1=-4, Side2=-5;
    static readonly int[] Defaults={(int)Key.W,(int)Key.S,(int)Key.A,(int)Key.D,(int)Key.LeftShift,(int)Key.LeftCtrl,(int)Key.Space,
        Lmb,Rmb,(int)Key.R,(int)Key.F,(int)Key.Q,(int)Key.C,Side1,(int)Key.B,(int)Key.G,(int)Key.X,Middle,(int)Key.M,(int)Key.H,(int)Key.T,(int)Key.P};
    static readonly string[] Names={"Forward","Backward","Move left","Move right","Sprint","Crouch (hold)","Jump","Fire",
        "Aim down sights","Reload","Interact","Swap weapon","Melee","Melee (alternate)","Repair","Primary throwable","Secondary throwable","Team ping","Village map","Toggle HUD","Change light","Toggle player"};
    static readonly string[] MouseNames={"","Left mouse","Right mouse","Middle mouse","Mouse 4","Mouse 5"};
    static readonly int[] First={0,0,(int)Bind.Fire,(int)Bind.Map}, Last={0,(int)Bind.Fire,(int)Bind.Map,Names.Length};
    readonly int[] bindings=(int[])Defaults.Clone();
    int listening=-1;
    string notice="";
    bool suppressClick;

    static bool Allowed(int code)
    {
        if(code<0) return code>=Side2;
        var k=(Key)code;
        return k!=Key.None && k!=Key.Escape && k!=Key.Tab && k!=Key.F10 && k!=Key.F11 &&
            k!=Key.LeftWindows && k!=Key.RightWindows && k!=Key.LeftAlt && k!=Key.RightAlt &&
            System.Enum.IsDefined(typeof(Key),k) && code<=(int)Key.OEM5;
    }

    void LoadBindings()
    {
        for(int i=0;i<bindings.Length;i++)
        {
            int value=PlayerPrefs.GetInt("Oploo.Key."+Names[i],Defaults[i]);
            // Older profiles saved the entire list whenever any binding changed.
            if(!PlayerPrefs.HasKey("Oploo.Key."+Names[(int)Bind.AltMelee]))
            {
                if(i==(int)Bind.Melee && value==(int)Key.V) value=Defaults[i];
                if(i==(int)Bind.AltMelee && bindings[(int)Bind.Melee]==Side1) value=Defaults[(int)Bind.Melee];
            }
            bindings[i]=Allowed(value)?value:Defaults[i];
        }
    }

    bool MeleePressed=>Control(Bind.Melee).wasPressedThisFrame || Control(Bind.AltMelee).wasPressedThisFrame;
    bool SharedBinding(int i)=>System.Array.IndexOf(bindings,bindings[i])!=System.Array.LastIndexOf(bindings,bindings[i]);

    void SaveBindings()
    {
        for(int i=0;i<bindings.Length;i++) PlayerPrefs.SetInt("Oploo.Key."+Names[i],bindings[i]);
        PlayerPrefs.Save();
    }

    ButtonControl InputFor(int code)=>code switch
    {
        Lmb=>Mouse.current.leftButton,Rmb=>Mouse.current.rightButton,Middle=>Mouse.current.middleButton,
        Side1=>Mouse.current.backButton,Side2=>Mouse.current.forwardButton,
        _=>Keyboard.current[(Key)code]
    };
    ButtonControl Control(Bind action)=>InputFor(bindings[(int)action]);
    string KeyName(Bind action)
    {
        int value=bindings[(int)action];
        if(value<0) return MouseNames[-value];
        if((Key)value is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt)
        {
            string key=((Key)value).ToString();
            return key.Insert(key.StartsWith("Left")?4:5," ");
        }
        return Keyboard.current==null?((Key)value).ToString():Keyboard.current[(Key)value].displayName;
    }

    bool Assign(int code,bool persist=true)
    {
        if(listening<0) return false;
        if(!Allowed(code))
        {
            notice="Reserved key. Choose another input or press Esc.";
            return false;
        }
        bindings[listening]=code;
        notice=SharedBinding(listening)?"Shared input. Both actions can trigger.":Names[listening]+" updated";
        listening=-1;
        if(persist) SaveBindings();
        return true;
    }

    void Listen(Keyboard key)
    {
        if(key.escapeKey.wasPressedThisFrame){listening=-1;notice="";return;}
        foreach(var k in key.allKeys)
            if(k.wasPressedThisFrame){Assign((int)k.keyCode);return;}
        for(int code=Lmb;code>=Side2;code--)
            if(InputFor(code).wasPressedThisFrame){Assign(code);return;}
    }
}
