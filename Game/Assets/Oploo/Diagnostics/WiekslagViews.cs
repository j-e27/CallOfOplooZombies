using UnityEngine;

public sealed partial class NightWatch
{
    // Fires one gust at a small crowd in front of the camera and lets the bodies fly for a moment.
    internal int StageGust(Vector3 eye,Vector3 aim,float flight)
    {
        var ahead=Vector3.ProjectOnPlane(aim,Vector3.up).normalized;
        var right=Vector3.Cross(Vector3.up,ahead);
        active.Clear();fallen.Clear();
        for(int i=0;i<6;i++)
            active.Add(new Walker{slot=i,position=new Vector3(eye.x,.08f,eye.z)+ahead*(3.2f+i%3*.9f)+right*((i%3-1)*.8f+i/3*.45f),
                heading=-ahead,hp=5000,age=2});
        Cooldown=ReadyIn=0;aimHold=1;
        Trigger(eye,Vector3.Lerp(aim,ahead,.7f).normalized,true);
        for(float t=0;t<flight;t+=1f/60)
            foreach(var e in fallen){Sail(e,1f/60);e.fall+=1f/60;}
        return fallen.Count;
    }
}

public partial class VillageWalk
{
    // The Klap v/d molenwiek plain and Pack-a-Punched: in the hand with its name, a gust with zombies in the air,
    // a fresh bottle going in, and the staff as a prize.
    System.Collections.IEnumerator WiekslagViews(NightWatch sample,Vector3 start,System.Action<bool> done)
    {
        bool ok=true;
        var live=watch;
        int slot=System.Array.FindIndex(NightWatch.Catalogue,g=>g.Class==NightWatch.WeaponClass.Wind);
        var gun=NightWatch.Catalogue[slot];
        for(int i=0;i<2;i++)
        {
            bool packed=i==1;
            string name=packed?"WiekslagPacked":"Wiekslag";
            sample.Reset(1);
            sample.SimulateLoadout(gun,packed,false,false);
            for(int frame=0;frame<30;frame++) sample.Tick(TickTime,start,Vector3.forward,false);
            watch=sample;
            menuPreview=true;
            watchView.Draw(sample);
            watchView.SettlePreview();
            watchView.Draw(sample);
            LateUpdate();
            bool glow=watchView.ChargeShows(slot,3,packed);
            ok &= glow && Capture(name+".png",1600,900);
            watch=live;
            menuPreview=false;
            overlay.Begin(false);
            yield return null;

            var eye=view.transform.position;
            var ahead=view.transform.forward;
            watchView.ClearPreviewFx();
            int flying=sample.StageGust(eye,ahead,.32f);
            watchView.Draw(sample);
            watchView.PreviewGust(eye+ahead*8,packed);
            ok &= Capture(name+"Gust.png",1600,900);
            watchView.ClearPreviewFx();
            yield return null;

            sample.StagePistolReload(.4f,false);
            watchView.Draw(sample);
            ok &= Capture(name+"Bottle.png",1600,900);
            Debug.Log($"Wiekslag view {name} glow={glow} flying={flying}");
        }
        sample.Reset(1);
        sample.StagePrize(gun);
        watchView.Draw(sample);
        var at=view.transform.position;
        var look=view.transform.rotation;
        var box=NightWatch.Sites[(int)NightWatch.Site.GardenBox];
        view.transform.position=box+new Vector3(.4f,.75f,-1.7f);
        view.transform.LookAt(box+Vector3.up*.5f);
        // The slash in its name must not be read as the start of the detail.
        var offer=ReadPrompt("[E]   Take "+gun.Name+"   /   Replace "+gun.Name+"   /   9s left");
        ok &= offer.title=="Take "+gun.Name && offer.detail=="Replace "+gun.Name+", 9s left";
        ok &= Capture("WiekslagPrize.png",1600,900);
        view.transform.SetPositionAndRotation(at,look);
        Debug.Log($"Wiekslag views passed={ok}");
        done(ok);
    }
}
