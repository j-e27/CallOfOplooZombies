using UnityEngine;
using System.Collections.Generic;

// The serving hatch is the local origin. The cab points along negative X.
public sealed partial class WatchView
{
    internal static readonly Vector3 TruckFoot=new(-3.15f,0,-65.87f);
    internal const float TruckYaw=-52.054f;
    internal static readonly Quaternion TruckTurn=Quaternion.Euler(0,TruckYaw,0);
    internal static readonly Vector3 TrayOffset=new(-.75f,1.58f,.28f);
    Transform truckRoot;
    const float TruckHalf=2.15f,TruckDepth=2.3f,TruckTop=3.3f,TruckSill=1.98f,HatchHalf=1.25f,HatchTop=3.16f;

    // The printed sheet: banner, menu, chalkboard and the wrap of the bin (pixels from the top left).
    static readonly Rect BannerArt=new(0,0,1536,400),MenuArt=new(1536,0,512,860),
        ChalkArt=new(0,400,420,600),WrapArt=new(420,400,1116,300);

    void BuildFoodTruck(Material steel,Material lamp)
    {
        var truck=truckRoot=Group(district,"Kom Thai / street food",TruckFoot);
        truck.localRotation=TruckTurn;
        // Use the cloud texture for fine paint mottling and vertical rain trails.
        Material Panel(Color colour,float glow,int coat=1)
        {
            var mat=Finish(colour,"Graphite",glow);
            mat.SetTexture("_Grain",LookClouds());
            mat.SetFloat("_TruckCoat",coat);
            return mat;
        }
        var red=Panel(new Color(.71f,.135f,.105f),.18f);
        var black=Panel(new Color(.275f,.3f,.325f),.23f);
        var glass=Panel(new Color(.135f,.22f,.26f),.15f,3);
        var silver=Panel(new Color(.74f,.74f,.7f),.15f,2);
        var seam=Finish(new Color(.065f,.063f,.056f),"Graphite");
        var gold=Panel(new Color(.91f,.66f,.245f),.21f);
        var white=Panel(new Color(.85f,.82f,.735f),.12f);
        var inside=Finish(new Color(.62f,.58f,.5f),"Graphite",.2f);
        var green=Finish(new Color(.42f,.68f,.09f),"Graphite",.25f);
        var leaf=Finish(new Color(.1f,.36f,.08f),"Oak",.15f);
        var glow=Finish(new Color(1,.05f,.03f),"Graphite",1.5f);
        var print=Finish(Color.white,"Graphite",.22f);
        print.SetTexture("_Print",Resources.Load<Texture2D>("Atlases/KomThai"));
        print.SetFloat("_Printed",1);

        var pieces=new Dictionary<Material,List<CombineInstance>>();
        Mesh Template(PrimitiveType type)
        {
            var t=Shape(truck,"Template",Vector3.zero,Vector3.one,black,type);
            var mesh=t.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(t.gameObject);
            t.gameObject.SetActive(false);
            return mesh;
        }
        var cube=Template(PrimitiveType.Cube);
        var drum=Template(PrimitiveType.Cylinder);
        var ball=Template(PrimitiveType.Sphere);
        // Everything that is built while this is set lies or hangs crooked.
        var fallen=Matrix4x4.identity;
        void Put(Material m,Mesh mesh,Matrix4x4 at)
        {
            if(!pieces.TryGetValue(m,out var list)) pieces[m]=list=new();
            list.Add(new CombineInstance{mesh=mesh,transform=fallen*at});
        }
        void Box(Material m,float x,float y,float z,float w,float h,float d,float roll=0,float pitch=0,float yaw=0)
            =>Put(m,cube,Matrix4x4.TRS(new(x,y,z),Quaternion.Euler(pitch,yaw,roll),new(w,h,d)));
        // Upright unless turned: facing puts the flat side towards the customer.
        void Drum(Material m,float x,float y,float z,float diameter,float length,bool facing=false)
            =>Put(m,drum,Matrix4x4.TRS(new(x,y,z),facing?Quaternion.Euler(90,0,0):Quaternion.identity,new(diameter,length*.5f,diameter)));
        void Ball(Material m,float x,float y,float z,float w,float h)
            =>Put(m,ball,Matrix4x4.TRS(new(x,y,z),Quaternion.identity,new(w,h,w)));
        void Tube(Material m,Vector3 a,Vector3 b,float diameter)
            =>Put(m,drum,Matrix4x4.TRS((a+b)*.5f,Quaternion.FromToRotation(Vector3.up,b-a),new(diameter,(b-a).magnitude*.5f,diameter)));
        // A convex side profile, listed counterclockwise as (x,y), drawn out from z0 to z1.
        void Extrude(Material m,float z0,float z1,params Vector2[] side)
        {
            var points=new List<Vector3>();
            var faces=new List<int>();
            int n=side.Length;
            foreach(float z in new[]{z0,z1})
                foreach(var p in side) points.Add(new(p.x,p.y,z));
            for(int i=2;i<n;i++) faces.AddRange(new[]{0,i,i-1,n,n+i-1,n+i});
            for(int i=0;i<n;i++)
            {
                var p=side[i];var q=side[(i+1)%n];
                int k=points.Count;
                points.Add(new(p.x,p.y,z0));points.Add(new(q.x,q.y,z0));
                points.Add(new(q.x,q.y,z1));points.Add(new(p.x,p.y,z1));
                faces.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            var mesh=new Mesh{name="Profile"};
            mesh.SetVertices(points);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();
            Put(m,mesh,Matrix4x4.identity);
        }
        // Part of the printed sheet, flat, or wrapped around a drum of the given radius.
        void Printed(Rect art,Vector3 centre,float w,float h,Quaternion turn,float radius=0,float arc=0)
        {
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var faces=new List<int>();
            int steps=radius>0?20:1;
            for(int i=0;i<=steps;i++)
            {
                float t=(float)i/steps,a=(.5f-t)*arc*Mathf.Deg2Rad;
                foreach(int s in new[]{-1,1})
                {
                    points.Add(radius>0?new(radius*Mathf.Sin(a),s*h*.5f,radius*Mathf.Cos(a)):new((.5f-t)*w,s*h*.5f,0));
                    uv.Add(new((art.x+t*art.width)/2048,1-(s<0?art.yMax:art.y)/1024));
                }
                if(i>0){int k=2*i;faces.AddRange(new[]{k-2,k-1,k,k,k-1,k+1});}
            }
            var mesh=new Mesh{name="Print"};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();
            Put(print,mesh,Matrix4x4.TRS(centre,turn,Vector3.one));
        }
        void Solid(string name,float x,float y,float z,float w,float h,float d)
        {
            var c=Group(truck,name,new(x,y,z)).gameObject.AddComponent<BoxCollider>();
            c.size=new(w,h,d);
        }

        // Closed box. The upper half is hollow, so shots still pass through the window.
        float mid=-TruckDepth*.5f,upper=TruckTop-TruckSill,above=TruckSill+upper*.5f;
        Solid("Truck",0,TruckSill*.5f,mid,2*TruckHalf,TruckSill,TruckDepth);
        Solid("Truck back",0,above,.06f-TruckDepth,2*TruckHalf,upper,.12f);
        Solid("Truck roof",0,TruckTop+.075f,mid,2*TruckHalf+.12f,.15f,TruckDepth+.12f);
        foreach(int s in new[]{-1,1})
        {
            Solid("Truck end",s*(TruckHalf-.05f),above,mid,.1f,upper,TruckDepth);
            Solid("Truck front",s*(TruckHalf+HatchHalf)*.5f,above,-.05f,TruckHalf-HatchHalf,upper,.1f);
        }
        Solid("Truck shelf",0,1.44f,.24f,2.56f,.05f,.44f);
        Solid("Truck cab",-3.1f,.66f,-1.1f,1.9f,1.32f,2);
        Solid("Truck cab",-2.85f,1.85f,-1.1f,1.35f,1.14f,1.84f);

        // Red box: front below and beside the window, back, ends and a floor at the sill.
        Box(red,0,1.345f,-.05f,2*TruckHalf,1.27f,.1f);
        Box(red,0,(HatchTop+TruckTop)*.5f,-.05f,2*TruckHalf,TruckTop-HatchTop,.1f);
        Box(red,0,2.005f,.06f-TruckDepth,2*TruckHalf,2.59f,.12f);
        foreach(int s in new[]{-1,1})
        {
            Box(red,s*(TruckHalf+HatchHalf)*.5f,(TruckSill+HatchTop)*.5f,-.05f,TruckHalf-HatchHalf,HatchTop-TruckSill,.1f);
            Box(red,s*(TruckHalf-.05f),2.005f,mid,.1f,2.59f,TruckDepth-.02f);
            foreach(float z in new[]{.005f,-TruckDepth-.005f}) Box(white,s*(TruckHalf-.02f),2,z,.07f,2.6f,.05f);
            foreach(float z in new[]{-.03f,-TruckDepth+.03f}) Box(white,s*(TruckHalf+.008f),2,z,.02f,2.6f,.07f);
            Box(white,s*(HatchHalf+.02f),(TruckSill+HatchTop)*.5f,.01f,.045f,HatchTop-TruckSill,.06f);
            Box(white,s*(TruckHalf+.004f),.59f,mid,.02f,.24f,TruckDepth);
        }
        Box(white,0,TruckSill+.02f,.012f,2*HatchHalf+.09f,.045f,.07f);
        for(int i=0;i<10;i++) Box(gold,0,.885f+i*.114f,.012f,3.72f,.088f,.03f);

        // Pale skirt, cut away around the rear wheel.
        Extrude(white,-.04f,.02f,new(1.03f,.47f),new(TruckHalf,.47f),new(TruckHalf,.71f),new(1.03f,.71f));
        Extrude(white,-.04f,.02f,new(-TruckHalf,.47f),new(-.02f,.47f),new(.16f,.71f),new(-TruckHalf,.71f));
        Box(white,0,.59f,-TruckDepth,2*TruckHalf,.24f,.04f);
        Box(black,0,.5f,mid,2*TruckHalf-.1f,.42f,TruckDepth-.55f);
        Box(steel,-.75f,.33f,mid,5.4f,.12f,.9f);

        // Roof edge, open hatch and the two lamps beside it.
        Box(black,0,TruckTop+.075f,mid,2*TruckHalf+.14f,.15f,TruckDepth+.14f);
        Box(inside,0,3.205f,.5f,2*HatchHalf,.03f,.98f,0,3);
        Box(red,0,3.24f,.5f,2*HatchHalf,.035f,1,0,3);
        Box(black,0,3.205f,1.01f,2*HatchHalf+.04f,.09f,.03f);
        foreach(int s in new[]{-1,1})
        {
            Tube(silver,new(s*1.2f,2.72f,.03f),new(s*1.2f,3.19f,.72f),.028f);
            Box(white,s*1.36f,3.02f,.05f,.16f,.1f,.08f);
            Box(gold,s*1.68f,3.19f,.09f,.43f,.16f,.17f);
            Box(glow,s*1.68f,3.1f,.09f,.36f,.02f,.12f);
        }

        // Kitchen behind the window.
        Box(inside,0,2.62f,-1.66f,2*TruckHalf-.2f,1.36f,.04f);
        Box(steel,0,TruckTop-.02f,-.9f,2*TruckHalf-.2f,.04f,1.6f);
        Box(silver,0,TruckSill+.005f,-.9f,2*TruckHalf-.2f,.03f,1.6f);
        foreach(int s in new[]{-1,1}) Box(inside,s*2.03f,2.62f,-.9f,.04f,1.32f,1.6f);
        Box(lamp,.5f,3.24f,-1,.9f,.04f,.12f);
        Box(silver,.72f,2.66f,-1.46f,1.25f,.035f,.36f);
        Box(green,.32f,2.79f,-1.45f,.34f,.22f,.2f);
        for(int i=0;i<4;i++) Drum(i%2==0?white:silver,1.25f-i*.17f,2.735f,-1.45f,.13f,.12f);
        Box(steel,-.75f,2.97f,-1.4f,1.35f,.48f,.52f);
        Box(silver,-.75f,2.73f,-1.18f,1.37f,.07f,.1f);
        Box(steel,.02f,2.09f,-1.25f,.72f,.17f,.5f);
        Drum(silver,.18f,2.24f,-1.25f,.3f,.15f);
        Drum(black,-.18f,2.2f,-1.25f,.32f,.06f);
        Box(white,.68f,2.05f,-.2f,.15f,.1f,.1f);
        Box(steel,.68f,2.055f,-.145f,.12f,.065f,.01f);
        foreach(float x in new[]{.42f,.56f}) Drum(inside,x,2.07f,-.4f,.17f,.12f);
        // Basket of peppers, a plant and a jar at the cab end.
        foreach(float y in new[]{2.03f,2.09f,2.15f}) Box(white,-.6f,y,-.24f,.3f,.018f,.2f);
        for(int i=0;i<9;i++) Ball(red,-.6f+(i%3-1)*.085f,2.17f+i/3%2*.025f,-.24f+(i/3-1)*.055f,.09f,.08f);
        Drum(white,-.86f,2.09f,-.22f,.14f,.18f);
        for(int i=0;i<9;i++)
            Ball(leaf,-.86f+.055f*Mathf.Cos(i*2.4f),2.23f+i*.024f,-.22f+.05f*Mathf.Sin(i*2.4f),.13f-.006f*i,.12f);
        Box(white,-1.08f,2.08f,-.24f,.2f,.17f,.16f);

        // Shelf below the window with cutlery, napkins and sauces.
        Box(silver,0,1.44f,.24f,2.56f,.05f,.44f);
        foreach(int s in new[]{-1,1})
        {
            Tube(steel,new(s*1.2f,1.46f,.42f),new(s*1.2f,1.89f,.03f),.014f);
            Box(silver,s*1.2f,1.89f,.035f,.09f,.06f,.03f);
        }
        Box(green,.44f,1.55f,.2f,.2f,.17f,.14f);
        for(int i=0;i<6;i++) Box(i%2==0?black:steel,.37f+i*.027f,1.665f,.2f,.018f,.13f,.02f,(i-2.5f)*7);
        Box(white,.13f,1.5f,.2f,.29f,.07f,.19f);
        Ball(white,.13f,1.56f,.2f,.2f,.12f);
        foreach(float x in new[]{-.12f,-.28f})
        {
            Drum(x>-.2f?red:black,x,1.555f,.2f,.08f,.18f);
            Drum(white,x,1.56f,.2f,.083f,.07f);
            Drum(x>-.2f?red:black,x,1.69f,.2f,.034f,.1f);
            Drum(gold,x,1.755f,.2f,.04f,.03f);
        }

        Box(black,-.75f,1.33f,.468f,.86f,.13f,.02f);
        Box(white,-.75f,1.33f,.463f,.89f,.16f,.02f);

        // Scaffold tube frame with the banner tied into it.
        const float low=3.55f,high=4.42f,reach=2.2f;
        foreach(float y in new[]{low,high}) Tube(silver,new(-reach,y,-.05f),new(reach,y,-.05f),.05f);
        foreach(int s in new[]{-1,1})
        {
            Tube(silver,new(s*reach,TruckTop+.1f,-.05f),new(s*reach,high,-.05f),.05f);
            Tube(silver,new(s*reach,high,-.05f),new(s*reach,TruckTop+.14f,-1.2f),.04f);
            foreach(float y in new[]{low,high}) Ball(steel,s*reach,y,-.05f,.085f,.085f);
        }
        for(int i=-7;i<=7;i++) foreach(float y in new[]{low,high}) Box(black,i*.29f,y,-.05f,.016f,.066f,.066f,9);
        // The ties at one end let go, so the banner hangs at a slant from the other.
        var hook=new Vector3(1.3f,4.34f,-.02f);
        fallen=Matrix4x4.TRS(hook,Quaternion.Euler(0,0,9),Vector3.one)*Matrix4x4.Translate(-hook);
        Printed(BannerArt,new(0,3.985f,-.02f),2.74f,.713f,Quaternion.identity);
        Box(red,0,3.985f,-.034f,2.74f,.713f,.015f);
        fallen=Matrix4x4.identity;
        for(int i=1;i<=2;i++) Tube(black,new(i*.65f,4.325f-.10f*(2-i),-.03f),new(i*.65f,4.42f,-.05f),.012f);
        foreach(float x in new[]{-.65f,-1.3f}) Tube(black,new(x,4.42f,-.02f),new(x+.05f,4.20f,0),.012f);

        // A steel shutter beside the window hangs from the one hinge that held.
        var hinge=new Vector3(1.36f,2.84f,.06f);
        fallen=Matrix4x4.TRS(hinge,Quaternion.Euler(-4,0,17),Vector3.one)*Matrix4x4.Translate(-hinge);
        Box(steel,1.62f,2.36f,.06f,.56f,1,.025f);
        for(int i=0;i<9;i++) Box(silver,1.62f,1.94f+i*.105f,.078f,.5f,.02f,.014f);
        fallen=Matrix4x4.identity;
        Box(black,hinge.x,hinge.y,.05f,.07f,.1f,.05f);

        // Festoon lights over the window and past the shelf.
        void Strand(Vector3 a,Vector3 b,float sag,int bulbs)
        {
            const int steps=12;
            Vector3 At(float t)=>Vector3.Lerp(a,b,t)+Vector3.down*(4*sag*t*(1-t));
            for(int i=0;i<steps;i++) Tube(black,At((float)i/steps),At((i+1f)/steps),.012f);
            for(int i=0;i<bulbs;i++)
            {
                var p=At((i+.5f)/bulbs);
                Drum(black,p.x,p.y-.03f,p.z,.032f,.05f);
                Ball(i%2==0?lamp:steel,p.x,p.y-.085f,p.z,.06f,.075f);
            }
        }
        Strand(new(1.45f,3.12f,.2f),new(-1.45f,3.08f,.2f),.14f,5);
        Strand(new(1.45f,3.12f,.2f),new(2.13f,2.3f,.05f),.1f,2);
        Strand(new(-1.45f,3.08f,.2f),new(-2.13f,2.15f,.05f),.1f,3);
        Strand(new(1.85f,1.98f,.05f),new(1.2f,1.52f,.05f),.03f,1);
        Strand(new(-1.95f,1.95f,.05f),new(-1.2f,1.52f,.05f),.03f,1);

        // Riveted aluminium skins, a washable kick plate and a vent behind the cooker.
        for(int i=-2;i<=2;i++)
        {
            float x=i*.82f;
            Box(steel,x,2,-2.305f,.012f,2.54f,.012f);
            for(int k=0;k<8;k++) Ball(silver,x, .85f+.33f*k,-2.314f,.023f,.023f);
        }
        foreach(float y in new[]{.81f,3.21f})
        {
            Box(gold,0,y,-2.32f,4.22f,.052f,.025f);
            Box(white,0,y+.045f,-2.32f,4.22f,.014f,.02f);
        }
        Box(silver,0,2.55f,-2.325f,2.85f,.76f,.04f);
        Printed(BannerArt,new(0,2.55f,-2.35f),2.79f,.72f,Quaternion.Euler(0,180,0));
        Box(silver,-.75f,1.43f,-2.32f,1.14f,.54f,.05f);
        Box(seam,-.75f,1.43f,-2.35f,1.06f,.46f,.02f);
        for(int i=0;i<7;i++) Box(silver,-.75f,1.24f+i*.064f,-2.38f,1.065f,.041f,.062f,0,-18);
        for(int i=0;i<10;i++)
            foreach(int s in new[]{-1,1}) Drum(steel,s*1.79f,.885f+i*.114f,.03f,.022f,.012f,true);

        // Door seals, locking rods and hinge straps.

        const float end=TruckHalf+.012f;
        Box(black,end,1.98f,mid,.012f,2.4f,.02f);
        foreach(int s in new[]{-1,1})
        {
            float rod=mid+s*.30f;
            Box(seam,end,1.98f,mid+s*1.035f,.015f,2.43f,.023f);
            foreach(float y in new[]{.77f,3.19f}) Box(seam,end,y,mid+s*.52f,.015f,.022f,1.04f);
            Drum(silver,end+.025f,1.98f,rod,.033f,2.32f);
            foreach(float y in new[]{.94f,1.87f,3.02f})
            {
                Box(steel,end+.024f,y,rod,.065f,.087f,.085f);
                Box(silver,end,y,mid+s*.94f,.035f,.074f,.23f);
                Drum(silver,end+.025f,y,mid+s*1.032f,.05f,.135f);
            }
            Box(silver,end+.044f,1.53f,mid+s*.205f,.045f,.036f,.23f);
            Box(seam,end,.6f,mid+s*.91f,.032f,.155f,.34f);
            Box(gold,end+.015f,.6f,mid+s*.795f,.03f,.105f,.09f);
            Box(white,end+.012f,3.28f,mid+s*.91f,.034f,.064f,.14f);
            Box(silver,end+.01f,1.55f,mid+s*.09f,.04f,.3f,.035f);
            Box(glow,end+.01f,.6f,mid+s*.98f,.03f,.12f,.2f);
        }
        Box(seam,end,.6f,mid,.036f,.15f,.56f);
        Box(gold,end+.022f,.6f,mid,.018f,.115f,.52f);
        for(int i=0;i<6;i++) Box(black,end+.033f,.6f,mid+(i-2.5f)*.072f,.008f,.068f,.036f);
        Box(steel,end+.05f,.42f,mid,.1f,.12f,TruckDepth-.2f);

        // Black cab with a short nose. The lower body and the cabin are separate convex profiles.
        Extrude(black,-2.12f,-.1f,new(-3.98f,.36f),new(-2.17f,.36f),new(-2.17f,1.47f),new(-3.62f,1.47f),new(-3.95f,1.2f));
        Extrude(black,-2.03f,-.19f,new(-3.64f,1.46f),new(-2.17f,1.46f),new(-2.17f,2.38f),new(-2.4f,2.44f),new(-3.02f,2.42f),new(-3.14f,2.36f));
        foreach(int s in new[]{0,1})
        {
            float outer=s==0?-.17f:-2.05f,step=s==0?1:-1;
            void Side(Material m,float proud,params Vector2[] p)
                =>Extrude(m,Mathf.Min(outer-.03f*step,outer+proud*step),Mathf.Max(outer-.03f*step,outer+proud*step),p);
            Side(seam,.004f,new(-3.42f,1.5f),new(-2.4f,1.5f),new(-2.4f,2.24f),new(-3.05f,2.24f));
            Side(glass,.012f,new(-3.34f,1.54f),new(-2.45f,1.54f),new(-2.45f,2.2f),new(-3.03f,2.2f));
            float door=s==0?-.097f:-2.123f;
            foreach(float x in new[]{-2.33f,-3.45f}) Box(seam,x,1.08f,door,.014f,.76f,.014f);
            Box(seam,-2.89f,.7f,door,1.12f,.014f,.014f);
            Box(silver,-2.5f,1.33f,door+.015f*step,.17f,.045f,.04f);
            Box(lamp,-3.86f,.93f,door,.1f,.11f,.05f);
            Tube(steel,new(-3.3f,1.56f,outer),new(-3.42f,1.66f,outer+.2f*step),.025f);
            Box(black,-3.43f,1.74f,outer+.22f*step,.06f,.3f,.17f);
            Box(silver,-2.87f,1.48f,door,.99f,.022f,.025f);
            Box(seam,-2.69f,1.88f,outer+.018f*step,.026f,.68f,.016f);
            Box(steel,-2.52f,.52f,door+.03f*step,.47f,.064f,.14f);
            // Wheels: tyre, pale rim, dark centre and hub.
            foreach(float x in new[]{.57f,-2.88f})
            {
                float face=s==0?-.02f:-TruckDepth+.02f;
                Drum(seam,x,.36f,face-.13f*step,.72f,.26f,true);
                Vector3 Arch(int k)=>new(x+.401f*Mathf.Cos(k*Mathf.PI/14),.36f+.401f*Mathf.Sin(k*Mathf.PI/14),face);
                for(int k=0;k<14;k++) Tube(steel,Arch(k),Arch(k+1),.048f);
                Drum(steel,x,.36f,face-.115f*step,.5f,.25f,true);
                Drum(silver,x,.36f,face-.11f*step,.46f,.25f,true);
                Drum(steel,x,.36f,face-.105f*step,.37f,.25f,true);
                Drum(silver,x,.36f,face-.1f*step,.3f,.25f,true);
                Drum(black,x,.36f,face-.09f*step,.12f,.25f,true);
                for(int i=0;i<8;i++)
                    Drum(black,x+.108f*Mathf.Cos(i*Mathf.PI/4),.36f+.108f*Mathf.Sin(i*Mathf.PI/4),face-.095f*step,.032f,.25f,true);
            }
            Box(steel,-2.88f,.735f,s==0?-.09f:-2.13f,.82f,.05f,.05f);
        }
        // Windscreen, grille and bumper.
        Extrude(glass,-1.95f,-.27f,new(-3.6f,1.54f),new(-3.56f,1.52f),new(-3.12f,2.3f),new(-3.16f,2.32f));
        foreach(float z in new[]{-.68f,-1.5f})
        {
            Tube(seam,new(-3.625f,1.53f,z),new(-3.54f,1.73f,z+.14f),.021f);
            Tube(seam,new(-3.555f,1.70f,z-.19f),new(-3.52f,1.76f,z+.45f),.029f);
        }
        Box(steel,-3.98f,.98f,-1.11f,.04f,.24f,1.2f);
        for(int i=0;i<3;i++) Box(silver,-4,.91f+i*.07f,-1.11f,.02f,.014f,1.16f);
        foreach(float z in new[]{-.33f,-1.89f}) Drum(white,-3.96f,.98f,z,.01f,.01f);
        foreach(float z in new[]{-.33f,-1.89f}) Box(white,-3.985f,.98f,z,.04f,.17f,.24f);
        Box(steel,-4,.5f,-1.11f,.14f,.2f,2.08f);

        // Standing tables, menu board, chalkboard and the wrapped bin.
        foreach(var p in new[]{new Vector2(1.15f,1.95f),new Vector2(-2.3f,1.95f)})
        {
            // One was kicked over. Nobody can stand in it, just as before.
            bool over=p.x<0;
            if(over) fallen=Matrix4x4.TRS(new(p.x+.42f,.50f,p.y),Quaternion.Euler(0,24,0)*Quaternion.Euler(0,0,91),Vector3.one)*Matrix4x4.Translate(new(-p.x,0,-p.y));
            Drum(black,p.x,1.055f,p.y,1.06f,.035f);
            Drum(steel,p.x,1.035f,p.y,1.03f,.02f);
            foreach(int s in new[]{-1,1}) foreach(int side in new[]{-1,1})
                Tube(steel,new(p.x-s*.36f,1.04f,p.y+side*.17f),new(p.x+s*.36f,0,p.y+side*.17f),.028f);
            foreach(int side in new[]{-1,1})
                Tube(steel,new(p.x+side*.35f,.03f,p.y-.17f),new(p.x+side*.35f,.03f,p.y+.17f),.026f);
            fallen=Matrix4x4.identity;
            if(over) for(int i=0;i<7;i++) Box(white,p.x-.5f+.17f*i,.012f+.001f*i,p.y+.45f+.13f*(i*5%4),.17f,.004f,.1f,0,0,i*47);
            else
            {
                Box(black,p.x+.12f,1.115f,p.y-.12f,.22f,.09f,.13f);
                for(int i=0;i<4;i++) Box(white,p.x+.12f,1.17f+i*.004f,p.y-.12f,.17f,.004f,.1f,0,0,i*9);
            }
            var table=Group(truck,"Table",new(p.x,.53f,p.y)).gameObject.AddComponent<CapsuleCollider>();
            table.height=1.07f;table.radius=.51f;
        }
        var board=new Vector3(2.02f,0,.72f);
        var turned=Quaternion.Euler(0,-14,0);
        foreach(int s in new[]{-1,1})
        {
            var lean=turned*Quaternion.Euler(-13*s,0,0);
            var centre=board+turned*new Vector3(0,.56f,.13f*s);
            Put(white,cube,Matrix4x4.TRS(centre,lean,new(.66f,1.12f,.03f)));
            if(s==1) Printed(MenuArt,centre+lean*new Vector3(0,.02f,.018f),.59f,.99f,lean);
        }
        Solid("Menu board",board.x,.55f,board.z,.62f,1.1f,.42f);
        var slate=Quaternion.Euler(-9,4,0);
        var chalk=new Vector3(1.22f,.41f,.17f);
        Put(black,cube,Matrix4x4.TRS(chalk,slate,new(.6f,.84f,.035f)));
        Printed(ChalkArt,chalk+slate*new Vector3(0,0,.02f),.56f,.8f,slate);
        var bin=new Vector3(-1.98f,0,.6f);
        Drum(black,bin.x,.4f,bin.z,.52f,.8f);
        Drum(steel,bin.x,.81f,bin.z,.55f,.05f);
        Printed(WrapArt,bin+Vector3.up*.42f,0,.44f,Quaternion.identity,.265f,188);
        Solid("Bin",bin.x,.41f,bin.z,.46f,.82f,.46f);

        foreach(var pair in pieces)
        {
            var part=Group(truck,"Truck detail",Vector3.zero);
            var mesh=new Mesh{name="Kom Thai",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.CombineMeshes(pair.Value.ToArray());
            if(pair.Key==glass) Glazing.Add(part,mesh.vertices,mesh.triangles);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
        }

        // The perk on the shelf.
        mealTray=Group(truck,NightWatch.MealName,TrayOffset);
        Shape(mealTray,"Bowl",Vector3.zero,new(.36f,.23f,.34f),silver,PrimitiveType.Sphere);
        Shape(mealTray,"Rim",Vector3.up*.067f,new(.37f,.022f,.35f),silver,PrimitiveType.Cylinder);
        Shape(mealTray,"Broth",Vector3.up*.093f,new(.32f,.01f,.3f),gold,PrimitiveType.Cylinder);
        for(int i=0;i<10;i++)
            Shape(mealTray,"Garnish",new(.09f*Mathf.Cos(i*2),.114f,.08f*Mathf.Sin(i*2)),new(.075f,.038f,.04f),
                i%3==0?green:i%3==1?red:gold,PrimitiveType.Sphere);
        foreach(int s in new[]{-1,1})
            Shape(mealTray,"Chopstick",new(.1f+s*.022f,.2f,0),new(.012f,.36f,.012f),gold)
                .localRotation=Quaternion.Euler(0,0,-24+s*6);
        var tag=Sign(truck,new(-.75f,1.33f,.483f),NightWatch.MealName+" / "+NightWatch.MealPrice,.011f,new Color(1,.94f,.78f));
        tag.transform.localRotation=Quaternion.Euler(0,180,0);

        void Lamp(string name,Vector3 at,float range,float power)
        {
            var light=Group(truck,name,at).gameObject.AddComponent<Light>();
            light.color=new Color(1,.68f,.4f);light.range=range;light.intensity=power;
        }
        Lamp("Serving light",new(0,2.7f,1.3f),8,6);
    }

    // Everything above the shelf, window sill and bonnet is out of bounds: walkers cannot follow there.
    void SealFoodTruck()
    {
        void Seal(float x,float y,float z,float w,float d)
            =>PlayerBlock(truckRoot,new Vector3(x,(y+5)*.5f,z),new(w,5-y,d));
        Seal(0,1.9f,-TruckDepth*.5f,2*TruckHalf+.12f,TruckDepth+.12f);
        Seal(0,1.4f,.24f,2.56f,.46f);
        Seal(-3.1f,1.25f,-1.1f,1.95f,2.1f);
    }
}
