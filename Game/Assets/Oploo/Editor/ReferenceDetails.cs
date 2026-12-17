using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static partial class OplooBuild
{
    static void Barrier(Transform parent,string label,Vector3 centre,Vector3 size,Quaternion rotation)
    {
        var part=new GameObject(label).AddComponent<BoxCollider>();
        part.transform.SetParent(parent,false);
        part.transform.SetLocalPositionAndRotation(centre,rotation);
        part.size=size;
    }

    // Raised strokes stay on the building surface and are occluded by nearby roofs.
    static void Lettering(string text,Vector3 c,Vector3 n,float size,float radius,string mat)
    {
        var letters=new Dictionary<char,string>{
            ['A']="004880 2363",['C']="8668280602206082",['D']="00086886826000",
            ['E']="88080080 0444",['H']="0008 8088 0484",['I']="4048 0888 0080",
            ['J']="0888826002",['K']="0008 880480",['L']="080080",['N']="00088088",
            ['O']="020628688682602002",['P']="000868866404",['R']="000868866404 4480",
            ['S']="86682806246482602002",['T']="0888 4840",['U']="080220608288",
            ['V']="084088",['3']="086886644464826000",['8']="24648668280624648260200224",
            ['B']="000868868564046483826000",['F']="000888 0464",['G']="86682806022060828444",
            ['M']="0008438880",['W']="0820456088",['Y']="084488 4440",['Z']="08880080",
            ['0']="020628688682602002",['1']="4840 2648 2060",['2']="06286886840080",
            ['4']="6860 680383",['5']="880808040464648282606000",['6']="682806000220608284662604",
            ['7']="088820",['9']="2868868226000204266684",
            ['.']="0010",['\'']="4826"};
        // The camera faces -n, so its screen right is the inverse of the mesh width axis.
        var horizontal=Vector3.Cross(n,up);
        for(int i=0;i<text.Length;i++)
        {
            if(!letters.TryGetValue(text[i],out string strokes)) continue;
            float offset=(i-(text.Length-1)*.5f)*size*.88f;
            float a=radius==0?0:offset/radius;
            var x=horizontal*Mathf.Cos(a)-up*Mathf.Sin(a);
            var y=horizontal*Mathf.Sin(a)+up*Mathf.Cos(a);
            var origin=c+(radius==0?offset:radius*Mathf.Sin(a))*horizontal+up*(radius*(Mathf.Cos(a)-1));
            foreach(string path in strokes.Split(' '))
            {
                Vector3 Point(int j)=>origin+(x*((path[j]-'0'-4)*.078f)+y*((path[j+1]-'0'-4)*.125f))*size;
                for(int j=2;j<path.Length;j+=2)
                {
                    var from=Point(j-2);var to=Point(j);
                    var overlap=(to-from).normalized*size*.054f;
                    Beam(mat,from-overlap,to+overlap,n,size*.145f,.034f);
                }
            }
        }
    }

    static void MillPanel(Vector3 c,float side)
    {
        var n=Vector3.forward*side;
        var centre=c+up*9.9f+n*2.56f;
        for(int i=0;i<6;i++)
        {
            var radial=Quaternion.AngleAxis(i*60,n)*up;
            var edge=Vector3.Cross(n,radial);
            var list=Batch("MillGreen");
            foreach(float sign in new[]{-1f,1f})
            {
                list.Add(centre);
                list.Add(centre+radial*.60f-edge*.34641f*sign);
                list.Add(centre+radial*1.21f);
                if(sign<0) (list[^1],list[^2])=(list[^2],list[^1]);
            }
            var red=Batch("MillRed");
            var p=centre+n*.012f;
            red.Add(p);red.Add(p+radial*.6f-edge*.25f);red.Add(p+radial*.95f);
        }
        Lettering("P.RUTTEN'S",centre+up*1.97f,n,.46f,2.77f,"Ink");
        Lettering("OCHTENDVOER",centre-up*1.94f,n,.426f,-2.62f,"Ink");
        if(side<0) return;
        Block("MillGreen",c+n*4.03f+up*1.27f,new(1.11f,2.5f,.14f));
        foreach(float sign in new[]{-1f,1f})
        {
            var mid=c+n*4.112f+up*1.27f;
            var list=Batch("Ivory");
            list.Add(mid);
            list.Add(mid+up*sign*1.23f+Vector3.right*(.51f*side*sign));
            list.Add(mid+up*sign*1.23f-Vector3.right*(.51f*side*sign));
        }
    }

    static void MillGreen()
    {
        var first=details.ToDictionary(k=>k.Key,k=>k.Value.Count);
        PostMill();
        Sails();
        var c=new Vector3(-42.35f,0,-58.1f);
        var orientation=Quaternion.Euler(0,-71,0);
        var mill=new GameObject("De Korenbloem • stairs and gallery").transform;
        mill.SetPositionAndRotation(c,orientation);
        MillInterior(c,mill);
        Barrier(mill,"Mill case",new(0,9.9f,0),new(6.48f,8.35f,5.03f),Quaternion.identity);
        Barrier(mill,"Gallery",new(-4.1f,5.79f,0),new(1.82f,.24f,5.4f),Quaternion.identity);
        // One continuous incline keeps the controller smooth on the 24 treads.
        var foot=new Vector3(-10.68f,.018f,0);
        var top=new Vector3(-4.9f,5.91f,0);
        var slope=Quaternion.FromToRotation(Vector3.right,(top-foot).normalized);
        var mid=(foot+top)*.5f;
        float run=(top-foot).magnitude;
        Barrier(mill,"Stairs",mid-slope*up*.09f,new(run,.18f,1.72f),slope);
        foreach(float side in new[]{-1f,1f})
        {
            Barrier(mill,"Stair rail",mid+up*.51f+Vector3.forward*side*.88f,new(run+.4f,.79f,.14f),slope);
            Barrier(mill,"Side rail",new(-4.11f,6.42f,2.58f*side),new(1.78f,1.14f,.12f),Quaternion.identity);
            Barrier(mill,"Rear rail",new(-4.94f,6.42f,1.76f*side),new(.12f,1.14f,1.85f),Quaternion.identity);
        }
        foreach(var pair in details)
        {
            first.TryGetValue(pair.Key,out int start);
            for(int i=start;i<pair.Value.Count;i++)
                pair.Value[i]=c+orientation*(pair.Value[i]-c);
        }
        // Short runs leave gaps where the circular path meets the green.
        for(int i=0;i<72;i++)
        {
            float a=i*5*Mathf.Deg2Rad;
            var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            if(Mathf.Abs(direction.z)<.26f || Mathf.Abs(direction.x)<.4f || Vector3.Dot(direction,orientation*Vector3.left)>.98f || Vector3.Dot(direction,orientation*Vector3.back)>.958f) continue;
            var p=c+direction*7.9f;
            var x=Vector3.Cross(up,direction);
            Barrier(mill,"Picket fence",Quaternion.Inverse(orientation)*(direction*7.9f+up*.45f),
                new(.73f,.9f,.11f),Quaternion.Inverse(orientation)*Quaternion.LookRotation(direction));
            for(int j=-1;j<=1;j++) Block("Timber",p+x*(j*.224f)+up*.45f,new(.055f,.9f,.055f));
            foreach(float h in new[]{.22f,.72f}) Box("Timber",p+up*h,x*.74f,up*.036f,direction*.045f);
        }
        // Daffodils along the open portions of the green, clear of the paths.
        foreach(float sign in new[]{-1f,1f})
        for(int i=0;i<39;i++)
        {
            float a=sign*(.39f+i*.022f);
            var p=c+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(10.44f+.32f*Mathf.Cos(i*4.6f));
            Block("Hedge",p+up*.15f,new(.028f,.3f,.028f));
            string flower=i%4==0?"OplooFlowersIvory":"OplooFlowersAmber";
            var q=Quaternion.Euler(0,(i*53)%180f,((i*7)%20)-10f);
            var head=p+up*.36f;
            var face=(new Vector3(-Mathf.Cos(a),0,-Mathf.Sin(a))*.8f+up*.45f).normalized;
            LeafCard(flower,head,q*Vector3.right*.09f,q*Vector3.up*.09f,3,face);
            var q2=q*Quaternion.Euler(0,78f,0);
            LeafCard(flower,head,q2*Vector3.right*.085f,q2*Vector3.up*.085f,3,(face+Vector3.forward*.4f).normalized);
            if(i%3==0) LeafCard("OplooFoliageGrass",p+up*.14f,q*Vector3.right*.16f,q*Vector3.up*.17f,2,(Vector3.up+Vector3.right*sign*.3f).normalized);
        }
    }

    static void Hall()
    {
        var c=new Vector3(.94f,0,162.88f);
        var n=new Vector3(.982f,0,-.19f).normalized;
        var x=Vector3.Cross(up,n);
        var hall=new GameObject("De Oude Heerlijkheid • forecourt").transform;
        Barrier(hall,"Door fronts",c+n*.33f+up*2.52f,new(15.2f,5.06f,.4f),Quaternion.LookRotation(n));
        void Part(string mat,float dx,float h,float z,float w,float height,float depth)
            =>Box(mat,c+x*dx+up*h+n*z,x*w,up*height,n*depth);
        Part("MillBase",0,2.56f,.085f,15.2f,5.12f,.33f);
        Part("Sill",0,.39f,.27f,15.25f,.76f,.15f);
        Part("Footway",0,.05f,2.32f,15.75f,.12f,4.7f);
        Part("Frame",0,5.15f,.31f,15.5f,.16f,.56f);
        Part("Plinth",0,4.82f,.275f,15.24f,.21f,.17f);
        var slope=up*3.23f-n*3.55f;
        Box("Slate",c+up*6.79f-n*1.2f,x*15.46f,slope,Vector3.Cross(x,slope.normalized)*.18f);
        for(int i=-3;i<=3;i++)
        {
            float a=i*2.05f,w=i==0?1.12f:1.68f;
            Part("Frame",a,1.56f,.36f,w,3,.12f);
            Part("Ink",a,1.33f,.437f,w-.12f,2.53f,.06f);
            Part("Glass",a,1.59f,.48f,w-.26f,1.81f,.035f);
            Part("Ink",a,2.84f,.446f,w-.12f,.39f,.059f);
            for(int j=-4;j<=4;j++)
            {
                var dx=j*w/9;
                var height=.174f*(1-j*j/16f);
                Part("Ink",a+dx,3.015f+height*.5f,.45f,w/9+.001f,height+.075f,.066f);
                Part("Frame",a+dx,3.069f+height,.448f,w/9+.002f,.074f,.11f);
                Part("Plinth",a+dx,3.205f+height,.323f,w/9-.02f,.174f,.136f);
            }
            Part("Brass",a-.13f,1.19f,.54f,.04f,.25f,.062f);
            if(i==0) continue;
            Part("Ink",a,1.34f,.51f,.08f,2.53f,.05f);
            for(int k=-2;k<2;k++)
            {
                Vector3 Point(int j)=>c+x*(a+.36f*j)+up*(j%2!=0?2.63f:j==0?3.21f:3.04f)+n*.501f;
                Beam("Frame",Point(k),Point(k+1),n,.053f,.045f);
            }
        }
        Lettering("DE OUDE HEERLIJKHEID",c+n*.32f+up*4.26f,n,.274f,5.8f,"MillRed");
        Part("SlateTrim",0,5.84f,-.15f,3.2f,1.66f,1.44f);
        Part("Frame",0,5.85f,.601f,2.95f,1.38f,.085f);
        for(int row=0;row<3;row++)
        for(int k=0;k<8;k++) Part("Pane",(k-3.5f)*.35f,5.42f+.43f*row,.66f,.293f,.37f,.03f);
        Part("Ink",0,6.65f,.17f,3.39f,.16f,1.37f);
        foreach(float side in new[]{-1f,1f})
        {
            Part("MillBase",side*7.58f,5.51f,-1.47f,.29f,1.68f,3.2f);
            Part("Graphite",side*7.52f,2.61f,.41f,.08f,5.02f,.082f);
            Part("Plinth",side*7.52f,5.39f,.05f,.31f,.62f,.35f);
            Part("SlateTrim",side*7.52f,5.77f,.05f,.38f,.135f,.42f);
        }
        var bells=c+x*2.35f+n*5.45f;
        Octagon("Sill",bells,1.05f,.99f,.13f);
        Octagon("Parking",bells+up*.13f,.91f,.86f,.05f);
        foreach(float sign in new[]{-1f,1f})
        {
            var planter=c+x*sign*7.37f+n*2.51f;
            Barrier(hall,"Planter",planter+up*.6f,new(1.21f,1.26f,1.21f),Quaternion.LookRotation(n));
            Octagon("Graphite",planter,.43f,.78f,.51f);
            Crown(planter+up*.88f,.59f,"Hedge");
            CrownCards("OplooFoliageHedge",planter+up*.88f,.59f,sign>0?71:83,2,1);
            Crown(planter+up*1.38f,.35f,"Leaf");
            CrownCards("OplooFoliageGrass",planter+up*1.38f,.35f,sign>0?57:63,2,2);
        }
        var post=new GameObject("Hall bells").AddComponent<BoxCollider>();
        post.transform.SetParent(hall,false);
        post.center=bells+up*3.5f;
        post.size=new(.39f,7,.39f);
        foreach(float side in new[]{-1f,1f})
        {
            var foot=bells+x*side*.11f;
            Box("Graphite",foot+up*3.5f,x*.12f,up*7,n*.16f);
            Beam("Graphite",foot+up*7,foot+up*7.9f+x*side*.49f,n,.12f,.13f);
        }
        for(int tier=0;tier<3;tier++)
        {
            float y=4.36f+1.03f*tier;
            Box("Graphite",bells+up*y,x*2.6f,up*.08f,n*.14f);
            for(int j=-2;j<=2;j++)
            {
                if(j==0) continue;
                float r=.29f-tier*.049f;
                var basePoint=bells+up*y+x*(j*.57f);
                Octagon("Bronze",basePoint-up*(r*2),r,.6f*r,r*.69f);
                Octagon("Bronze",basePoint-up*(r*1.31f),.6f*r,.37f*r,r*1.35f);
                Octagon("Bronze",basePoint-up*2.08f*r,r*1.03f,r,.11f*r);
                Octagon("Graphite",basePoint-up*2.19f*r,r*.12f,r*.12f,.82f*r);
            }
        }
        // WS-6b: striped canvas awning over the central three bays (the old town hall trades as a
        // koffiehuis) with its name picked out on the valance and iron arms on the piers.
        {
            const float width=4.2f, attachY=3.86f, frontY=3.06f, attachZ=.42f, frontZ=2.08f;
            const int stripes=12;
            float sw=width/stripes;
            var canvasSlope=up*(frontY-attachY)+n*(frontZ-attachZ);
            var mid=c+up*((attachY+frontY)*.5f)+n*((attachZ+frontZ)*.5f);
            var face=Vector3.Cross(x,canvasSlope.normalized).normalized;
            for(int i=0;i<stripes;i++)
            {
                float dx=(i+.5f)*sw-width*.5f;
                string mat=i%2==0?"Rug":"Ivory";
                Box(mat,mid+x*dx,x*sw,canvasSlope,face*.018f);
                Box(mat,c+up*(frontY-.13f)+n*frontZ+x*dx,x*sw,up*.32f,n*.016f);
            }
            Box("Graphite",c+up*attachY+n*(attachZ+.02f),x*(width+.16f),up*.09f,n*.07f);
            Box("Graphite",c+up*(frontY-.31f)+n*frontZ,x*(width+.06f),up*.045f,n*.05f);
            foreach(float s in new[]{-1f,1f})
            {
                float dx=s*(width*.5f-.06f);
                Beam("Graphite",c+x*dx+up*2.74f+n*.48f,c+x*dx+up*(frontY-.02f)+n*frontZ,x,.045f,.045f);
                Box("Graphite",c+x*dx+up*2.72f+n*.5f,x*.05f,up*.26f,n*.05f);
            }
            Lettering("KOFFIE",c+up*(frontY-.14f)+n*(frontZ+.022f),n,.15f,0,"Ink");
        }
    }

    static void Disc(Vector3 c,Vector3 n,float radius,string mat)
    {
        var list=Batch(mat);
        for(int i=0;i<32;i++)
        {
            list.Add(c);
            list.Add(c+Quaternion.AngleAxis(i*11.25f,n)*up*radius);
            list.Add(c+Quaternion.AngleAxis((i+1)*11.25f,n)*up*radius);
        }
    }

    static void GothicArch(Vector3 spring,Vector3 n,float width,string border,float thickness,string fill=null)
    {
        var x=Vector3.Cross(up,n);
        Vector3 Point(int i)
        {
            float t=(i-10)*.1f;
            float q=.34f+.66f*Mathf.Abs(t);
            return spring+x*(width*t*.5f)+up*(width*.69f*Mathf.Sqrt(Mathf.Max(0,1-q*q)));
        }
        for(int i=0;i<20;i++)
        {
            var a=Point(i);var b=Point(i+1);
            if(fill!=null)
            {
                var list=Batch(fill);
                list.Add(spring);list.Add(b);list.Add(a);
            }
            Beam(border,a,b,n,thickness,.10f);
        }
    }

    static void Tracery(Vector3 origin,Vector3 n,float length,float high)
    {
        var x=Vector3.Cross(up,n);
        bool aboveDoor=origin.z>149 && origin.x<32;
        float sill=aboveDoor?3.38f:Mathf.Min(3.42f,high*.34f);
        var basePoint=origin+n*.09f+up*sill;
        // Keep the entire pointed arch below the lowest adjacent eave.
        float w=Mathf.Min(2.18f,length*.54f), h=Mathf.Min(4.56f,high-sill-w*.65f-.54f);
        if(h<1.6f) return;
        Panel("Glass",basePoint+up*h/2,x*w,up*h);
        var spring=basePoint+up*h;
        GothicArch(spring,n,w,"Limestone",.105f,"Glass");
        foreach(float side in new[]{-1f,1f})
        {
            GothicArch(spring+n*.025f+x*w*.25f*side,n,w*.49f,"Limestone",.074f);
            Panel("Pane",basePoint+x*side*w*.25f+up*h*.5f+n*.01f,x*w*.40f,up*h*.98f);
        }
        foreach(float side in new[]{-1f,0,1})
            Box("Limestone",basePoint+x*side*w*.5f+up*h*.5f,x*.099f,up*h,n*.11f);
        for(int i=1;i<6;i++) Panel("Ink",basePoint+up*(h*i/6)+n*.02f,x*w,up*.036f);
        var eye=basePoint+up*(h+.37f*w);
        Disc(eye+n*.05f,n,.185f*w,"Limestone");
        Disc(eye+n*.07f,n,.14f*w,"Pane");
        Box("Limestone",basePoint,x*(w+.31f),up*.16f,n*.29f);
        if(length>2.65f)
        {
            float buttress=Mathf.Min(10.3f,high*.89f);
            var p=origin+x*(length*.5f-.14f)+n*.2f;
            Box("MillBase",p+up*buttress*.5f,x*.56f,up*buttress,n*.57f);
            Box("Sill",p+up*buttress,x*.59f,up*.21f,n*.62f);
            Box("Sill",p+up*3.4f,x*.62f,up*.14f,n*.63f);
        }
    }
}
