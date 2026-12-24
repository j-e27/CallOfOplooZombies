using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// The first scene of the build. Loading the village blocks for a few seconds, so this puts
// the name of the game on the screen first, exactly where the main menu will show it.
public sealed class Startup : MonoBehaviour
{
    const string Village="Oploo";
    static NightOverlay waiting;
    NightOverlay overlay;

    // The menu draws on with the same overlay, so the name never leaves the screen.
    internal static NightOverlay Take()
    {
        var overlay=waiting;
        waiting=null;
        return overlay;
    }

    void Awake()
    {
        // Tests and batch runs measure the village itself and go straight there.
        if(Application.isBatchMode || Array.Exists(Environment.GetCommandLineArgs(),
            arg=>arg.StartsWith("-oploo",StringComparison.OrdinalIgnoreCase)))
        {
            SceneManager.LoadScene(Village);
            return;
        }
        QualitySettings.vSyncCount=0;
        VillageWalk.OpenDisplay();
        overlay=waiting=new NightOverlay();
        overlay.Keep();
        StartCoroutine(Open());
    }

    IEnumerator Open()
    {
        // The switch to full screen lands a frame or so later. Show the name at the new
        // size before the load begins, because nothing is drawn until that is done.
        int settled=0;
        for(int i=0;i<12 && settled<2;i++)
        {
            Draw();
            int width=Screen.width,height=Screen.height;
            yield return null;
            settled=i>0 && width==Screen.width && height==Screen.height?settled+1:0;
        }
        SceneManager.LoadScene(Village);
    }

    void Draw()
    {
        float scale=Mathf.Min(Screen.width/1080f,Screen.height/800f);
        float w=Screen.width/scale,h=Screen.height/scale;
        overlay.Begin(true);
        overlay.Scale(scale);
        overlay.Panel(-2,-2,w+4,h+4,Theme.Night);
        overlay.GameName(VillageWalk.MenuEdge*w,h*.5f-318);
        overlay.End();
    }
}
