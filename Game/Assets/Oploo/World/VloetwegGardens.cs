using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        void Park(float x,float z,float yaw,Color paint,bool van=false,float scale=1,bool abandoned=false)
        {
            int seed=Mathf.Abs(Mathf.RoundToInt(x*11+z*17));
            var body=Group(frame,van?"Delivery van":"Parked car",new(x,.077f,z));
            body.localRotation=Quaternion.Euler(0,yaw,0);
            body.localScale=Vector3.one*scale;
            var model=WreckModel(van?"van":"car",seed);
            var finish=new Material(Resources.Load<Shader>("OplooWreck"));
            finish.SetColor("_Colour",paint);
            finish.SetFloat("_Rust",abandoned?.9f:.35f+.07f*(seed%4));
            finish.SetFloat("_Seed",x+z);
            finish.SetTexture("_Clouds",LookClouds());
            Renderer Model(string name,Mesh mesh,UnityEngine.Rendering.ShadowCastingMode shadows)
            {
                var node=Group(body,name,Vector3.zero).gameObject;
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var painter=node.AddComponent<MeshRenderer>();
                painter.sharedMaterial=finish;
                painter.shadowCastingMode=shadows;
                return painter;
            }
            // The same as the wrecks in the village: a simple model from a distance, which also casts the shadow.
            var simple=WreckModel(van?"van_far":"car_far",seed);
            var levels=body.gameObject.AddComponent<LODGroup>();
            levels.SetLODs(new[]{new LOD(.4f,new[]{Model("Near",model,UnityEngine.Rendering.ShadowCastingMode.Off)}),
                new LOD(.012f,new[]{Model("Far",simple,UnityEngine.Rendering.ShadowCastingMode.Off)})});
            Model("Shadow",simple,UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
            levels.RecalculateBounds();
            var box=body.gameObject.AddComponent<BoxCollider>();
            box.center=model.bounds.center;
            box.size=Vector3.Scale(model.bounds.size,new(.86f,.94f,.97f));
        }

        void Glazing(Vector3 at,Vector3 normal,float width,float height)
        {
            windows.Add((frame.TransformPoint(at+normal*.055f),frame.TransformDirection(normal),width,height,2));
            Vector3 across=Vector3.Cross(Vector3.up,normal);
            Batch(iron).Box(at,across*(width+.08f),Vector3.up*(height+.1f),normal*.09f);
            Batch(stone).Box(at-Vector3.up*(height/2+.065f)+normal*.12f,
                across*(width+.24f),Vector3.up*.12f,normal*.32f);
        }

        void Home(int number,float depth)
        {
            int side=number%2==0?1:-1;
            var paint=number%3==0?green:side>0?blue:rust;
            Batch(paint).Box(new(0,1.12f,-.27f),new(1.09f,2.18f,.15f));
            Batch(panes).Box(new(0,1.65f,-.36f),new(.68f,.71f,.05f));
            Batch(gold).Box(new(0,.92f,-.36f),new(.38f,.072f,.07f));
            Batch(gold).Box(new(.41f,1.09f,-.38f),new(.042f,.22f,.08f));
            Batch(cream).Box(new(0,2.86f,-.51f),new(2.16f,.16f,1.2f));
            Batch(slate).Box(new(.92f,1.59f,-.07f),new(.39f,.35f,.13f));
            Name((number+2).ToString(),.92f,1.59f,-.15f,.037f);
            Flowers(3.35f*side,.49f,-.36f,2.2f);
            for(int s=-1;s<=1;s+=2)
            {
                Glazing(new(5.5f*s,6.53f,depth/2),Vector3.right*s,.83f,.96f);
                Batch(cream).Box(new(5.5f*s,3.01f,depth/2),new(.12f,.15f,depth));
                Batch(iron).Box(new(5.27f*s,2.8f,depth+.07f),new(.11f,5.6f,.13f));
            }
            if(depth<10) Batch(brick).Box(new(-3.9f*side,7.89f,depth*.5f),new(.82f,2.52f,.82f));
            // Roof rises three metres from the eaves to the ridge.
            var slope=new Vector3(0,3,depth/2+.38f);
            var normal=Vector3.Cross(Vector3.right,slope).normalized;
            for(int i=-2;i<=2;i++)
            {
                var at=new Vector3(i*1.16f,5.6f,-.38f)+slope*.49f-normal*.09f;
                if(number%3==1 && i!=0) continue;
                Batch(stone).Box(at,Vector3.right*1.13f,-normal*.11f,slope*.46f);
                Batch(panes).Box(at-normal*.067f,Vector3.right*1.04f,-normal*.05f,slope*.44f);
                if(number%3!=1)
                    for(int j=-1;j<=1;j++) Batch(slate).Box(at-normal*.1f+slope*(.11f*j),Vector3.right*1.04f,-normal*.02f,slope*.005f);
            }
        }

        void Neighbourhood()
        {
            Frame("Vloetweg garden house",LocalAlong(104,-10),-36.87f);
            Building(11,8,5.6f,cream);
            Roof(11,8,5.6f,slate);
            Home(28,8);
            for(int j=-1;j<=1;j++)
            {
                Window(j*3.35f,4.24f,1.64f,1.5f);
                if(j!=0) Window(j*3.35f,1.46f,2.44f,1.67f);
            }
            Batch(pave).Box(new(0,.04f,-2.36f),new(1.66f,.04f,4.72f));
            Batch(pave).Box(new(7.5f,.052f,.68f),new(3.4f,.05f,10.6f));
            Park(7.52f,.7f,180,new(.13f,.14f,.15f));
            for(int s=-1;s<=1;s+=2)
            {
                Hedge(new(s*3.46f,.51f,-3.3f),new(4.36f,.98f,.7f));
                Tree(s*10.6f,-2);
            }
            Frame("Garage forecourt",LocalAlong(101,17),143.13f);
            Park(-2.87f,-4,180,new(.83f,.83f,.8f),true);
            Frame("Vloetweg back gardens",LocalStart,143.13f);
            foreach(float x in new[]{30f,46f,69f,81f,117f})
            {
                float z=x==69?29:25;
                if(x==69)
                {
                    Fence(x-3.25f,z,3.5f);
                    Fence(x+3.25f,z,3.5f);
                }
                else
                {
                    Fence(x,z,10);
                    // The side towards the neighbour. The other side is open.
                    Fence(x+5,z-2.25f,4.4f,true);
                }
                Shed(x==69?65.6f:x-2,z-2.37f);
                Tree(x+3.5f,z-2);
            }
            foreach(float x in new[]{25f,41f,122f,149f})
            {
                Hedge(new(x,.58f,7.17f),new(4.4f,1.14f,.72f));
                Flowers(x,.2f,6.48f,3.24f);
            }
            // The lane turns at the back gate, then follows the gap between houses.
            Batch(pave).Box(new(118,.03f,-9.5f),new(1.82f,.028f,8.2f));
            Frame("School lane gardens",Vector3.zero);
            foreach(float x in new[]{-169f,-184f,-199f,-214f,-229f})
            {
                Fence(x,-180,11);
                Tree(x+4,-181.7f);
            }
            // Leave passages between the plots and both ends of the school path.
            Batch(pave).Box(new(-222,.029f,-240.6f),new(1.82f,.028f,19.2f));
            Fence(-218,-236,4);
            Fence(-224.6f,-246,2.4f);
            Tree(-219,-243);
            Batch(pave).Box(new(-213,.029f,-232.3f),new(16.2f,.028f,1.82f));
            Batch(pave).Box(new(-204,.029f,-221f),new(1.82f,.028f,24.4f));
            Shed(-239,-262);
            Fence(-240,-266,7);
            Tree(-243,-272);
            Tree(-235,-265);
            Tree(-213,-302);
            for(int i=0;i<8;i++)
            {
                Tree(-276,-163-i*17);
                Tree(-126-i*17,-306);
            }
            // Stagger the allotment entrances so neither end of the field overlooks
            // the entire lane. Leave room to run around both ends of each hedge.
            foreach(var (x,z,side) in new[]{(-131f,-231f,1),(-140f,-246f,-1),(-152f,-258f,1)})
            {
                Fence(x,z,10);
                Hedge(new(x,.93f,z-.72f),new(9.8f,1.86f,1.12f));
                Hedge(new(x+side*4.4f,.78f,z-4.9f),new(1.02f,1.56f,7.3f));
                Tree(x-side*3.8f,z-3.1f);
                Tree(x+side*4.3f,z-10.1f);
                Shed(x+side*.85f,z-4.35f);
                Batch(pave).Box(new(x+side*1.81f,.029f,z-7.9f),new(1.5f,.03f,3.8f));
            }
            // Frame the junction from the north without closing the branch road.
            foreach(float x in new[]{-154f,-146f,-137f})
            {
                Tree(x,-180);
                Fence(x,-177.5f,6);
                Hedge(new(x,.92f,-176.6f),new(6.6f,1.84f,1.22f));
            }
            // Kitchen gardens and a small orchard on the field side of the shops.
            // Leave a walkable strip on both sides of each row.
            for(int i=0;i<3;i++)
            {
                float x=-133-i*12;
                float z=-265-i*5;
                Shed(x,z);
                // One plot beside the next: closed at the back and on one side.
                Fence(x-.5f,z+3,9);
                Fence(x-5,z-1.6f,9,true);
                for(int j=0;j<3;j++)
                {
                    float bed=x-3+j*3;
                    KitchenBed(bed,z-6,i*3+j);
                    if(j!=1) Tree(bed,z-13);
                }
            }
            Batch(lawn).Box(new(-316,-.54f,-240),new(72,1,208));
            Batch(lawn).Box(new(-180,-.54f,-345),new(200,1,70));
            // Distant farm roofs beyond the flight boundary break up the horizon. Their fronts look at the village.
            for(int i=0;i<7;i++)
            {
                Backdrop(-298-i%3*5,-164-i*22,-90+(i*37%23-11),i);
                Backdrop(-115-i*24,-330-i%2*7,180+(i*29%25-12),i+1);
            }
        }

        void Backdrop(float x,float z,float yaw,int variation)
        {
            Frame("Outlying farm",new(x,0,z),yaw);
            float width=12+variation%3*3, height=4+variation%2*1.6f;
            Batch(variation%3==0?tan:brick).Box(new(0,height/2,5),new(width,height,10));
            Roof(width,10,height,variation%2==0?slate:clay);
            for(int j=-2;j<=2;j++)
                Batch(panes).Box(new(j*2.35f,1.72f,-.05f),new(1.22f,1.65f,.14f));
        }
    }
}
