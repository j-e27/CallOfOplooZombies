using UnityEngine;
using System.Collections.Generic;

public partial class VillageWalk
{
    // One uncapped offscreen render per simulation tick, including the frame
    // boundary. Read back the three saved frames only after the wave.
    sealed class WaveSample
    {
        readonly Camera camera;
        readonly NightOverlay hud;
        readonly RenderTexture[] shots=new RenderTexture[3];
        readonly RenderTexture target;
        readonly int limit=Application.targetFrameRate;
        readonly List<double> frames=new(2048);
        readonly System.Diagnostics.Stopwatch timer=new();
        int lastShots,captures,slow;
        public WaveSample(Camera view,NightOverlay overlay)
        {
            camera=view;
            Application.targetFrameRate=-1;
            target=RenderTexture.GetTemporary(1920,1080,24);
            camera.enabled=false;
            camera.targetTexture=target;
            hud=overlay;
            hud.CaptureCamera(camera);
            for(int i=0;i<shots.Length;i++) shots[i]=RenderTexture.GetTemporary(1600,900);
            Resume();
        }

        public void Resume()=>timer.Restart();
        public void Render()
        {
            Canvas.ForceUpdateCanvases();
            camera.Render();
        }

        public void Frame(NightWatch state)
        {
            timer.Stop();
            double ms=timer.Elapsed.TotalMilliseconds;
            frames.Add(ms);
            if(ms>1000.0/60) slow++;
            if(state.Shots==lastShots) return;
            lastShots=state.Shots;
            if(state.Cleared<captures*2 || captures>=shots.Length) return;
            var previous=RenderTexture.active;
            Graphics.Blit(target,shots[captures++]);
            RenderTexture.active=previous;
        }

        public bool Complete(NightWatch state)
        {
            hud.CaptureCamera(null);
            camera.targetTexture=null;
            camera.enabled=true;
            RenderTexture.ReleaseTemporary(target);
            Application.targetFrameRate=limit;
            frames.Sort();
            bool passed=state.State==NightWatch.Phase.Break && state.Cleared==NightWatch.SquadTotal(1,1)
                && captures==3 && frames.Count>0;
            for(int i=0;i<shots.Length;i++)
            {
                if(i<captures) passed &= SaveCapture("WaveShot"+(i+1)+".png",shots[i]);
                else RenderTexture.ReleaseTemporary(shots[i]);
            }
            if(frames.Count>0)
                Debug.Log($"Wave 1080p offscreen frames={frames.Count} p99ms={frames[(frames.Count-1)*99/100]:F2} maxms={frames[frames.Count-1]:F2} over16.67ms={slow} cleared={state.Cleared} passed={passed}");
            return passed;
        }
    }
}
