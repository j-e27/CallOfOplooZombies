using UnityEngine;
using Hue=FairKit.Hue;
using Coat=FairKit.Coat;

// The white party tent on the street side of the kermis, with its bar.
public sealed partial class WatchView
{
    internal static readonly Vector3 TentCentre=new(-.13f,0,-58.02f);
    internal const float TentYaw=77.099f;
    internal static readonly Quaternion TentTurn=Quaternion.Euler(0,TentYaw,0);
    Transform tentRoot;
    void BuildTent(Material wood,Material rail)
    {
        var root=tentRoot=Attraction("Feesttent",TentCentre.x,TentCentre.z,TentYaw);
        FairBlock(0,1.35f,2.45f,10,2.7f,.1f);
        KeepOff(0,2.7f,0,10.1f,5.1f);
        FairBlock(4.95f,1.35f,0,.1f,2.7f,5);
        foreach(int s in new[]{-1,1}) FairBlock(3*s,1.35f,-2.46f,4,2.7f,.1f);
        EmergencyExit(root,wood,rail);

        // Laid boards on a low frame, just above the kerb of the street.
        fair.Box(Hue.Brown,V(0,.055f,0),V(10,.11f,5));
        for(int i=0;i<20;i++) fair.Box(i%3==0?Hue.Wood:Hue.Plank,V(-4.75f+i*.5f,.112f,0),V(.48f,.028f,4.96f));

        // A plate to walk up, from the grass to the boards.
        fair.Tiles(FairKit.Tread,V(-.96f,.02f,-2.86f),V(1.92f,0,0),V(0,.105f,.37f),.32f);

        // Walls of white canvas between aluminium posts.
        void Wall(float x,float z,float w,float d)=>fair.Box(Hue.White,V(x,1.35f,z),V(w,2.7f,d),Coat.Cloth);
        BackWall();
        Wall(4.95f,0,.1f,5);
        foreach(int s in new[]{-1,1})
        {
            Wall(-4.95f,1.75f*s,.1f,1.5f);
            FairBlock(-4.95f,1.35f,1.75f*s,.1f,2.7f,1.5f);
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

        foreach(int s in new[]{-1,1})
        {
            for(int i=0;i<2;i++) fair.Festoon(V(s*(1.05f+2*i),2.6f,-2.66f),V(s*(3+2*i),2.6f,-2.66f),.16f,7);
            // Lights along the ridge, across the dance floor.
            fair.Festoon(V(s*4.8f,2.72f,-2.2f),V(0,3.45f,0),.25f,12);
            fair.Festoon(V(s*4.8f,2.72f,1.3f),V(0,3.45f,0),.25f,10,Hue.RedLamp);
        }

        // The banner over the entrance. One of its ropes gave way a little.
        fair.Place(V(0,2.97f,-2.84f),Quaternion.Euler(4,0,-5));
        fair.Print(FairKit.TentSign,0,0,0,3.3f,.438f);
        fair.Cloth(Hue.Brown,V(1.66f,-.225f,.008f),V(-1.66f,-.225f,.008f),V(-1.66f,.225f,.008f),V(1.66f,.225f,.008f));
        foreach(int s in new[]{-1,1}) fair.Rod(Hue.Brown,V(s*1.64f,.2f,0),V(s*1.9f,.43f+s*.10f,.62f),.012f,-1,5);
        fair.Place();
        // Small flags on a cord along the gutter. The last stretch came down and lies on the grass.
        var flags=new[]{Hue.Red,Hue.White,Hue.Navy};
        void Flags(Vector3 a,Vector3 b,float sag,int count,Vector3 hang)
        {
            Vector3 At(float t)=>Vector3.Lerp(a,b,t)+Vector3.down*(4*sag*t*(1-t));
            for(int i=0;i<12;i++) fair.Rod(Hue.Brown,At(i/12f),At((i+1)/12f),.008f,-1,4,Coat.Painted,false);
            for(int i=0;i<count;i++)
            {
                if(i%7==4) continue;
                Vector3 p=At((i+.16f)/count),q=At((i+.84f)/count),tip=(p+q)*.5f+hang*(.17f+.02f*(i%3));
                fair.Cloth(flags[i%3],p,q,tip,tip);
            }
        }
        foreach(int s in new[]{-1,1}) Flags(V(s*1.75f,2.63f,-2.8f),V(s*3.4f,2.63f,-2.8f),.14f,8,V(.04f*s,-1,-.06f).normalized);
        Flags(V(-3.4f,2.63f,-2.8f),V(-5,2.63f,-2.8f),.17f,8,V(.05f,-1,-.05f).normalized);
        Flags(V(3.4f,2.63f,-2.8f),V(3.75f,.12f,-3.05f),-.05f,9,V(.5f,-.85f,-.05f).normalized);
        Flags(V(3.75f,.125f,-3.05f),V(5.3f,.125f,-3.45f),0,7,V(.1f,-.02f,-1).normalized);

        Stage();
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

    // The back of the tent hangs in five bays with folds. Beside the bar one came loose from the gutter.
    void BackWall()
    {
        const int columns=12,rows=5;
        for(int bay=0;bay<5;bay++)
        {
            bool torn=bay==4;
            Vector3 At(int i,int j)
            {
                float u=(float)i/columns,v=(float)j/rows,free=Mathf.Sin(u*Mathf.PI);
                float fold=(.030f*Mathf.Sin(u*25+bay*2)+.016f*Mathf.Sin(u*47+bay))*(1-.5f*v);
                // Slack in the middle of the bay, and the wind in its foot.
                float y=2.7f*v-.03f*free*v,z=2.45f+(.05f*Mathf.Sin(v*Mathf.PI)+fold)*free;
                if(torn)
                {
                    // The corner fell in a straight line from the next post, towards the inside.
                    float drop=Mathf.Max(0,u-.34f)*1.9f*v*v;
                    y-=drop;z-=drop*(.24f+.05f*Mathf.Sin(u*31));
                }
                return V(-5+2*(bay+u),Mathf.Max(.03f,y),z);
            }
            for(int i=0;i<columns;i++) for(int j=0;j<rows;j++) fair.Cloth(Hue.White,At(i,j),At(i+1,j),At(i+1,j+1),At(i,j+1));
        }
    }

    // What the disc jockey left behind in the corner beside the bar, clear of the way through the tent.
    void Stage()
    {
        const float Floor=.126f;
        FairBlock(-3.55f,.62f,2.02f,2.5f,1.24f,.74f);
        foreach(int s in new[]{-1,1})
        {
            // Speaker boxes. The upper one of the left pair lies on the floor.
            for(int j=0;j<2;j++)
            {
                bool fell=s==-1 && j==1;
                fair.Place(fell?V(-4.42f,Floor+.25f,1.42f):V(-3.55f+s*.95f,Floor+.31f+j*.62f,2.06f),fell?Quaternion.Euler(90,24,0):Quaternion.Euler(0,-s*(4+j*5),0));
                fair.Box(Hue.Black,Vector3.zero,V(.54f,.6f,.5f));
                fair.Box(Hue.Dark,V(0,0,-.255f),V(.48f,.54f,.02f));
                fair.Disc(Hue.Grey,V(0,-.07f,-.268f),V(0,0,-1),.17f,16);
                fair.Disc(Hue.Black,V(0,-.07f,-.271f),V(0,0,-1),.14f,16);
                fair.Ball(Hue.Steel,V(0,-.07f,-.268f),V(.05f,.05f,.025f));
                fair.Disc(Hue.Grey,V(0,.18f,-.268f),V(0,0,-1),.05f,12);
            }
        }
        fair.Place(V(-3.55f,Floor,1.95f),3);
        // Table with a cloth, two players and a mixer.
        fair.Box(Hue.Dark,V(0,.84f,0),V(1.24f,.05f,.58f));
        for(int i=0;i<8;i++) fair.Cloth(Hue.Navy,V(-.62f+i*.155f,.06f+.02f*(i%3),-.3f+(i%2)*.03f),V(-.465f+i*.155f,.06f+.02f*((i+1)%3),-.3f+((i+1)%2)*.03f),
            V(-.465f+i*.155f,.86f,-.295f),V(-.62f+i*.155f,.86f,-.295f),Coat.Painted);
        foreach(int s in new[]{-1,1})
        {
            fair.Box(Hue.Grey,V(s*.38f,.91f,.02f),V(.4f,.09f,.36f));
            fair.Disc(Hue.Black,V(s*.4f,.958f,.02f),Vector3.up,.15f,18);
            fair.Disc(Hue.Red,V(s*.4f,.960f,.02f),Vector3.up,.045f,10);
            fair.Rod(Hue.Silver,V(s*.4f+.17f,.97f,.15f),V(s*.4f+.1f,.97f,-.04f),.008f,-1,5);
        }
        fair.Box(Hue.Black,V(0,.90f,.02f),V(.26f,.07f,.34f));
        for(int i=0;i<4;i++) fair.Box(Hue.Silver,V(-.09f+i*.06f,.942f,-.08f+.05f*(i*3%4)),V(.03f,.015f,.02f));
        fair.Place();
        // The lighting bar came down on the boards in front of it.
        Vector3 a=V(-4.86f,Floor+.02f,1.16f),b=V(-2.35f,Floor+.52f,1.50f);
        fair.Rod(Hue.Steel,a,b,.028f,-1,8);
        for(int i=0;i<4;i++)
        {
            var p=Vector3.Lerp(a,b,.16f+i*.23f);
            var aim=V(.3f-.2f*i,.35f,-1).normalized;
            fair.Rod(Hue.Black,p+V(0,.10f,0),p+V(0,.10f,0)+aim*.24f,.085f,.10f,10);
            fair.Disc(i%2==0?Hue.RedLamp:Hue.BlueLamp,p+V(0,.10f,0)+aim*.243f,aim,.085f,10);
        }
    }
}
