using System.Collections;
using UnityEngine;

// Pictures of every part of the village that the review of the map changed. Start with -oplooMap.
public partial class VillageWalk
{
    // What stands in the line of sight, to find out where an odd piece comes from.
    void Seen(string label,Vector3 from,Vector3 to)
    {
        var ray=new Ray(from,to-from);
        foreach(var r in FindObjectsByType<MeshRenderer>())
            if(r.enabled && r.bounds.size.magnitude<14 && !r.transform.IsChildOf(view.transform) && r.bounds.IntersectRay(ray,out float d) && d<20)
                Debug.Log($"Seen {label} {d:0.0} {r.transform.parent?.parent?.name}/{r.transform.parent?.name}/{r.name} {r.bounds.center} {r.bounds.size}");
    }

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
            Look("Hall"+time,Hall(.2f,1.7f,-.5f),Hall(-3,1.3f,-5)); yield return null;
            Look("SchoolLamps"+time,On(20,-1,1.8f),On(60,1,3.4f)); yield return null;
        }
        Look("LampJunction",new(5,2,-45),new(-2,3.4f,-33)); yield return null;
        Look("Gallery",Mill(-7.5f,8.2f,-3),Mill(-3.8f,6.2f,.6f)); yield return null;
        SetLight(false);
        watch.PreviewPower(false);
        for(int i=0;i<5;i++){watchView.Draw(watch);yield return null;}
        yield return Reflect();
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
        Look("SchoolBox",Site(NightWatch.Site.SchoolBox)+new Vector3(1.6f,1,-2.8f),Site(NightWatch.Site.SchoolBox)); yield return null;
        yield return Box(NightWatch.Site.MeadowBox);
        Look("MeadowBox",Site(NightWatch.Site.MeadowBox)+new Vector3(-1.2f,1,-2.8f),Site(NightWatch.Site.MeadowBox)); yield return null;
        Look("MillRoof",Mill(5.5f,5,-7.5f),Mill(1.2f,4.2f,-2));
        Seen("mill roof",Mill(7,1.7f,-7),Mill(1.1f,4.6f,-1.9f));
        Look("WeirSigns",new(21.5f,2,-134.5f),new(23.5f,3.6f,-139.3f));
        Seen("weir signs",new(19,2.4f,-139),new(23,3.9f,-139.3f));
        Look("WeirSignsBack",new(26,2,-142.5f),new(23.5f,3.6f,-139.3f));
        Look("KitchenOutside",new(20,1.7f,-25.5f),new(23.2f,1.4f,-22.4f));
        Look("HallCorner",Hall(12,3,9),Hall(7,5,0));
        Look("Logs",new(-33,2,-66),new(-38,.6f,-72.6f)); yield return null;
        Look("MillGreen",new(-20,2,-52),new(-31,1,-60)); yield return null;
        Look("Window",On(36,2,1.8f),On(38,11,2.4f)); yield return null;
        Look("FieldsWest",new(-12,9,-44),new(-150,6,0)); yield return null;
        Look("FieldsNorth",new(4,9,20),new(-60,8,180)); yield return null;
        Switch(Mode.Walk);
        SetLight(false);
        for(int i=0;i<5;i++) yield return null;
        Look("ExploreWest",new(-30,3,40),new(-150,8,60)); yield return null;
        Look("ExploreStreet",new(1.6f,2,18),new(4,6,42)); yield return null;
        Look("ExploreAbove",new(15,70,-30),new(-120,0,120)); yield return null;
        Debug.Log($"Map pictures passed={ok}");
        Application.Quit(ok?0:1);
    }
}

public sealed partial class NightWatch
{
    internal void PreviewPower(bool on)=>Powered=on;
    internal void PreviewBox(Site site)=>ActiveBox=site;
}
