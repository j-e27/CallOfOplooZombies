using UnityEngine;

public partial class VillageWalk
{
    // Pictures of the sights on the guns in the hand: SightReflex<gun>.png through the reflex sight,
    // SightScope<gun>.png with the 3x scope, and SightZoom1 to 3 for the steps of the variable scope.
    bool SightViews(NightWatch sample)
    {
        bool ok=true;
        void Shot(NightWatch.Mod mod,int step,string name)
        {
            sample.PreviewSight(mod,step);
            AimView(true,1);
            menuPreview=true;
            for(int i=0;i<2;i++){watchView.Draw(sample,AimBlend);watchView.SettlePreview();}
            float zoom=sample.Magnification;
            float seen=Mathf.Tan(normalFov*Mathf.Deg2Rad*.5f)/Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            bool good=zoom==0 || Mathf.Abs(seen-zoom)<.01f;
            if(mod==NightWatch.Mod.Reflex) good &= watchView.ReflexAlpha(AimBlend)>.99f && watchView.ReflexAlpha(0)==0;
            ok &= good && Capture("Sight"+name+".png",1600,900);
            Debug.Log($"Sight {name} gun={sample.Current.Key} zoom={seen:F2} scoped={sample.Scoped(AimBlend)} passed={good}");
        }
        var live=watch;
        watch=sample;
        var gun=sample.Current;
        if(gun.Key is "k12" or "msmc" or "brak" or "schar" or "hamer" or "donder" or "haan" or "boer") Shot(NightWatch.Mod.Reflex,0,"Reflex"+gun.Key);
        if(gun.Key is "brak" or "schar" or "hamer") Shot(NightWatch.Mod.Scope,0,"Scope"+gun.Key);
        if(gun.Key=="reiger") for(int i=0;i<3;i++) Shot(NightWatch.Mod.Zoom,i,"Zoom"+(i+1));
        sample.PreviewSight(NightWatch.Mod.None);
        if(gun.Key is "brak" or "schar" or "hamer")
        {
            // From the hip, to see how the scope sits on the gun.
            sample.PreviewSight(NightWatch.Mod.Scope);
            AimView(false,1);
            for(int i=0;i<2;i++){watchView.Draw(sample);watchView.SettlePreview();}
            ok &= Capture("SightHip"+gun.Key+".png",1600,900);
            sample.PreviewSight(NightWatch.Mod.None);
        }
        AimView(false,1);
        menuPreview=false;
        overlay.Begin(false);
        watch=live;
        return ok;
    }
}
