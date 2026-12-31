using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        // Keep the footprint solid for navigation. Set the lower wall back to make
        // space for real display furniture, visible from both ends of the street.
        void DisplayShell(float w,float d,float h,Material wall)
        {
            Solid(new(0,h/2,d/2),new(w,h,d));
            Batch(wall).Box(new(0,h/2,(d+3)/2),new(w,h,d-3));
            Batch(wall).Box(new(0,(h+3)/2,1.5f),new(w,h-3,3));
            Batch(concrete).Box(new(0,1.5f,2.95f),new(w-.1f,3,.08f));
            Batch(slate).Box(new(0,.1f,1.5f),new(w,.2f,3));
            foreach(int s in new[]{-1,1})
                Batch(wall).Box(new(s*(w/2-.09f),1.5f,1.5f),new(.18f,3,3));
        }

        void DisplayFrame(float x,float y,float w,float h,float z=-.1f)
        {
            foreach(int s in new[]{-1,1})
            {
                Batch(cream).Box(new(x+s*w/2,y,z),new(.1f,h,.14f));
                Batch(cream).Box(new(x,y+s*h/2,z),new(w+.1f,.1f,.16f));
            }
            Batch(iron).Box(new(x,y+h*.29f,z),new(w,.055f,.09f));
        }

        void BikeDisplay(float x,int i)
        {
            Bicycle(x,.79f,.16f);
            if(i%2==0) Bicycle(x,1.83f,.16f);
        }

        readonly Material leather=Finish(new(.15f,.34f,.33f),"Couch"),
            amber=Finish(new(.42f,.19f,.055f),"Graphite",.1f),
            claret=Finish(new(.13f,.045f,.06f),"Graphite",.05f),
            pegboard=Finish(new(.60f,.50f,.37f),"Board");

        // Boarded floor and wainscot of the café, up to the sills of the windows.
        void CafeWoodwork(float depth)
        {
            for(int i=0;i<50;i++)
            {
                float x=-4.9f+i*.2f,joint=1.4f+(i*7%11)*.55f;
                var board=Batch(i%5==2?oakDark:oak);
                board.Box(new(x,.058f,joint/2),new(.192f,.012f,joint-.008f));
                Batch(i%4==1?oakDark:oak).Box(new(x,.058f,(joint+depth)/2),new(.192f,.012f,depth-joint-.008f));
            }
            foreach(int s in new[]{-1,1})
            {
                Batch(oakDark).Box(new(4.77f*s,.53f,depth/2),new(.05f,.94f,depth-.3f));
                Batch(oakDark).Box(new(4.75f*s,.12f,depth/2),new(.05f,.16f,depth-.3f));
                Batch(oak).Box(new(4.755f*s,1,depth/2),new(.09f,.05f,depth-.3f));
                for(float z=.4f;z<depth-.3f;z+=.42f) Batch(oak).Box(new(4.735f*s,.58f,z),new(.03f,.76f,.05f));
                Batch(oakDark).Box(new(3*s,.53f,depth-.23f),new(3.6f,.94f,.05f));
                Batch(oakDark).Box(new(3*s,.12f,depth-.25f),new(3.6f,.16f,.05f));
                Batch(oak).Box(new(3*s,1,depth-.245f),new(3.6f,.05f,.09f));
                for(int i=-4;i<=4;i++) Batch(oak).Box(new(3*s+i*.42f,.58f,depth-.265f),new(.05f,.76f,.03f));
            }
            for(float z=1.1f;z<depth-.4f;z+=1.9f) Batch(oakDark).Box(new(0,2.9f,z),new(9.7f,.15f,.17f));
        }

        // Upholstered benches with stitched channels on both sides of a table.
        void Booth(float x,float z)
        {
            Solid(new(x,.86f,z),new(2,.13f,1.12f));
            Slats(oak,new(x,.9f,z),new(2,.05f,1.12f),6);
            Batch(oakDark).Box(new(x,.85f,z),new(1.86f,.05f,.98f));
            Batch(iron).Tube(new(x,.09f,z),new(x,.83f,z),.055f,.055f,12);
            Batch(iron).Tube(new(x,.064f,z),new(x,.1f,z),.3f,.24f,16);
            foreach(float end in new[]{-1f,1f})
            {
                float seat=z+end;
                Solid(new(x,.32f,seat),new(2,.56f,.54f));
                Batch(oakDark).Box(new(x,.21f,seat+end*.02f),new(1.92f,.3f,.5f));
                for(int i=-1;i<=1;i+=2)
                {
                    float at=x+i*.5f;
                    Batch(leather).Box(new(at,.43f,seat),new(.985f,.15f,.5f));
                    Batch(leather).Tube(new(at-.4925f,.43f,seat-end*.25f),new(at+.4925f,.43f,seat-end*.25f),.075f,.075f,12);
                    Batch(leather).Box(new(at,.51f,seat),new(.93f,.035f,.42f));
                }
                Batch(leather).Box(new(x,.88f,z+end*1.24f),new(1.98f,.7f,.07f));
                for(int i=0;i<13;i++)
                {
                    float at=x-.924f+i*.154f;
                    Batch(leather).Tube(new(at,.5f,z+end*1.2f),new(at,1.17f,z+end*1.2f),.075f,.075f,10);
                }
                Batch(oak).Box(new(x,1.235f,z+end*1.23f),new(2.04f,.05f,.18f));
                foreach(int s in new[]{-1,1}) Batch(oakDark).Box(new(x+s*1.01f,.63f,z+end*1.23f),new(.04f,1.16f,.17f));
            }
        }

        void Bottle(Vector3 p,Material glass,float high,float round,int kind)
        {
            var m=Batch(glass);
            float body=high*(kind==0?.58f:.66f);
            m.Tube(p,p+Vector3.up*body,round,round,12);
            m.Tube(p+Vector3.up*body,p+Vector3.up*(body+.035f),round,round*.72f,12);
            m.Tube(p+Vector3.up*(body+.035f),p+Vector3.up*(body+.065f),round*.72f,.0165f,12);
            m.Tube(p+Vector3.up*(body+.065f),p+Vector3.up*(high-.02f),.0165f,.014f,10);
            Batch(kind==1?iron:gold).Tube(p+Vector3.up*(high-.03f),p+Vector3.up*high,.018f,.018f,10);
            Batch(kind==2?wallPaint:cream).Tube(p+Vector3.up*(body*.25f),p+Vector3.up*(body*.72f),round+.0015f,round+.0015f,12);
            Batch(kind==0?toolRed:kind==1?gold:doorGreen).Tube(p+Vector3.up*(body*.42f),p+Vector3.up*(body*.55f),round+.003f,round+.003f,12);
        }

        void Bar()
        {
            for(int s=-1;s<=1;s+=2)
            {
                Solid(new(s*2.8f,1.2f,1.55f),new(3.43f,2.4f,2.76f));
                float x=s*2.8f;
                // Boarded back wall with uprights, a cornice and a plinth.
                Batch(oakDark).Box(new(x,1.4f,2.94f),new(3.54f,2.8f,.1f));
                for(int j=0;j<=14;j++)
                    foreach(int face in new[]{-1,1})
                        Batch(oakDark).Box(new(x-1.68f+j*.24f,1.4f,2.94f+face*.056f),new(.224f,2.7f,.014f+.006f*(j%2)));
                Batch(oak).Box(new(x,2.76f,2.94f),new(3.62f,.1f,.22f));
                foreach(int side in new[]{-1,1}) Batch(oak).Box(new(x+side*1.75f,1.4f,2.7f),new(.07f,2.8f,.5f));
                // Panelled counter with a brass foot rail.
                Batch(oakDark).Box(new(x,.64f,1.22f),new(3.4f,1,.62f));
                for(int j=0;j<4;j++)
                {
                    float at=x-1.275f+j*.85f;
                    foreach(int side in new[]{-1,1})
                    {
                        Batch(oak).Box(new(at+side*.37f,.66f,.9f),new(.07f,.86f,.035f));
                        Batch(oak).Box(new(at,.66f+side*.395f,.9f),new(.67f,.07f,.035f));
                    }
                }
                Batch(brassRail).Tube(new(x-1.65f,.24f,.79f),new(x+1.65f,.24f,.79f),.02f,.02f,10);
                Slats(oak,new(x,1.16f,1.22f),new(3.5f,.07f,.76f),4);
                Batch(brassRail).Tube(new(x,1.19f,1),new(x,1.56f,1),.045f,.04f,14);
                Batch(brassRail).Tube(new(x-.24f,1.56f,1),new(x+.24f,1.56f,1),.045f,.045f,14);
                for(int j=-1;j<=1;j++)
                {
                    Batch(brassRail).Tube(new(x+j*.16f,1.55f,.96f),new(x+j*.16f,1.47f,.87f),.014f,.011f,10);
                    Batch(j==0?oakDark:claret).Tube(new(x+j*.16f,1.6f,.98f),new(x+j*.16f,1.76f,.95f),.014f,.024f,10);
                }
                for(int row=0;row<3;row++)
                {
                    float y=1.22f+row*.43f;
                    Batch(oak).Box(new(x,y,2.65f),new(3.44f,.045f,.46f));
                    var rng=new System.Random(row*5+s+3);
                    for(int j=-8;j<=8;j++)
                    {
                        // A few were taken, or lie where they fell.
                        if(rng.Next(8)==0) continue;
                        var p=new Vector3(x+j*.195f+Between(rng,-.02f,.02f),y+.0225f,2.56f+Between(rng,-.05f,.08f));
                        int kind=rng.Next(3);
                        Bottle(p,kind==0?doorGlass:kind==1?amber:claret,Between(rng,.27f,.345f),Between(rng,.036f,.046f),kind);
                    }
                }
                foreach(float dx in new[]{-.86f,.86f})
                {
                    Batch(iron).Tube(new(x+dx,.05f,.42f),new(x+dx,.08f,.42f),.21f,.19f,16);
                    Batch(iron).Tube(new(x+dx,.08f,.42f),new(x+dx,.8f,.42f),.03f,.03f,12);
                    Batch(oakDark).Tube(new(x+dx,.79f,.42f),new(x+dx,.83f,.42f),.2f,.21f,16);
                    Batch(leather).Tube(new(x+dx,.83f,.42f),new(x+dx,.88f,.42f),.21f,.21f,16);
                    Batch(leather).Tube(new(x+dx,.88f,.42f),new(x+dx,.92f,.42f),.21f,.14f,16);
                    Batch(gold).Tube(new(x+dx,2.12f,.85f),new(x+dx,2.38f,.85f),.27f,.07f,16);
                    Batch(iron).Tube(new(x+dx,2.38f,.85f),new(x+dx,3,.85f),.012f,.012f);
                }
            }
        }
        readonly Material brassRail=Finish(new(.62f,.43f,.17f),"Graphite",.06f),
            doorGlass=Finish(new(.05f,.2f,.09f),"Graphite",.07f);

        // Drawers under a timber top, with a vice at the end nearest the lane.
        void Workbench(int s)
        {
            Solid(new(3.65f*s,.54f,5.5f),new(1.8f,1.04f,3.8f));
            Batch(slate).Box(new(3.68f*s,.54f,5.5f),new(1.74f,.92f,3.76f));
            Batch(iron).Box(new(3.72f*s,.05f,5.5f),new(1.66f,.1f,3.7f));
            Slats(oak,new(3.65f*s,1.085f,5.5f),new(1.9f,.09f,3.94f),7);
            for(int i=0;i<4;i++)
                for(int j=0;j<3;j++)
                {
                    var c=new Vector3(2.79f*s,.86f-j*.29f,4.09f+i*.94f);
                    Batch(i%2==0?liftPaint:toolRed).Box(c,new(.035f,.262f,.9f));
                    Batch(alloy).Box(c+new Vector3(-s*.035f,.07f,0),new(.022f,.022f,.44f));
                    Batch(wallPaint).Box(c+new Vector3(-s*.02f,-.03f,0),new(.006f,.05f,.13f));
                }
            var vice=new Vector3(3*s,1.13f,3.95f);
            Batch(liftPaint).Tube(vice,vice+Vector3.up*.09f,.12f,.08f,14);
            Batch(liftPaint).Box(vice+new Vector3(0,.16f,0),new(.3f,.15f,.13f));
            Batch(liftPaint).Box(vice+new Vector3(-s*.24f,.16f,0),new(.06f,.17f,.17f));
            Batch(alloy).Tube(vice+new Vector3(0,.13f,0),vice+new Vector3(-s*.4f,.13f,0),.017f,.017f);
            Batch(alloy).Tube(vice+new Vector3(-s*.39f,.02f,0),vice+new Vector3(-s*.39f,.24f,0),.009f,.009f);
        }

        // Perforated board with open-ended spanners, screwdrivers and hammers on their hooks.
        void ToolBoard(int s)
        {
            float wall=4.72f*s;
            Batch(pegboard).Box(new(wall,2.1f,5.5f),new(.03f,1.54f,3.8f));
            foreach(int end in new[]{-1,1})
            {
                Batch(oakDark).Box(new(wall,2.1f+end*.77f,5.5f),new(.05f,.05f,3.85f));
                Batch(oakDark).Box(new(wall,2.1f,5.5f+end*1.9f),new(.05f,1.54f,.05f));
            }
            var face=Vector3.left*s;
            float front=wall-s*.018f;
            for(int i=0;i<10;i++)
            {
                float z=3.8f+i*.2f,length=.17f+i*.022f,jaw=.026f+i*.0028f;
                var hook=new Vector3(front,2.68f,z);
                Batch(alloy).Box(hook-Vector3.up*(length/2+jaw)+face*.008f,new(.012f,length,jaw*.72f));
                Batch(alloy).Ring(hook,face,jaw,jaw*.55f,-60,240,.016f);
                Batch(alloy).Ring(hook-Vector3.up*(length+jaw*2),face,jaw,jaw*.55f,0,360,.016f);
                Batch(iron).Tube(hook+Vector3.up*jaw*.3f,hook+Vector3.up*jaw*.3f+face*.05f,.004f,.004f);
            }
            for(int i=0;i<9;i++)
            {
                var hook=new Vector3(front,2.02f,3.8f+i*.13f)+face*.022f;
                Batch(i%3==0?safetyYellow:i%3==1?toolRed:liftPaint).Tube(hook,hook+Vector3.up*.1f,.013f,.018f,10);
                Batch(alloy).Tube(hook,hook-Vector3.up*(.1f+i%4*.025f),.004f,.004f,6);
            }
            for(int i=0;i<3;i++)
            {
                var hook=new Vector3(front,2.6f,6.1f+i*.3f)+face*.03f;
                Batch(oak).Tube(hook,hook-Vector3.up*(.3f+i*.04f),.013f,.017f,10);
                Batch(iron).Box(hook+Vector3.up*.02f,new(.04f,.045f,.13f+i*.02f));
            }
            // A saw, and a coil of hose.
            Batch(alloy).Box(new Vector3(front,1.83f,6.45f)+face*.01f,new(.006f,.13f,.62f));
            Batch(oak).Box(new Vector3(front,1.83f,6.84f)+face*.014f,new(.026f,.15f,.15f));
            for(int i=0;i<3;i++)
                Batch(bikeTyre).Ring(new(front,1.72f,5.45f),face,.25f-i*.032f,.224f-i*.032f,0,360,.03f);
        }

        void SnackCounter()
        {
            Batch(red).Box(new(0,.59f,.69f),new(9.8f,1,.95f));
            Batch(stone).Box(new(0,1.12f,.69f),new(9.8f,.1f,1.1f));
            Batch(cream).Box(new(0,2.84f,0),new(10,.36f,.18f));
            foreach(int s in new[]{-1,1})
            {
                Batch(cream).Box(new(4.73f*s,1.5f,0),new(.54f,3,.18f));
                Batch(iron).Box(new(2.5f*s,1.93f,2.52f),new(3.8f,1.32f,.11f));
                Name(s<0?"FRIET   2,50\nSPECIAAL   3,50":"KROKET   2,25\nFRIKANDEL   2,25",2.5f*s,1.96f,2.43f,.048f);
                for(int j=0;j<4;j++)
                {
                    var p=new Vector3(s*(2.9f+.29f*j),1.17f,.56f);
                    Batch(j%2==0?gold:red).Tube(p,p+Vector3.up*.32f,.081f,.058f);
                    Batch(cream).Tube(p+Vector3.up*.32f,p+Vector3.up*.4f,.052f,.015f);
                }
                Batch(slate).Box(new(s*1.6f,1.38f,.62f),new(.65f,.43f,.25f));
                Batch(teal).Box(new(s*1.6f,1.4f,.48f),new(.57f,.31f,.04f));
            }
        }

        void Workshop()
        {
            foreach(int s in new[]{-1,1})
            {
                Solid(new(s*2.6f,1,1.72f),new(1.8f,2,1.16f));
                Batch(liftPaint).Box(new(s*1.33f,1.56f,1.42f),new(.23f,2.84f,.31f));
                Solid(new(s*1.33f,1.56f,1.42f),new(.23f,2.84f,.31f));
                Batch(safetyYellow).Box(new(s*1.59f,.87f,1.42f),new(.48f,.14f,.22f));
            }
            foreach(int s in new[]{-1,1})
            {
                // Base plate, bolts and hydraulic line of each lift post, and pads on the arms.
                Batch(liftPaint).Box(new(s*1.33f,.1f,1.42f),new(.5f,.05f,.56f));
                for(int i=0;i<4;i++)
                {
                    var bolt=new Vector3(s*1.33f+(i%2==0?-.2f:.2f),.12f,1.42f+(i<2?-.22f:.22f));
                    Batch(alloy).Tube(bolt,bolt+Vector3.up*.03f,.022f,.022f,6);
                }
                foreach(int face in new[]{-1,1})
                {
                    Batch(bikeTyre).Tube(new(s*1.41f,.2f,1.42f+face*.17f),new(s*1.41f,2.5f,1.42f+face*.17f),.014f,.014f);
                    Batch(alloyTrim).Box(new(s*1.33f,1.5f,1.42f+face*.157f),new(.06f,2.4f,.012f));
                }
                Batch(bikeTyre).Tube(new(s*1.72f,.94f,1.42f),new(s*1.72f,.98f,1.42f),.09f,.08f,14);
            }
            // Tool chest on castors with drawers on both long sides.
            Batch(toolRed).Box(new(-2.39f,1,1.78f),new(1.3f,1.56f,.58f));
            Batch(graphite).Box(new(-2.39f,1.8f,1.78f),new(1.36f,.05f,.66f));
            for(int i=0;i<7;i++)
                foreach(int side in new[]{-1,1})
                {
                    float high=i<2?.3f:.17f,y=i<2?.41f+i*.33f:.995f+(i-2)*.186f;
                    if(y>1.75f) continue;
                    Batch(toolRed).Box(new(-2.39f,y,1.78f+side*.3f),new(1.2f,high-.018f,.03f));
                    Batch(alloy).Box(new(-2.39f,y+high*.3f,1.78f+side*.325f),new(1.1f,.018f,.022f));
                }
            foreach(int side in new[]{-1,1})
                foreach(int end in new[]{-1,1})
                    Batch(bikeTyre).Tube(new(-2.39f+side*.5f-.025f,.14f,1.78f+end*.2f),new(-2.39f+side*.5f+.025f,.14f,1.78f+end*.2f),.075f,.075f,14);
            // Tyres with rounded shoulders and a groove, stacked by eye.
            for(int i=0;i<5;i++)
            {
                var c=new Vector3(2.36f+.025f*Mathf.Sin(i*2.3f),.08f+i*.25f,1.4f+.025f*Mathf.Cos(i*1.7f));
                void Hoop(float lo,float hi,float a,float b)=>Batch(bikeTyre).Tube(c+Vector3.up*lo,c+Vector3.up*hi,a,b,24);
                Hoop(0,.04f,.47f,.53f);
                Hoop(.04f,.115f,.54f,.54f);
                Hoop(.115f,.13f,.52f,.52f);
                Hoop(.13f,.205f,.54f,.54f);
                Hoop(.205f,.245f,.53f,.47f);
                if(i<4) continue;
                Batch(alloyTrim).Tube(c+Vector3.up*.2f,c+Vector3.up*.25f,.33f,.31f,24);
                Batch(iron).Tube(c+Vector3.up*.25f,c+Vector3.up*.256f,.24f,.24f,24);
                Batch(alloy).Tube(c+Vector3.up*.256f,c+Vector3.up*.268f,.08f,.07f,16);
            }
            Batch(liftPaint).Box(new(0,2.51f,1.42f),new(2.5f,.21f,.31f));
            Name("JOOSTEN",0,2.51f,1.25f,.044f);
        }

        void WaitingRoom()
        {
            Batch(tan).Box(new(-5.46f,1.5f,0),new(6.08f,3,.18f));
            Batch(tan).Box(new(3,.45f,0),new(11,.63f,.18f));
            Batch(tan).Box(new(8.13f,1.5f,0),new(.74f,3,.18f));
            Batch(cream).Box(new(-.74f,.79f,1),new(3.2f,1.16f,.74f));
            Batch(teal).Box(new(-.74f,1.18f,1),new(3.22f,.13f,.78f));
            Batch(iron).Box(new(-.74f,1.56f,1.16f),new(.64f,.41f,.1f));
            Batch(teal).Box(new(-.74f,2,2.78f),new(2.84f,.58f,.08f));
            Name("BALIE",-.74f,2,2.72f,.06f);
            for(int i=0;i<6;i++)
            {
                float x=1.55f+i*1.02f;
                Batch(teal).Box(new(x,.72f,1.54f),new(.78f,.11f,.68f));
                Batch(teal).Box(new(x,1.09f,1.83f),new(.78f,.76f,.11f));
                Batch(iron).Box(new(x,.43f,1.54f),new(.09f,.5f,.09f));
                if(i%2==0) Batch(i==2?blue:green).Box(new(x,2,2.78f),new(.92f,.65f,.06f));
            }
        }
    }
}
