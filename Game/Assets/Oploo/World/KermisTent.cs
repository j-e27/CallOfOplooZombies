using UnityEngine;
using Hue=FairKit.Hue;
using Coat=FairKit.Coat;

// The white party tent on the street side of the kermis, with its bar.
public sealed partial class WatchView
{
    // A timber ticket office on the grass south of the food truck, open on two sides.
    void TicketOffice(Transform root,Material wood,Material steel)
    {
        void Panel(Hue colour,float x,float y,float z,float w,float h,float d)
        {
            fair.Box(colour,V(x,y,z),V(w,h,d));
            FairBlock(x,y,z,w,h,d);
        }
        KeepOff(6.7f,2.65f,0,3.5f,5);
        FairBlock(6.7f,2.72f,0,3.7f,.18f,5.3f);
        Panel(Hue.Teal,5.05f,1.32f,.92f,.1f,2.64f,3.15f);
        Panel(Hue.Teal,5.05f,1.32f,-2.36f,.1f,2.64f,.28f);
        fair.Box(Hue.Cream,V(5.05f,2.45f,-1.45f),V(.1f,.4f,1.6f));
        fair.Box(Hue.Dark,V(6.7f,.03f,0),V(3.4f,.06f,5));
        fair.Box(Hue.Maroon,V(6.7f,2.72f,0),V(3.7f,.18f,5.3f));
        for(int i=0;i<14;i++)
            fair.Box(Hue.Wood,V(5.13f+i*.24f,.064f,0),V(.231f,.018f,4.94f));
        Panel(Hue.Teal,6.7f,1.32f,-2.45f,3.4f,2.64f,.1f);
        Panel(Hue.Teal,5.45f,1.32f,2.45f,.9f,2.64f,.1f);
        Panel(Hue.Teal,8,1.32f,2.45f,.8f,2.64f,.1f);
        Panel(Hue.Navy,8.35f,.49f,0,.1f,.98f,5);
        Panel(Hue.Teal,8.35f,2.38f,0,.1f,.52f,5);
        foreach(int sign in new[]{-1,1})
            Panel(Hue.Teal,8.35f,1.55f,sign*2,.1f,1.14f,1);
        var glass=Resources.Load<Material>("Arms/Glass");
        for(int i=0;i<3;i++)
        {
            var pane=Fragile(root,"Ticket window",V(8.35f,1.55f,i-1),V(.045f,1.13f,.96f));
            Shape(pane,"Glass",Vector3.zero,V(.025f,1.13f,.96f),glass);
            foreach(float y in new[]{-.53f,.53f}) Shape(pane,"Trim",V(0,y,0),V(.06f,.045f,.98f),steel);
        }
        for(int i=0;i<=3;i++) fair.Box(Hue.Cream,V(8.35f,1.55f,i-1.5f),V(.11f,1.15f,.05f));
        fair.Box(Hue.Cream,V(8.33f,1,0),V(.5f,.07f,3.3f));
        fair.Box(Hue.Navy,V(6.7f,2.44f,-2.53f),V(3,.45f,.05f));
        Sign(root,V(6.7f,2.44f,-2.57f),"K A S S A",.035f,Color.white);
        fair.Bulbs(Hue.Amber,V(5,2.62f,-2.65f),V(8.44f,2.62f,-2.65f),.18f,.05f);
        FairLamp("Ticket counter",V(6.7f,2.36f,0),new Color(1,.68f,.36f),4,3);
        // A low breakable rail along the queue, away from both exits.
        for(int i=0;i<2;i++)
        {
            var rail=Fragile(root,"Queue fence",V(9.5f,.53f,i*1.6f-.8f),V(.13f,1.06f,1.55f));
            foreach(int side in new[]{-1,1})
            {
                Shape(rail,"Post",V(0,0,.71f*side),V(.105f,1.06f,.105f),wood);
                Shape(rail,"Board",V(0,.19f*side,0),V(.085f,.13f,1.55f),wood);
            }
        }
        Panel(Hue.Wood,5.3f,.55f,.86f,.55f,1.1f,2.1f);
        for(int i=0;i<4;i++)
        {
            var tin=Fragile(root,"Ticket roll",V(5.3f,1.2f,.15f+i*.42f),V(.18f,.2f,.18f));
            Shape(tin,"Roll",Vector3.zero,V(.18f,.1f,.18f),steel,PrimitiveType.Cylinder);
        }
    }

    void BuildTent(Material wood,Material rail)
    {
        // Face the diagonal street from the Kom Thai side of the crossing.
        var root=Attraction("Kermis Oploo / feesttent",-9.85f,-68.35f,107);
        FairBlock(0,1.35f,2.45f,10,2.7f,.1f);
        KeepOff(0,2.7f,0,10.1f,5.1f);
        FairBlock(4.95f,1.35f,0,.1f,2.7f,5);
        foreach(int s in new[]{-1,1}) FairBlock(3*s,1.35f,-2.46f,4,2.7f,.1f);
        EmergencyExit(root,wood,rail);

        // Laid boards on a low frame.
        fair.Box(Hue.Brown,V(0,.03f,0),V(10,.06f,5));
        for(int i=0;i<20;i++) fair.Box(i%3==0?Hue.Wood:Hue.Plank,V(-4.75f+i*.5f,.066f,0),V(.48f,.028f,4.96f));

        // Walls of white canvas between aluminium posts.
        void Wall(float x,float z,float w,float d)=>fair.Box(Hue.White,V(x,1.35f,z),V(w,2.7f,d),Coat.Cloth);
        Wall(0,2.45f,10,.1f);
        Wall(4.95f,0,.1f,5);
        foreach(int s in new[]{-1,1})
        {
            Wall(-4.95f,1.75f*s,.1f,1.5f);
            // Welded skirt, header and seams around four clear vinyl panels.
            fair.Box(Hue.White,V(3*s,.29f,-2.46f),V(4,.58f,.1f),Coat.Cloth);
            fair.Box(Hue.White,V(3*s,2.5f,-2.46f),V(4,.4f,.1f),Coat.Cloth);
            for(int j=1;j<=5;j+=2)
                fair.Box(Hue.White,V((j==1?1.085f:j==5?4.915f:j)*s,1.44f,-2.46f),V(j==3?.34f:.17f,1.72f,.1f),Coat.Cloth);
        }
        fair.Box(Hue.White,V(-4.95f,2.49f,0),V(.1f,.42f,2),Coat.Cloth);
        var vinyl=new Material(Resources.Load<Material>("Arms/Glass")){color=new Color(.64f,.78f,.84f,.24f)};
        const float eave=2.7f,ridge=3.72f,half=2.56f;
        for(int i=0;i<=5;i++)
        {
            float x=-5+2*i;
            foreach(int s in new[]{-1,1})
            {
                if(i!=2 && i!=3 || s==1) fair.Box(Hue.Silver,V(x,1.35f,s*2.53f),V(.09f,2.7f,.07f));
                fair.Box(Hue.Steel,V(x,.02f,s*2.6f),V(.26f,.04f,.24f));
                // Rafters under the roof, and the seam on top of it.
                fair.Rod(Hue.Silver,V(x*.985f,eave-.02f,s*2.44f),V(x*.985f,ridge-.09f,0),.035f,-1,6);
                fair.Rod(Hue.White,V(x,eave+.03f,s*half),V(x,ridge+.02f,0),.025f,-1,5,Coat.Cloth);
            }
            if(i>0 && i<5) fair.Rod(Hue.Silver,V(x,eave,-2.4f),V(x,eave,2.4f),.025f,-1,6);
        }
        foreach(int s in new[]{-1,1})
        {
            var roof=Group(root,"Canvas roof",V(0,(ridge+eave)*.5f,s*half*.5f));
            roof.localRotation=Quaternion.Euler(s*Mathf.Atan2(ridge-eave,half)*Mathf.Rad2Deg,0,0);
            roof.gameObject.AddComponent<BoxCollider>().size=V(10,.12f,Mathf.Sqrt(half*half+(ridge-eave)*(ridge-eave))+.06f);
            // Every bay of the roof sags a little between the rafters.
            for(int i=0;i<5;i++)
                for(int j=0;j<4;j++)
                {
                    Vector3 Roof(float u,float v)
                    {
                        float dip=.05f*Mathf.Sin(u*Mathf.PI)*Mathf.Sin(v*Mathf.PI);
                        return V(-5+2*(i+u),Mathf.Lerp(eave,ridge,v)-dip,s*Mathf.Lerp(half,0,v));
                    }
                    for(int k=0;k<4;k++)
                        fair.Cloth(Hue.White,Roof(k*.25f,j*.25f),Roof((k+1)*.25f,j*.25f),Roof((k+1)*.25f,(j+1)*.25f),Roof(k*.25f,(j+1)*.25f));
                }
            // Scalloped edge along the gutter.
            for(int i=0;i<40;i++)
            {
                float x=-5+i*.25f,z=s*(half+.005f);
                fair.Cloth(Hue.White,V(x,eave-.12f,z),V(x+.25f,eave-.12f,z),V(x+.25f,eave+.02f,z),V(x,eave+.02f,z));
                fair.Cloth(Hue.White,V(x+.07f,eave-.2f,z),V(x+.18f,eave-.2f,z),V(x+.25f,eave-.12f,z),V(x,eave-.12f,z));
            }
            // Gable ends.
            fair.Cloth(Hue.White,V(s*4.97f,eave,-half),V(s*4.97f,eave,half),V(s*4.97f,ridge,0),V(s*4.97f,ridge,0));
            fair.Rod(Hue.Silver,V(s*4.93f,eave,0),V(s*4.93f,ridge-.05f,0),.03f,-1,6);
            // Arched windows, seen from both sides.
            for(int i=0;i<2;i++)
            {
                float x=s*(2+2*i);
                Shape(root,"Clear vinyl",V(x,1.44f,-2.46f),V(1.67f,1.73f,.012f),vinyl);
                for(int k=-1;k<=1;k++)
                {
                    fair.Box(Hue.White,V(x+k*.415f,1.44f,-2.46f),V(.032f,1.72f,.034f),Coat.Cloth);
                    fair.Box(Hue.White,V(x,1.44f+k*.43f,-2.46f),V(1.66f,.032f,.034f),Coat.Cloth);
                }
                // Opaque corner gussets and a stitched arch.
                for(int j=0;j<20;j++)
                {
                    Vector3 Edge(int k)
                    {
                        float a=k*Mathf.PI/20;
                        return V(x+.83f*Mathf.Cos(a),1.87f+.43f*Mathf.Sin(a),-2.46f);
                    }
                    var a=Edge(j);var b=Edge(j+1);
                    fair.Cloth(Hue.White,a,b,V(b.x,2.31f,b.z),V(a.x,2.31f,a.z));
                    fair.Rod(Hue.White,a,b,.027f,-1,6,Coat.Cloth);
                }
            }
            // The open bay: curtains gathered halfway up its posts.
            float Gather(float v)=>v<.42f?Mathf.Lerp(.3f,.13f,v/.42f):Mathf.Lerp(.13f,.5f,(v-.42f)/.58f);
            const int folds=9,rows=8;
            Vector3 Fold(int i,int j)
            {
                float u=(float)i/folds,v=(float)j/rows;
                return V(s*(1.03f-u*Gather(v)),.1f+2.52f*v,-2.5f+(i%2==0?-.045f:.045f)*(1-.5f*v));
            }
            for(int i=0;i<folds;i++) for(int j=0;j<rows;j++)
                fair.Cloth(Hue.White,Fold(i,j),Fold(i+1,j),Fold(i+1,j+1),Fold(i,j+1));
            fair.Box(Hue.Red,V(s*.96f,1.16f,-2.5f),V(.2f,.07f,.14f));
            fair.Box(Hue.Silver,V(s*1.03f,1.35f,-2.52f),V(.09f,2.7f,.09f));
        }
        fair.Rod(Hue.White,V(-5.02f,ridge+.02f,0),V(5.02f,ridge+.02f,0),.04f,-1,6,Coat.Cloth);

        // Name above the entrance.
        fair.Box(Hue.Navy,V(0,2.76f,-2.65f),V(4.62f,.7f,.06f));
        fair.Print(FairKit.TentSign,0,2.76f,-2.69f,4.5f,.6f);
        foreach(int s in new[]{-1,1})
        {
            fair.Bulbs(Hue.Amber,V(-2.31f,2.76f+s*.35f,-2.69f),V(2.31f,2.76f+s*.35f,-2.69f),.16f,.06f,Hue.WhiteLamp);
            fair.Bulbs(Hue.Amber,V(s*2.31f,2.45f,-2.69f),V(s*2.31f,3.07f,-2.69f),.16f,.06f);
            for(int i=0;i<2;i++) fair.Festoon(V(s*(1.05f+2*i),2.6f,-2.66f),V(s*(3+2*i),2.6f,-2.66f),.16f,7);
            // Lights along the ridge, across the dance floor.
            fair.Festoon(V(s*4.8f,2.72f,-2.2f),V(0,3.45f,0),.25f,12);
            fair.Festoon(V(s*4.8f,2.72f,1.3f),V(0,3.45f,0),.25f,10,Hue.RedLamp);
        }

        // Bar: panelled front, steel top, a tap column and the price board.
        FairBlock(3.35f,.51f,.7f,1.64f,1.02f,.88f);
        FairBlock(0,.55f,1.7f,4,1.1f,.68f);
        fair.Box(Hue.Brown,V(0,.57f,1.72f),V(4,1.02f,.62f));
        for(int i=-3;i<=3;i++)
        {
            fair.Box(Hue.Wood,V(i*.56f,.6f,1.395f),V(.5f,.86f,.05f));
            fair.Box(Hue.Plank,V(i*.56f,.6f,1.365f),V(.38f,.7f,.03f));
        }
        fair.Box(Hue.Gold,V(0,.98f,1.36f),V(4.02f,.05f,.04f));
        fair.Rod(Hue.Gold,V(-2,.25f,1.24f),V(2,.25f,1.24f),.024f);
        for(int i=-2;i<=2;i++) fair.Rod(Hue.Gold,V(i*.95f,.25f,1.24f),V(i*.95f,.25f,1.38f),.016f,-1,6);
        fair.Box(Hue.Silver,V(0,1.12f,1.7f),V(4.2f,.07f,.8f));
        foreach(int s in new[]{-1,1})
        {
            // Tap column with three handles.
            fair.Rod(Hue.Silver,V(s*1.48f,1.15f,1.6f),V(s*1.48f,1.5f,1.6f),.05f,.045f,12);
            fair.Rod(Hue.Silver,V(s*1.48f-.24f,1.52f,1.6f),V(s*1.48f+.24f,1.52f,1.6f),.055f,-1,12);
            for(int j=-1;j<=1;j++)
            {
                float x=s*1.48f+j*.16f;
                fair.Rod(Hue.Gold,V(x,1.5f,1.56f),V(x,1.42f,1.46f),.014f,-1,6);
                fair.Rod(j==0?Hue.Red:Hue.Black,V(x,1.56f,1.57f),V(x,1.74f,1.53f),.014f,.024f);
            }
            fair.Box(Hue.Dark,V(s*1.48f,1.163f,1.5f),V(.5f,.02f,.22f));
            fair.Rod(Hue.Wood,V(s*1.95f,0,2.24f),V(s*1.95f,2.36f,2.24f),.05f);
            for(int j=0;j<3;j++) fair.Rod(Hue.Silver,V(s*(.95f+j*.12f),1.155f,1.86f),V(s*(.95f+j*.12f),1.29f,1.86f),.036f,.042f,10);
        }
        // Shelves with glasses and bottles behind the bar.
        fair.Box(Hue.Navy,V(0,1.55f,2.38f),V(4,1.66f,.03f),Coat.Backlit);
        fair.Print(FairKit.BarBoard,0,1.86f,2.355f,1,1);
        foreach(int s in new[]{-1,1})
            for(int row=0;row<3;row++)
            {
                float y=1.2f+row*.38f;
                fair.Box(Hue.Wood,V(s*1.25f,y,2.27f),V(1.3f,.03f,.2f));
                for(int j=0;j<9;j++)
                {
                    float x=s*1.25f-.56f+j*.14f;
                    if(row==1) fair.Rod(Hue.WhiteLamp,V(x,y+.015f,2.27f),V(x,y+.14f,2.27f),.028f,.036f,8,Coat.Backlit);
                    else
                    {
                        var glass=((j+row)%4) switch{0=>Hue.Green,1=>Hue.Toffee,2=>Hue.Maroon,_=>Hue.Teal};
                        fair.Rod(glass,V(x,y+.015f,2.27f),V(x,y+.19f,2.27f),.034f,-1,8,Coat.Backlit);
                        fair.Rod(glass,V(x,y+.19f,2.27f),V(x,y+.28f,2.27f),.03f,.012f,8,Coat.Backlit);
                    }
                }
            }
        fair.Bulbs(Hue.Amber,V(-1.9f,2.44f,2.26f),V(1.9f,2.44f,2.26f),.2f,.07f,Hue.WhiteLamp);
        for(int i=-5;i<=5;i++)
        {
            var home=fair.Root;
            fair.Root=Fragile(home,"Bar bottle",new(i*.29f,1.31f,1.7f),new(.105f,.32f,.105f));
            var glass=i%2==0?Hue.Toffee:Hue.Green;
            fair.Lathe(glass,Vector3.zero,10,Coat.Painted,new(.001f,-.155f),new(.046f,-.155f),new(.048f,.03f),new(.02f,.1f),new(.017f,.165f),new(.001f,.165f));
            fair.Lathe(Hue.Cream,Vector3.zero,10,Coat.Painted,new(.049f,-.1f),new(.05f,-.01f));
            fair.Rod(Hue.Gold,V(0,.15f,0),V(0,.17f,0),.02f,-1,8);
            fair.Root=home;
        }
        FairLamp("Tent lamp",V(0,2.75f,.4f),new Color(1,.8f,.55f),7,2.6f);
    }
}
