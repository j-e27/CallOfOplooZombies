using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    Transform carousel,whirl,graveMarker;
    Material fairBulbs;
    // One lamp under the roof of each stall.
    readonly List<Light> stallLamps=new();
    void BuildFair(Material canvas,Material navy,Material rose,Material bulbs,Material ink,Material rail,Material red,Material gold,Material blue,Material wood)
    {
        fairBulbs=bulbs;
        // Batch the trim, lights and painted panels separately for each moving assembly.
        var pieces=new Dictionary<(Transform,Material),List<CombineInstance>>();
        var cube=Shape(district,"Box template",Vector3.zero,Vector3.one,rail);
        var drum=Shape(district,"Round template",Vector3.zero,Vector3.one,rail,PrimitiveType.Cylinder);
        var boxMesh=cube.GetComponent<MeshFilter>().sharedMesh;
        var roundMesh=drum.GetComponent<MeshFilter>().sharedMesh;
        var bulbMesh=BulbMesh();
        Transform root=district;
        void Part(Material mat,float x,float y,float z,float w,float h,float d,float roll=0,bool round=false,float yaw=0,float pitch=0)
        {
            if(!pieces.TryGetValue((root,mat),out var list)) pieces[(root,mat)]=list=new();
            list.Add(new CombineInstance{mesh=round?roundMesh:boxMesh,
                transform=Matrix4x4.TRS(new(x,y,z),Quaternion.Euler(pitch,yaw,roll),new(w,round?h*.5f:h,d))});
        }
        // A light bulb in a small fitting.
        void Bulb(Material mat,float x,float y,float z,float size,float yaw=0)
        {
            if(!pieces.TryGetValue((root,mat),out var list)) pieces[(root,mat)]=list=new();
            list.Add(new CombineInstance{mesh=bulbMesh,transform=Matrix4x4.TRS(new(x,y,z),Quaternion.identity,Vector3.one*size)});
            var back=Quaternion.Euler(0,yaw,0)*Vector3.forward*(size*.45f);
            Part(rail,x+back.x,y,z+back.z,size*.6f,size*.6f,size*.45f,yaw:yaw);
        }
        void Block(float x,float y,float z,float w,float h,float d)
        {
            var c=root.gameObject.AddComponent<BoxCollider>();
            c.center=new(x,y,z); c.size=new(w,h,d);
        }
        // Roofs and tops within a jump from the mill stairs, where no walker can follow.
        void KeepOff(float x,float y,float z,float w,float d,float top=PlayerCeiling)
            =>PlayerBlock(root,new(x,(y+top)*.5f,z),new(w,top-y,d));
        void Type(string text,float x,float y,float z,float size)
            =>Sign(root,new(x,y,z),text,size,Color.white);
        void Row(float x,float y,float z,int n)
        {
            for(int i=0;i<n;i++) Bulb(i%5==0?blue:bulbs,x+i*.2f,y,z,.072f);
        }
        root=Group(district,"Tombstone Soda",NightWatch.TombMachine-Vector3.up);
        root.localRotation=Quaternion.Euler(0,65,0);
        Block(0,1,0,1.1f,2,.8f);
        Part(ink,0,1,0,1.1f,2,.8f);
        Part(rose,0,1,-.401f,.98f,1.85f,.04f);
        Part(ink,0,1.86f,0,.84f,.84f,.79f,45);
        Part(navy,0,1.02f,-.43f,.84f,1.68f,.04f);
        Part(rail,0,.56f,-.48f,.64f,.35f,.12f);
        Part(ink,0,.58f,-.55f,.5f,.22f,.04f);
        Part(bulbs,0,1.91f,-.46f,.07f,.47f,.04f);
        Part(bulbs,0,2,-.46f,.32f,.07f,.04f);
        Type("TOMBSTONE\nS O D A",0,1.43f,-.48f,.022f);
        Type("2000",0,.95f,-.48f,.026f);
        root=graveMarker=Group(district,"Dropped gear",Vector3.zero);
        Part(navy,0,.52f,0,.64f,1,.22f);
        Part(blue,0,1.23f,0,.115f,.78f,.11f);
        Part(blue,0,1.35f,0,.55f,.105f,.11f);
        Type("R.I.P.",0,.64f,-.13f,.031f);
        root.gameObject.SetActive(false);

        root=Group(district,"Kermis Oploo / feesttent",new(-9.85f,0,-67));
        // Face the diagonal street from the Kom Thai side of the crossing.
        root.localRotation=Quaternion.Euler(0,107,0);
        Part(wood,0,.04f,0,10,.08f,5);
        Block(0,1.35f,2.45f,10,2.7f,.1f);
        KeepOff(0,2.7f,0,10.1f,5.1f);
        Part(canvas,0,1.35f,2.45f,10,2.7f,.1f);
        foreach(int s in new[]{-1,1})
        {
            if(s==1)
            {
                Block(4.95f,1.35f,0,.1f,2.7f,5);
                Part(canvas,4.95f,1.35f,0,.1f,2.7f,5);
            }
            else
            {
                foreach(float z in new[]{-1.75f,1.75f})
                {
                    Block(-4.95f,1.35f,z,.1f,2.7f,1.5f);
                    Part(canvas,-4.95f,1.35f,z,.1f,2.7f,1.5f);
                }
                Part(canvas,-4.95f,2.49f,0,.1f,.42f,2);
                EmergencyExit(root,wood,rail);
            }
            Block(3*s,1.35f,-2.46f,4,2.7f,.1f);
            Part(canvas,3*s,1.35f,-2.46f,4,2.7f,.1f);
            var roof=Shape(root,"Canvas fly",new(0,3.17f,s*1.25f),new(10.24f,.13f,2.84f),canvas);
            roof.localRotation=Quaternion.Euler(21*s,0,0);
            for(int j=0;j<12;j++) Part(canvas,s*4.97f,2.72f+j*.08f,0,.08f,.1f,5-j*.42f);
            for(int i=0;i<2;i++)
            {
                float x=s*(2+2*i);
                Part(ink,x,1.04f,-2.53f,1.45f,1.24f,.04f);
                for(int k=0;k<16;k++)
                {
                    float t=(k-7.5f)*.09f;
                    float h=Mathf.Sqrt(.73f*.73f-t*t);
                    Part(ink,x+t,1.65f+h*.5f,-2.53f,.092f,h,.04f);
                }
                for(int k=-1;k<=1;k++){
                    Part(canvas,x+k*.36f,1.05f,-2.57f,.033f,1.26f,.03f);
                    Part(canvas,x+k*.25f,1.66f+(k==0?.36f:.25f),-2.57f,.033f,.73f,.03f,-45*k);
                    Part(canvas,x,1.24f+.41f*k,-2.57f,1.46f,.032f,.03f);
                }
            }
            for(int i=1;i<=5;i+=2) Part(rail,s*i,1.35f,-2.57f,.07f,2.7f,.07f);
            Part(bulbs,s*2,2.54f,0,1.6f,.06f,.15f);
        }
        Part(navy,0,2.73f,-2.66f,4.45f,.68f,.09f);
        Type("KERMIS   OPLOO",0,2.74f,-2.72f,.063f);
        Row(-4.9f,2.33f,-2.62f,50);
        Part(navy,0,1.46f,2.36f,4,1.8f,.05f);
        Block(3.35f,.51f,.7f,1.64f,1.02f,.88f);
        Part(wood,0,.55f,1.7f,4,1.1f,.68f);
        Block(0,.55f,1.7f,4,1.1f,.68f);
        Part(rail,0,1.12f,1.7f,4.2f,.08f,.8f);
        foreach(int side in new[]{-1,1})
        {
            Part(gold,0,1.46f+side*.86f,2.31f,4,.038f,.04f);
            Part(wood,side*1.82f,1.74f,2.21f,.1f,1.24f,.16f);
            for(int j=0;j<3;j++)
                Part(rail,side*(1.34f+j*.14f),1.35f,1.53f,.07f,.42f,.07f,0,true);
        }
        Row(-1.9f,2.27f,2.26f,20);
        for(int j=-7;j<=7;j++) Part(wood,j*.26f,.56f,1.33f,.24f,1,.065f);
        Part(gold,0,.25f,1.23f,4,.048f,.048f);
        for(int i=-5;i<=5;i++)
        {
            var bottle=Fragile(root,"Bar bottle",new(i*.29f,1.31f,1.7f),new(.105f,.32f,.105f));
            var glass=i%2==0?wood:navy;
            Shape(bottle,"Bottle",Vector3.down*.04f,new(.098f,.11f,.098f),glass,PrimitiveType.Cylinder);
            Shape(bottle,"Label",Vector3.down*.05f,new(.1f,.048f,.1f),canvas,PrimitiveType.Cylinder);
            Shape(bottle,"Neck",Vector3.up*.113f,new(.044f,.054f,.044f),glass,PrimitiveType.Cylinder);
        }

        root=Group(district,"Autoscooter",new(-50,0,-69.6f));
        root.localRotation=Quaternion.Euler(0,200,0);
        root.localScale=new(.76f,1,.76f);
        Part(rail,0,.13f,0,8,.26f,5);
        Part(ink,0,3.3f,0,8.35f,.2f,5.25f);
        Part(navy,0,1.7f,2.44f,8,2.92f,.1f);
        Block(0,1.6f,2.44f,8,3.2f,.1f);
        KeepOff(0,3.2f,0,8.8f,5.8f);
        // The gaps between the parked cars can only be reached by climbing over them.
        KeepOff(0,0,.3f,7.4f,4.2f,3.2f);
        foreach(int s in new[]{-1,1})
        {
            Part(rose,0,.24f,s*2.5f,8,.055f,.05f);
            Part(rose,0,3.34f,s*2.61f,8.4f,.64f,.14f);
            Part(navy,0,3.32f,s*2.71f,4.6f,.59f,.08f);
            for(int j=0;j<4;j++) Part(gold,s*(2.53f+j*.45f),3.34f,-2.72f,.28f,.28f,.06f,45);
            foreach(int k in new[]{-1,1}){
                Part(rail,s*3.85f,1.62f,k*2.34f,.15f,3.24f,.15f);
                Block(s*3.85f,1.62f,k*2.34f,.15f,3.24f,.15f);
            }
            Part(rose,s*4.11f,3.33f,0,.12f,.64f,5.25f);
            for(int i=-12;i<=12;i++) Part(bulbs,s*4.19f,3.1f,i*.2f,.06f,.09f,.09f);
            Row(-4,3.33f+s*.32f,-2.79f,41);
        }
        Type("BOTSAUTO'S",0,3.33f,-2.77f,.078f);
        // Ribbed ceiling, racing stripes and a chequered backboard.
        for(int j=-4;j<=4;j++)
        {
            Part(rail,j*.86f,3.15f,0,.09f,.09f,4.9f);
            Part(j%2==0?blue:bulbs,j*.86f,3.09f,0,.045f,.025f,3.85f);
        }
        for(int j=0;j<20;j++)
            for(int k=0;k<2;k++)
                Part((j+k)%2==0?canvas:ink,-3.8f+j*.4f,1.48f+k*.4f,2.36f,.4f,.4f,.045f);
        for(int s=-1;s<=1;s+=2)
        {
            Part(red,0,1.68f+s*.49f,2.35f,8,.09f,.05f);
            Part(gold,0,1.68f+s*.58f,2.35f,8,.035f,.055f);
        }
        for(int i=0;i<5;i++)
        {
            float x=(i-2)*1.44f,z=i%2==0?.97f:-.93f;
            Part(ink,x,.42f,z,1.31f,.29f,1.84f,0,true);
            var paint=i==0?gold:i==1?rose:i==2?navy:i==3?red:blue;
            Part(rail,x,.54f,z,1.24f,.054f,1.76f,0,true);
            Part(paint,x,.63f,z,1.16f,.32f,1.67f,0,true);
            Part(paint,x,.78f,z-.5f,.98f,.24f,.64f,0,true);
            Part(canvas,x,.907f,z-.51f,.12f,.018f,.57f);
            Part(ink,x,.81f,z+.08f,.75f,.08f,.56f);
            for(int s=-1;s<=1;s+=2)
            {
                Part(paint,x+s*.47f,.84f,z+.1f,.16f,.22f,.82f,0,true);
                Part(rail,x+s*.25f,.76f,z-.742f,.22f,.18f,.09f,0,true);
                Part(rose,x+s*.28f,.72f,z+.72f,.16f,.084f,.09f);
            }
            Type((i+1).ToString("00"),x,.65f,z-.851f,.015f);
            Part(ink,x,.87f,z+.43f,.89f,.52f,.25f);
            Part(rail,x,.89f,z-.25f,.055f,.36f,.055f);
            Part(ink,x,1.07f,z-.25f,.38f,.06f,.38f,0,true);
            Part(rail,x,1.96f,z+.65f,.033f,2.44f,.033f);
            Block(x,.58f,z,1.22f,1.16f,1.71f);
            for(int s=-1;s<=1;s+=2) Part(bulbs,x+s*.25f,.76f,z-.8f,.14f,.09f,.08f);
        }
        // The west stalls follow the curve around the mill. Leave the stair foot
        // between the autoscooter and the claw machines clear for both routes.
        var stalls=new (string title,float x,float z,float yaw)[]{
            ("TOUWTREKKEN",-45.6f,-49.9f,-20),
            ("OLIEBOLLEN",-51.1f,-54.1f,-64),
            ("SCHIETTENT",-52.2f,-58.1f,-80),
            ("GRIJPKRANEN",-42.35f,-66.8f,210),
            ("SNOEP",-48.8f,-51.15f,-42),
            ("VISKRAAM",-14.8f,-43.6f,-95),
        };
        for(int i=0;i<stalls.Length;i++)
        {
            var stall=stalls[i];
            root=Group(district,stall.title,new(stall.x,0,stall.z));
            root.localRotation=Quaternion.Euler(0,stall.yaw,0);
            var trim=i==0?navy:i==1?wood:i==2?rose:i==3?navy:i==4?red:navy;
            var stripe=i==1?gold:i==3?blue:trim;
            if(i==2)
            {
                // Keep the firing lane above the counter clear to the target faces.
                Block(0,.52f,0,3,1.04f,1.6f);
                Block(0,1.62f,.74f,3,1.4f,.12f);
                Block(0,2.47f,0,3.15f,.46f,1.88f);
                KeepOff(0,1.04f,0,3,1.6f,2.5f);
            }
            else Block(0,1.25f,0,3,2.5f,1.6f);
            KeepOff(0,2.5f,0,3.2f,1.9f);
            Part(trim,0,.48f,0,3,.96f,1.6f);
            Part(wood,0,1.62f,.74f,3,1.4f,.12f);
            // Boarded inside, in the two colours of the stall. The targets stand out against navy.
            for(int j=0;j<12;j++)
                Part(i==2?navy:j%2==0?canvas:stripe,-1.375f+j*.25f,1.62f,.665f,.236f,1.38f,.04f);
            foreach(int s in new[]{-1,1})
                Part(i==2?navy:canvas,s*1.47f,1.62f,.38f,.045f,1.38f,.62f);
            Part(rail,0,2.21f,-.22f,1.7f,.05f,.13f);
            Part(bulbs,0,2.175f,-.22f,1.6f,.035f,.07f);
            var lamp=Group(root,"Stall lamp",new(0,2.02f,-.3f)).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.range=3.4f;
            lamp.color=new Color(1,.78f,.5f);
            lamp.intensity=0;
            stallLamps.Add(lamp);
            Part(rail,0,1,-.53f,3.12f,.08f,.7f);
            Part(trim,0,2.47f,0,3.15f,.46f,1.88f);
            Part(wood,0,.91f,-.84f,3.09f,.078f,.09f);
            Part(gold,0,.13f,-.815f,3,.038f,.044f);
            Part(gold,0,2.3f,-.95f,3.14f,.025f,.034f);
            Part(gold,0,2.68f,-.95f,3.14f,.025f,.034f);
            for(int j=-2;j<=2;j++)
            {
                Part(wood,j*.59f,.51f,-.822f,.53f,.62f,.043f);
                Part(trim,j*.59f,.51f,-.848f,.48f,.56f,.024f);
                Part(gold,j*.59f,.51f,-.87f,.18f,.18f,.024f,45);
                Part(canvas,j*.59f,.51f,-.89f,.094f,.094f,.024f,45);
            }
            for(int j=-1;j<=1;j+=2){
                Part(gold,j*1.43f,1.59f,-.71f,.083f,1.32f,.083f);
                if(i!=3) continue;
                Part(rail,j*.84f,1.78f,-.26f,.04f,1,.04f);
                for(int s=-1;s<=1;s+=2) Part(rail,j*.84f+.09f*s,1.32f,-.26f,.036f,.23f,.04f,s*42);
            }
            for(int j=-6;j<=6;j++)
            {
                var fabric=j%2==0?canvas:stripe;
                Part(fabric,j*.24f,2.25f,-.87f,.24f,.055f,.57f,pitch:-19);
                Part(fabric,j*.24f,2.12f,-1.13f,.24f,.12f,.052f);
                Part(fabric,j*.24f,2.06f,-1.13f,.24f,.054f,.19f,0,true,pitch:90);
                Bulb(bulbs,j*.24f,2.21f,-.57f,.05f);
            }
            if(i==3 || i==0)
            {
                // Prizes in the crane case and at the ends of the pull strings.
                for(int j=-4;j<=4;j++)
                {
                    float x=j*.29f,y=1.19f+(i==0?.09f*(j%2):0);
                    var fur=j%3==0?gold:j%2==0?canvas:rose;
                    Part(fur,x,y,-.35f,.2f,.19f,.15f,0,true);
                    Part(fur,x,y+.14f,-.35f,.22f,.15f,.17f,0,true);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Part(fur,x+s*.081f,y+.22f,-.35f,.071f,.066f,.065f,0,true);
                        Part(ink,x+s*.044f,y+.16f,-.433f,.022f,.026f,.017f);
                    }
                }
            }
            if(i==4)
            {
                for(int j=-4;j<=4;j++)
                {
                    float x=j*.3f,y=1.55f+.14f*(j%2);
                    var candy=j%3==0?rose:j%2==0?gold:blue;
                    Part(canvas,x,1.33f,-.25f,.023f,.53f,.023f);
                    Part(candy,x,y,-.25f,.28f,.068f,.28f,0,true,pitch:90);
                    Part(canvas,x,y,-.293f,.18f,.024f,.18f,0,true,pitch:90);
                    Part(candy,x,y,-.31f,.09f,.023f,.09f,0,true,pitch:90);
                    Part(candy,x,1.15f,-.49f,.217f,.21f,.21f,0,true);
                    Part(canvas,x,1.27f,-.49f,.235f,.042f,.23f,0,true);
                }
            }
            if(i==5)
            {
                for(int j=-1;j<=1;j++)
                {
                    float x=j*.87f;
                    Part(wood,x,1.12f,-.4f,.82f,.16f,.64f);
                    Part(canvas,x,1.21f,-.4f,.76f,.048f,.58f);
                    for(int k=-1;k<=1;k++){
                        Part(rail,x,1.26f,-.4f+k*.17f,.44f,.083f,.13f,0,true);
                        Part(navy,x+.24f,1.26f,-.4f+k*.17f,.1f,.055f,.1f,yaw:45);
                    }
                }
                Type("HARING    /    KIBBELING",0,1.73f,.65f,.033f);
            }
            if(i==2)
            {
                for(int j=-2;j<=2;j++)
                {
                    var target=Fragile(root,"Knockdown",new(j*.52f,1.47f,.29f),new(.38f,.43f,.16f));
                    target.GetComponent<BoxCollider>().center=Vector3.up*.22f;
                    targets.Add(target);
                    for(int k=0;k<3;k++)
                    {
                        float size=.36f-k*.13f;
                        Shape(target,"Ring",new(0,.22f,-.04f*k),new(size,.021f,size),
                            k==0?canvas:k==1?red:bulbs,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(90,0,0);
                    }
                }
            }
            if(i==1)
            {
                for(int j=-1;j<=1;j++){
                    Part(wood,0,1.58f+j*.29f,.16f,2.72f,.04f,.6f);
                    for(int k=-5;k<=5;k++) Part(j==0?gold:wood,k*.23f,1.68f+j*.29f,.04f,.21f,.14f,.22f,0,true);
                }
            }
            if(i==0)
                for(int j=-4;j<=4;j++) Part(j%2==0?gold:red,j*.29f,1.78f,-.35f,.012f,1.02f,.012f);
            Row(-1.4f,2.73f,-.96f,15);
            Type(stall.title,0,2.48f,-.97f,.046f);
        }
        for(int i=0;i<2;i++)
        {
            root=Group(district,i==0?"Kindermolen":"Snelheidsmolen",i==0?new(-51,0,-63):new(-33.7f,0,-51.6f));
            Block(0,.66f,0,4.24f,1.32f,4.24f);
            KeepOff(0,1.32f,0,4.24f,4.24f);
            Part(navy,0,.22f,0,4.5f,.44f,4.5f,0,true);
            Part(gold,0,.41f,0,4.55f,.08f,4.55f,0,true);
            Part(red,0,1.5f,0,.71f,3,.71f,0,true);
            root=Group(root,"Rotor",Vector3.zero);
            if(i==0) carousel=root; else whirl=root;
            for(int k=0;k<12;k++)
            {
                float a=k*Mathf.PI/6,x=Mathf.Cos(a),z=Mathf.Sin(a);
                float yaw=90-k*30;
                var shell=i==0?(k%2==0?rose:gold):(k%2==0?navy:blue);
                Part(shell,1.64f*x,.82f,1.64f*z,.71f,.44f,.71f,0,true);
                Part(canvas,1.64f*x,.95f,1.64f*z,.72f,.046f,.72f,0,true);
                Part(ink,1.64f*x,1.05f,1.64f*z,.51f,.11f,.51f,0,true);
                Part(shell,1.89f*x,1.19f,1.89f*z,.55f,.42f,.13f,yaw:yaw);
                Part(rail,1.4f*x,1.18f,1.4f*z,.53f,.046f,.045f,yaw:yaw);
                Bulb(bulbs,1.97f*x,1.21f,1.97f*z,.09f,yaw);
                if(i==0)
                {
                    Part(gold,1.34f*x,1.65f,1.34f*z,.055f,2.36f,.055f);
                    Part(k%2==0?canvas:rose,2.19f*x,2.65f,2.19f*z,1.18f,.31f,.09f,yaw:yaw);
                    Part(gold,2.2f*x,2.49f,2.2f*z,1.2f,.052f,.108f,yaw:yaw);
                    for(int j=-1;j<=1;j++)
                        Bulb(bulbs,2.26f*x+j*.34f*z,2.65f,2.26f*z-j*.34f*x,.075f,yaw);
                }
                else
                {
                    Part(rail,.92f*x,.73f,.92f*z,.14f,.12f,1.5f,yaw:yaw);
                    Part(gold,1.02f*x,.81f,1.02f*z,.041f,.042f,1.21f,yaw:yaw);
                    Part(blue,.37f*x,1.52f,.37f*z,.052f,1.91f,.052f);
                }
            }
            if(i==0)
            {
                for(int k=0;k<7;k++)
                    Part(k%2==0?rose:gold,0,2.82f+k*.14f,0,4.55f-.62f*k,.16f,4.55f-.62f*k,0,true);
                Part(gold,0,3.98f,0,.065f,.52f,.065f);
                Part(rose,.24f,4.16f,0,.48f,.24f,.05f);
            }
            else
            {
                for(int k=0;k<4;k++)
                    Part(k%2==0?blue:canvas,0,2.44f+k*.15f,0,1.56f-k*.29f,.13f,1.56f-k*.29f,0,true);
                Part(gold,0,3.17f,0,.41f,.41f,.41f,45);
            }
        }
        // Set back so the path around the mill stays wide enough to run with a horde behind.
        root=Group(district,"Trampoline",new(-41,0,-49.4f));
        Block(0,.66f,0,2.95f,1.32f,2.95f);
        KeepOff(0,1.32f,0,2.95f,2.95f);
        Part(blue,0,.73f,0,3.18f,.18f,3.18f,0,true);
        Part(ink,0,.82f,0,2.75f,.07f,2.75f,0,true);
        for(int i=0;i<8;i++)
        {
            float angle=i*Mathf.PI/4;
            float x=1.5f*Mathf.Cos(angle),z=1.5f*Mathf.Sin(angle);
            Part(i%2==0?red:gold,x,1.26f,z,.09f,2.52f,.09f);
            Bulb(bulbs,x,2.58f,z,.13f);
            float mid=angle+Mathf.PI/8;
            for(int j=0;j<3;j++)
                Part(j==2?gold:rail,1.386f*Mathf.Cos(mid),1.32f+j*.52f,1.386f*Mathf.Sin(mid),
                    1.15f,.031f,.031f,yaw:90-mid*Mathf.Rad2Deg);
        }
        root=Group(district,"Aggregaat",new(-51.8f,0,-49.9f));
        root.localRotation=Quaternion.Euler(0,-42,0);
        Block(0,.63f,0,1.8f,1.26f,1);
        Part(ink,0,.24f,0,1.86f,.45f,1.08f);
        Part(red,0,.85f,0,1.8f,.86f,1);
        for(int j=0;j<7;j++) Part(ink,-.77f+.12f*j,.85f,-.51f,.065f,.58f,.04f);
        Part(rail,.51f,.86f,-.52f,.49f,.31f,.06f);
        Part(bulbs,.62f,.85f,-.56f,.08f,.08f,.03f);
        foreach(var pair in pieces)
        {
            var batch=Group(pair.Key.Item1,"Fair detail",Vector3.zero);
            var mesh=new Mesh{name="Kermis",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.CombineMeshes(pair.Value.ToArray());
            batch.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            batch.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key.Item2;
        }
        Object.Destroy(cube.gameObject);
        Object.Destroy(drum.gameObject);
        Object.Destroy(bulbMesh);
    }
    // A ball of twenty triangles, halved once. Small enough to use hundreds of times.
    static Mesh BulbMesh()
    {
        float g=(1+Mathf.Sqrt(5))/2;
        var points=new List<Vector3>{new(-1,g,0),new(1,g,0),new(-1,-g,0),new(1,-g,0),new(0,-1,g),new(0,1,g),
            new(0,-1,-g),new(0,1,-g),new(g,0,-1),new(g,0,1),new(-g,0,-1),new(-g,0,1)};
        var faces=new[]{0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,
            3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
        for(int i=0;i<points.Count;i++) points[i]=points[i].normalized;
        var triangles=new List<int>();
        var halves=new Dictionary<(int,int),int>();
        int Half(int a,int b)
        {
            var key=a<b?(a,b):(b,a);
            if(halves.TryGetValue(key,out int i)) return i;
            points.Add((points[a]+points[b]).normalized);
            return halves[key]=points.Count-1;
        }
        for(int i=0;i<faces.Length;i+=3)
        {
            int a=faces[i],b=faces[i+1],c=faces[i+2],ab=Half(a,b),bc=Half(b,c),ca=Half(c,a);
            triangles.AddRange(new[]{a,ab,ca,b,bc,ab,c,ca,bc,ab,bc,ca});
        }
        var mesh=new Mesh{name="Bulb"};
        mesh.SetVertices(points.ConvertAll(p=>p*.5f));
        mesh.SetNormals(points);
        mesh.SetUVs(0,points.ConvertAll(p=>new Vector2(p.x,p.y)));
        mesh.SetTriangles(triangles,0);
        return mesh;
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
    void DrawFair(NightWatch state)
    {
        if(resetTargets>0 && Time.time>=resetTargets)
        {
            foreach(var target in targets) target.localRotation=Quaternion.identity;
            resetTargets=0;
        }
        fairBulbs.SetFloat("_Glow",state.Powered?1.12f+.09f*Mathf.Sin(Time.time*5):0f);
        foreach(var lamp in stallLamps) lamp.intensity=state.Powered?2.2f:0;
        if(state.Powered){
            whirl.Rotate(0,Time.deltaTime*55,0);
            carousel.Rotate(0,-Time.deltaTime*22,0);
        }
        graveMarker.gameObject.SetActive(state.RecoveryTime>0);
        if(state.RecoveryTime>0)
        {
            graveMarker.position=state.Grave;
            graveMarker.rotation=Quaternion.Euler(0,actor.eulerAngles.y,0);
        }
    }
}
