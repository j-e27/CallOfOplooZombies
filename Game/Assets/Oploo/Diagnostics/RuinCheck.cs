using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Pictures of the roots, fissures and holes, and a check that no root stands where walkers arrive or
// where the bus drives. Start with -oplooRuins.
public partial class VillageWalk
{
    IEnumerator RuinViews()
    {
        yield return null;
        bool ok=true;
        bool graphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        void Look(string file,Vector3 from,Vector3 to)
        {
            view.transform.position=from;
            view.transform.LookAt(to);
            watchView.DrawVillageLook(Time.time,true);
            if(graphics) ok &= Capture("Ruin"+file+".png",1600,900);
        }
        Vector3 On(float along,float side,float y)=>WatchView.SchoolRoute.Along(along,side)+Vector3.up*y;
        Switch(Mode.Survive);
        for(int i=0;i<20;i++){watchView.Draw(watch);yield return null;}
        body.enabled=false;
        hidePlayer=true;
        Physics.SyncTransforms();
        int blocked=0,near=0;
        foreach(var p in NightWatch.Arrivals())
            foreach(var hit in Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.4f,.75f,1))
                if(hit.name=="Root leg"){blocked++;Debug.Log($"Root leg at arrival {p}");}
        for(float z=Shuttle.AtStop(2).Route;z<=Shuttle.AtStop(1).Route;z+=1)
        {
            var pose=new Shuttle.Pose(z);
            foreach(var hit in Physics.OverlapBox(pose.World(new Vector3(0,1.5f,0)),new(Shuttle.HalfWidth+.35f,1.3f,Shuttle.HalfLength),Quaternion.Euler(0,pose.Degrees,0),1))
                if(hit.name=="Root leg"){near++;Debug.Log($"Root leg in the bus lane at {z}");}
        }
        ok &= blocked==0 && near==0;
        var shift=CompactVillage.Shift;
        foreach(bool night in new[]{false,true})
        {
            SetLight(night);
            yield return Reflect();
            string time=night?"Night":"Day";
            Look("Street"+time,new(-1.5f,2,-31),new(1,3.4f,0));
            Look("Vloetweg"+time,On(44,-1,2),On(74,1,3.4f));
            Look("Church"+time,new(8,2,42),new(19,9.5f,33));
            if(night) break;
            Look("Fissure",new(-1.6f,1.7f,-19),new(-1.4f,0,-13));
            Look("Junction",new(5,2.2f,-34.5f),new(-3,6,-46));
            Look("EastRoad",new(27,2,-34),new(50,6,-31));
            Look("StreetNorth",new(4,2,14),new(1.5f,4.4f,-6));
            Look("HouseRoof",new(3,2.4f,-6),new(14,6.6f,-15));
            Look("Mill",new(-33,2.2f,-50),new(-60,3.4f,-59));
            Look("Meadow",new(-6,2,-118),new(-23,3,-116));
            Look("Graves",new(62,2,48),new(82,3.4f,54));
            Look("Nave",new(41,3.4f,21),new(33,9,34));
            Look("VloetwegStart",On(-3,1,2),On(18,0,3.4f));
            Look("Homes",On(38,1.5f,2),On(30,11,3.6f));
            Look("Cafe",On(58,-3,2),On(70,11,5));
            Look("SchoolRow",new Vector3(-196,2,-205)+WatchView.SchoolRoute.Offset,new Vector3(-222,5,-198)+WatchView.SchoolRoute.Offset);
            Look("Blauwstraat",new Vector3(-250,2,-226)+WatchView.SchoolRoute.Offset,new Vector3(-256,4.6f,-240)+WatchView.SchoolRoute.Offset);
            Look("Practice",On(116,-2,2),On(134,8,5));
            Look("Above",new(12,46,-78),new(4,0,-28));
            Look("VloetwegAbove",On(20,38,52),On(82,0,0));
            Look("NorthAbove",new Vector3(-14,40,150)+shift,new Vector3(28,3,134)+shift);
        }
        Switch(Mode.Walk);
        SetLight(false);
        for(int i=0;i<5;i++) yield return null;
        Look("ExploreMiddle",new(1.6f,2,18),new(4,6,42));
        Look("ExploreNorth",new(8,2,62),new(9,5,80));
        Debug.Log($"Ruins arrivals blocked={blocked} lane={near} passed={ok}");
        Application.Quit(ok?0:1);
    }
}

public sealed partial class NightWatch
{
    // Every place where walkers can enter, in the shortened village.
    internal static IEnumerable<Vector3> Arrivals()
    {
        foreach(var list in new[]{Entries,StreetEntries,MillEntries,LawnEntries,GraveEntries,MeadowEntries,RoadEntries,LinkEntries,SchoolEntries,SchoolFlanks})
            foreach(var p in list) yield return p;
        foreach(var p in Shuttle.Posts) yield return p;
    }
}
