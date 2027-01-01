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
        Debug.Log($"Ruins pictures at {GraphicsLevel.Current.Name}");
        bool graphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        void Look(string file,Vector3 from,Vector3 to)
        {
            view.transform.position=from;
            view.transform.LookAt(to);
            watchView.DrawVillageLook(Time.time,true);
            // Only the fires near the eye burn.
            DrawDecayAt(from);
            if(graphics) ok &= Capture("Ruin"+file+".png",1600,900);
        }
        Vector3 On(float along,float side,float y)=>WatchView.SchoolRoute.Along(along,side)+Vector3.up*y;
        Switch(Mode.Survive);
        for(int i=0;i<20;i++){watchView.Draw(watch);yield return null;}
        body.enabled=false;
        hidePlayer=true;
        Physics.SyncTransforms();
        var plain=new HashSet<string>();
        var missing=new HashSet<string>();
        var materials=new HashSet<Material>();
        foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
        foreach(var material in renderer.sharedMaterials)
        {
            if(!material || !material.shader || material.shader.name=="Hidden/InternalErrorShader" ||
                material.name=="Default-Material") missing.Add(renderer.name);
            else if(materials.Add(material) && material.HasProperty("_BaseMap") && !material.GetTexture("_BaseMap"))
                plain.Add(material.name);
        }
        Debug.Log($"Village materials={materials.Count} missing={missing.Count} [{string.Join(", ",missing)}] no base map=[{string.Join(", ",plain)}]");
        ok &= missing.Count==0;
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
            Look("DrainPump"+time,NightWatch.Pump+new Vector3(-1.25f,.53f,-1.7f),NightWatch.Pump-Vector3.up*.21f);
            // Loose stones on brick, half on the pavement, and on asphalt.
            Look("StonesBrick"+time,new(-1.6f,1.7f,-19),new(-1.4f,0,-15.5f));
            Look("StonesPavement"+time,new(-.4f,1.7f,-24.6f),new(2.4f,0,-22.2f));
            Look("StonesAsphalt"+time,new(38,1.7f,-35.6f),new(42,0,-35.7f));
            // Walk across the shallow root that meets the pavement crack at 19 m.
            for(int step=0;step<4;step++)
            {
                Look("GroundRoot"+time+step,On(15.6f+step*.42f,.6f,1.64f),On(19,.3f,.04f));
                yield return null;
            }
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
            Look("WielertroonTop",On(34.5f,-2.2f,1.7f),On(31,-7.8f,4.1f));
            Look("WielertroonFull",On(37,-1,1.7f),On(31,-7.8f,3.3f));
            Look("Belongings",new(1.2f,1.8f,-31.5f),new(4.5f,.2f,-26));
            Look("Horizon",new(0,30,-20),new(60,42,60));
            Look("Above",new(12,46,-78),new(4,0,-28));
            Look("VloetwegAbove",On(20,38,52),On(82,0,0));
            Look("NorthAbove",new Vector3(-14,40,150)+shift,new Vector3(28,3,134)+shift);
        }
        // The village as it is in later rounds.
        bool apocalypse=true;
        Vector3 Church(float u,float y,float w)=>NightWatch.ChurchPoint(u,y,w);
        SetLight(true);
        AskStage(0);
        watchView.Draw(watch);
        yield return Reflect();
        Look("ChurchHole",Church(9.5f,2,0),Church(16.2f,5.4f,-2.4f));
        Look("ChurchPews",Church(16.4f,2,-.2f),Church(11.6f,1,2.8f));
        Look("ChurchUp",Church(13,1.8f,-.4f),Church(16.2f,9.5f,-2.6f));
        Look("ChurchBack",Church(26,2.2f,1),Church(12,4.5f,-1.5f));
        Look("Moon",new(-1.5f,2,-31),new Vector3(-1.5f,2,-31)+new Vector3(-3.17f,4.16f,-8.52f));
        Look("CrackStreet",new(1.2f,1.7f,-29.4f),new(3,0,-33));
        Look("CrackMeadow",new(-10,1.7f,-99),new(-9,0,-96));
        Look("BloodTriage",On(132,7.4f,1.8f),On(136,13.5f,.1f));
        Look("BloodChurch",Church(-13,1.75f,0),Church(-5,.3f,0));
        Look("CrackVloetweg",On(24.5f,0,1.75f),On(28,-2,0));
        Look("FairSweets",new(-45.3f,1.8f,-55.1f),new(-48.8f,1.6f,-51.15f));
        Look("FairCars",new(-46,1.8f,-64),new(-50,2.2f,-69.6f));
        Look("FairCycloon",new(-33.4f,2,-56.4f),new(-33.7f,1.3f,-51.6f));
        Look("FairTent",WatchView.TentCentre+new Vector3(0,1.8f,0),WatchView.TentCentre+new Vector3(-3,1,-2));
        // Can a player still make out walkers, ten and twenty-five metres away?
        foreach(var (file,from,to) in new[]{("WalkersStreet",new Vector3(-1.5f,1.7f,-34),new Vector3(1,1.2f,-6)),
            ("WalkersFair",WatchView.TentCentre+new Vector3(-5,1.7f,0),new Vector3(-30,1.2f,-57)),
            ("WalkersChurch",Church(5,1.7f,0),Church(24,1.2f,0)),("WalkersVloetweg",On(58,-1,1.75f),On(84,0,1.2f))})
        {
            watch.Parade(from,to);
            for(int i=0;i<3;i++){watchView.Draw(watch);yield return null;}
            Look(file,from,to);
        }
        watch.Parade(default,default);
        watchView.Draw(watch);
        for(int s=1;s<=3;s++)
        {
            AskStage(s);
            for(int i=0;i<4;i++) yield return null;
            Look("Fall"+s+"Street",new(-1.5f,2,-41),new(1,4.4f,-8));
            Look("Fall"+s+"Vloetweg",On(72,-1,2),On(100,2,5));
            Look("Fall"+s+"Church",new(3,2,22),new(19,16,33));
            Look("Fall"+s+"Above",new(12,46,-78),new(4,0,-28));
            Look("Fall"+s+"Row",On(20,38,52),On(82,0,0));
            Look("Fall"+s+"North",new Vector3(-6,2,118)+shift,new Vector3(12,9,136)+shift);
        }
        // The late roots have no legs that stop anyone, so none may come down where walkers can stand.
        Physics.SyncTransforms();
        foreach(var node in FindObjectsByType<MeshCollider>())
        {
            if(node.gameObject.layer!=NightWatch.CoverLayer || !node.transform.parent || !node.transform.parent.parent || !node.transform.parent.parent.parent ||
                !node.transform.parent.parent.parent.name.StartsWith("Late root")) continue;
            var reach=node.bounds;
            int touched=0;
            for(float x=reach.min.x;x<=reach.max.x;x+=.5f)
            for(float z=reach.min.z;z<=reach.max.z;z+=.5f)
            {
                var p=new Vector3(x,.08f,z);
                if(!HousePaths.InBounds(p) || !HousePaths.WalkerClear(p) || Physics.Raycast(p+Vector3.up*.2f,Vector3.up,2.6f,1)) continue;
                foreach(var hit in Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.7f,.3f,1<<NightWatch.CoverLayer))
                    if(hit==node){if(touched++<3) Debug.Log($"Late root in the way at {p}");break;}
            }
            Debug.Log($"{node.transform.parent.parent.parent.name} touched={touched}");
            apocalypse &= touched==0;
        }
        foreach(var (u,w) in new[]{(9f,0f),(14,0),(16.5f,0),(20,0),(16.5f,-4.2f),(12,4.3f),(9,-1.79f)})
            if(!HousePaths.WalkerClear(Church(u,.08f,w))){apocalypse=false;Debug.Log($"Church path blocked at {u} {w}");}
        AskStage(0);
        askedStage=null;
        Switch(Mode.Walk);
        SetLight(false);
        for(int i=0;i<5;i++) yield return null;
        Look("ExploreMiddle",new(1.6f,2,18),new(4,6,42));
        Look("ExploreNorth",new(8,2,62),new(9,5,80));
        ok &= apocalypse;
        Debug.Log($"Ruins arrivals blocked={blocked} lane={near} passed={ok}");
        Application.Quit(ok?0:1);
    }
}

public sealed partial class NightWatch
{
    // Walkers for a picture: some at ten metres and some at twenty-five, on the line from `from` to `to`.
    internal void Parade(Vector3 from,Vector3 to)
    {
        active.Clear();
        var ahead=new Vector3(to.x-from.x,0,to.z-from.z);
        if(ahead==Vector3.zero) return;
        float far=Mathf.Min(25,ahead.magnitude);
        ahead.Normalize();
        var right=new Vector3(ahead.z,0,-ahead.x);
        for(int i=0;i<6;i++)
            active.Add(new Walker{slot=i,age=3,hp=950,gait=1,heading=-ahead,
                position=new Vector3(from.x,.08f,from.z)+ahead*(i<3?Mathf.Min(10,far*.6f):far)+right*((i%3-1)*1.5f)});
    }
    // Every place where walkers can enter, in the shortened village.
    internal static IEnumerable<Vector3> Arrivals()
    {
        foreach(var list in new[]{Entries,StreetEntries,MillEntries,LawnEntries,GraveEntries,MeadowEntries,RoadEntries,LinkEntries,SchoolEntries,SchoolFlanks})
            foreach(var p in list) yield return p;
        foreach(var p in Shuttle.Posts) yield return p;
    }
}
