using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

// A new window shows white until Unity presents its first frame, and the main thread is busy loading
// by then. So a short-lived thread fills it with the dark of the loading screen as soon as it is shown.
static class DarkWindow
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    const uint Dark=0x0C0D00; // 0x00BBGGRR
    struct Area { public int left,top,right,bottom; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string type,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Area area);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("user32.dll")] static extern int FillRect(IntPtr dc,ref Area area,IntPtr brush);
    [DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(uint color);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr item);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Begin()
    {
        if(Application.isBatchMode) return;
        new Thread(Paint){IsBackground=true,Name="Dark window"}.Start();
    }
    static void Paint()
    {
        try
        {
            uint self=GetCurrentProcessId();
            var brush=CreateSolidBrush(Dark);
            // Three seconds is plenty for the window to appear. A few fills cover a late resize.
            for(int wait=0,fills=0;wait<600 && fills<12;wait++)
            {
                var window=IntPtr.Zero;
                while((window=FindWindowEx(IntPtr.Zero,window,"UnityWndClass",null))!=IntPtr.Zero)
                {
                    GetWindowThreadProcessId(window,out uint owner);
                    if(owner!=self || !IsWindowVisible(window) || !GetClientRect(window,out var area)) continue;
                    var dc=GetDC(window);
                    if(dc==IntPtr.Zero) continue;
                    FillRect(dc,ref area,brush);ReleaseDC(window,dc);fills++;
                }
                Thread.Sleep(5);
            }
            DeleteObject(brush);
        }
        catch(Exception){ /* Only the colour of the first second. */ }
    }
#endif
}
