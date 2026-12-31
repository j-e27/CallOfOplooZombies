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
            Look("Church"+time,new(3,2,22),new(19,13,33));
            if(night) break;
            Look("Fissure",new(-1.6f,1.7f,-19),new(-1.4f,0,-13));
            Look("Junction",new(5,2.2f,-34.5f),new(-3,6,-46));
            Look("EastRoad",new(27,2,-34),new(50,6,-31));
            Look("StreetNorth",new(4,2,14),new(1.5f,4.4f,-6));
            Look("HouseRoof",new(-2.5f,2,-27),new(12,6,-16));
            Look("Mill",new(-36,9,-44),new(-60,4,-58));
            Look("Meadow",new(-12,2,-96),new(-23,3,-112));
            Look("Graves",new(62,2,48),new(82,3.4f,54));
            Look("Nave",new(41,3.4f,21),new(33,9,34));
            Look("VloetwegStart",On(-3,1,2),On(18,0,3.4f));
            Look("Homes",On(38,1.5f,2),On(30,11,3.6f));
            Look("Cafe",On(58,-3,2),On(70,11,5));
            Look("SchoolRow",new Vector3(-196,2,-205)+WatchView.SchoolRoute.Offset,new Vector3(-222,5,-198)+WatchView.SchoolRoute.Offset);
            Look("Blauwstraat",new Vector3(-250,2,-226)+WatchView.SchoolRoute.Offset,new Vector3(-256,4.6f,-240)+WatchView.SchoolRoute.Offset);
            Look("Practice",On(116,-2,2),On(134,8,5));
            Look("LootedShop",On(62,-3.2f,1.9f),On(70,-8.2f,.6f));
            Look("LootedBikes",On(44,-1.5f,1.9f),On(51,-7,.9f));
            Look("CafeInside",On(69.4f,17,1.75f),On(72,22.3f,1));
            Look("Triage",On(128,8.6f,1.9f),On(133,16.5f,.4f));
            Look("BusStop",On(Shuttle.Vloetweg-3.6f,.6f,1.8f),On(Shuttle.Vloetweg+.2f,4.9f,.5f));
            Look("Missing",On(Shuttle.Vloetweg+4,-2.2f,1.8f),On(Shuttle.Vloetweg+5.6f,-5.1f,1.4f));
            Look("Sheets",On(28.4f,3.6f,1.9f),On(26.8f,10,2.8f));
            Look("Pumps",On(101,1.5f,1.8f),On(104.5f,6.4f,.6f));
            Look("Shelter",new Vector3(-216,1.9f,-210.5f)+WatchView.SchoolRoute.Offset,new Vector3(-211,.5f,-217.5f)+WatchView.SchoolRoute.Offset);
            Look("Vigil",On(33,-3,1.9f),On(31,-7.2f,.7f));
            Look("Belongings",new(1.2f,1.8f,-31.5f),new(4.5f,.2f,-26));
            Look("Horizon",new(0,30,-20),new(60,42,60));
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
