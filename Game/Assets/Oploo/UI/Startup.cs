using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// The first scene of the build. Loading the village takes a few seconds, so this puts the name
// of the game on the screen first, exactly where the main menu will show it, with a loading sign.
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
        // In the background, so that the ring keeps turning while the village is read.
        var load=SceneManager.LoadSceneAsync(Village);
        while(!load.isDone)
        {
            Draw();
            yield return null;
        }
    }

    void Draw()
    {
        float scale=Mathf.Min(Screen.width/1080f,Screen.height/800f);
        float w=Screen.width/scale,h=Screen.height/scale;
        overlay.Begin(true);
        overlay.Scale(scale);
        overlay.Panel(-2,-2,w+4,h+4,Theme.Coal);
        float x=VillageWalk.HomeLeft(w),y=h*.5f-320;
        float size=VillageWalk.TitleScale(w);
        overlay.GameName(x,y,size);
        const string label="Loading";
        float left=x+200*size-(overlay.Measure(label,22)+52)*.5f;
        y+=205*size+36;
        overlay.Spinner(left+19,y+24,16,Time.realtimeSinceStartup*.9f);
        overlay.Label(left+52,y,180,48,label,22,Theme.Chalk,false);
        overlay.End();
    }
}
