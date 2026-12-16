using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public partial class VillageWalk
{
    enum Bind { Forward, Back, Left, Right, Sprint, Fire, Aim, Reload, Interact, Swap, Melee, Map, Labels, Light }
    const int Lmb=-1, Rmb=-2, Middle=-3, Side1=-4, Side2=-5;
    static readonly int[] Defaults={(int)Key.W,(int)Key.S,(int)Key.A,(int)Key.D,(int)Key.LeftShift,
        Lmb,Rmb,(int)Key.R,(int)Key.F,(int)Key.Q,(int)Key.V,(int)Key.M,(int)Key.H,(int)Key.T};
    static readonly string[] Names={"Forward","Backward","Move left","Move right","Sprint","Fire",
        "Aim down sights","Reload","Interact","Swap weapon","Melee","Village map","Exploration labels","Change light"};
    static readonly string[] MouseNames={"","Left mouse","Right mouse","Middle mouse","Mouse 4","Mouse 5"};
    static readonly int[] First={0,0,5,11}, Last={0,5,11,14};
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
            if(i==(int)Bind.Interact || i==(int)Bind.Swap || i==(int)Bind.Melee){bindings[i]=0;continue;}
            int value=PlayerPrefs.GetInt("Oploo.Key."+Names[i],Defaults[i]);
            if(!Allowed(value) || System.Array.IndexOf(bindings,value,0,i)>=0)
            {
                Defaults.CopyTo(bindings,0);
                return;
            }
            bindings[i]=value;
        }
        int use=PlayerPrefs.GetInt("Oploo.Key.Interact",(int)Key.F);
        bindings[(int)Bind.Interact]=0;
        if(!Allowed(use) || System.Array.IndexOf(bindings,use)>=0)
        {
            use=(int)Key.F;
            if(System.Array.IndexOf(bindings,use)>=0)
                for(int k=(int)Key.A;k<=(int)Key.Z;k++)
                    if(System.Array.IndexOf(bindings,k)<0){use=k;break;}
        }
        bindings[(int)Bind.Interact]=use;
        int swap=PlayerPrefs.GetInt("Oploo.Key.Swap weapon",(int)Key.Q);
        if(!Allowed(swap) || System.Array.IndexOf(bindings,swap)>=0)
        {
            swap=(int)Key.Q;
            if(System.Array.IndexOf(bindings,swap)>=0)
                for(int k=(int)Key.A;k<=(int)Key.Z;k++)
                    if(System.Array.IndexOf(bindings,k)<0){swap=k;break;}
        }
        bindings[(int)Bind.Swap]=swap;
        int melee=PlayerPrefs.GetInt("Oploo.Key.Melee",(int)Key.V);
        if(!Allowed(melee) || System.Array.IndexOf(bindings,melee)>=0)
        {
            melee=(int)Key.V;
            if(System.Array.IndexOf(bindings,melee)>=0)
                for(int k=(int)Key.A;k<=(int)Key.Z;k++)
                    if(System.Array.IndexOf(bindings,k)<0){melee=k;break;}
        }
        bindings[(int)Bind.Melee]=melee;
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
    string KeyName(Bind action)
    {
        int value=bindings[(int)action];
        if(value<0) return MouseNames[-value];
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
