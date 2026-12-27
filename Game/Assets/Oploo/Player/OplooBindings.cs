using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public partial class VillageWalk
{
    enum Bind { Forward, Back, Left, Right, Sprint, Crouch, Jump, Dive, Fire, Aim, Reload, Interact, Swap, Melee, Repair, Frag, Decoy, Map, Labels, Light }
    const int Lmb=-1, Rmb=-2, Middle=-3, Side1=-4, Side2=-5;
    static readonly int[] Defaults={(int)Key.W,(int)Key.S,(int)Key.A,(int)Key.D,(int)Key.LeftShift,(int)Key.LeftCtrl,(int)Key.Space,(int)Key.C,
        Lmb,Rmb,(int)Key.R,(int)Key.F,(int)Key.Q,(int)Key.V,(int)Key.B,(int)Key.G,(int)Key.X,(int)Key.M,(int)Key.H,(int)Key.T};
    static readonly string[] Names={"Forward","Backward","Move left","Move right","Sprint","Crouch (hold)","Jump","Dive while sprinting","Fire",
        "Aim down sights","Reload","Interact","Swap weapon","Melee","Repair","Primary throwable","Secondary throwable","Village map","Exploration labels","Change light"};
    static readonly string[] MouseNames={"","Left mouse","Right mouse","Middle mouse","Mouse 4","Mouse 5"};
    static readonly int[] First={0,0,8,17}, Last={0,8,17,20};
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
            if(i==(int)Bind.Interact || i==(int)Bind.Swap || i==(int)Bind.Melee || i==(int)Bind.Repair || i==(int)Bind.Crouch || i==(int)Bind.Jump || i==(int)Bind.Dive || i==(int)Bind.Frag || i==(int)Bind.Decoy){bindings[i]=0;continue;}
            int value=PlayerPrefs.GetInt("Oploo.Key."+Names[i],Defaults[i]);
            if(!Allowed(value) || System.Array.IndexOf(bindings,value,0,i)>=0)
            {
                Defaults.CopyTo(bindings,0);
                return;
            }
            bindings[i]=value;
        }
        // Keep existing bindings when an added action's default is already taken.
        foreach(var action in new[]{Bind.Interact,Bind.Swap,Bind.Melee,Bind.Repair,Bind.Crouch,Bind.Jump,Bind.Dive,Bind.Frag,Bind.Decoy})
        {
            int i=(int)action;
            int value=PlayerPrefs.GetInt("Oploo.Key."+Names[i],Defaults[i]);
            if(!Allowed(value) || System.Array.IndexOf(bindings,value)>=0)
            {
                value=Defaults[i];
                if(System.Array.IndexOf(bindings,value)>=0)
                    for(int k=(int)Key.A;k<=(int)Key.Z;k++)
                        if(System.Array.IndexOf(bindings,k)<0){value=k;break;}
            }
            bindings[i]=value;
        }
    }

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
    int conflictBinding=-1;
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
        int other=System.Array.IndexOf(bindings,code);
        if(other>=0 && other!=listening)
        {
            conflictBinding=other;
            notice="Already used for "+Names[other]+". Choose another input or press Esc.";
            return false;
        }
        bindings[listening]=code;
        notice=Names[listening]+" updated";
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
