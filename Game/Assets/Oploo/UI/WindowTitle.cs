using System;
using System.Runtime.InteropServices;
using UnityEngine;

public partial class VillageWalk
{
    // The build version belongs in the OS window title, not in the menus.
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern bool SetWindowText(IntPtr window,string caption);
    [DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();
    void ApplyWindowTitle()
    {
        if(Application.isEditor) return;
        try{SetWindowText(GetActiveWindow(),Application.productName+" "+Application.version);}
        catch(Exception error){Debug.LogWarning("Window title: "+error.Message);}
    }
}
