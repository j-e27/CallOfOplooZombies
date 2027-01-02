using UnityEngine;
using System.Collections.Generic;
using Hue=FairKit.Hue;
using Coat=FairKit.Coat;

// The kermis around De Korenbloem, after photos of the real one: bumper cars, a Cycloon, claw
// machines and a shooting gallery. The front of every attraction looks along its own -z.
public sealed partial class WatchView
{
    Transform carousel,whirl,graveMarker;
    readonly Material[] fairCoats=new Material[6];
    // One lamp under the roof of each attraction, with its strength when the power is on.
    readonly List<(Light light,float power,Color colour)> fairLamps=new();
    FairKit fair;

    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    // Starts an attraction. What follows is placed in its own space.
    Transform Attraction(string name,float x,float z,float yaw)
    {
        fair.Root=Group(district,name,V(x,0,z));
        fair.Root.localRotation=Quaternion.Euler(0,yaw,0);
        fair.Place();
        return fair.Root;
    }
    void FairBlock(float x,float y,float z,float w,float h,float d)
    {
        var c=fair.Root.gameObject.AddComponent<BoxCollider>();
        c.center=new(x,y,z);c.size=new(w,h,d);
    }
    // Roofs and tops within a jump from the mill stairs, where no walker can follow.
    void KeepOff(float x,float y,float z,float w,float d,float top=PlayerCeiling)
        =>PlayerBlock(fair.Root,new(x,(y+top)*.5f,z),new(w,top-y,d));
    void FairLamp(string name,Vector3 at,Color color,float range,float power)
    {
        var lamp=Group(fair.Root,name,at).gameObject.AddComponent<Light>();
        lamp.type=LightType.Point;
        lamp.range=range;
        lamp.color=color;
        lamp.intensity=0;
        fairLamps.Add((lamp,power,color));
        if(fair.Root.name=="TOUWTREKKEN") flickering=lamp;
    }

    void BuildFair(Material wood,Material rail)
    {
        var sheet=Resources.Load<Texture2D>("Atlases/Kermis");
        var worn=Resources.Load<Texture2D>("Atlases/KermisWorn");
        for(int i=0;i<fairCoats.Length;i++)
        {
            fairCoats[i]=Finish(Color.white,"Graphite");
            fairCoats[i].SetTexture("_Print",i==(int)Coat.Worn?worn:sheet);
            // The worn sheet has its dirt painted on. The others get it from the shader.
            fairCoats[i].SetFloat("_Printed",i==(int)Coat.Worn?1:2);
        }
        fair=new FairKit(fairCoats);
        BuildTombstone();
        BuildTent(wood,rail);
        BuildBumperCars();
        BuildStalls();
        BuildCarousel();
        BuildCycloon();
        BuildTrampoline();
        BuildGenerator();
        fair.Attach();
        Debug.Log($"Kermis triangles={fair.Triangles}");
        fair=null;
    }

    void BuildTombstone()
    {
        var root=fair.Root=Group(district,"Tombstone Soda",NightWatch.TombMachine-Vector3.up);
        root.localRotation=Quaternion.Euler(0,65,0);
        fair.Place();
        FairBlock(0,1,0,1.1f,2,.8f);
        fair.Box(Hue.Dark,V(0,1,0),V(1.1f,2,.8f));
        fair.Box(Hue.Maroon,V(0,1,-.401f),V(.98f,1.85f,.04f));
        fair.Box(Hue.Dark,V(0,1.86f,0),V(.84f,.84f,.79f),Quaternion.Euler(0,0,45));
        fair.Box(Hue.Navy,V(0,1.02f,-.43f),V(.84f,1.68f,.04f));
        fair.Box(Hue.Steel,V(0,.56f,-.48f),V(.64f,.35f,.12f));
        fair.Box(Hue.Dark,V(0,.58f,-.55f),V(.5f,.22f,.04f));
        fair.Box(Hue.Amber,V(0,1.91f,-.46f),V(.07f,.47f,.04f),Coat.LampsA);
        fair.Box(Hue.Amber,V(0,2,-.46f),V(.32f,.07f,.04f),Coat.LampsA);
        Sign(root,V(0,1.43f,-.48f),"TOMBSTONE\nS O D A",.022f,Color.white);
        Sign(root,V(0,.95f,-.48f),"2000",.026f,Color.white);

        root=graveMarker=fair.Root=Group(district,"Dropped gear",Vector3.zero);
        fair.Box(Hue.Navy,V(0,.52f,0),V(.64f,1,.22f));
        fair.Box(Hue.Teal,V(0,1.23f,0),V(.115f,.78f,.11f));
        fair.Box(Hue.Teal,V(0,1.35f,0),V(.55f,.105f,.11f));
        Sign(root,V(0,.64f,-.13f),"R.I.P.",.031f,Color.white);
        root.gameObject.SetActive(false);
    }

    // Highest point a jump from the mill gallery can reach, with room to spare.
    const float PlayerCeiling=10;
    // Layer 4 (Water) is in none of the shot, grenade, sight or path masks, so these boxes
    // stop the player and nothing else.
    const int PlayerOnly=4;
    static void PlayerBlock(Transform parent,Vector3 centre,Vector3 size)
    {
        var g=new GameObject("Player block");
        g.layer=PlayerOnly;
        g.transform.SetParent(parent,false);
        g.transform.localPosition=centre;
        g.AddComponent<BoxCollider>().size=size;
    }
    // Other places a player could climb to and walkers could not reach.
    void KeepPlayersDown()
    {
        void Above(float x,float y,float z,float w,float d,float top=5)
            =>PlayerBlock(district,new(x,(y+top)*.5f,z),new(w,top-y,d));
        SealFoodTruck();
        Above(36.4f,1.9f,-13.25f,18,.44f);          // garden hedge
        Above(75,1.4f,45,.16f,28.4f);               // graveyard fence, with a dead strip behind it
        var chapel=new GameObject("Chapel ledge").transform;
        chapel.SetParent(district,false);
        chapel.SetPositionAndRotation(NightWatch.ChurchPoint(4.4f,0,3.7f),Quaternion.LookRotation(NightWatch.Aisle));
        PlayerBlock(chapel,new(0,8.3f,0),new(2.4f,3.2f,3));
    }
    // Without any power the children's carousel starts by itself now and then, with its organ.
    AudioSource organ;
    static readonly Color Ember=new(1,.42f,.14f);
    Light carouselLamp,flickering;
    void HauntCarousel(bool dead,double time)
    {
        const float Pause=95,Ride=18;
        float t=Mathf.Repeat((float)time-60,Pause);
        float turn=dead && t<Ride?Mathf.SmoothStep(0,1,t/4)*Mathf.SmoothStep(0,1,(Ride-t)/6):0;
        if(turn>0)
        {
            carousel.Rotate(0,-Time.deltaTime*15*turn,0);
            if(!carouselLamp) carouselLamp=fairLamps.Find(l=>l.light.name=="Carousel lamp").light;
            carouselLamp.intensity=.9f*turn*(Mathf.PerlinNoise(Time.time*9,3)<.38f?.15f:1);
        }
        if(bank==null) return;
        if(!organ && turn>0)
        {
            organ=Loop(carousel.parent,"fair_organ",34);
            organ.transform.localPosition=V(0,1.6f,0);
        }
        if(!organ) return;
        // It runs on the same belt, so the tune sags with the speed.
        organ.pitch=Mathf.Lerp(.42f,.83f,turn);
        Run(organ,turn*.5f*effectsGain);
    }
    void DrawFair(NightWatch state)
    {
        if(resetTargets>0 && Time.time>=resetTargets)
        {
            foreach(var target in targets) target.localRotation=Quaternion.identity;
            resetTargets=0;
        }
        bool on=state.Powered && !Blackout;
        // The two groups of bulbs take turns, without ever going fully dark.
        float beat=.4f*Mathf.Sin(Time.time*4.5f);
        fairCoats[(int)Coat.LampsA].SetFloat("_Glow",on?2+beat:0);
        fairCoats[(int)Coat.LampsB].SetFloat("_Glow",on?2-beat:0);
        fairCoats[(int)Coat.Backlit].SetFloat("_Glow",on?.42f:.10f);
        fairCoats[(int)Coat.Cloth].SetFloat("_Glow",on?.1f:.05f);
        // Only enough light to find the seats at night. More would wash out the dirt.
        fairCoats[(int)Coat.Worn].SetFloat("_Glow",on?.1f:.05f);
        // Without power a few emergency lamps still smoulder, too weak to cast shadows.
        foreach(var (light,power,colour) in fairLamps)
        {
            light.intensity=on?power:Blackout?0:Mathf.Min(.14f,power*.08f);
            light.color=on?colour:Ember;
        }
        // The string game has a bad contact.
        if(on && flickering) flickering.intensity*=Mathf.PerlinNoise(Time.time*7.3f,.4f)<.34f?.18f:1;
        if(on){
            whirl.Rotate(0,Time.deltaTime*55,0);
            carousel.Rotate(0,-Time.deltaTime*22,0);
        }
        HauntCarousel(!state.Powered && !Contest,state.MatchTime);
        graveMarker.gameObject.SetActive(state.RecoveryTime>0);
        if(state.RecoveryTime>0)
        {
            graveMarker.position=state.Grave;
            graveMarker.rotation=Quaternion.Euler(0,actor.eulerAngles.y,0);
        }
    }
}
