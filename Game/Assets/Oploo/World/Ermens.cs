using UnityEngine;

public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        // `left` and `right` are the parts of the poster that still hang there, from the bottom up.
        public void GroceryPanel(float x,int cell,float left=1,float right=1)
        {
            var p=new Vector3(x,.26f,-.175f);
            var w=Vector3.right*1.52f;
            var h=Vector3.up*1.58f;
            Quad(p,p+h*left,p+h*right+w,p+w);
            // Inset the UVs to keep adjacent photos out of the window edges.
            for(int i=0;i<4;i++)
                uv[uv.Count-4+i]=new((cell%3+(i<2?.012f:.988f))/3,(1-cell/3+(i==1?.988f*left:i==2?.988f*right:.012f))/2);
        }
    }

    internal sealed partial class SchoolRoute
    {
        const float ShopCentre=48;
        readonly Material burgundy=new(VillageSurface("MillBase")){color=new(.72f,.51f,.47f)};
        readonly Material darkTiles=new(VillageSurface("Slate")){
            mainTexture=Resources.Load<Texture2D>("HouseTiles"),
            mainTextureScale=Vector2.one,color=new(.38f,.37f,.38f)};

        void Ermens()
        {
            Frame("Bike Totaal Marc Ermens",LocalAlong(ShopCentre,-7.3f),-36.87f);
            Batch(pave).Box(new(1,.044f,-1.35f),new(21,.045f,2.83f));
            DisplayShell(17,4.7f,3.54f,burgundy);
            Batch(iron).Box(new(0,3.56f,2.32f),new(17.12f,.1f,4.82f));
            Batch(iron).Box(new(0,1.58f,2.79f),new(16.7f,2.83f,.1f));
            for(int i=-3;i<=3;i++)
            {
                float x=i*2.4f;
                Batch(burgundy).Box(new(x-1.2f,1.52f,0),new(.38f,3.04f,.36f));
                if(i==0)
                {
                    Batch(slate).Box(new(0,.1f,-.4f),new(2,.1f,1.05f));
                    Batch(iron).Box(new(0,1.54f,0),new(.055f,2.89f,.09f));
                    Batch(iron).Box(new(0,1.48f,.19f),new(1.45f,2.56f,.13f));
                }
                else BikeDisplay(x,i);
                Batch(clearGlass).Box(new(x,1.56f,.03f),new(2,2.82f,.022f));
                foreach(float s in new[]{-1f,1f})
                {
                    Batch(iron).Box(new(x+s*.99f,1.53f,0),new(.075f,2.95f,.14f));
                    Batch(iron).Box(new(x,1.55f+s*1.39f,0),new(2,.092f,.15f));
                }
                if(Mathf.Abs(i)==1 || i==3)
                    Batch(alloyTrim).Ring(new(x,1.61f,-.024f),Vector3.back,.51f,.47f,0,360,.012f);
                Batch(warm).Box(new(x,2.94f,.7f),new(.38f,.05f,.12f));
            }
            Batch(burgundy).Box(new(8.4f,1.52f,0),new(.38f,3.04f,.36f));
            Batch(iron).Box(new(0,3.26f,-.32f),new(4.66f,.73f,.53f));
            Batch(gold).Ring(new(-1.85f,3.26f,-.6f),Vector3.back,.225f,.189f,0,360,.026f);
            Batch(gold).Box(new(-1.85f,3.31f,-.61f),new(.2f,.032f,.018f));
            foreach(int s in new[]{-1,1})
                Batch(gold).Tube(new(-1.85f,3.16f,-.61f),new(-1.85f+.076f*s,3.27f,-.61f),.015f,.015f);
            Batch(gold).Box(new(-.48f,3.26f,-.6f),new(.018f,.41f,.024f));
            Name("BIKE\nTotaal",-1.1f,3.26f,-.61f,.036f);
            Name("MARC ERMENS",.89f,3.26f,-.61f,.039f);
            Name("4A",1.19f,1.48f,-.2f,.034f);
            Lamp(new(0,2.8f,-.85f),7);

            // The tiled roof runs parallel to the street, with a cross gable above the corner.
            Solid(new(5.48f,4.43f,2.36f),new(6.04f,1.66f,4.72f));
            Batch(burgundy).Box(new(5.48f,5.24f,2.36f),new(6.27f,.095f,5.02f));
            Batch(iron).Box(new(8.57f,5.25f,2.36f),new(.16f,.12f,5.06f));
            Batch(iron).Tube(new(8.58f,0,4.59f),new(8.58f,5.28f,4.59f),.062f,.062f);
            Batch(burgundy).Box(new(5.48f,4.42f,2.36f),new(6.04f,1.64f,4.72f));
            foreach(int s in new[]{-1,1})
            {
                var eave=new Vector3(5.48f+s*3.13f,5.25f,-.12f);
                var top=new Vector3(5.48f,7.63f,-.12f);
                var span=Vector3.forward*5;
                Batch(darkTiles).Slope(eave,eave+span,top+span,top);
                Batch(burgundy).Tube(eave,top,.09f,.09f);
                Window(5.48f+s*1.83f,4.22f,.7f,.91f);
                Batch(burgundy).Face(eave,top,top+Vector3.down*2.4f,top+Vector3.down*2.4f,Vector3.back);
                var rear=eave+span;
                Batch(burgundy).Face(rear,top+span,top+span+Vector3.down*2.4f,top+span+Vector3.down*2.4f,Vector3.forward);
            }
            Window(5.48f,4.54f,.91f,1.45f);
            Batch(cream).Ring(new(5.48f,6.42f,-.15f),Vector3.back,.27f,.21f,0,360,.05f);
            Batch(panes).Tube(new(5.48f,6.42f,-.16f),new(5.48f,6.42f,-.1f),.21f,.21f,16);
            Batch(burgundy).Box(new(2.98f,6.01f,3.48f),new(.43f,2.52f,.45f));

            // Small tiled dormer over the double garage, facing Deken Schmerlingstraat.
            Batch(burgundy).Box(new(7.84f,5.98f,3.34f),new(1.47f,1.56f,1.86f));
            Glazing(new(8.58f,6.12f,3.34f),Vector3.right,.81f,.81f);
            for(int s=-1;s<=1;s+=2)
            {
                var a=new Vector3(8.74f,6.75f,3.34f+s*1.04f);
                var b=new Vector3(8.74f,7.36f,3.34f);
                Batch(darkTiles).Slope(a,a+Vector3.left*2,b+Vector3.left*2,b);
                // Set the gable on the dormer wall and box in the projecting tile edges.
                var inset=Vector3.left*.16f;
                var sill=b-Vector3.up*.63f;
                Batch(burgundy).Face(a+inset,b+inset,sill+inset,sill+inset,Vector3.right);
                Batch(iron).Box((a+b)*.5f+inset*.5f,Vector3.right*.22f,Vector3.up*.09f,b-a);
                Batch(iron).Box(a+Vector3.left, new(2,.1f,.26f));
            }
            // The side wall faces the garden. Two roller shutters sit under the upstairs windows.
            foreach(float z in new[]{1.25f,3.45f})
            {
                Batch(iron).Box(new(8.53f,1.39f,z),new(.1f,2.66f,2.07f));
                for(int j=0;j<20;j++)
                    Batch(slate).Box(new(8.59f,.18f+.122f*j,z),new(.056f,.112f,1.85f));
                Glazing(new(8.5f,4.23f,z),Vector3.right,.78f,.98f);
            }
            Batch(pave).Box(new(10.82f,.043f,2.4f),new(4.62f,.046f,4.8f));
            Beech(new(13.42f,.64f,3.29f),.52f,1.22f,3.04f);
            Beech(new(11.63f,.64f,4.49f),3.12f,1.22f,.56f);
            Batch(lawn).Box(new(11.88f,.075f,3.18f),new(2.64f,.026f,2.43f));
            Planting(new(12.81f,.104f,3.43f),.58f,1.47f,172);
            Planting(new(11.57f,.104f,3.91f),1.9f,.46f,173);
            Flowers(11.82f,.16f,2.16f,2.41f);
            // Glass return and masonry end pier beside the courtyard.
            Block(burgundy,new(10.85f,1.61f,-.05f),new(.36f,3.22f,2.26f));
            Block(clearGlass,new(9.6f,1.61f,-1.14f),new(2.12f,3.22f,.05f));
            Batch(iron).Box(new(9.61f,3.23f,-.04f),new(2.86f,.18f,2.43f));
            Batch(iron).Box(new(9.6f,1.56f,-1.18f),new(.056f,3.12f,.05f));
            Block(burgundy,new(9.6f,1.58f,1.01f),new(2.2f,3.16f,.18f));
            Batch(iron).Box(new(9.6f,.1f,-.06f),new(2.2f,.17f,2.1f));
            Bicycle(9.55f,-.59f);
            Block(rust,new(10.03f,.83f,-1.89f),new(1.86f,.085f,.54f));
            foreach(int s in new[]{-1,1})
            {
                Block(rust,new(10.03f,.49f,-1.89f+.52f*s),new(1.86f,.078f,.25f));
                foreach(float x in new[]{9.39f,10.67f})
                    Batch(oakDark).Box(new(x,.43f,-1.89f+.33f*s),Vector3.right*.094f,new Vector3(0,.76f,-.53f*s),Vector3.forward*.09f);
            }

            for(int i=-6;i<=6;i++)
            {
                var p=new Vector3(i*1.34f,.06f,-2.61f);
                if(i==0) continue;
                Batch(slate).Tube(p,p+Vector3.up*.12f,.154f,.113f);
                Batch(slate).Tube(p+Vector3.up*.12f,p+Vector3.up*.68f,.113f,.087f);
                Batch(slate).Tube(p+Vector3.up*.68f,p+Vector3.up*.744f,.087f,.028f);
                Solid(p+Vector3.up*.35f,new(.22f,.7f,.22f));
            }
            Frame("Ermens shop roof",LocalAlong(ShopCentre+3,-7.3f),-36.87f);
            Roof(11,4.7f,3.61f,darkTiles,2.18f);
            for(int j=0;j<6;j++)
            {
                float x=j<2?-1.57f-.56f*j:4.19f+.62f*(j-2);
                Frame("Ermens city bike",LocalAlong(ShopCentre-x,-5.94f),-36.87f+(j<2?60:119)+j*2);
                Bicycle(0,.018f*j);
            }
        }

        void SuperWindows()
        {
            Building(21,9,3.7f,burgundy,true);
            var prints=new Material(VillageSurface("Slate")){
                mainTexture=Resources.Load<Texture2D>("SuperPlusGroceries"),
                mainTextureScale=Vector2.one,color=new(.60f,.55f,.48f)};
            prints.DisableKeyword("_NORMALMAP");
            // Six photographic panels below the glass, with shop shelving visible above.
            for(int i=0;i<6;i++)
            {
                float x=.51f+i*1.52f;
                // Two were torn by the people who climbed in.
                Batch(prints).GroceryPanel(x,i,i==4?.34f:1,i==1?.22f:i==4?.81f:1);
                Batch(clearGlass).Box(new(x+.76f,2.4f,0),new(1.51f,1.14f,.023f));
                Batch(cream).Box(new(x,1.61f,-.2f),new(.075f,2.78f,.09f));
                Batch(cream).Box(new(x+.76f,.24f,-.2f),new(1.52f,.09f,.12f));
            }
            Batch(cream).Box(new(9.63f,1.61f,-.2f),new(.09f,2.78f,.09f));
            for(int i=0;i<5;i++)
            {
                float y=.43f+.49f*i;
                Batch(iron).Box(new(0,y,2.31f),new(20,.07f,.88f));
                // Only what nobody wanted is still there, pulled out of line.
                for(int j=-39;j<=39;j++)
                {
                    float luck=Mathf.Repeat(Mathf.Sin(j*12.9898f+i*78.233f)*437.585f,1);
                    if(luck>.2f) continue;
                    Batch(((j+40)/4+i)%3==0?rust:((j+40)/4+i)%3==1?cream:green)
                        .Box(new(j*.25f,y+.2f,2.08f+luck*.9f),new(.223f,.33f,.28f));
                }
            }
            Batch(burgundy).Box(new(-7.98f,1.51f,0),new(5,3.02f,.3f));
            for(int i=0;i<3;i++)
            {
                float x=-9.56f+i*1.56f;
                Batch(cream).Box(new(x,1.85f,-.2f),new(.99f,1.32f,.11f));
                Batch(green).Box(new(x,1.82f,-.27f),new(.88f,1.16f,.03f));
                Name("ACTIE",x,2.16f,-.3f,.04f);
                Name(i==0?"1,99":i==1?"2,49":"1,59",x,1.68f,-.3f,.062f);
            }
            Batch(clearGlass).Box(new(-2.51f,1.59f,0),new(5.93f,2.83f,.03f));
            Batch(slate).Box(new(-1.22f,1.51f,.21f),new(1.43f,2.76f,.07f));
            Batch(cream).Box(new(-4.18f,.55f,-.11f),new(2.62f,.6f,.15f));
            Sign(frame,new(-4.19f,.55f,-.21f),"pluk de dag",.052f,new Color(.73f,.08f,.06f));
            foreach(float x in new[]{-5.5f,-4.18f,-2.83f,-1.92f,-.48f,.44f})
                Batch(cream).Box(new(x,1.56f,-.12f),new(.11f,2.92f,.12f));
            Batch(iron).Box(new(-1.2f,2.91f,-.24f),new(3.42f,.18f,.47f));
            Batch(slate).Box(new(-1.2f,.11f,-.37f),new(2.96f,.09f,.94f));
            // Parking bays, worn through where the tyres cross them.
            for(int i=-4;i<=4;i++)
                foreach(var (z,length) in new[]{(-2.22f,1.1f),(-3.62f,1.25f),(-5.0f,.9f)})
                    Batch(stone).Box(new(i*2.2f,.0745f,z+.07f*(i%3)),new(.085f,.004f,length-.09f*((i+5)%3)));
            foreach(float x in new[]{-8.94f,-4.4f,.42f,4.87f,9.1f})
                Block(iron,new(x,1.55f,-1.12f),new(.076f,3.1f,.076f));
            // Five painted panels on a steel frame. One is gone, and one hangs from its left end.
            Batch(iron).Box(new(0,3.33f,-.54f),new(21.2f,.56f,1.16f));
            for(int i=1;i<4;i++) Batch(red).Box(new(-8.52f+i*4.26f,3.33f,-1.17f),new(4.235f,.64f,.1f));
            Batch(red).Box(new(-10.63f,3.33f,-.58f),new(.06f,.64f,1.26f));
            var hang=Quaternion.Euler(0,-2,-12);
            Batch(red).Box(new Vector3(6.42f,3.42f,-1.2f)+hang*Vector3.right*2.12f,hang*Vector3.right*4.235f,hang*Vector3.up*.64f,hang*Vector3.forward*.07f);
            Batch(cream).Box(new(-1.2f,3.33f,-1.26f),new(3.2f,.74f,.12f));
            Sign(frame,new(-1.2f,3.33f,-1.34f),"Super",.111f,Color.red).fontStyle=FontStyle.BoldAndItalic;
            Sign(frame,new(-.09f,3.33f,-1.34f),"+",.12f,new Color(.05f,.25f,.31f));
            var cart=Batch(green);
            cart.Tube(new(-2.66f,3.51f,-1.34f),new(-2.51f,3.22f,-1.34f),.022f,.022f);
            for(int i=0;i<3;i++)
                cart.Box(new(-2.37f,3.24f+i*.073f,-1.34f),new(.39f,.026f,.022f));
            for(int i=0;i<4;i++)
                cart.Box(new(-2.54f+i*.12f,3.31f,-1.34f),new(.025f,.18f,.022f));
            foreach(float x in new[]{-2.49f,-2.25f})
                cart.Ring(new(x,3.15f,-1.34f),Vector3.back,.049f,.024f,0,360,.02f);
            Lamp(new(-1.2f,2.68f,1.16f),4);
        }
    }
}
