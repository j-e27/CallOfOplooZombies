using UnityEngine;

// WS-4 T4.9: hook methods for the combat-FX (WS-7) and audio (WS-8) workstreams.
// DrawHooks runs at the very top of WatchView.Draw, before any pose, view-model or
// sound work, and only calls these methods. WS-7 fills the visual hooks (bodies live
// in WatchView.Fx.cs); OnShot / OnReloadEvent remain the SoundBank event points.
public sealed partial class WatchView
{
    // World position of the active gun's muzzle (updated every frame in DrawHooks).
    public Vector3 MuzzleWorld {get;private set;}
    float lastMelee,lastHit;

    void DrawHooks(NightWatch state)
    {
        int selected=System.Array.IndexOf(NightWatch.Catalogue,state.Current);
        if(selected<0) selected=0;
        MuzzleWorld=blaster.TransformPoint(muzzles[selected]);
        FxBegin(state);
        bool fired=state.Shots>shots;
        bool killed=state.Cleared>cleared;
        bool hit=state.Hit>lastHit;
        bool hurt=state.Hurt>previousHurt;
        bool reloadStart=state.Reload>lastReload && lastReload<=0f;
        bool reloadDone=lastReload>.34f && state.Reload<=.34f;
        if(fired)
        {
            bool lastShot=state.Ammo<=1 && state.Reserve>0;
            FxShot(MuzzleWorld,lastShot);
            OnShot(killed);
        }
        if(hit || killed) FxHit(false,killed);
        if(hurt) FxHurt();
        if(reloadStart){ FxReloadStart(); OnReloadEvent(false); }
        if(reloadDone) OnReloadEvent(true);
        if(state.MeleeTime>0 && lastMelee<=0) FxMeleeHit();
        lastMelee=state.MeleeTime;
        lastHit=state.Hit;
        FxEnd();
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
