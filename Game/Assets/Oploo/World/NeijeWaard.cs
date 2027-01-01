using UnityEngine;

public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        public void LogoPanel(Vector3 centre,float width)=>LogoPanel(centre,width,Quaternion.identity);
        public void LogoPanel(Vector3 centre,float width,Quaternion turn)
        {
            // Centre the square logo on the original 1280 by 669 artwork.
            var x=turn*Vector3.right*(width*.5f);
            var y=turn*Vector3.up*(width*.5f);
            Quad(centre-x-y,centre-x+y,centre+x+y,centre+x-y);
            uv[^4]=new(.29f,.08f);
            uv[^3]=new(.29f,.884f);
            uv[^2]=new(.71f,.884f);
            uv[^1]=new(.71f,.08f);
        }
    }

    internal sealed partial class SchoolRoute
    {
        readonly Material canvas=Finish(new(.195f,.198f,.224f),"Render",.33f),
            trim=Finish(new(.92f,.72f,.33f),"Graphite",.12f),
            logo=Finish(Color.white,"Graphite",.28f);

        void Terrace()
        {
            logo.SetTexture("_Print",Resources.Load<Texture2D>("Atlases/NeijeWaard"));
            logo.SetFloat("_Printed",1);
            Lamp(new(0,2.52f,-3.43f),7);
            Batch(iron).Box(new(0,4.35f,-.36f),new(1.14f,1.42f,.46f));
            Batch(logo).LogoPanel(new(0,4.48f,-.599f),1.01f);
            Name("SNACK & BAR",0,3.8f,-.61f,.019f);

            // Coral roller awning over the bar, sloping down to the wind screens.
            Batch(salmon).Box(new(0,2.99f,-1.92f),new(10.03f,0,0),new(0,.086f,0),new(0,.71f,3.92f));
            Batch(ivory).Box(new(0,2.6f,-3.9f),new(10.1f,.19f,.14f));
            Batch(iron).Box(new(0,3.36f,-.16f),new(10.06f,.14f,.22f));
            foreach(float x in new[]{-4.9f,-1.7f,1.7f,4.9f})
                Batch(iron).Tube(new(x,3.24f,0),new(x,2.56f,-3.86f),.035f,.035f);

            foreach(float x in new[]{-3.1f,3.1f,7.14f,11.02f})
            {
                var p=new Vector3(x,0,-2.76f);
                Block(iron,p+Vector3.up*.83f,new(1.76f,.095f,.88f));
                Batch(slate).Box(p+Vector3.up*.46f,new(.27f,.76f,.31f));
                Drinks(p+Vector3.up*.88f);
                for(int s=-1;s<=1;s+=2)
                {
                    for(int i=-1;i<=1;i+=2)
                    {
                        // One of the four was kicked over when everybody ran.
                        int number=(s+1)+(i+1)/2;
                        bool over=number==Mathf.RoundToInt(x*.9f+10)%4;
                        Chair(over?p+new Vector3(i*.72f,.38f,s*.88f):p+new Vector3(i*.49f,0,s*.9f),s,
                            over?Quaternion.Euler(0,s*i*9,i*90):Quaternion.identity);
                    }
                }
                Solid(p+Vector3.up*.45f,new(1.66f,.84f,2.31f));
                if(x>10) FallenParasol(p);
                else if(x>5) Parasol(p);
                else
                {
                    Block(forest,new(x,.43f,-4.98f),new(3.82f,.77f,.1f));
                    Block(clearGlass,new(x,1.17f,-4.98f),new(3.82f,.78f,.045f));
                    foreach(float dx in new[]{-1.91f,0,1.91f})
                        Lantern(x+dx,-4.98f);
                }
            }
            foreach(float x in new[]{-5.01f,5.01f,13.07f})
            {
                Block(forest,new(x,.43f,-3.52f),new(.1f,.77f,2.95f));
                Block(clearGlass,new(x,1.17f,-3.52f),new(.045f,.78f,2.95f));
                Lantern(x,-2.05f);
            }
            Lantern(13.07f,-4.98f);
            OpenFlag(-5.86f);
            OpenFlag(14.55f,true);
            Block(iron,new(4.66f,.91f,-5.43f),new(1.06f,1.52f,.14f));
            Batch(forest).Box(new(4.66f,.91f,-5.52f),new(.97f,1.43f,.04f));
            Batch(logo).LogoPanel(new(4.66f,1.32f,-5.56f),.49f);
            Sign(frame,new(4.66f,.89f,-5.56f),"WIJ ZIJN OPEN",.017f,new Color(1,.8f,.3f));
            Name("KOFFIE / THEE\n€ 1,50",4.66f,.55f,-5.56f,.021f);
            Batch(iron).Box(new(4.66f,.13f,-5.43f),new(1.19f,.16f,.53f));
            Bicycle(10.43f,-4.79f);
            Bicycle(12.32f,-4.53f);
            Bicycle(14.26f,-4.13f);
            Hedge(new(15.85f,1.09f,-2.7f),new(1.05f,2.15f,4.39f));
        }

        // Terrace lantern: a frosted glass between four bars, under a metal hood.
        void Lantern(float x,float z)
        {
            Vector3 At(float y)=>new(x,y,z);
            void Turn(Material m,float low,float high,float wide,float end,int sides=12)=>Batch(m).Tube(At(low),At(high),wide,end,sides);
            Turn(iron,.09f,.14f,.095f,.07f);
            Turn(forest,.14f,1.6f,.036f,.03f);
            Turn(iron,1.6f,1.66f,.045f,.1f);
            Turn(iron,1.66f,1.685f,.128f,.128f,16);
            Turn(warm,1.685f,1.95f,.078f,.09f,16);
            for(int i=0;i<4;i++)
            {
                var way=Quaternion.Euler(0,45+i*90,0)*Vector3.forward;
                Batch(iron).Tube(At(1.68f)+way*.112f,At(1.97f)+way*.126f,.0085f,.0085f,6);
            }
            for(int i=0;i<16;i++)
            {
                Vector3 Rim(int step)=>At(1.82f)+Quaternion.Euler(0,step*22.5f,0)*Vector3.forward*.119f;
                Batch(iron).Tube(Rim(i),Rim(i+1),.006f,.006f,5);
            }
            Turn(iron,1.965f,1.99f,.152f,.152f,16);
            Turn(iron,1.99f,2.07f,.148f,.045f,16);
            Turn(iron,2.07f,2.125f,.022f,.012f,8);
        }

        // `back` is the side of the backrest.
        void Chair(Vector3 foot,int back,Quaternion turn)
        {
            void Part(Material m,Vector3 centre,Vector3 size)
                =>Batch(m).Box(foot+turn*centre,turn*Vector3.right*size.x,turn*Vector3.up*size.y,turn*Vector3.forward*size.z);
            Part(canvas,new(0,.52f,0),new(.61f,.09f,.53f));
            Part(iron,new(0,.83f,back*.25f),new(.61f,.58f,.064f));
            for(int leg=-1;leg<=1;leg+=2) Part(iron,new(leg*.24f,.29f,0),new(.042f,.46f,.43f));
        }

        // Snapped above the table and folded over it.
        void FallenParasol(Vector3 p)
        {
            Batch(iron).Tube(p,p+Vector3.up*1.02f,.046f,.045f);
            Vector3 low=p+new Vector3(-.78f,1.02f,.17f),high=p+new Vector3(1.28f,1.16f,-.3f);
            Batch(iron).Tube(low-(high-low)*.12f,low,.043f,.043f);
            Batch(canvas).Tube(low,Vector3.Lerp(low,high,.72f),.19f,.13f,9);
            Batch(canvas).Tube(Vector3.Lerp(low,high,.72f),high,.13f,.03f,9);
            Batch(trim).Tube(Vector3.Lerp(low,high,.02f),Vector3.Lerp(low,high,.05f),.196f,.193f,9);
            // A corner of the cloth hangs down over the edge.
            Vector3 a=Vector3.Lerp(low,high,.02f)-Vector3.forward*.16f,b=Vector3.Lerp(low,high,.5f)-Vector3.forward*.14f,tip=p+new Vector3(-.42f,.42f,-.52f);
            Batch(canvas).Face(a,b,tip,tip,Vector3.back);
            Batch(canvas).Face(a,tip,tip,b,Vector3.forward);
        }

        void Parasol(Vector3 p)
        {
            Batch(iron).Tube(p,p+Vector3.up*3,.046f,.043f);
            var top=p+Vector3.up*3.12f;
            for(int j=0;j<4;j++)
            {
                var turn=Quaternion.Euler(0,90*j,0);
                var a=p+turn*new Vector3(-1.91f,2.54f,-1.91f);
                var b=p+turn*new Vector3(1.91f,2.54f,-1.91f);
                Batch(canvas).Face(a,b,top,top,Vector3.up);
                Batch(canvas).Face(a,top,top,b,Vector3.down);
                Batch(canvas).Box((a+b)*.5f-Vector3.up*.12f,b-a,Vector3.up*.25f,turn*Vector3.forward*.04f);
                Batch(trim).Box((a+b)*.5f-Vector3.up*.245f,b-a,Vector3.up*.034f,turn*Vector3.forward*.062f);
                Batch(iron).Tube(a,top,.019f,.019f);
                var text=Sign(frame,(a+b)*.5f+turn*new Vector3(0,-.116f,-.038f),"UIT LIEFDE VOOR BIER",.023f,Color.white);
                text.transform.localRotation=turn;
            }
        }

        void OpenFlag(float x,bool fallen=false)
        {
            var foot=new Vector3(x,.08f,-5.16f);
            // Blown over along the pavement, with its print to the sky.
            var turn=fallen?Quaternion.Euler(0,-7,0)*Quaternion.LookRotation(Vector3.down,Vector3.right):Quaternion.identity;
            if(fallen)
            {
                foot.y=.14f;
                Batch(iron).Box(foot+Vector3.up*.16f,turn*Vector3.right*.76f,turn*Vector3.up*.14f,turn*Vector3.forward*.54f);
                Solid(foot+Vector3.up*.16f,new(.16f,.54f,.76f));
            }
            else
            {
                Block(iron,foot+Vector3.up*.065f,new(.76f,.14f,.54f));
                Solid(foot+Vector3.up*1.78f,new(.12f,3.56f,.12f));
            }
            Batch(iron).Tube(foot,foot+turn*Vector3.up*3.69f,.04f,.019f);
            Batch(forest).Box(foot+turn*new Vector3(.35f,2.04f,0),turn*Vector3.right*.7f,turn*Vector3.up*3.21f,turn*Vector3.forward*.045f);
            Batch(logo).LogoPanel(foot+turn*new Vector3(.35f,3.25f,-.035f),.63f,turn);
            var text=Sign(frame,foot+turn*new Vector3(.35f,1.67f,-.041f),"WIJ ZIJN OPEN",.05f,new Color(1,.79f,.31f));
            text.fontStyle=FontStyle.Bold;
            text.transform.localRotation=turn*Quaternion.Euler(0,0,90);
        }
    }
}
