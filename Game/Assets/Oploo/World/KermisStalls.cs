using UnityEngine;
using System;
using Hue=FairKit.Hue;
using Coat=FairKit.Coat;
using Toy=FairKit.Toy;

// The stalls of the kermis. The west ones follow the curve around the mill.
public sealed partial class WatchView
{
    static readonly (Toy toy,Hue fur)[] Prizes={
        (Toy.Bear,Hue.Brown),(Toy.Bunny,Hue.Rose),(Toy.Duck,Hue.Yellow),(Toy.Penguin,Hue.Black),(Toy.Frog,Hue.Green),
        (Toy.Elephant,Hue.Sky),(Toy.Octopus,Hue.Purple),(Toy.Bear,Hue.Toffee),(Toy.Bunny,Hue.White),(Toy.Octopus,Hue.Red),(Toy.Elephant,Hue.Pink)};
    void Prize(int i,float x,float y,float z,float height,float yaw=0)
    {
        var p=Prizes[(i%Prizes.Length+Prizes.Length)%Prizes.Length];
        fair.Plush(p.toy,p.fur,V(x,y,z),height,yaw);
    }

    void BuildStalls()
    {
        // Leave the stair foot between the autoscooter and the claw machines clear for both routes.
        Attraction("TOUWTREKKEN",-45.6f,-49.9f,-20);
        Stall(Hue.Navy,Hue.Blue,FairKit.Touw,FairKit.Counter);
        StringGame();
        Attraction("OLIEBOLLEN",-51.1f,-54.1f,-64);
        Stall(Hue.Maroon,Hue.Gold,FairKit.Oliebollen,FairKit.Counter);
        Bakery();
        Attraction("SCHIETTENT",-52.2f,-58.1f,-80);
        ShootingGallery();
        Attraction("GRIJPKRANEN",-42.35f,-66.8f,210);
        ClawMachines();
        Attraction("SNOEP",-48.8f,-51.15f,-42);
        Stall(Hue.Pink,Hue.Rose,FairKit.Snoep,FairKit.Counter,true);
        SweetStall();
        // The flood lifted this one over the dike, which explains why it stands outside. It is dark and empty.
        var drowned=Attraction("VISKRAAM",-14.8f,-43.6f,-95);
        drowned.localPosition+=V(0,-.16f,0);
        drowned.localRotation*=Quaternion.Euler(5,0,-7);
        fair.Dead=true;
        Stall(Hue.Sky,Hue.White,FairKit.Vis,FairKit.FishMenu);
        fairLamps.RemoveAt(fairLamps.Count-1);
        UnityEngine.Object.Destroy(drowned.GetComponentInChildren<Light>().gameObject);
        FishStall();
        fair.Dead=false;
    }

    // A trailer with a painted front: counter, posts, lit soffit and a tilted name board.
    void Stall(Hue body,Hue stripe,Rect name,Rect counter,bool fallen=false)
    {
        FairBlock(0,1.25f,0,3,2.5f,1.6f);
        KeepOff(0,2.5f,0,3.2f,1.9f);
        StallBase(body,counter);
        // Closed ends and back, boarded in two colours on the inside.
        fair.Box(body,V(0,1.62f,.77f),V(3,1.4f,.06f));
        for(int j=0;j<12;j++) fair.Box(j%2==0?Hue.Cream:stripe,V(-1.375f+j*.25f,1.62f,.72f),V(.24f,1.38f,.05f),Coat.Backlit);
        foreach(int s in new[]{-1,1})
        {
            fair.Box(body,V(s*1.48f,1.62f,.3f),V(.05f,1.4f,1));
            fair.Box(Hue.Cream,V(s*1.45f,1.62f,.3f),V(.02f,1.38f,.98f),Coat.Backlit);
            if(!fallen) fair.Box(Hue.Gold,V(s*1.43f,1.62f,-.7f),V(.075f,1.32f,.075f));
            else
            {
                // The front posts snapped. What is left of them leans outwards.
                fair.Box(Hue.Gold,V(s*1.45f,1.16f,-.72f),V(.075f,.42f,.075f),Quaternion.Euler(-9,0,-s*8));
                fair.Box(Hue.Gold,V(s*.72f,.075f,-1.62f-s*.17f),V(.88f,.07f,.07f),Quaternion.Euler(0,s*34,0));
            }
            fair.Box(Hue.Gold,V(s*1.51f,2.24f,0),V(.02f,.04f,1.6f));
            // A row of planks on the outside keeps the ends from looking like a crate.
            for(int j=0;j<5;j++) fair.Box(j%2==0?stripe:body,V(s*1.51f,.3f+j*.15f,0),V(.015f,.13f,1.5f));
        }
        if(fallen) Tip();
        StallRoof(body,2.26f,.6f,name,Hue.Amber,Hue.WhiteLamp);
        fair.Place();
    }
    // The roof of a stall that gave way. It still hangs on its back wall.
    void Tip()
    {
        var turn=Quaternion.Euler(-16,2,6);
        var hinge=V(0,2.3f,.8f);
        fair.Place(hinge-turn*hinge,turn);
    }
    void StallBase(Hue body,Rect counter)
    {
        // The back is a plain trailer: ribs, a service door, a vent and rear lamps.
        for(int j=0;j<7;j++) fair.Box(Hue.Cream,V(0,1.02f+j*.19f,.803f),V(2.98f,.018f,.012f));
        fair.Box(Hue.Silver,V(-.75f,1.2f,.808f),V(.78f,1.92f,.03f));
        fair.Box(body,V(-.75f,1.2f,.818f),V(.7f,1.84f,.03f));
        fair.Box(Hue.Steel,V(-.47f,1.2f,.845f),V(.05f,.16f,.03f));
        fair.Box(Hue.Silver,V(.75f,1.85f,.808f),V(.6f,.32f,.03f));
        for(int j=0;j<4;j++) fair.Box(Hue.Dark,V(.75f,1.75f+j*.065f,.826f),V(.52f,.035f,.02f));
        foreach(int s in new[]{-1,1}) fair.Box(Hue.Red,V(s*1.38f,.3f,.8f),V(.16f,.09f,.03f));
        fair.Box(Hue.Dark,V(0,.09f,0),V(2.94f,.18f,1.5f));
        fair.Box(body,V(0,.55f,0),V(3,.82f,1.58f));
        if(counter==FairKit.FishMenu)
        {
            fair.Print(counter,0,.8f,-.8f,2.94f,.25f);
            for(int j=0;j<12;j++) fair.Box(j%2==0?Hue.Blue:Hue.White,V(-1.36f+j*.2475f,.4f,-.795f),V(.24f,.5f,.02f),Coat.Backlit);
        }
        else fair.Print(counter,0,.55f,-.8f,2.94f,.76f);
        fair.Box(Hue.Gold,V(0,.15f,-.805f),V(3.02f,.04f,.05f));
        fair.Box(Hue.Silver,V(0,1,-.53f),V(3.12f,.08f,.7f));
        fair.Box(Hue.Gold,V(0,.93f,-.85f),V(3.09f,.05f,.06f));
        // Tread plate step for the customers.
        fair.Tiles(FairKit.Tread,V(-1.5f,.045f,-1.28f),V(3,0,0),V(0,0,.46f),.23f);
        fair.Box(Hue.Dark,V(0,.02f,-1.28f),V(3,.045f,.02f));
    }
    // From its lower edge up: soffit, tilted board with the name and side boards.
    void StallRoof(Hue body,float y,float height,Rect name,Hue first,Hue second,Func<float,float> skyline=null)
    {
        const float half=1.62f,front=-.98f;
        fair.Box(body,V(0,y+.23f,.02f),V(3.15f,.42f,1.86f));
        // A tarpaulin under battens, with its folds over the edge at the back.
        for(int j=0;j<8;j++)
        {
            float x=-1.56f+j*.39f,sink=.012f*(j%3);
            fair.Cloth(Hue.Grey,V(x,y+.447f,-.9f),V(x+.39f,y+.447f,-.9f),V(x+.39f,y+.452f,.97f),V(x,y+.452f,.97f),Coat.Painted);
            fair.Cloth(Hue.Grey,V(x,y+.452f,.97f),V(x+.39f,y+.452f,.97f),V(x+.38f,y+.16f-sink,1.0f),V(x+.01f,y+.13f+sink,1.02f),Coat.Painted);
        }
        for(int j=0;j<3;j++) fair.Box(Hue.Wood,V(0,y+.47f,-.68f+j*.7f),V(3.2f,.04f,.07f),Quaternion.Euler(0,j==1?3:0,0));
        fair.Box(Hue.Cream,V(0,y,-.2f),V(3.12f,.03f,1.46f),Coat.Backlit);
        Vector3 On(float u,float v)=>V(-half+2*half*u,y-.02f+height*v,front-.14f*v);
        fair.Board(name,skyline==null?1:64,skyline,On,Coat.Backlit,Hue.Dark);
        foreach(int s in new[]{-1,1})
        {
            // Left to right as seen from that end.
            Vector3 a=V(s*1.585f,y+.02f,-s*.95f),b=V(s*1.585f,y+.02f,s*.95f),up=V(0,.42f,0);
            fair.Print(FairKit.Diamonds,a,b,b+up,a+up);
        }
        fair.Bulbs(first,V(-half,y-.03f,front-.02f),V(half,y-.03f,front-.02f),.115f,.07f,second);
        fair.Bulbs(first,V(-1.45f,y-.04f,-.72f),V(1.45f,y-.04f,-.72f),.2f,.07f,second);
        if(skyline==null) fair.Bulbs(first,V(-half,y+height,front-.14f),V(half,y+height,front-.14f),.145f,.06f);
        else fair.Outline(second,u=>On(u,skyline(u))+V(0,.025f,0),.12f,.055f);
        // In front of the counter, so that it also lights the ground where the public stood.
        FairLamp("Stall lamp",V(0,2.15f,-1.5f),new Color(1,.78f,.5f),6.5f,3);
    }

    // The Wild West gallery. The lane between the counter and the targets stays open for shots.
    void ShootingGallery()
    {
        FairBlock(0,.52f,0,3,1.04f,1.6f);
        FairBlock(0,1.62f,.74f,3,1.4f,.12f);
        FairBlock(0,2.47f,0,3.15f,.46f,1.88f);
        KeepOff(0,1.04f,0,3,1.6f,2.5f);
        KeepOff(0,2.5f,0,3.2f,1.9f);
        StallBase(Hue.Maroon,FairKit.WestCounter);
        // Rocks along the top edge, as on a painted canyon, highest behind the name.
        float Rocks(float u)
        {
            float middle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.38f,u))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.8f,.7f,u));
            return Mathf.Lerp(.76f+.07f*Mathf.Sin(u*21)+.03f*Mathf.Sin(u*47),.975f+.02f*Mathf.Sin(u*60),middle);
        }
        StallRoof(Hue.Maroon,2.26f,.98f,FairKit.West,Hue.WhiteLamp,Hue.Amber,Rocks);
        fair.Box(Hue.Maroon,V(0,1.62f,.77f),V(3,1.4f,.06f));
        fair.Box(Hue.Sky,V(0,1.62f,.72f),V(2.96f,1.38f,.04f),Coat.Backlit);
        foreach(int s in new[]{-1,1})
        {
            fair.Box(Hue.Maroon,V(s*1.48f,1.62f,.3f),V(.04f,1.4f,1));
            fair.Box(Hue.Sky,V(s*1.455f,1.62f,.3f),V(.015f,1.38f,.98f),Coat.Backlit);
            fair.Box(Hue.Yellow,V(s*1.44f,1.62f,-.74f),V(.08f,1.3f,.08f));
            for(int j=0;j<5;j++) fair.Box(j%2==0?Hue.Orange:Hue.Maroon,V(s*1.51f,.3f+j*.15f,0),V(.015f,.13f,1.5f));
        }
        // On the wall: cards, the wheel, coloured caps and shelves with glasses.
        fair.Print(FairKit.Cards,-1.1f,1.53f,.695f,.66f,1.05f);
        fair.Print(FairKit.Wheel,-.42f,1.55f,.69f,.62f,.62f);
        fair.Print(FairKit.Caps,.32f,1.53f,.695f,.8f,1.05f);
        for(int row=0;row<3;row++)
        {
            fair.Box(Hue.Yellow,V(1.09f,1.1f+row*.32f,.6f),V(.68f,.03f,.18f));
            for(int j=0;j<6;j++)
            {
                float x=.81f+j*.11f,y=1.115f+row*.32f;
                if(row==1) Prize(j*3+1,x,y,.58f,.2f);
                else fair.Rod(row==0?Hue.WhiteLamp:Prizes[j].fur,V(x,y,.6f),V(x,y+.13f,.6f),.026f,.035f,8,Coat.Backlit);
            }
        }
        // Prizes hang in two thick rows under the roof, with word plates in front.
        for(int j=0;j<14;j++) Prize(j*4+j/3,-1.36f+j*.209f,1.9f+.03f*(j%3),-.62f+.05f*(j%2),.33f,(j%5-2)*9);
        for(int j=0;j<13;j++) Prize(j*3+5,-1.26f+j*.21f,1.96f,-.4f,.28f,(j%4-1.5f)*12);
        for(int i=0;i<4;i++)
        {
            float x=-1.08f+i*.72f;
            fair.Box(Hue.Dark,V(x,2.12f,-.83f),V(.47f,.17f,.02f));
            fair.Print(FairKit.Plate(i),x,2.12f,-.845f,.45f,.15f);
        }
        // Five targets on stands. They fall back when hit.
        var home=fair.Root;
        for(int j=-2;j<=2;j++)
        {
            var target=fair.Root=Fragile(home,"Knockdown",new(j*.52f,1.47f,.29f),new(.38f,.43f,.16f));
            target.GetComponent<BoxCollider>().center=Vector3.up*.22f;
            targets.Add(target);
            fair.Rod(Hue.Dark,V(0,-.44f,.03f),V(0,.1f,.03f),.014f,-1,6);
            var rings=new[]{Hue.White,Hue.Red,Hue.White,Hue.Yellow};
            for(int k=0;k<4;k++)
                fair.Rod(rings[k],V(0,.22f,.01f-.012f*k),V(0,.22f,-.006f-.012f*k),.19f-k*.048f,-1,24,k==3?Coat.LampsA:Coat.Backlit);
        }
        fair.Root=home;
        fair.Box(Hue.Dark,V(0,1.045f,.3f),V(2.5f,.03f,.12f));
        // Air rifles on the counter, chained to it, and cups with pellets.
        for(int i=-1;i<=1;i++)
        {
            fair.Place(V(i*.95f,1.075f,-.55f),i*9+86);
            fair.Rod(Hue.Black,V(0,.012f,-.5f),V(0,.012f,.05f),.013f,-1,7);
            fair.Rod(Hue.Dark,V(0,-.012f,-.3f),V(0,-.012f,.02f),.011f,-1,6);
            fair.Box(Hue.Wood,V(0,-.004f,.02f),V(.04f,.045f,.3f));
            fair.Box(Hue.Wood,V(0,-.012f,.3f),V(.038f,.07f,.34f),Quaternion.Euler(6,0,0));
            fair.Place(V(i*.95f+.33f,1.04f,-.4f));
            fair.Rod(Hue.Red,Vector3.zero,V(0,.09f,0),.034f,.042f,10);
        }
        fair.Place();
    }

    // Glass cases on both long sides, roller shutters at the ends and boards tilted like wings.
    void ClawMachines()
    {
        FairBlock(0,1.25f,0,3,2.5f,1.6f);
        KeepOff(0,2.5f,0,3.2f,1.9f);
        fair.Box(Hue.Dark,V(0,.09f,0),V(2.9f,.18f,1.5f));
        fair.Box(Hue.Maroon,V(0,1.25f,0),V(2.9f,2.2f,.7f));
        fair.Box(Hue.Maroon,V(0,2.4f,0),V(3.08f,.24f,1.7f));
        foreach(int s in new[]{-1,1})
        {
            // Shutter between two maroon posts.
            float yaw=s==1?-90:90;
            fair.Place(V(s*1.45f,0,0),yaw);
            fair.Box(Hue.Silver,V(0,1.24f,.01f),V(1.4f,2.1f,.06f));
            fair.Tiles(FairKit.Shutter,V(-.62f,.34f,-.028f),V(1.24f,0,0),V(0,1.72f,0),.43f);
            fair.Box(Hue.Silver,V(0,2.14f,-.05f),V(1.3f,.17f,.1f));
            fair.Tiles(FairKit.Tread,V(-.62f,.18f,-.04f),V(1.24f,0,0),V(0,.16f,0),.16f);
            foreach(int k in new[]{-1,1}) fair.Box(Hue.Maroon,V(k*.7f,1.25f,-.02f),V(.13f,2.5f,.13f));
        }
        foreach(int s in new[]{-1,1})
        {
            // Both sides are the same: turn the whole side around.
            fair.Place(Vector3.zero,s==-1?0:180);
            for(int i=-1;i<=1;i++) ClawCase(i*.94f,i+(s==1?3:0));
            // Soffit full of red bulbs under the raised boards.
            fair.Print(FairKit.Diamonds,V(-1.6f,2.21f,-.78f),V(1.6f,2.21f,-.78f),V(1.6f,2.34f,-1.2f),V(-1.6f,2.34f,-1.2f));
            for(int row=0;row<3;row++)
                fair.Bulbs(Hue.RedLamp,V(-1.55f,2.2f+row*.043f,-.82f-row*.14f),V(1.55f,2.2f+row*.043f,-.82f-row*.14f),.15f,.075f,row==1?Hue.Amber:Hue.RedLamp);
            foreach(int k in new[]{-1,1})
            {
                // Two boards that rise towards the outside, with a gap in the middle.
                Vector3 On(float u,float v)
                {
                    float x=k==-1?-1.7f+1.67f*u:.03f+1.67f*u;
                    return V(x,2.3f+.045f*Mathf.Abs(x)+(.66f+.05f*Mathf.Abs(x))*v,-1.2f-.05f*v);
                }
                fair.Board(k==-1?FairKit.ClawLeft:FairKit.ClawRight,6,null,On,Coat.Backlit,Hue.Dark);
                fair.Outline(Hue.RedLamp,u=>On(u,1)+V(0,.025f,0),.13f,.055f);
                fair.Rod(Hue.Steel,V(k*1.5f,2.5f,-.8f),V(k*1.5f,2.7f,-1.18f),.022f,-1,6);
            }
        }
        fair.Place();
        fair.Box(Hue.Grey,V(0,2.54f,0),V(3.05f,.05f,2.2f));
        fair.Tiles(FairKit.Shutter,V(-1.5f,2.567f,-1.08f),V(3,0,0),V(0,0,2.16f),.6f);
        FairLamp("Stall lamp",V(0,2.1f,-1.75f),new Color(1,.48f,.36f),6,2.6f);
    }
    void ClawCase(float x,int seed)
    {
        const float back=-.36f,front=-.79f,half=.44f,floor=.86f,top=1.96f;
        float middle=(back+front)*.5f,depth=back-front;
        fair.Box(Hue.Pink,V(x,.46f,middle),V(2*half,.56f,depth));
        fair.Box(Hue.Rose,V(x,.46f,front-.004f),V(2*half-.12f,.42f,.012f));
        fair.Box(Hue.Dark,V(x,.79f,middle),V(2*half,.1f,depth));
        // Prize flap, coin slot, joystick and button.
        fair.Box(Hue.Black,V(x-.2f,.4f,front-.014f),V(.26f,.2f,.012f));
        fair.Box(Hue.Silver,V(x+.2f,.52f,front-.016f),V(.1f,.15f,.016f));
        fair.Box(Hue.Silver,V(x+.08f,.79f,front-.05f),V(.5f,.05f,.12f));
        fair.Rod(Hue.Black,V(x,.8f,front-.06f),V(x,.89f,front-.07f),.01f,-1,5);
        fair.Ball(Hue.Red,V(x,.9f,front-.071f),V(.024f,.024f,.024f));
        fair.Bulb(Hue.Yellow,V(x+.17f,.825f,front-.06f),.05f);
        // White beads with prizes half sunk in them, against a pale lit back.
        fair.Box(Hue.Sky,V(x,(floor+top)*.5f,back-.01f),V(2*half-.04f,top-floor,.02f),Coat.Backlit);
        fair.Print(FairKit.Pellets,V(x-half+.03f,.84f,front+.03f),V(x+half-.03f,.84f,front+.03f),V(x+half-.03f,1.04f,front+.035f),V(x-half+.03f,1.04f,front+.035f));
        fair.Tiles(FairKit.Pellets,V(x-half+.03f,1.04f,front+.035f),V(2*half-.06f,0,0),V(0,.05f,depth-.06f),.4f,Coat.Backlit);
        for(int i=0;i<5;i++)
        {
            float t=(i-2)*.165f;
            Prize(seed*7+i*3,x+t,1.02f+.03f*(i%2),middle+(i%2==0?-.07f:.08f),.25f,(i-2)*-14+seed*5);
        }
        // Claw on its cable below the gantry.
        float cx=x+.12f*(((seed%3)+3)%3-1);
        fair.Box(Hue.Steel,V(x,1.87f,middle),V(2*half-.06f,.03f,.05f));
        fair.Box(Hue.Red,V(cx,1.84f,middle),V(.13f,.06f,.12f));
        fair.Rod(Hue.Black,V(cx,1.82f,middle),V(cx,1.63f,middle),.006f,-1,4);
        fair.Rod(Hue.Silver,V(cx,1.65f,middle),V(cx,1.57f,middle),.022f,.035f,10);
        for(int i=0;i<3;i++)
        {
            float a=i*2*Mathf.PI/3+.5f;
            Vector3 dir=V(Mathf.Sin(a),0,Mathf.Cos(a)),knee=V(cx,1.5f,middle)+dir*.09f;
            fair.Rod(Hue.Silver,V(cx,1.58f,middle)+dir*.02f,knee,.008f,-1,5);
            fair.Rod(Hue.Silver,knee,V(cx,1.41f,middle)+dir*.03f,.008f,-1,5);
        }
        // Frame of the glass, a light bar on top, and a glint across the pane.
        foreach(int s in new[]{-1,1})
        {
            fair.Box(Hue.Silver,V(x+s*(half-.012f),(floor+top)*.5f,front+.012f),V(.028f,top-floor,.028f));
            fair.Bulbs(Hue.RedLamp,V(x+s*half,.95f,front-.01f),V(x+s*half,1.95f,front-.01f),.125f,.04f,Hue.Amber);
        }
        fair.Box(Hue.Silver,V(x,floor-.01f,front+.012f),V(2*half,.03f,.03f));
        fair.Box(Hue.WhiteLamp,V(x,1.925f,front+.05f),V(2*half-.08f,.03f,.05f),Coat.LampsA);
        fair.Box(Hue.Maroon,V(x,2.09f,middle),V(.94f,.26f,depth));
        fair.Print(FairKit.Diamonds,x,2.09f,front-.003f,.9f,.2f);
    }

    void StringGame()
    {
        // Every string runs over the bar to a prize against the wall.
        var strings=new[]{Hue.Red,Hue.Yellow,Hue.White,Hue.Green,Hue.Pink,Hue.Blue};
        fair.Rod(Hue.Gold,V(-1.4f,2.02f,.05f),V(1.4f,2.02f,.05f),.025f);
        for(int j=0;j<24;j++)
        {
            float x=-1.27f+j*.11f,gather=j<12?-.62f:.62f;
            var end=V(gather+(x-gather)*.12f,1.25f,-.45f);
            fair.Rod(strings[j%6],V(x,2.045f,.05f),end,.0055f,-1,3,Coat.Backlit,false);
            fair.Rod(strings[j%6],end,end+V((x-gather)*.12f,-.21f,-.1f),.0055f,-1,3,Coat.Backlit,false);
            fair.Rod(strings[j%6],V(x,2.045f,.05f),V(x,1.75f-.3f*(j%2),.5f),.0055f,-1,3,Coat.Backlit,false);
            if(j%2==0) Prize(j/2*5+2,x,1.4f,.52f,.34f,(j%5-2)*8);
            else if(j%4==1) Prize(j+3,x,1.08f,.5f,.34f,(j%3-1)*10);
        }
        foreach(int s in new[]{-1,1}) fair.Hoop(Hue.Gold,V(s*.62f,1.25f,-.45f),V(0,1,-.4f),.085f,.012f,12);
        for(int j=0;j<14;j++) Prize(j*2+1,-1.35f+j*.208f,1.93f,-.66f,.3f,(j%4-1.5f)*10);
    }

    void Bakery()
    {
        Awning(Hue.Red);
        // Shelves with full trays, a fryer and a glass case dusted with sugar.
        for(int j=0;j<2;j++)
        {
            fair.Box(Hue.Wood,V(-.35f,1.42f+j*.34f,.5f),V(2,.035f,.36f));
            for(int k=0;k<10;k++) for(int m=0;m<2;m++)
                fair.Ball(k%3==0?Hue.Toffee:Hue.Wood,V(-1.24f+k*.2f,1.5f+j*.34f+.03f*m,.42f+m*.14f),V(.085f,.07f,.08f),Coat.Backlit,9,6);
        }
        fair.Box(Hue.Silver,V(1.05f,1.3f,.45f),V(.72f,.55f,.45f));
        fair.Box(Hue.Black,V(1.05f,1.582f,.45f),V(.6f,.012f,.35f));
        fair.Box(Hue.Steel,V(1.05f,2.05f,.42f),V(.8f,.3f,.5f));
        fair.Rod(Hue.Black,V(1.25f,1.6f,.3f),V(1.35f,1.75f,-.05f),.014f,-1,6);
        foreach(float x in new[]{-.95f,0f,.95f})
        {
            fair.Box(Hue.Silver,V(x,1.06f,-.48f),V(.82f,.035f,.42f));
            for(int k=0;k<14;k++)
            {
                int layer=k<9?0:1;
                float px=layer==0?(k%5-2)*.15f+(k/5)*.05f:(k-11)*.15f,pz=layer==0?-.58f+(k/5)*.16f:-.5f;
                fair.Ball(x==0?Hue.Tan:Hue.Toffee,V(x+px,1.13f+layer*.11f,pz),V(.082f,.07f,.078f),Coat.Backlit,9,6);
                fair.Ball(Hue.White,V(x+px,1.155f+layer*.11f,pz),V(.06f,.05f,.057f),Coat.Backlit,7,5);
            }
            // Edges of the glass guard.
            foreach(int s in new[]{-1,1}) fair.Rod(Hue.Silver,V(x+s*.44f,1.04f,-.76f),V(x+s*.44f,1.42f,-.62f),.009f,-1,5);
            fair.Rod(Hue.Silver,V(x-.44f,1.42f,-.62f),V(x+.44f,1.42f,-.62f),.009f,-1,5);
        }
        for(int i=0;i<4;i++) fair.Box(i%2==0?Hue.White:Hue.Red,V(1.32f,1.07f+i*.05f,-.3f),V(.16f,.048f,.16f),Quaternion.Euler(0,i*7,0));
    }

    void SweetStall()
    {
        Tip();
        Awning(Hue.Pink);
        fair.Place();
        var sweets=new[]{Hue.Red,Hue.Yellow,Hue.Teal,Hue.Pink,Hue.Green,Hue.Orange,Hue.Purple};
        // Jars in two steps on the counter.
        for(int j=0;j<11;j++) for(int k=0;k<2;k++)
        {
            float x=-1.3f+j*.26f+k*.02f,y=1.04f+k*.14f,z=-.66f+k*.24f;
            if(k==1) fair.Box(Hue.Cream,V(x,1.11f,z),V(.255f,.13f,.2f));
            fair.Rod(sweets[(j*3+k)%7],V(x,y,z),V(x,y+.17f,z),.085f,-1,12,Coat.Backlit);
            fair.Rod(Hue.White,V(x,y+.17f,z),V(x,y+.2f,z),.088f,-1,12);
        }
        // Lollipops in a rack, bags of candyfloss and gingerbread hearts under the roof.
        for(int j=0;j<13;j++)
        {
            float x=-1.26f+j*.21f,y=1.62f+.1f*(j%2);
            fair.Rod(Hue.White,V(x,1.3f,.2f),V(x,y,.2f),.008f,-1,5);
            for(int k=0;k<4;k++)
                fair.Rod(k%2==0?sweets[j%7]:Hue.White,V(x,y,.2f-k*.008f),V(x,y,.186f-k*.008f),.095f-k*.024f,-1,16,Coat.Backlit);
        }
        fair.Box(Hue.White,V(0,1.3f,.2f),V(2.7f,.05f,.1f));
        for(int j=0;j<8;j++)
        {
            float x=-1.22f+j*.35f;
            fair.Ball(j%3==0?Hue.Sky:j%3==1?Hue.Rose:Hue.Lemon,V(x,1.95f,.42f),V(.15f,.21f,.12f),Coat.Backlit,9,7);
            fair.Rod(Hue.White,V(x,2.13f,.42f),V(x,2.2f,.42f),.03f,.05f,6,Coat.Backlit);
        }
        for(int j=0;j<7;j++)
        {
            float x=-1.2f+j*.4f;
            fair.Rod(Hue.Red,V(x,2.2f,-.5f),V(x,2.05f,-.5f),.006f,-1,4);
            foreach(int s in new[]{-1,1})
            {
                fair.Ball(Hue.Wood,V(x+s*.038f,1.98f,-.5f),V(.06f,.085f,.02f),Quaternion.Euler(0,0,-s*28),Coat.Backlit,10,6);
                fair.Ball(Hue.White,V(x+s*.034f,1.985f,-.512f),V(.042f,.06f,.014f),Quaternion.Euler(0,0,-s*28),Coat.Backlit,8,5);
            }
        }
    }

    void FishStall()
    {
        Awning(Hue.Blue);
        // A sloping bed of ice with rows of fish, lemons and a dish of herring.
        fair.Box(Hue.Silver,V(0,1.07f,-.42f),V(2.8f,.07f,.62f));
        // The trays slid to the low end. Two crates and the lifebuoy drifted off.
        foreach(var (x,turn) in new[]{(1.05f,14f),(.78f,-31f),(1.12f,62f)})
            fair.Box(Hue.Steel,V(x,1.13f+.03f*(turn>50?1:0),-.45f),V(.5f,.05f,.34f),Quaternion.Euler(0,turn,0));
        foreach(var (x,z,turn,tip) in new[]{(-2.3f,-.5f,31f,9f),(2.5f,-2.1f,-52f,-14f),(2.3f,1.4f,12f,7f)})
        {
            fair.Place(V(x,.20f,z),Quaternion.Euler(tip,turn,tip*.6f));
            for(int s=-1;s<=1;s+=2)
            {
                fair.Box(Hue.Blue,V(s*.29f,0,0),V(.03f,.24f,.4f));
                fair.Box(Hue.Blue,V(0,0,s*.19f),V(.58f,.24f,.03f));
            }
            fair.Box(Hue.Navy,V(0,-.1f,0),V(.56f,.03f,.38f));
        }
        fair.Place(V(3.1f,.24f,-1.5f),Quaternion.Euler(6,0,-4));
        for(int j=0;j<16;j++)
        {
            float a=j*Mathf.PI/8,b=a+Mathf.PI/8;
            Vector3 Floats(float t)=>V(.26f*Mathf.Cos(t),0,.26f*Mathf.Sin(t));
            fair.Rod(j/2%4==0?Hue.Red:Hue.White,Floats(a),Floats(b),.06f,-1,8);
        }
        fair.Place();
        // Fryer, paper cones, and a net with floats and a lifebuoy on the wall.
        fair.Box(Hue.Silver,V(-.95f,1.3f,.45f),V(.85f,.55f,.42f));
        fair.Box(Hue.Black,V(-.95f,1.58f,.45f),V(.7f,.012f,.3f));
        for(int j=0;j<5;j++) fair.Rod(j%2==0?Hue.White:Hue.Blue,V(-.2f+j*.13f,1.2f,.2f),V(-.2f+j*.13f,1.42f,.2f),.012f,.055f,10,Coat.Backlit);
        for(int j=0;j<14;j++)
        {
            fair.Rod(Hue.Tan,V(.1f+j*.09f,2.15f,.68f),V(.32f+j*.075f,1.55f,.67f),.004f,-1,3,Coat.Painted,false);
            fair.Rod(Hue.Tan,V(.1f+j*.09f,2.15f,.68f),V(-.02f+j*.09f,1.6f,.67f),.004f,-1,3,Coat.Painted,false);
        }
        for(int j=0;j<5;j++) fair.Ball(j%2==0?Hue.Orange:Hue.White,V(.2f+j*.27f,2.12f-.05f*(j%2),.62f),V(.05f,.05f,.05f),Coat.Backlit,8,6);
    }

    // Short striped awning with a scalloped edge.
    void Awning(Hue second)
    {
        const int n=22;
        for(int j=0;j<n;j++)
        {
            float x=-1.54f+j*.14f;
            var hue=j%2==0?Hue.White:second;
            Vector3 a=V(x,2.07f,-1.22f),b=V(x+.14f,2.07f,-1.22f);
            fair.Cloth(hue,a,b,V(x+.14f,2.24f,-.84f),V(x,2.24f,-.84f),Coat.Backlit);
            fair.Cloth(hue,a+V(0,-.09f,0),b+V(0,-.09f,0),b,a,Coat.Backlit);
            fair.Cloth(hue,a+V(.04f,-.13f,0),b+V(-.04f,-.13f,0),b+V(0,-.09f,0),a+V(0,-.09f,0),Coat.Backlit);
        }
        foreach(int s in new[]{-1,1}) fair.Rod(Hue.Silver,V(s*1.5f,2.06f,-1.2f),V(s*1.45f,1.9f,-.74f),.014f,-1,6);
    }

    void BuildGenerator()
    {
        Attraction("Aggregaat",-51.8f,-49.9f,-42);
        FairBlock(0,.63f,0,1.8f,1.26f,1);
        // A silenced generator on a trailer.
        fair.Box(Hue.Dark,V(0,.3f,0),V(1.86f,.1f,.9f));
        fair.Box(Hue.Red,V(0,.8f,0),V(1.8f,.86f,.98f));
        fair.Box(Hue.Dark,V(0,1.24f,0),V(1.84f,.04f,1.02f));
        for(int i=0;i<8;i++) fair.Box(Hue.Black,V(-.52f,.52f+i*.075f,-.497f),V(.6f,.045f,.02f),Quaternion.Euler(-24,0,0));
        fair.Box(Hue.Silver,V(.42f,.86f,-.5f),V(.6f,.46f,.03f));
        fair.Box(Hue.Black,V(.3f,.95f,-.52f),V(.26f,.16f,.012f));
        foreach(int i in new[]{0,1}) fair.Disc(Hue.White,V(.24f+i*.12f,.95f,-.528f),V(0,0,-1),.045f,12,Coat.Backlit);
        fair.Bulb(Hue.Green,V(.55f,1,-.525f),.05f);
        fair.Bulb(Hue.RedLamp,V(.63f,1,-.525f),.05f,true);
        // Sockets with cables to the ground.
        for(int i=0;i<3;i++)
        {
            float x=.24f+i*.17f;
            fair.Box(i==0?Hue.Red:Hue.Blue,V(x,.73f,-.53f),V(.1f,.1f,.05f));
            fair.Rod(Hue.Black,V(x,.7f,-.56f),V(x+.05f,.36f,-.6f),.018f,-1,6);
            fair.Rod(Hue.Black,V(x+.05f,.36f,-.6f),V(x-.04f,.03f,-.54f),.018f,-1,6);
        }
        foreach(int s in new[]{-1,1})
        {
            fair.Rod(Hue.Black,V(.1f,.22f,s*.4f),V(.1f,.22f,s*.54f),.22f,-1,18);
            fair.Disc(Hue.Silver,V(.1f,.22f,s*.545f),V(0,0,s),.12f,14);
            fair.Box(Hue.Dark,V(.1f,.47f,s*.48f),V(.56f,.04f,.16f));
        }
        fair.Rod(Hue.Steel,V(-.6f,1.24f,.25f),V(-.6f,1.42f,.25f),.04f,-1,10);
        fair.Rod(Hue.Steel,V(.88f,.3f,0),V(1.15f,.3f,0),.035f,-1,8);
        fair.Rod(Hue.Steel,V(1.08f,.32f,.1f),V(1.08f,.02f,.1f),.025f,-1,8);
    }
}
