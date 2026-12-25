using UnityEngine;

public sealed partial class NightWatch
{
    // A weapon as it lies in the open weapon box, just after the spin.
    internal void StagePrize(Gear gun)
    {
        Box=ActiveBox=Site.GardenBox;
        Offer=gun;
        OfferTime=9;
    }
    // The host has just paid for a roll.
    internal void TestRoll(Gear gun)
    {
        StagePrize(gun);
        OfferTime=BoxRoll+BoxWait;
    }
}

public partial class VillageWalk
{
    // The Ray Gun plain and Pack-a-Punched: in the hand with its name, with the power cell out,
    // a bolt in flight, its blast, and the gun as a prize.
    System.Collections.IEnumerator RayGunViews(NightWatch sample,Vector3 start,System.Action<bool> done)
    {
        bool ok=true;
        var live=watch;
        for(int i=0;i<2;i++)
        {
            bool packed=i==1;
            string name=packed?"RayGunPacked":"RayGun";
            sample.Reset(1);
            sample.SimulateLoadout(NightWatch.Catalogue[13],packed,false,false);
            for(int frame=0;frame<25;frame++) sample.Tick(TickTime,start,Vector3.forward,false);
            watch=sample;
            menuPreview=true;
            watchView.Draw(sample);
            watchView.SettlePreview();
            watchView.Draw(sample);
            LateUpdate();
            bool glow=watchView.ChargeShows(13,2,packed);
            ok &= glow && Capture(name+".png",1600,900);
            watch=live;
            menuPreview=false;
            overlay.Begin(false);
            yield return null;

            watchView.Draw(sample);
            var eye=view.transform.position;
            var ahead=view.transform.forward;
            bool wall=Physics.Raycast(eye,ahead,out var hit,8,1,QueryTriggerInteraction.Ignore);
            var end=wall?hit.point+hit.normal*.04f:eye+ahead*8;
            watchView.ClearPreviewFx();
            watchView.PreviewBolt(end,packed,.35f*Vector3.Distance(eye,end)/NightWatch.BoltSpeed);
            ok &= Capture(name+"Bolt.png",1600,900);
            watchView.PreviewBoltBurst(end,packed);
            ok &= Capture(name+"Blast.png",1600,900);
            watchView.ClearPreviewFx();
            yield return null;

            // The hand holds the fresh power cell up beside the gun.
            sample.StagePistolReload(.55f,false);
            watchView.Draw(sample);
            bool cell=watchView.CellShows(13);
            ok &= cell;
            ok &= Capture(name+"Cell.png",1600,900);
            Debug.Log($"Ray Gun view {name} glow={glow} cell={cell} distance={Vector3.Distance(eye,end):F1}");
        }
        sample.Reset(1);
        sample.StagePrize(NightWatch.Catalogue[13]);
        watchView.Draw(sample);
        var at=view.transform.position;
        var look=view.transform.rotation;
        var box=NightWatch.Sites[(int)NightWatch.Site.GardenBox];
        view.transform.position=box+new Vector3(.4f,.75f,-1.7f);
        view.transform.LookAt(box+Vector3.up*.5f);
        ok &= Capture("RayGunPrize.png",1600,900);
        view.transform.SetPositionAndRotation(at,look);
        Debug.Log($"Ray Gun views passed={ok}");
        done(ok);
    }
}
