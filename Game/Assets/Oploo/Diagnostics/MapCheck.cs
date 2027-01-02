using System.Collections;
using UnityEngine;

// Pictures of every part of the village that the review of the map changed. Start with -oplooMap.
public partial class VillageWalk
{
    IEnumerator MapViews()
    {
        yield return null;
        bool ok=true;
        void Look(string file,Vector3 from,Vector3 to)
        {
            view.transform.position=from;
            view.transform.LookAt(to);
            watchView.DrawVillageLook(Time.time,true);
            DrawDecayAt(from);
            ok &= Capture("Map"+file+".png",1600,900);
        }
        Vector3 On(float along,float side,float y)=>WatchView.SchoolRoute.Along(along,side)+Vector3.up*y;
        Vector3 Mill(float x,float y,float z)=>NightWatch.MillPoint(x,y,z);
        Vector3 Church(float u,float y,float w)=>NightWatch.ChurchPoint(u,y,w);
        Vector3 Hall(float x,float y,float z)=>NightWatch.HallPoint(x,y,z);
        Vector3 Local(float x,float y,float z)=>new Vector3(x,y,z)+WatchView.SchoolRoute.Offset;
        Vector3 Site(NightWatch.Site site)=>NightWatch.Sites[(int)site];
        Switch(Mode.Survive);
        for(int i=0;i<20;i++){watchView.Draw(watch);yield return null;}
        body.enabled=false;
        hidePlayer=true;
        foreach(bool night in new[]{false,true})
        {
            SetLight(night);
            watch.PreviewPower(night);
            for(int i=0;i<3;i++){watchView.Draw(watch);yield return null;}
            if(night) watchView.SettlePower();
            for(int i=0;i<3;i++){watchView.Draw(watch);yield return null;}
            yield return Reflect();
            string time=night?"Night":"Day";
            Look("Mill"+time,Mill(13,1.8f,-15),Mill(0,8.5f,0)); yield return null;
            Look("MillEntrance"+time,Mill(-2,1.8f,-11),Mill(0,3.6f,0)); yield return null;
            Look("MillInside"+time,Mill(1.8f,1.7f,-2.6f),Mill(-2.4f,1.3f,1.6f)); yield return null;
            Look("ChurchBack"+time,Church(50,1.8f,7),Church(35,6,0)); yield return null;
            Look("Lounge"+time,new(17.8f,1.7f,-20.6f),new(11.5f,.7f,-25.6f)); yield return null;
            Look("Kitchen"+time,new(25.9f,1.7f,-18.2f),new(21.6f,1.3f,-15)); yield return null;
            Look("Street"+time,new(-1.5f,2,-31),new(1,3.4f,0)); yield return null;
            Look("Watermill"+time,new(19,2.4f,-139),new(33,6,-132.5f)); yield return null;
            Look("FieldsEast"+time,new(24,9,-36),new(150,8,-20)); yield return null;
            Look("Tractor"+time,new(-4.5f,1.8f,-81.5f),new(7.5f,1.3f,-84)); yield return null;
            Look("TractorNear"+time,new(1.7f,1.8f,-85.4f),new(7.3f,1.2f,-82.6f)); yield return null;
            Look("Scarecrow"+time,new(10.6f,1.6f,-84.9f),new(12.6f,1.1f,-83.6f)); yield return null;
            Look("Hall"+time,Hall(.2f,1.7f,-.5f),Hall(-3,1.3f,-5)); yield return null;
            Look("SchoolLamps"+time,On(20,-1,1.8f),On(60,1,3.4f)); yield return null;
        }
        Look("LampJunction",new(5,2,-45),new(-2,3.4f,-33)); yield return null;
        Look("Gallery",Mill(-7.5f,8.2f,-3),Mill(-3.8f,6.2f,.6f)); yield return null;
        SetLight(false);
        watch.PreviewPower(false);
        for(int i=0;i<5;i++){watchView.Draw(watch);yield return null;}
        yield return Reflect();
        Look("HayTrailer",new(13.6f,2.2f,-91.5f),new(9,1.2f,-87)); yield return null;
        Look("KitchenScarecrow",Local(-144.5f,1.7f,-261),Local(-146.5f,1,-271.6f)); yield return null;
        Look("MillBack",Mill(11,2,5),Mill(3,2,0)); yield return null;
        Look("MillWindow",Mill(7,1.7f,-7),Mill(2.9f,1.4f,-2.9f)); yield return null;
        Look("WaterWheel",new(40.5f,2,-123.5f),new(34.8f,2.2f,-131)); yield return null;
        Look("Breach",new(24,1.8f,-31),new(23.2f,1.4f,-22.4f)); yield return null;
        Look("BreachInside",new(23,1.7f,-18.9f),new(23.2f,1.5f,-22.4f)); yield return null;
        Look("Registration",Hall(0,1.7f,-.6f),Hall(-5.2f,.8f,-3.9f)); yield return null;
        Look("HallSign",Hall(5,2,9),Hall(0,3.2f,0)); yield return null;
        Look("PackAPunch",Hall(0,1.7f,-1.6f),Hall(0,1.3f,-4.8f)); yield return null;
        foreach(var (name,site) in new[]{("DrinkA",NightWatch.Site.Shrine),("DrinkB",NightWatch.Site.Oranje),("DrinkC",NightWatch.Site.Mout),
            ("DrinkD",NightWatch.Site.DoubleTap),("DrinkE",NightWatch.Site.Deadshot)})
        {
            var at=Site(site);
            Look(name,at-NightWatch.MachineBack(site)*2+Vector3.up*.5f,at+Vector3.up*.2f); yield return null;
        }
        Look("Graves",Church(41,1.7f,-1),Church(46,.9f,3)); yield return null;
        Look("Seam",new(2.6f,2,-9),new(.6f,0,2)); yield return null;
        Look("Tree",new(-3,2,-20),new(8.5f,4,-17)); yield return null;
        Look("EastRow",new(20,2,-36),new(44,4,-30)); yield return null;
        Look("Chapel",Local(-248,1.9f,-271),Local(-261,1.6f,-271)); yield return null;
        IEnumerator Box(NightWatch.Site site)
        {
            watch.PreviewBox(site);
            for(int i=0;i<3;i++){watchView.Draw(watch);yield return null;}
        }
        yield return Box(NightWatch.Site.SchoolBox);
        Look("SchoolBox",Site(NightWatch.Site.SchoolBox)+new Vector3(2,1,2.6f),Site(NightWatch.Site.SchoolBox)); yield return null;
        yield return Box(NightWatch.Site.GarageBox);
        Look("GarageBox",Site(NightWatch.Site.GarageBox)+Quaternion.Euler(0,143.13f,0)*new Vector3(2.9f,.6f,-2.6f),Site(NightWatch.Site.GarageBox)); yield return null;
        yield return Box(NightWatch.Site.MeadowBox);
        Look("MeadowBox",Site(NightWatch.Site.MeadowBox)+new Vector3(-1.2f,1,-2.8f),Site(NightWatch.Site.MeadowBox)); yield return null;
        Look("MillRoof",Mill(5.5f,5,-7.5f),Mill(1.2f,4.2f,-2));
        Look("KitchenOutside",new(20,1.7f,-25.5f),new(23.2f,1.4f,-22.4f));
        Look("HallCorner",Hall(12,3,9),Hall(7,5,0));
        Look("Logs",new(-33,2,-66),new(-38,.6f,-72.6f)); yield return null;
        Look("MillGreen",new(-20,2,-52),new(-31,1,-60)); yield return null;
        Look("Window",On(36,2,1.8f),On(38,11,2.4f)); yield return null;
        Look("FieldsWest",new(-12,9,-44),new(-150,6,0)); yield return null;
        Look("FieldsNorth",new(4,9,20),new(-60,8,180)); yield return null;
        Look("PondRoad",new(27,2.2f,-100),new(35,0,-108)); yield return null;
        Look("MillWindowEast",Mill(6.4f,1.8f,-6.4f),Mill(2.8f,1.4f,-2.8f)); yield return null;
        Look("MillWindowWest",Mill(-6.4f,1.8f,-6.4f),Mill(-2.8f,1.4f,-2.8f)); yield return null;
        Look("MillWindowInside",Mill(0,1.7f,0),Mill(2.8f,1.4f,-2.8f)); yield return null;
        Look("TowerCorner",Church(-20,2,-15),Church(-3,17,-3)); yield return null;
        Look("TowerRubble",Church(-9.5f,1.8f,-8),Church(-4.8f,.2f,-4.8f)); yield return null;
        Look("ThickRoot",new(-22,2.5f,-88),new(-30,3,-96)); yield return null;
        Look("BrokenArch",new(33,7,14),new(37,2,22)); yield return null;
        Look("BlauwstraatWreck",Local(-250,2,-222),Local(-246.6f,.8f,-232)); yield return null;
        foreach(var (name,from,to) in new[]{
            // The starting house and its garden.
            ("LivingHoles",new Vector3(18.4f,1.7f,-28.05f),new Vector3(12,1.4f,-27.7f)),("LivingInside",new(14.2f,1.7f,-22.2f),new(12.2f,1.3f,-27.4f)),
            ("FrontWindows",new(13.6f,1.7f,-19.4f),new(9.4f,1.7f,-23.2f)),("FrontStreet",new(.5f,1.7f,-25),new(9,1.9f,-22.6f)),
            ("UpperRoom",new(13.4f,4.9f,-18.2f),new(13,4.3f,-25.5f)),("Cot",new(14.4f,4.9f,-24.2f),new(17,3.6f,-25.4f)),
            ("Barricade",new(35.4f,1.8f,-18.4f),new(31.4f,.5f,-22.8f)),("Lawn",new(43,1.7f,-16),new(34,0,-24)),
            // Streets and roads.
            ("FrontPaths",new(59.5f,2.6f,-32.5f),new(59.5f,.4f,-21)),("WestPaths",new(-50,2.6f,-31.5f),new(-54,.3f,-20)),
            ("Scorched",new(18.6f,2.6f,-35.6f),new(14,.2f,-32)),("DikePath",new(15,1.8f,-41),new(10.5f,.4f,-45)),
            ("HallSquare",new(15,2.6f,46),new(7,0,49)),("FenceSheets",new(37,1.8f,-35),new(46,1.2f,-28.4f)),
            // The mill, the pond and the meadow.
            ("MillSouthWest",Mill(-7,1.7f,-7),Mill(-2.9f,1.4f,-2.9f)),("Tally",Mill(-5.1f,7.4f,.5f),Mill(-3,7,0)),
            ("PondCar",new(37.5f,2.2f,-105.2f),new(31,0,-110.6f)),("MillRoot",new(46,2.4f,-118),new(35,2.6f,-130)),
            // The church.
            ("ChurchRoofs",Church(27,9,26),Church(20,10,0)),("ChurchSouth",Church(22,1.8f,-21),Church(18,7,0)),("ChurchGlass",Church(9,1.7f,0),Church(33,4.5f,0)),
            ("Loft",Church(7.5f,1.7f,.6f),Church(-.6f,6.4f,0)),("LoftEdge",Church(-2,7.2f,-1.6f),Church(2,5.6f,1.2f)),("TowerCrack",Church(-19,2,-9),Church(0,14,0)),
            // Vloetweg and the school end.
            ("Monument",On(31,2.4f,1.8f),On(31,-7.8f,2.2f)),("BrokenRoot",On(104,-1.5f,1.8f),On(115,9,6.5f)),
            ("Triage",On(133.5f,2.5f,1.8f),On(133,12.5f,.5f)),("RoofHoles",On(70,-3,22),On(92,10,5))})
        {
            Look(name,from,to); yield return null;
        }
        Switch(Mode.Walk);
        SetLight(false);
        for(int i=0;i<5;i++) yield return null;
        Look("ExploreWest",new(-30,3,40),new(-150,8,60)); yield return null;
        Look("ExploreStreet",new(1.6f,2,18),new(4,6,42)); yield return null;
        Look("ExploreAbove",new(15,70,-30),new(-120,0,120)); yield return null;
        Look("ExplorePond",new(27,2,-95),new(37,0,-108)); yield return null;
        Debug.Log($"Map pictures passed={ok}");
        Application.Quit(ok?0:1);
    }
}

public sealed partial class NightWatch
{
    internal void PreviewPower(bool on)=>Powered=on;
    internal void PreviewBox(Site site)=>ActiveBox=site;
}
