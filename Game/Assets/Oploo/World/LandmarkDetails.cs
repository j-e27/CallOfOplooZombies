using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    static readonly Vector3 Hall=NightWatch.SurveyHall,HallFront=NightWatch.HallFront;

    // Remove just the two survey triangles spanning the street face. Keep the
    // floor, roof and connected buildings in the same moving mesh and collider.
    internal static void OpenHall()
    {
        var shell=GameObject.Find("BAG 1702100000004396");
        var mesh=shell.GetComponent<MeshFilter>().mesh;
        var vertices=mesh.vertices;
        var walls=mesh.GetTriangles(0);
        bool Front(int i)=>Mathf.Abs(Vector3.Dot(vertices[walls[i]]-Hall,HallFront))<.08f;
        int kept=0;
        for(int i=0;i<walls.Length;i+=3)
        {
            if(Front(i) && Front(i+1) && Front(i+2)) continue;
            for(int j=0;j<3;j++) walls[kept++]=walls[i+j];
        }
        mesh.SetTriangles(walls,0,kept,0);
        shell.GetComponent<MeshCollider>().sharedMesh=mesh;
        GameObject.Find("De Oude Heerlijkheid \u2022 forecourt/Door fronts").GetComponent<BoxCollider>().enabled=false;
    }

    // The baked front spans all seven bays. Clear both entrances and the old door hardware.
    internal static int StripHall(string batch,Vector3[] points,int[] indices,int count)
    {
        if(batch is not ("Brass" or "Ink" or "SlateTrim" or "MillBase" or "Sill" or "Frame" or "Glass" or "Plinth" or "MillRed")) return count;
        var along=Vector3.Cross(Vector3.up,HallFront);
        bool Old(Vector3 point)
        {
            var p=point-Hall;
            float x=Vector3.Dot(p,along),z=Vector3.Dot(p,HallFront);
            int bay=Mathf.RoundToInt(x/2.05f);
            // Loose brick blocks stuck through both ends of the roof.
            if(batch is "MillBase" or "Plinth" or "SlateTrim" && Mathf.Abs(x)>6.6f && Mathf.Abs(x)<8.2f && z> -4.6f && z<.4f && p.y>4.6f && p.y<6.4f) return true;
            if(batch=="SlateTrim") return false;
            // The skirting of the old front runs on across both doorways.
            if(batch=="Plinth") return Mathf.Abs(x)<7.9f && z> -.1f && z<.05f && p.y> -.1f && p.y<.36f;
            // Thin red strokes on red brick: nobody could read the name from the square.
            if(batch=="MillRed") return Mathf.Abs(x)<3.4f && z>.1f && z<.6f && p.y>3.3f && p.y<4.7f;
            if(Mathf.Abs(x)>7.66f || z<-.1f || z>.59f) return false;
            if(batch is "MillBase" or "Sill") return z<.36f && p.y<5.13f;
            if((bay==0 || bay==3) && Mathf.Abs(x-bay*2.05f)<.9f && p.y<3.07f && z>.28f) return true;
            if(batch is not ("Brass" or "Ink")) return false;
            return bay!=0 && Mathf.Abs(bay)<=3 && Mathf.Abs(x-bay*2.05f)<.17f && z>.48f && z<.58f && p.y>0 && p.y<2.62f;
        }
        int kept=0;
        for(int i=0;i<count;i+=3)
        {
            if(Old(points[indices[i]]) && Old(points[indices[i+1]]) && Old(points[indices[i+2]])) continue;
            for(int j=0;j<3;j++) indices[kept+j]=indices[i+j];
            kept+=3;
        }
        return kept;
    }

    // Attach surveyed details to the same district roots as the houses.
    void LandmarkDetails(Transform detail,Transform north,Mesh unit,Material enamel,Material glass)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var up=Vector3.up;
        Vector3 hall=Hall,front=HallFront;
        var along=Vector3.Cross(up,front);
        var bays=new List<(Vector3,Vector3,float,float,int)>();
        var sills=new HouseMesh();
        for(int i=-3;i<=3;i++)
        {
            if(i==0 || i==3) continue;
            var centre=hall+front*.43f+along*(2.05f*i);
            bays.Add((centre+up*1.59f,front,1.44f,1.84f,2));
            sills.Profile(centre+up*.615f,front,1.62f,.096f,(0,0),(0,.22f),(.014f,.244f));
        }
        // The other two bays are open doorways.
        BuildWindowBatch(Group(north,"Hall windows",Vector3.zero),bays,unit,enamel,glass,false,
            w=>new(.745f,7.4f+Vector3.Dot(w.Item1-hall,along),1.55f,14.8f));
        sills.Attach(north,"Hall stone aprons",Surface("Sill"));
    }

    // In the last days people signed up here for a seat on a bus that never came.
    static void Registration(Transform room)
    {
        // The room looks out along +z. Both doorways and the floor before the machine stay free.
        const float G=.05f;
        var wood=new HouseMesh();
        void Board(Vector3 centre,Vector3 size,Quaternion turn)=>wood.Box(centre,turn*Vector3.right*size.x,turn*Vector3.up*size.y,turn*Vector3.forward*size.z);
        void Chair(float x,float z,float yaw,bool fallen)
        {
            var turn=Quaternion.Euler(0,yaw,0)*(fallen?Quaternion.Euler(-90,0,0):Quaternion.identity);
            var foot=new Vector3(x,G+(fallen?.20f:0),z);
            void Part(Vector3 p,Vector3 size)=>Board(foot+turn*p,size,turn);
            Part(new(0,.45f,0),new(.42f,.035f,.42f));
            Part(new(0,.80f,.20f),new(.40f,.22f,.03f));
            foreach(int s in new[]{-1,1})
            {
                Part(new(s*.18f,.22f,-.18f),new(.035f,.44f,.035f));
                Part(new(s*.18f,.45f,.19f),new(.035f,.90f,.035f));
            }
        }
        Board(new(-5.1f,G+.74f,-3.7f),new(1.9f,.045f,.75f),Quaternion.Euler(0,8,0));
        foreach(int a in new[]{-1,1}) foreach(int b in new[]{-1,1})
            Board(new Vector3(-5.1f,G+.37f,-3.7f)+Quaternion.Euler(0,8,0)*new Vector3(a*.86f,0,b*.31f),new(.06f,.72f,.06f),Quaternion.Euler(0,8,0));
        var block=Group(room,"Registration table",new(-5.1f,.45f,-3.7f)).gameObject.AddComponent<BoxCollider>();
        block.size=new(1.9f,.9f,.8f);
        Chair(-5.4f,-4.55f,176,false);
        Chair(-4.5f,-4.7f,205,true);
        Chair(-6.35f,-1.2f,98,false);
        Chair(-6.2f,-1.95f,60,true);
        wood.Attach(room,"Registration furniture",Leftover.wood);
        new Scene(room,"Registration",Vector3.zero,180,61)
            .Carton(6.35f,G,2.9f,14,.5f,false).Carton(6.3f,G+.37f,2.92f,-8,.40f).Carton(5.75f,G,5.0f,24,.44f)
            .Clothes(5.6f,G,1.7f,.35f,4).Suitcase(4.3f,G,5.05f,12,3).Suitcase(3.8f,G,4.95f,-16,1,.5f)
            .Candles(5.3f,G+.765f,3.72f,.5f,5,.3f).Tins(4.75f,G+.765f,3.65f,.2f,4)
            .SleepingBag(-2.55f,G,4.55f,90,2).Backpack(-3.9f,G,5.1f,-14,0).Shoes(-1.7f,G,3.9f,30)
            .Board(2.75f,G,5.28f,1.9f,1.2f).Missing(2.75f,1.35f+G+.34f,5.255f,6,3)
            .Message("REGISTRATIE\nEVACUATIE\nBUS 23: VOL",5.55f,1.5f,5.36f,1.5f,.86f,.0235f,0,0)
            .Finish(.05f);
    }

    static void HallInterior(Transform detail,Transform north)
    {
        var room=Group(north,"De Oude Heerlijkheid",Hall);
        room.localRotation=Quaternion.LookRotation(HallFront);
        var batches=new Dictionary<string,HouseMesh>();
        void Panel(string finish,Vector3 centre,Vector3 size,bool solid=false)
        {
            if(!batches.TryGetValue(finish,out var mesh)) batches[finish]=mesh=new HouseMesh();
            mesh.Box(centre,size);
            if(!solid) return;
            var wall=room.gameObject.AddComponent<BoxCollider>();
            wall.center=centre;
            wall.size=size;
        }

        // Two exits onto the square keep a pursuing wave from trapping a buyer.
        void Bay(float left,float right)
        {
            float x=(left+right)*.5f,w=right-left;
            Panel("MillBase",new(x,1.35f,.07f),new(w,2.7f,.36f),true);
            Panel("Sill",new(x,.37f,.29f),new(w,.74f,.12f));
            Panel("Timber",new(x,.52f,-.14f),new(w,1.04f,.08f));
        }
        Bay(-7.6f,-.99f);
        Bay(.99f,5.25f);
        Bay(7.05f,7.6f);
        Panel("MillBase",new(0,3.91f,.07f),new(15.2f,2.42f,.36f),true);
        foreach(float x in new[]{0f,6.15f})
        {
            float half=x==0?.99f:.9f;
            foreach(float side in new[]{-1f,1f})
                Panel("Frame",new(x+side*half,1.36f,.14f),new(.12f,2.72f,.67f));
            Panel("Sill",new(x,.025f,.07f),new(2*half,.05f,.36f));
            Panel("Frame",new(x,2.68f,.14f),new(2*half+.12f,.14f,.67f));
        }

        // A timber-panelled former meeting room with a tiled floor, beams and brass pendants.
        Panel("Limestone",new(0,2,-5.75f),new(13.9f,4,.32f),true);
        Panel("Timber",new(0,.6f,-5.53f),new(13.9f,1.2f,.15f));
        Panel("Brass",new(0,1.22f,-5.51f),new(13.9f,.045f,.18f));
        for(int i=-13;i<=13;i++)
            Panel("Oak",new(i*.5f,.62f,-5.44f),new(.046f,1.16f,.055f));
        foreach(float side in new[]{-1f,1f})
        {
            Panel("MillBase",new(side*6.96f,2,-2.83f),new(.24f,4,5.7f),true);
            Panel("Timber",new(side*6.8f,.59f,-2.83f),new(.12f,1.18f,5.7f));
        }
        Panel("Ivory",new(0,3.88f,-2.86f),new(14,.14f,5.8f),true);
        for(int x=-11;x<11;x++)
        for(int z=0;z<9;z++)
            Panel((x+z)%2==0?"Limestone":"Graphite",new((x+.5f)*.63f,.023f,-.1f-(z+.5f)*.62f),new(.63f,.046f,.62f));
        HouseMesh shade=new(),globe=new();
        for(int i=-2;i<=2;i++)
        {
            float x=i*2.75f;
            Panel("Timber",new(x,3.69f,-2.85f),new(.18f,.28f,5.8f));
            if(i%2!=0) continue;
            var bulb=new Vector3(x,3.01f,-2.46f);
            Panel("Graphite",bulb+Vector3.up*.29f,new(.035f,.58f,.035f));
            shade.Tube(bulb+Vector3.up*.14f,bulb-Vector3.up*.10f,.07f,.31f,16);
            for(int k=0;k<4;k++) globe.Tube(bulb+Vector3.up*(.02f-.045f*k),bulb+Vector3.up*(-.025f-.045f*k),
                .1f*Mathf.Sin(Mathf.PI*(k+.5f)/5),.1f*Mathf.Sin(Mathf.PI*(k+1.5f)/5),12);
            var lamp=Group(room,"Pendant",bulb-Vector3.up*.24f).gameObject.AddComponent<Light>();
            lamp.color=new Color(1,.73f,.47f);
            lamp.intensity=2.6f;
            lamp.range=6;
        }
        foreach(var pair in batches)
            pair.Value.Attach(room,pair.Key,detail.Find(pair.Key).GetComponent<MeshRenderer>().sharedMaterial);
        shade.Attach(room,"Lamp shades",detail.Find("Brass").GetComponent<MeshRenderer>().sharedMaterial);
        globe.Attach(room,"Lamp globes",Finish(new(1,.78f,.5f),"Render",1.1f),false);

        // The name on a painted board over the middle door, cream on dark green.
        var board=new HouseMesh();
        board.Box(new(0,4.15f,.30f),new(5.5f,.62f,.07f));
        var edge=new HouseMesh();
        foreach(float s in new[]{-1f,1f})
        {
            edge.Box(new(0,4.15f+s*.31f,.31f),new(5.58f,.045f,.10f));
            edge.Box(new(s*2.76f,4.15f,.31f),new(.045f,.66f,.10f));
        }
        board.Attach(room,"Name board",Finish(new(.055f,.15f,.105f),"Timber"));
        edge.Attach(room,"Name board",Finish(new(.66f,.58f,.42f),"Timber"));
        Lettered(room,new(0,4.13f,.345f),"DE OUDE HEERLIJKHEID",.066f,new Color(.96f,.89f,.72f),.16f)
            .transform.localRotation=Quaternion.Euler(0,180,0);
        Registration(room);
    }
}
