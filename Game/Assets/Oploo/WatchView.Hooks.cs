using UnityEngine;

// WS-4 T4.9: hook methods for the combat-FX (WS-7) and audio (WS-8) workstreams.
// DrawHooks runs at the very top of WatchView.Draw, before any pose, view-model or
// sound work, and only calls these methods. Fill in the empty bodies below instead
// of editing Draw: FxShot / FxHit / FxHurt / FxReloadStart / FxMeleeHit are the
// visual event points and OnShot / OnReloadEvent are the SoundBank event points.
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
    }

    // --- visual event hooks (WS-7 fills these in) -------------------------------
    void FxShot(Vector3 muzzleWorld,bool lastShot) {}
    void FxHit(bool head,bool killed) {}   // NightWatch exposes no head flag yet: head is always false
    void FxHurt() {}
    void FxReloadStart() {}
    void FxMeleeHit() {}

    // --- SoundBank event hooks (WS-8 fills these in) ----------------------------
    void OnShot(bool killed) {}
    void OnReloadEvent(bool done) {}
}
