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
            Look("Mill"+time,Mill(13,1.8f,-15),Mill(0,8.5f,0));
            Look("MillEntrance"+time,Mill(-2,1.8f,-11),Mill(0,3.6f,0));
            Look("MillInside"+time,Mill(1.8f,1.7f,-2.6f),Mill(-2.4f,1.3f,1.6f));
            Look("ChurchBack"+time,Church(50,1.8f,7),Church(35,6,0));
            Look("Lounge"+time,new(17.8f,1.7f,-20.6f),new(11.5f,.7f,-25.6f));
            Look("Kitchen"+time,new(25.9f,1.7f,-18.2f),new(21.6f,1.3f,-15));
            Look("Street"+time,new(-1.5f,2,-31),new(1,3.4f,0));
            Look("Watermill"+time,new(19,2.4f,-139),new(33,6,-132.5f));
            Look("FieldsEast"+time,new(24,9,-36),new(150,8,-20));
            Look("Hall"+time,Hall(3,1.7f,1.2f),Hall(-1,1.5f,-4.8f));
            Look("SchoolLamps"+time,On(20,-1,1.8f),On(60,1,3.4f));
        }
        Look("LampJunction",new(5,2,-45),new(-2,3.4f,-33));
        Look("Gallery",Mill(-7.5f,8.2f,-3),Mill(-3.8f,6.2f,.6f));
        SetLight(false);
        watch.PreviewPower(false);
        for(int i=0;i<5;i++){watchView.Draw(watch);yield return null;}
        yield return Reflect();
        Look("MillBack",Mill(11,2,5),Mill(3,2,0));
        Look("MillWindow",Mill(7,1.7f,-7),Mill(2.9f,1.4f,-2.9f));
        Look("WaterWheel",new(40.5f,2,-123.5f),new(34.8f,2.2f,-131));
        Look("Breach",new(24,1.8f,-31),new(23.2f,1.4f,-22.4f));
        Look("BreachInside",new(23,1.7f,-18.9f),new(23.2f,1.5f,-22.4f));
        Look("Registration",Hall(0,1.7f,-.6f),Hall(-5.2f,.8f,-3.9f));
        Look("HallSign",Hall(5,2,9),Hall(0,3.2f,0));
        Look("PackAPunch",Hall(0,1.7f,-1.6f),Hall(0,1.3f,-4.8f));
        foreach(var (name,site) in new[]{("DrinkA",NightWatch.Site.Shrine),("DrinkB",NightWatch.Site.Oranje),("DrinkC",NightWatch.Site.Mout),
            ("DrinkD",NightWatch.Site.DoubleTap),("DrinkE",NightWatch.Site.Deadshot)})
        {
            // From whichever side of the machine has room for the camera.
            var at=Site(site);
            float most=0;
            var away=Vector3.forward;
            for(int k=0;k<16;k++)
            {
                var way=Quaternion.Euler(0,k*22.5f,0)*Vector3.forward;
                float free=Physics.Raycast(at+Vector3.up*.5f+way*.9f,way,out var hit,4,1)?hit.distance:4;
                if(free>most){most=free;away=way;}
            }
            Look(name,at+away*Mathf.Min(3,most+.6f)+Vector3.up*.5f,at+Vector3.up*.15f);
        }
        Look("Graves",Church(41,1.7f,-1),Church(46,.9f,3));
        Look("Seam",new(2.6f,2,-9),new(.6f,0,2));
        Look("Tree",new(-3,2,-20),new(8.5f,4,-17));
        Look("EastRow",new(20,2,-36),new(44,4,-30));
        Look("Chapel",Local(-248,1.9f,-271),Local(-261,1.6f,-271));
        Look("SchoolBox",Site(NightWatch.Site.SchoolBox)+new Vector3(2.5f,1.4f,2.5f),Site(NightWatch.Site.SchoolBox));
        Look("MeadowBox",Site(NightWatch.Site.MeadowBox)+new Vector3(-3,1.2f,3),Site(NightWatch.Site.MeadowBox));
        Look("Logs",new(-33,2,-66),new(-38,.6f,-72.6f));
        Look("MillGreen",new(-20,2,-52),new(-31,1,-60));
        Look("Window",On(36,2,1.8f),On(38,11,2.4f));
        Look("FieldsWest",new(-12,9,-44),new(-150,6,0));
        Look("FieldsNorth",new(4,9,20),new(-60,8,180));
        Switch(Mode.Walk);
        SetLight(false);
        for(int i=0;i<5;i++) yield return null;
        Look("ExploreWest",new(-30,3,40),new(-150,8,60));
        Look("ExploreStreet",new(1.6f,2,18),new(4,6,42));
        Look("ExploreAbove",new(15,70,-30),new(-120,0,120));
        Debug.Log($"Map pictures passed={ok}");
        Application.Quit(ok?0:1);
    }
}

public sealed partial class NightWatch
{
    internal void PreviewPower(bool on)=>Powered=on;
}
