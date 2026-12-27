using UnityEngine;

// WS-4 T4.9: hook methods for the combat-FX (WS-7) and audio (WS-8) workstreams.
// DrawHooks runs at the very top of WatchView.Draw, before any pose, view-model or
// sound work, and only calls these methods. WS-7 fills the visual hooks (bodies live
// in WatchView.Fx.cs); OnShot / OnReloadEvent remain the SoundBank event points.
public sealed partial class WatchView
{
    // World position of the active gun's muzzle (updated after recoil and aim).
    public Vector3 MuzzleWorld {get;private set;}
    float lastMelee,lastHit;

    // Render the same simulation snapshot across frames, as happens between network updates.
    internal System.Collections.IEnumerator VerifyShotEffects(NightWatch state,Vector3 start,System.Action<bool> done)
    {
        foreach(var gun in NightWatch.Catalogue)
        {
            if(gun.Key is not ("op12" or "reiger" or "schar")) continue;
            state.Reset(1);
            state.SimulateLoadout(gun,false,false,false);
            for(int i=0;i<25;i++) state.Tick(1f/60,start,Vector3.forward,false);
            Draw(state);
            yield return null;
            int before=nextBrass;
            state.Tick(1f/60,start,Vector3.forward,true);
            Draw(state);
            bool ok=state.Shots==1 && shotFrame==Time.frameCount;
            // Include the delayed ejection when the DSR-50 bolt opens.
            for(float elapsed=0;elapsed<.55f;elapsed+=Time.deltaTime)
            {
                yield return null;
                Draw(state);
                ok &= shotFrame!=Time.frameCount;
            }
            ok &= !flash.activeSelf && nextBrass-before==1 && pendingCase<0;
            state.SimulateReload();
            Draw(state);
            ok &= reloadFrame==Time.frameCount;
            yield return null;
            Draw(state);
            ok &= reloadFrame!=Time.frameCount && shotFrame!=Time.frameCount;
            Debug.Log($"Shot effects gun={gun.Key} passed={ok}");
            done(ok);
        }
    }

    bool DrawHooks(NightWatch state)
    {
        FxBegin(state);
        bool fired=state.Shots>shots;
        bool killed=state.Cleared>cleared;
        bool hit=state.Hit>lastHit;
        bool hurt=state.Hurt>previousHurt;
        bool reloadStart=state.Reload>lastReload && lastReload<=0f;
        bool reloadDone=lastReload>.34f && state.Reload<=.34f;
        if(fired)
        {
            OnShot(killed);
        }
        if(hit || killed) FxHit(false,killed);
        if(hurt) FxHurt();
        if(reloadStart){ FxReloadStart(); OnReloadEvent(false); }
        if(reloadDone) OnReloadEvent(true);
        if(state.MeleeTime>0 && lastMelee<=0) FxMeleeHit();
        lastMelee=state.MeleeTime;
        lastHit=state.Hit;
        return fired;

    }

    // --- visual event hooks (WS-7 fills these in) -------------------------------
    void FxShot(Vector3 muzzleWorld,bool lastShot){ FxShotEvent(muzzleWorld,lastShot); }
    void FxHit(bool head,bool killed){ FxHitEvent(head,killed); }   // head is derived from the struck walker's critical flag
    void FxHurt(){ FxHurtEvent(); }
    void FxReloadStart(){ FxReloadStartEvent(); }
    void FxMeleeHit(){ FxMeleeHitEvent(); }

    // --- SoundBank event hooks (WS-8 fills these in) ----------------------------
    void OnShot(bool killed) {}
    void OnReloadEvent(bool done) {}
}
