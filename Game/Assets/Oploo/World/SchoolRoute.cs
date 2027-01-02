using System.Collections.Generic;
using UnityEngine;

// Distances run from the original west edge towards the school.
public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        internal static bool Ready { get; private set; }
        Transform cordon;
        readonly Transform district=Group(null,"Vloetweg",Vector3.zero);
        readonly List<BoxCollider> oldEdges=new();
        readonly Dictionary<Material,HouseMesh> batches=new();
        readonly Material brick=Finish(new(.72f,.53f,.41f),"MillBase"), cream=Finish(new(.83f,.79f,.69f),"Render"),
            slate=Finish(new(.28f,.31f,.34f),"Slate"), iron=Finish(new(.14f,.17f,.18f),"Graphite"),
            // The paint has faded like that on the Grotestraat. A little light of its own keeps signs readable at night.
            panes=Finish(new(.24f,.38f,.46f),"Graphite",.12f),
            pave=Finish(new(.65f,.61f,.54f),"Pavers"), lawn=Finish(new(.72f,.65f,.46f),"Grass"),
            hedge=Finish(new(.30f,.235f,.15f),"Grass"), red=Finish(new(.56f,.115f,.085f),"Graphite"),
            green=Finish(new(.10f,.33f,.20f),"Graphite",.05f), gold=Finish(new(.72f,.50f,.18f),"Graphite",.08f),
            rust=Finish(new(.54f,.29f,.16f),"Graphite"), blue=Finish(new(.12f,.28f,.42f),"Graphite",.06f);
        // The entire district is authored in one frame. Move the frame once,
        // keeping all distances between the shops and the school unchanged.
        internal static readonly Vector3 Offset=new(75,0,106);
        internal static Vector3 Start=>LocalStart+Offset;
        internal static Vector3 Along(float distance,float side=0)=>LocalAlong(distance,side)+Offset;
        static readonly Vector3 LocalStart=new(-120,0,-189);
        internal static Vector3 Monument=>Along(31,-7.8f);
        static readonly Quaternion Street=Quaternion.Euler(0,143.13f,0);
        static Vector3 LocalAlong(float distance,float side=0)=>LocalStart+Street*new Vector3(distance,0,side);
        readonly List<(Vector3,Vector3,float,float,int)> windows=new();
        readonly Dictionary<Vector3,float> publicRooms=new();
        readonly List<GameObject> trees=new();
        readonly Material tiles=new(VillageSurface("Slate")){
            mainTexture=Resources.Load<Texture2D>("HouseTiles"),
            mainTextureScale=Vector2.one, color=new(.46f,.46f,.48f)};
        readonly Material stone=Finish(new(.78f,.77f,.76f),"Render");
        readonly Material concrete=Finish(new(.74f,.72f,.7f),"Render");
        readonly Material teal=Finish(new(.18f,.33f,.31f),"Graphite");
        readonly Material plinth=Finish(new(.42f,.36f,.33f),"MillBase");
        readonly Material tan=Finish(new(.82f,.70f,.50f),"MillBase");
        readonly Material clay=new(VillageSurface("Slate")){
            mainTexture=Resources.Load<Texture2D>("HouseTiles"),
            mainTextureScale=Vector2.one, color=new(.84f,.47f,.31f)};
        Transform frame;

        HouseMesh Batch(Material m)
        {
            if(!batches.TryGetValue(m,out var mesh)) batches[m]=mesh=new HouseMesh();
            return mesh;
        }
        void Frame(string name,Vector3 position,float yaw=0)
        {
            Flush();
            frame=Group(district,name,position);
            frame.localRotation=Quaternion.Euler(0,yaw,0);
        }
        readonly StreetBlocks blocks=new();
        void Flush()
        {
            // The church shelter moves, and the evacuation and the cordon come and go.
            bool still=frame && frame.parent==district && frame!=churchStop && frame!=evacuation && frame!=cordon;
            foreach(var pair in batches)
            {
                if(still && pair.Key!=clearGlass && pair.Value.Join(blocks,district.worldToLocalMatrix*frame.localToWorldMatrix,pair.Key))
                {
                    if(pair.Key==panes) pair.Value.Glaze(frame);
                    continue;
                }
                var made=pair.Value.Attach(frame,frame.name,pair.Key,pair.Key!=clearGlass);
                if(pair.Key==clearGlass) pair.Value.Glaze(frame,made,frame==churchStop);
                else if(pair.Key==panes) pair.Value.Glaze(frame);
            }
            batches.Clear();
        }
        void Solid(Vector3 centre,Vector3 size)
        {
            var c=frame.gameObject.AddComponent<BoxCollider>();
            c.center=centre;
            c.size=size;
        }
        void Block(Material m,Vector3 centre,Vector3 size)
        {
            Batch(m).Box(centre,size);
            Solid(centre,size);
        }
        void Name(string text,float x,float y,float z,float size)
            =>Sign(frame,new(x,y,z),text,size,Color.white);

        internal SchoolRoute()
        {
            HousePaths.ResetSchool();
            blocks.Keep(warm,white,beacon);
            tiles.SetTexture("_BumpMap",Resources.Load<Texture2D>("HouseTiles_nor"));
            clay.SetTexture("_BumpMap",Resources.Load<Texture2D>("HouseTiles_nor"));
            foreach(var group in Object.FindObjectsByType<LODGroup>())
                if(group.name.StartsWith("Village tree ") && group.name.EndsWith("(Clone)")) trees.Add(group.gameObject);
            // Unity hands them over in any order, which gave the street other trees after every start.
            static (string,float,float) Place(GameObject tree)=>(tree.name,tree.transform.position.x,tree.transform.position.z);
            trees.Sort((left,right)=>Place(left).CompareTo(Place(right)));
            foreach(var edge in Object.FindObjectsByType<BoxCollider>())
                if(edge.name=="Edge") oldEdges.Add(edge);
            Frame("Survey extension",Vector3.zero);
            // The district now overlaps the south-west of the original survey.
            Block(lawn,new(-237.5f,-.488f,-225),new(85,1,170));
            Block(lawn,new(-137.5f,-.488f,-308),new(115,1,4));
            foreach(var (x,z,w,d) in new (float,float,float,float)[]{
                (120,0,1,402),(0,200,242,1),(-120,83,1,234),(57.5f,-200,125,1),
                (-162.5f,-34,85,1),(-205,-119,1,170),(-105,-204,200,1),(-5,-202,1,4)})
                Solid(new Vector3(x,45,z)-Offset,new(w,100,d));

            Frame("Village paving", -Offset);
            Roads();
            Frame("Vloetweg carriageway",LocalStart,143.13f);
            StreetLamps(158);
            Frame("Vloetweg junction",LocalAlong(23),-126.87f);
            StreetLamps(18);
            Frame("Deken bend",LocalAlong(20,-17),143.13f);
            StreetLamps(28);
            Frame("Deken Schmerlingstraat",LocalAlong(46.67f,-17),180);
            StreetLamps(83);
            Frame("Blauwstraat",new(-250,0,-287),-90);
            StreetLamps(90);
            VillageStops();
            VloetwegVerge();
            Shops();
            Frame("Wielertroon",Monument-Offset,-36.87f);
            Throne();
            Cafe();
            Station();
            int first=windows.Count;
            Practice();
            int lessons=windows.Count;
            Chapel();
            School();
            SchoolWing();
            for(int i=first;i<windows.Count;i++) publicRooms[windows[i].Item1]=i<lessons?7.2f:9;
            Frame("Village gardens",Vector3.zero);
            for(int i=0;i<8;i++)
            {
                float x=-162-11*i;
                if(x< -192) Hedge(new(x,1,-175),new(10.9f,2,2));
                if(x< -192) Tree(x,-170+(i%3)*3);
                Tree(x,-300);
            }
            for(int i=0;i<6;i++) Tree(-110-i*17,-248-i*8);
            for(int i=0;i<10;i++) Tree(-272+i*5,-298+i%3*3);
            // Continue the line of trees along the new bend, beyond the fences.
            foreach(var (distance,side) in new[]{(-12,14),(-6,13),(6,12)})
            {
                var verge=LocalAlong(distance,side);
                Tree(verge.x,verge.z);
            }
            Tree(-159,-188);
            Tree(-151,-186);
            Tree(-199,-216);
            Tree(-241,-215);
            Tree(-241,-208);
            for(int i=0;i<9;i++)
            {
                var verge=LocalAlong(18+i*11,30);
                Tree(verge.x,verge.z);
            }
            for(int i=0;i<5;i++)
            {
                Frame("Deken Schmerlingstraat house",new(-169-i*15,0,-194),i%2*4);
                Building(11,10,5.6f,i%2==0?brick:cream);
                Home(i,10);
                Roof(11,10,5.6f,i%2==0?clay:slate);
                Batch(cream).Box(new(0,5.55f,-.21f),new(11.6f,.24f,.43f));
                Batch(brick).Box(new(3.3f,7.3f,4),new(.84f,3.8f,.84f));
                Batch(pave).Box(new(0,.044f,-2.1f),new(1.7f,.05f,4.2f));
                for(int s=-1;s<=1;s+=2) Hedge(new(s*3.6f,.46f,-3.3f),new(4.6f,.92f,.65f));
                for(int j=-1;j<=1;j++)
                {
                    Window(3.4f*j,4.15f,1.62f,1.53f);
                    Window(3.4f*j,1.48f,j==0?1.12f:2.5f,j==0?2.55f:1.75f);
                }
            }
            // Close gaps between the commercial buildings with residential frontages.
            foreach(var (distance,side) in new[]{(30,1),(46,1),(84,-1),(127,-1)})
            {
                Frame("Vloetweg house",LocalAlong(distance,side*10),side>0?143.13f:-36.87f);
                Building(11,9,5.6f,distance==84?tan:brick);
                Home(distance/2,9);
                Roof(11,9,5.6f,distance%2==0?clay:slate);
                for(int j=-1;j<=1;j++)
                {
                    Window(3.35f*j,4.25f,1.66f,1.5f);
                    Window(3.35f*j,1.44f,j==0?1.12f:2.52f,j==0?2.45f:1.75f);
                }
                Hedge(new(-3.2f,.52f,-3),new(4.35f,1,.65f));
                Batch(pave).Box(new(0,.044f,-2.4f),new(1.75f,.05f,4.8f));
            }
            Neighbourhood();
            Blauwstraat();
            Evacuation();
            LastDays();
            Frame("Survival perimeter",Vector3.zero);
            cordon=frame;
            Frame("Vloetweg direction", -Offset);
            frame.SetParent(cordon,true);
            // Mark the turning beside the paid gate from the fairground side.
            Batch(iron).Box(new(-18.45f,1.1f,-75),new(.08f,2.2f,.08f));
            Batch(cream).Box(new(-18.45f,2.15f,-75),new(1.95f,.48f,.075f));
            Batch(blue).Box(new(-18.45f,2.15f,-74.96f),new(1.89f,.42f,.02f));
            var direction=Sign(frame,new(-18.45f,2.15f,-74.94f),"VLOETWEG",.045f,Color.white);
            direction.transform.localRotation=Quaternion.Euler(0,180,0);
            Flush();
            frame=cordon;
            // The boundary steps back around the forecourt of the chapel, which closes the view along Blauwstraat.
            Hedge(new(-258,1.35f,-284.35f),new(.8f,2.7f,14.3f));
            Hedge(new(-258,1.35f,-223.65f),new(.8f,2.7f,82.3f));
            foreach(float z in new[]{-277.2f,-264.8f}) Hedge(new(-259.7f,1.35f,z),new(3.4f,2.7f,.8f));
            void Verge(float a,float b)=>Hedge(new(-122,1.35f,(a+b)/2),new(.8f,2.7f,b-a));
            Verge(-291.5f,VillageBoundary.East[^1].y-Offset.z);
            Verge(VillageBoundary.West[^1].y-Offset.z,-182.5f);
            foreach(float z in new[]{-291f,-183f}) Hedge(new(-190,1.35f,z),new(136,2.7f,.8f));
            Flush();
            var shader=Resources.Load<Shader>("OplooWindow");
            if(shader && shader.isSupported)
            {
                var glass=new Material(shader);
                glass.SetTexture("_Clouds",LookClouds());
                var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.SetActive(false);
                var unit=cube.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(cube);
                // Up to 11 casing pieces of 24 vertices each per opening. Keep
                // neighbouring facades together and well below the 16-bit limit.
                const int perBatch=160;
                var enamel=new Material(VillageSurface("Ivory")){name="Grubby frames",color=Grubby};
                enamel.SetFloat("_Smoothness",.15f);
                for(int i=0;i<windows.Count;i+=perBatch)
                {
                    var panes=windows.GetRange(i,Mathf.Min(perBatch,windows.Count-i));
                    BuildWindowBatch(district,panes,unit,enamel,glass,false,
                        pane=>
                        {
                            // Rows of tables behind the windows of the practice and the school, and a board on the wall of a classroom.
                            var room=StreetRoom(pane);
                            if(publicRooms.TryGetValue(pane.Item1,out float wide)) (room.y,room.w)=(room.y/room.w*wide,wide);
                            return room;
                        });
                }
            }
            blocks.Finish(district);
            district.position=Offset;
            Overgrow();
        }
        internal void Show(bool on,bool survival)
        {
            foreach(var edge in oldEdges) edge.enabled=!on;
            district.gameObject.SetActive(on);
            churchStop.localPosition=compactStop-(survival?Vector3.zero:CompactVillage.Shift);
            cordon.gameObject.SetActive(survival);
            evacuation.gameObject.SetActive(survival);
            Ready=survival;
            Physics.SyncTransforms();
        }

        readonly List<(Light lamp,float daytime)> lights=new();
        void Lamp(Vector3 point,float reach,bool cool=false,float daytime=0)
        {
            var lamp=Group(frame,"Porch lantern",point).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.shadows=LightShadows.None;
            lamp.range=reach;
            lamp.color=cool?new Color(.74f,.89f,1):new Color(1,.7f,.42f);
            lights.Add((lamp,daytime));
        }
        // A lamp on a post hangs twice as high as one in a porch.
        const float PostReach=12.5f;
        // The roads and their loose stones were made with whatever the light was at that moment.
        internal void FollowStreet(NightFinish finish)
        {
            Material brick=VillageSurface("Pavers"),foot=VillageSurface("Footway");
            foreach(var part in district.GetComponentsInChildren<MeshRenderer>(true))
                if(part.sharedMaterial==brick || part.sharedMaterial==foot) finish.Match(part);
        }
        internal void LightAt(float dusk)
        {
            foreach(var (lamp,daytime) in lights) lamp.intensity=Mathf.Lerp(daytime,lamp.range==PostReach?13:4.2f,dusk);
            warm.SetFloat("_Glow",.12f+2.6f*dusk);
            white.SetFloat("_Glow",.65f+1.33f*dusk);
            beacon.SetFloat("_Glow",.12f+1.25f*dusk);
        }
        Transform churchStop;
        Vector3 compactStop;
        void VillageStops()
        {
            // The church shelter opens towards Grotestraat.
            var pose=Shuttle.AtStop(1);
            Frame("Sint Matthias shelter",pose.World(new Vector3(4.35f,0,2.4f))-Offset,pose.Degrees+90);
            churchStop=frame;
            compactStop=frame.localPosition;
            Batch(footPaving).Box(new(0,.045f,0),new(6,.05f,2.42f));
            Block(iron,new(0,2.53f,0),new(3.84f,.105f,1.64f));
            Block(clearGlass,new(0,1.27f,.71f),new(3.65f,2.46f,.036f));
            for(int s=-1;s<=1;s+=2)
            {
                Block(clearGlass,new(1.81f*s,1.27f,.04f),new(.038f,2.46f,1.36f));
                foreach(float z in new[]{-.65f,.7f})
                    Block(cream,new(1.81f*s,1.29f,z),new(.074f,2.5f,.074f));
                Batch(iron).Box(new(s*.8f,.3f,.29f),new(.07f,.54f,.41f));
            }
            // BusView puts the only sign at each stop.
            Bin(-2.27f,-.42f);
            Block(teal,new(0,.54f,.28f),new(2.38f,.085f,.45f));
            Batch(white).Box(new(0,2.45f,.12f),new(2.1f,.028f,.078f));
            Lamp(new(0,2.3f,0),5);
            for(int s=-1;s<=1;s+=2)
            {
                Frame("Halte Vloetweg",LocalAlong(Shuttle.Vloetweg,s*4.75f),s>0?143.13f:-36.87f);
                Batch(footPaving).Box(new(0,.049f,0),new(9,.06f,2.84f));
                Bin(-2.3f,.12f);
                Beech(new(0,.45f,1.07f),7.85f,.8f,.49f);
                if(s<0)
                {
                    Solid(new(0,.49f,.31f),new(2,.12f,.46f));
                    Slats(oak,new(0,.525f,.31f),new(2,.05f,.46f),4);
                    Slats(oak,new(0,.83f,.51f),new(2,.5f,.045f),4);
                    foreach(float x in new[]{-.81f,.81f}) Batch(iron).Box(new(x,.29f,.31f),new(.077f,.49f,.41f));
                    continue;
                }
                Bicycle(2.13f,.29f);
                foreach(float x in new[]{-3.74f,3.74f})
                {
                    Block(iron,new(x,.13f,0),new(.51f,.11f,.68f));
                    Block(cream,new(x,.8f,0),new(.36f,1.28f,.085f));
                    for(int i=0;i<3;i++)
                        Batch(red).Box(new(x,.44f+i*.361f,-.05f),new(.35f,-.24f,0),Vector3.up*.187f,Vector3.forward*.024f);
                }
            }
        }
        readonly Material footPaving=VillageSurface("Footway");

        internal static void GradeApproach(Vector3[] vertices)
        {
            var local=Quaternion.Inverse(Street);
            for(int i=0;i<vertices.Length;i++)
            {
                var p=local*(vertices[i]-Start);
                if(p.x< -36 || p.x>12 || Mathf.Abs(p.z)>23 || vertices[i].z> -70) continue;
                float grade=Mathf.SmoothStep(0,1,(p.x+36)/6);
                vertices[i].y=Mathf.Min(p.y,Mathf.Lerp(.114f,.036f,grade));
            }
        }

        // The stretches of road and pavement, corner by corner, to know what a loose stone came from.
        readonly List<(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool foot)> laid=new();
        bool OnPavement(Vector3 p)
        {
            bool foot=false;
            foreach(var s in laid)
            {
                if(!PavingMap.Inside(p,s.a,s.b,s.c) && !PavingMap.Inside(p,s.a,s.c,s.d)) continue;
                // The road lies over the pavement where they cross.
                if(!s.foot) return false;
                foot=true;
            }
            return foot;
        }
        // Build all carriageways and pavements in world coordinates so their
        // brick courses line up across bends and junctions.
        void Roads()
        {
            var bricks=Batch(VillageSurface("Pavers"));
            var foot=Batch(VillageSurface("Footway"));
            var kerb=Batch(VillageSurface("Kerb"));
            Vector3 Local(float x,float z)=>new Vector3(x,0,z)+Offset;
            void Ribbon(Vector3[] nodes,float[] trims,float height,float half=3.25f)
            {
                var path=new List<Vector3>{nodes[0]};
                for(int i=1;i<nodes.Length-1;i++)
                {
                    var p=nodes[i];
                    var a=p+(nodes[i-1]-p).normalized*trims[i-1];
                    var b=p+(nodes[i+1]-p).normalized*trims[i-1];
                    for(int j=0;j<=16;j++)
                    {
                        float t=j/16f;
                        path.Add(Vector3.Lerp(Vector3.Lerp(a,p,t),Vector3.Lerp(p,b,t),t));
                    }
                }
                path.Add(nodes[^1]);
                Vector3 Side(int i)
                {
                    var a=(path[i]-path[Mathf.Max(0,i-1)]).normalized;
                    var b=(path[Mathf.Min(path.Count-1,i+1)]-path[i]).normalized;
                    return Vector3.Cross((a+b).normalized,Vector3.up);
                }
                for(int i=1;i<path.Count;i++)
                {
                    var a=path[i-1];var b=path[i];
                    var u=Side(i-1);var v=Side(i);
                    void Strip(HouseMesh m,float left,float right,float y)
                    {
                        var h=Vector3.up*y;
                        m.Face(a+u*left+h,b+v*left+h,b+v*right+h,a+u*right+h,Vector3.up);
                        if(m!=kerb) laid.Add((a+u*left,b+v*left,b+v*right,a+u*right,m==foot));
                    }
                    Strip(bricks,-half,half,height);
                    for(int side=-1;side<=1;side+=2)
                    {
                        Strip(foot,side*half,side*(half+1.75f),height-.015f);
                        Strip(kerb,side*half,side*(half+.13f),height-.01f);
                    }
                }
            }
            // Round the southern turn onto Blauwstraat and the northern
            // turn onto Deken Schmerlingstraat as one continuous loop.
            var junction=Along(23);
            var elbow=Along(23,-17);
            var bend=Along(46.67f,-17);
            Ribbon(new[]{new Vector3(-15.8f,0,-72),new Vector3(-19,0,-79.4f),
                new Vector3(-39,0,-79.4f),Local(-250,-286.5f),Local(-250,-203.4f),
                bend,elbow,junction},new[]{5f,7f,17f,9f,8f,7f},.062f);
            Ribbon(new[]{new Vector3(-36,0,-67),new Vector3(-36,0,-74),new Vector3(-38,0,-80)},
                new[]{2f},.058f,1.8f);
            // Flare the two inside corners of the junction by the monument.
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 Corner(float x,float z)=>Along(23+s*x,-z)+Vector3.up*.067f;
                var pivot=Corner(3.24f,3.24f);
                Vector3 Arc(float t,float inset=0)
                    =>Corner(3.24f+inset+(3-inset)*t*t,3.24f+inset+(3-inset)*(1-t)*(1-t));
                for(int j=0;j<12;j++)
                {
                    float a=j/12f,b=(j+1)/12f;
                    bricks.Face(pivot,Arc(a),Arc(b),Arc(b),Vector3.up);
                    kerb.Face(Arc(a),Arc(a,.14f),Arc(b,.14f),Arc(b),Vector3.up);
                }
            }
        }

        void StreetLamps(float length)
        {
            foreach(int s in new[]{-1,1})
            {
                for(float x=frame.name=="Vloetweg carriageway"?17:11;x<length;x+=24)
                {
                    if(x>length-13 || (frame.name=="Blauwstraat" && x<18) || length<30 || (frame.name=="Vloetweg carriageway" && s<0 && x<50)) continue;
                    if(frame.name=="Deken Schmerlingstraat" && x==59 && s>0) continue;
                    // Keep the forecourt and house doorway free of lamp posts.
                    float distance=frame.name=="Vloetweg carriageway" && x==113?122:x;
                    var p=new Vector3(distance,0,s*4.2f);
                    Batch(iron).Tube(p,p+Vector3.up*5,.082f,.05f);
                    Batch(iron).Box(p+new Vector3(0,5,-s*.44f),new(.12f,.1f,1));
                    // Only the lamps that still burn have a bright head. Of the others some hang by their wire.
                    bool burns=(x-17)%48==0 || x==35,hangs=!burns && Mathf.RoundToInt(x+s*5)%3==0;
                    var turn=hangs?Quaternion.Euler(s*58,0,14):Quaternion.identity;
                    Batch(burns?warm:iron).Box(p+new Vector3(0,hangs?4.66f:4.92f,-s*(hangs?.95f:.85f)),turn*new Vector3(.22f,0,0),turn*new Vector3(0,.09f,0),turn*new Vector3(0,0,.48f));
                    if(burns) Lamp(p+new Vector3(0,4.55f,-s*.85f),PostReach);
                    Solid(p+Vector3.up*2.5f,new(.16f,5,.16f));
                }
            }
        }
        // `party` is the side, -1 or 1, that stands against the neighbour. A window there would come out in its room.
        void Building(float w,float d,float h,Material wall,bool display=false,bool pitched=false,int party=0)
        {
            if(display) DisplayShell(w,d,h,wall);
            else Block(wall,new(0,h/2,d/2),new(w,h,d));
            for(float x=-w/2+2;x<w/2-1;x+=3.5f)
            {
                Glazing(new(x,1.66f,d),Vector3.forward,1.75f,1.58f);
                if(h>5) Glazing(new(x,4.14f,d),Vector3.forward,1.28f,1.42f);
            }
            if(!pitched) Batch(slate).Box(new(0,h,d/2),new(w+.46f,.23f,d+.42f));
            Batch(plinth).Box(new(0,.17f,d/2),new(w+.08f,.34f,d+.08f));
            foreach(int s in new[]{-1,1})
            {
                Batch(iron).Tube(new(s*(w/2-.14f),0,-.08f),new(s*(w/2-.14f),h,-.08f),.065f,.065f);
                for(float z=1.6f;z<d-1;z+=3)
                {
                    if(s==party) continue;
                    Glazing(new(s*w/2,1.85f,z),Vector3.right*s,1.64f,1.75f);
                    if(h>5 && z>2) Glazing(new(s*w/2,4.22f,z),Vector3.right*s,1.19f,1.38f);
                }
            }
        }
        void Roof(float w,float d,float h,Material m,float rise=3)
        {
            var top=new Vector3(0,h+rise,d/2);
            foreach(int s in new[]{-1,1})
            {
                var eave=new Vector3(0,h,d/2+s*(d/2+.38f));
                var span=Vector3.right*(w/2+.36f);
                Batch(m).Slope(eave-span,eave+span,top+span,top-span);
                // The frames are still at the origin of the district, before it moves to its place.
                roofs.Add((frame.TransformPoint(eave),frame.TransformPoint(top),frame.right,w/2));
                // The tile faces are one-sided. Close the soffit and both verge
                // overhangs so the sky cannot show through from street level.
                Batch(cream).Box(eave-Vector3.forward*(s*.19f),new(w+.76f,.15f,.46f));
                for(int end=-1;end<=1;end+=2)
                {
                    var offset=Vector3.right*(end*(w/2+.18f));
                    Batch(cream).Box((top+eave)*.5f+offset-Vector3.up*.053f,
                        Vector3.right*.37f,Vector3.up*.104f,top-eave);
                }
                var a=new Vector3(s*w/2,h,-.38f);
                Batch(brick).Face(a,a+Vector3.forward*(d+.76f),top+Vector3.right*(s*w/2),top+Vector3.right*(s*w/2),Vector3.right*s);
            }
            Batch(m).Tube(top-Vector3.right*(w/2+.35f),top+Vector3.right*(w/2+.35f),.16f,.16f);
            var roof=frame.gameObject.AddComponent<MeshCollider>();
            var mesh=new Mesh{name="Roof"};
            var vertices=new List<Vector3>();
            for(int i=0;i<2;i++)
            {
                var v=Vector3.right*((i-.5f)*w);
                vertices.Add(v+new Vector3(0,h,0));
                vertices.Add(v+top);
                vertices.Add(v+new Vector3(0,h,d));
            }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(new[]{0,1,3,3,1,4,1,2,4,4,2,5},0);
            roof.sharedMesh=mesh;
        }
        void Window(float x,float y,float w,float h)
        {
            windows.Add((frame.TransformPoint(x,y,-.1f),-frame.forward,w,h,w>1.3f?2:1));
            Batch(cream).Box(new(x,y,-.04f),new(w+.14f,h+.14f,.12f));
            Batch(panes).Box(new(x,y,-.11f),new(w,h,.074f));
            Batch(slate).Box(new(x,y-h/2-.06f,-.12f),new(w+.2f,.095f,.28f));
        }
        // The door of a public building: two leaves, nailed shut by the last people who left.
        void EntranceDoor(float x,float width,float height,Material paint)
        {
            const float Foot=.09f;
            float middle=Foot+height/2,leaf=width/2;
            Batch(iron).Box(new(x,middle+.04f,-.05f),new(width+.18f,height+.08f,.14f));
            Batch(slate).Box(new(x,.1f,-.2f),new(width+.3f,.06f,.42f));
            foreach(int s in new[]{-1,1})
            {
                float c=x+s*leaf/2;
                Batch(paint).Box(new(c,middle,-.14f),new(leaf-.035f,height-.05f,.07f));
                Batch(graphite).Box(new(c,Foot+height*.66f,-.18f),new(leaf-.3f,height*.42f,.02f));
                Batch(stone).Box(new(c,1.06f,-.22f),new(leaf-.2f,.045f,.05f));
                Batch(iron).Box(new(c,Foot+.14f,-.18f),new(leaf-.1f,.2f,.015f));
            }
            foreach(var (y,tilt,end) in new[]{(1.36f,.13f,.1f),(1.83f,-.09f,-.05f),(2.3f,.05f,.04f)})
            {
                var along=new Vector3(width+.12f,tilt,0);
                var at=new Vector3(x+end,y,-.26f);
                Batch(tilt<0?plankDark:plank).Box(at,along,Vector3.up*.17f,Vector3.forward*.032f);
                foreach(int s in new[]{-1,1}) Batch(iron).Box(at+along*(.46f*s)-Vector3.forward*.018f,new(.022f,.022f,.01f));
            }
        }
        void Front(float width,string name,Material colour)
        {
            Batch(pave).Box(new(0,.032f,-2.36f),new(width,.044f,5));
            int n=(int)(width/5);
            float step=(width-1)/(2*n+1);
            for(int i=-n;i<=n;i++)
                DisplayFrame(i*step,i==0?1.39f:1.55f,step-.23f,i==0?2.54f:2.22f);
            Batch(colour).Box(new(0,3.48f,-.23f),new(width-.3f,.61f,.52f));
            Name(name,0,3.5f,-.51f,Mathf.Min(.068f,width*.23f/name.Length));
            Batch(iron).Box(new(.22f,1.24f,-.21f),new(.05f,.52f,.09f));
        }
        void Shops()
        {
            Ermens();
            Frame("Super+",LocalAlong(68,-9),-36.87f);
            Lamp(new(0,2.9f,-1.7f),8);
            // Nested trolley frames with swivel wheels and a stainless return rail.
            for(int j=0;j<6;j++)
            {
                float x=-8+j*.56f;
                for(int s=-1;s<=1;s+=2)
                {
                    Batch(stone).Tube(new(x+s*.21f,.17f,-.62f),new(x+s*.21f,.96f,-1.37f),.021f,.02f);
                    Batch(stone).Tube(new(x+s*.21f,.24f,-.62f),new(x+s*.21f,.24f,-1.32f),.022f,.022f);
                    foreach(float z in new[]{-.68f,-1.3f})
                        Batch(iron).Tube(new(x+s*.18f,.15f,z),new(x+s*.24f,.15f,z),.083f,.083f,8);
                    for(int k=0;k<4;k++)
                        Batch(stone).Box(new(x,.5f+k*.11f,-1+s*.4f),new(.5f,.024f,.025f));
                }
            }
            Block(iron,new(-6.62f,.34f,-2),new(4.16f,.068f,.068f));
            foreach(float x in new[]{-8.6f,-4.65f}) Batch(iron).Box(new(x,.2f,-2),new(.068f,.4f,.068f));
            SuperWindows();
            Park(-3.3f,-3.35f,180,new(.14f,.18f,.24f),scale:.84f);
            Park(5.5f,-3.35f,0,new(.73f,.74f,.75f),scale:.84f);
            Batch(pave).Box(new(0,.05f,-2.78f),new(21,.045f,5.6f));
            for(int i=0;i<6;i++)
            {
                float x=-8+i*.56f;
                Batch(red).Box(new(x,.97f,-1.38f),new(.5f,.05f,.06f));
            }
            Solid(new(-6.6f,.5f,-1),new(3.4f,1,1));
            foreach(int i in new[]{-9,-7,7,9})
            {
                Batch(iron).Tube(new(i,3.3f,-.8f),new(i,4.52f,-2),.033f,.033f);
                Batch(cream).Box(new(i,4.11f,-2.33f),new(.05f,.74f,.8f));
                Batch(red).Box(new(i,3.87f,-2.33f),new(.06f,.22f,.81f));
                // The name of the shop, to be read from both ends of the street.
                foreach(int s in new[]{-1,1})
                    Sign(frame,new(i+s*.031f,4.24f,-2.33f),"Super+",.03f,new Color(.62f,.08f,.06f)).transform.localRotation=Quaternion.Euler(0,-90*s,0);
            }
        }

        // A gable facing the road. Turn the ridge ninety degrees relative to the houses.
        void Gable(float width,float depth,float height,float rise=3,bool cafe=false,bool roundWindow=true)
        {
            var ridge=frame.position-frame.right*(width/2)+frame.forward*(depth/2);
            float yaw=frame.eulerAngles.y;
            Frame("Front gable",ridge, yaw+90);
            var roofTiles=clay;
            if(cafe)
            {
                roofTiles=new Material(clay){color=new Color(.97f,.38f,.19f)};
                roofTiles.SetFloat("_Smoothness",.04f);
                roofTiles.SetFloat("_SpecularHighlights",0);
                roofTiles.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            Roof(depth,width,height,roofTiles,rise);
            for(int s=-1;s<=1;s+=2)
            {
                var eave=new Vector3(depth/2+.24f,height,width/2+s*(width/2+.38f));
                var peak=new Vector3(depth/2+.24f,height+rise,width/2);
                Batch(cream).Box((peak+eave)*.5f,Vector3.right*.23f,Vector3.up*.21f,eave-peak);
                if(!cafe && roundWindow)
                    Batch(blue).Box((peak+eave)*.5f+Vector3.right*.13f,Vector3.right*.06f,Vector3.up*.106f,eave-peak);
            }
            if(cafe)
            {
                Batch(cream).Box(new(-.64f,height+2.05f,width-1.11f),new(1.57f,1.56f,1.87f));
                Batch(slate).Box(new(-.64f,height+2.84f,width-1.11f),new(1.84f,.14f,2.13f));
                Batch(panes).Box(new(-.64f,height+2.15f,width-.15f),new(1.27f,.92f,.08f));
            }
            if(!roundWindow) return;
            Batch(cream).Ring(new(depth/2+.03f,height+rise*.44f,width*.5f),Vector3.right,.36f,.25f,0,360,.05f);
            Batch(panes).Ring(new(depth/2+.025f,height+rise*.44f,width*.5f),Vector3.right,.26f,0,0,360,.05f);
        }

        void Cafe()
        {
            Frame("De Neije Waard",LocalAlong(69,11),143.13f);
            OpenShop(12,5.55f,false);
            Lamp(new(0,2.38f,1.26f),6);
            Bar();
            Terrace();
            Batch(pave).Box(new(5,.05f,-2.89f),new(20,.04f,5.8f));
            foreach(int s in new[]{-1,1})
            {
                DisplayFrame(s*2.8f,1.58f,2.82f,2);
                Shutter(s*1.52f,4.36f,1.36f,1.68f);
            }
            Gable(10,12,5.55f,5.65f,true);
            Frame("Cafetaria",LocalAlong(79,11),143.13f);
            Lamp(new(0,2.55f,-1.85f),7);
            Building(10,9,3.7f,brick,true,party:-1);
            SnackCounter();
            Takeaway();
            Front(10,"SNACK & BAR",forest);
            Block(iron,new(0,1,-.38f),new(5,.11f,.77f));
        }

        void Station()
        {
            Frame("AVIA XPress",LocalAlong(104.85f,7),143.13f);
            Lamp(new(2,2.84f,1),9,true,1.65f);
            Forecourt();
            Batch(pave).Box(new(0,.048f,5),new(30,.06f,16));
            Canopy();
            for(int i=0;i<2;i++)
            {
                float x=i*5-.55f;
                Block(iron,new(x,1.59f,3),new(.17f,3.16f,.17f));
                Block(cream,new(x,1.09f,2),new(1.1f,2.08f,.72f));
                Batch(red).Box(new(x,.46f,2),new(1.12f,.81f,.75f));
                Batch(iron).Box(new(x,1.72f,1.6f),new(.98f,.54f,.1f));
                Batch(cream).Box(new(x,1.74f,1.544f),new(.84f,.36f,.02f));
                Batch(iron).Box(new(x,1.74f,1.528f),new(.78f,.30f,.02f));
                Name("0.00 L    0.00 EUR",x,1.75f,1.47f,.016f);
                for(int vent=0;vent<5;vent++)
                    Batch(iron).Box(new(x,.29f+vent*.051f,1.62f),new(.64f,.018f,.018f));
                Sign(frame,new(x,1.04f,1.61f),"AVIA",.04f,Color.red);
                for(int s=-1;s<=1;s+=2)
                {
                    var grade=s==1?green:gold;
                    Batch(grade).Box(new(x+s*.23f,1.334f,1.62f),new(.41f,.15f,.05f));
                    Name(s==1?"E10":"B7",x+s*.23f,1.334f,1.586f,.014f);
                    // Slack hose with a rounded hanging bend and a raised nozzle in its cradle.
                    Vector3 At(float side,float y,float z)=>new(x+s*side,y,z);
                    var last=At(.52f,1.93f,2.18f);
                    for(int j=1;j<=16;j++)
                    {
                        float t=j/16f,u=1-t;
                        var point=u*u*At(.52f,1.93f,2.18f)+2*u*t*At(1.34f,-.79f,2.12f)+t*t*At(.61f,.99f,1.78f);
                        Batch(iron).Tube(last,point,.027f,.027f,8);
                        last=point;
                    }
                    Batch(iron).Box(At(.55f,1.23f,1.88f),new(.14f,.46f,.15f));
                    Batch(grade).Tube(last,At(.64f,1.28f,1.73f),.044f,.058f,8);
                    Batch(grade).Tube(At(.64f,1.28f,1.73f),At(.56f,1.38f,1.86f),.058f,.033f,8);
                    Batch(iron).Tube(At(.64f,1.17f,1.74f),At(.55f,1.22f,1.84f),.018f,.018f,6);
                }
            }
            PaymentIsland();
            // Keep the roadside pylon clear of the abandoned car in Survival.
            const float pylon=-9.85f;
            Block(red,new(pylon,2.35f,0),new(2,4.7f,.34f));
            Name("AVIA\nXPress",pylon,3.83f,-.18f,.077f);
            foreach(float y in new[]{1.5f,2.66f})
            {
                Batch(blue).Box(new(pylon,y,-.19f),new(1.75f,.6f,.08f));
                Name(y>2?"E10   1.819":"B7   1.619",pylon,y,-.25f,.041f);
            }
            Frame("AVIA payment controls",LocalAlong(106.49f,7.63f),143.13f);
            frame.localScale=Vector3.one*.55f;
            frame.localPosition+=Vector3.up*.83f;
            PaymentTerminal();
            Frame("Autobedrijf Joosten",LocalAlong(101,17),143.13f);
            OpenShop(9,4.7f,true);
            Lamp(new(0,2.7f,1),5,true,1.8f);
            Workshop();
            Batch(blue).Box(new(0,5.28f,-.17f),new(6.82f,.72f,.32f));
            Name("AUTOBEDRIJF JOOSTEN",0,5.28f,-.35f,.073f);
            Gable(10,9,4.7f,3.6f);
            Frame("Joosten house",LocalAlong(116.4f,9.3f),143.13f);
            JoostenHouse();
        }

        void Practice()
        {
            Frame("Huisartsenpraktijk Oploo",LocalAlong(135,15),143.13f);
            Lamp(new(-5.65f,2.6f,-2),7);
            Block(tan,new(-10.2f,1.57f,3.5f),new(3.4f,3.14f,7));
            Batch(iron).Box(new(-10.2f,3.18f,3.5f),new(3.67f,.18f,7.23f));
            for(int i=0;i<3;i++)
            {
                Batch(iron).Box(new(-11.82f,1.68f,1.25f+2.2f*i),new(.25f,2.6f,2.18f));
                Batch(cream).Box(new(-11.98f,1.68f,1.25f+2.2f*i),new(.11f,2.26f,1.98f));
            }
            Building(17,10,3.25f,tan,true);
            WaitingRoom();
            // Low over the bodies and candles in front of the door, so that they can be seen from the road.
            Lamp(new(2.1f,1.35f,-3.5f),5.5f);
            Park(4.7f,-6.6f,180,new(.22f,.23f,.25f));
            Batch(pave).Box(new(0,.045f,-5),new(20,.055f,10));
            Block(cream,new(1.5f,5,4.8f),new(14,3.7f,10.65f));
            for(int i=0;i<8;i++)
                for(int j=0;j<7;j++)
                    Batch((i+j)%3==0?stone:concrete).Box(new(-4.625f+i*1.75f,3.42f+j*.52f,-.56f),new(1.739f,.51f,.13f));
            // Privacy screen in front of the upper practice window.
            Batch(panes).Box(new(3.12f,4.96f,-.66f),new(7.84f,1.83f,.09f));
            for(int j=0;j<=22;j++)
                Batch(rust).Box(new(-.74f+j*.35f,4.96f,-.78f),new(.12f,2.1f,.23f));
            Batch(stone).Box(new(3.12f,3.91f,-.8f),new(8.09f,.13f,.46f));
            Batch(iron).Box(new(-3.1f,4.96f,-.67f),new(2.06f,1.83f,.1f));
            Batch(panes).Box(new(-3.1f,4.96f,-.75f),new(1.87f,1.65f,.1f));
            for(int i=0;i<6;i++)
            {
                DisplayFrame(-1.6f+i*1.79f,1.82f,1.54f,2.16f);
                Batch(clearGlass).Box(new(-1.6f+i*1.79f,1.82f,-.1f),new(1.44f,2.06f,.025f));
                Batch(cream).Box(new(-2.5f+i*1.79f,1.57f,-.39f),new(.17f,3.14f,.46f));
                Batch(cream).Box(new(-3+i*2.2f,.079f,-6.8f),new(.064f,.01f,5.7f));
            }
            Hedge(new(-10,.51f,-5.7f),new(1.55f,1,7.3f));
            EntranceDoor(-5.45f,1.42f,2.72f,ivory);
            Block(slate,new(-5.28f,3.35f,-1.25f),new(8.15f,.86f,2.7f));
            Name("HUISARTS",-4.1f,3.34f,-2.63f,.088f);
            Name("37a",-4.21f,1.47f,-.2f,.044f);
            for(int i=0;i<2;i++)
            {
                float x=-6.72f+i*2.47f;
                Batch(iron).Box(new(x,1,-4.5f),new(.053f,.053f,6));
                for(int j=0;j<4;j++)
                    Batch(iron).Tube(new(x,0,-1.5f-j*2),new(x,1,-1.5f-j*2),.029f,.029f);
                Solid(new(x,.52f,-4.5f),new(.06f,1,6));
                Bicycle(-8,-3-i*1.13f);
            }
        }


        void Chapel()
        {
            Frame("Sint Matthiaskapel",new(-261,0,-271),-90);
            Batch(pave).Box(new(0,.045f,-2),new(12,.045f,8));
            Block(brick,new(0,1.56f,0),new(1.86f,3.12f,.85f));
            Batch(iron).Box(new(0,1.76f,-.45f),new(.84f,1.13f,.08f));
            Batch(iron).Ring(new(0,2.32f,-.45f),Vector3.back,.42f,0,0,180,.04f);
            Batch(cream).Tube(new(0,1.24f,-.54f),new(0,2.16f,-.54f),.27f,.13f);
            Batch(cream).Tube(new(0,2.16f,-.54f),new(0,2.44f,-.54f),.14f,.155f);
            Batch(cream).Box(new(0,1.19f,-.55f),new(1.04f,.14f,.53f));
            Batch(iron).Box(new(0,.63f,-.46f),new(.77f,.73f,.08f));
            Name("1940 - 1945",0,.76f,-.52f,.018f);
            for(int i=-1;i<=1;i++)
                Batch(iron).Tube(new(i*.23f,1.24f,-.84f),new(i*.23f,2.46f,-.84f),.012f,.012f);
            for(int i=-5;i<=5;i++)
            {
                foreach(int s in new[]{-1,1})
                    Batch(tiles).Tube(new(i*.19f,3.07f,.63f*s),new(i*.19f,3.46f,0),.115f,.115f);
            }
            foreach(int s in new[]{-1,1})
            {
                Hedge(new(s*3.5f,1.35f,0),new(5,2.7f,.87f));
                Solid(new(s*4,.58f,-3.3f),new(.56f,.13f,2.55f));
                Slats(oak,new(s*4,.59f,-3.3f),new(.56f,.1f,2.55f),4);
                foreach(float z in new[]{-4.1f,-2.5f}) Batch(cream).Box(new(s*4,.27f,z),new(.62f,.54f,.18f));
            }
        }

        void SchoolWing()
        {
            Frame("Matthias classrooms",new(-236,0,-240),90);
            Building(18,10,3.65f,brick);
            Roof(18,10,3.65f,clay);
            for(int i=-3;i<=3;i++)
            {
                float x=i*2.52f;
                Batch(teal).Box(new(x,1.87f,-.04f),new(2.55f,2.83f,.15f));
                Window(x,1.87f,2.24f,2.52f);
                for(int j=0;j<2;j++)
                    Batch(panes).Box(new(x,4.92f+1.01f*j,1.67f+j*1.82f),
                        new(2.44f,0,0),new(0,.08f,0),new(0,.965f,1.73f));
            }
            Batch(pave).Box(new(0,.045f,-4.33f),new(21,.045f,8.78f));
            for(int i=-26;i<=26;i++)
                Batch(iron).Box(new(i*.38f,.58f,-8.25f),new(.035f,1.16f,.035f));
            Block(iron,new(0,.78f,-8.25f),new(20,.05f,.06f));
            // At the end of the court, looking along it. Somebody hung from the hoop once too often.
            Block(iron,new(-9.5f,1.52f,-4.42f),new(.14f,3.04f,.14f));
            Batch(cream).Box(new(-9.38f,3.1f,-4.42f),new(.1f,1.04f,1.72f));
            Batch(red).Box(new(-9.325f,3.06f,-4.42f),new(.012f,.05f,.6f));
            Batch(red).Box(new(-9.325f,3.5f,-4.42f),new(.012f,.05f,.6f));
            foreach(int s in new[]{-1,1}) Batch(red).Box(new(-9.325f,3.28f,-4.42f+.28f*s),new(.012f,.48f,.05f));
            Vector3 Rim(float a)=>new(-9.04f+.27f*Mathf.Cos(a),2.88f-.13f*Mathf.Cos(a),-4.42f+.27f*Mathf.Sin(a));
            for(int i=0;i<16;i++) Batch(red).Tube(Rim(i*Mathf.PI/8),Rim((i+1)*Mathf.PI/8),.025f,.025f);
            PlayCourt();
            // A slide looking onto Blauwstraat.
            foreach(int s in new[]{-1,1})
            {
                foreach(int end in new[]{-1,1}) Block(iron,new(4+s*.54f,1.48f,-4+.66f*end),new(.1f,2.96f,.1f));
                // The sides of the ladder, which leans against the deck.
                Batch(iron).Tube(new(4+s*.44f,.05f,-5.12f),new(4+s*.44f,2.1f,-4.74f),.026f,.026f);
            }
            Batch(green).Box(new(4,2.05f,-3.32f),new(1,.75f,.06f));
            Batch(red).Box(new(4,3,-4),new(1.66f,.18f,1.48f));
            Batch(gold).Box(new(5.4f,.94f,-4),new(2.9f,-1.44f,0),new(0,.14f,0),new(0,0,.8f));
            for(int i=0;i<6;i++) Batch(cream).Box(new(4,.3f+i*.27f,-5.07f+i*.05f),new(.9f,.05f,.07f));
        }

        void School()
        {
            Frame("Basisschool Matthias",new(-222,0,-218),180);
            Lamp(new(-2,3.04f,-2.62f),8);
            SchoolYard();
            // Courtyard paving, hopscotch and benches leave a clear lane to the gate.
            for(int i=0;i<8;i++)
            {
                int pairs=i%3==1?2:1;
                for(int j=0;j<pairs;j++)
                {
                    var p=new Vector3(2.5f+.51f*(j-(pairs-1)*.5f),.084f,-8.6f+i*.53f);
                    Batch(i%2==0?cream:gold).Box(p,new(.48f,.012f,.49f));
                    Batch(pave).Box(p+Vector3.up*.009f,new(.405f,.01f,.412f));
                }
            }
            for(int j=0;j<2;j++)
            {
                var p=new Vector3(-12+4*j,.5f,-10.18f);
                Solid(p,new(3,.12f,.58f));
                Slats(oak,p+Vector3.up*.03f,new(3,.055f,.58f),5);
                Slats(oak,p+new Vector3(0,.46f,-.28f),new(3,.35f,.045f),3);
                foreach(float end in new[]{-1.18f,1.18f})
                {
                    Batch(iron).Box(p+new Vector3(end,-.24f,0),new(.1f,.48f,.45f));
                    Batch(iron).Box(p+new Vector3(end,.2f,-.3f),new(.08f,.52f,.08f));
                }
            }
            Building(28,13,4.55f,brick);
            Block(brick,new(6,5.51f,6.6f),new(13,2.2f,12));
            Batch(cream).Box(new(6,6.65f,6.6f),new(14.1f,.19f,13.4f));
            var apex=new Vector3(6,9.3f,6.6f);
            for(int s=-1;s<=1;s+=2)
            {
                var a=new Vector3(6-7*s,6.74f,6.6f-6.65f*s);
                var b=a+Vector3.right*(14*s);
                Batch(clay).Face(a,b,apex,apex,Vector3.up);
                Batch(clay).Face(b,b+Vector3.forward*(13.3f*s),apex,apex,Vector3.up);
            }
            var hip=new Mesh{name="Matthias roof"};
            hip.vertices=new Vector3[]{new(-1,6.74f,-.05f),new(13,6.74f,-.05f),
                new(13,6.74f,13.25f),new(-1,6.74f,13.25f),apex};
            hip.triangles=new[]{0,4,1,1,4,2,2,4,3,3,4,0};
            frame.gameObject.AddComponent<MeshCollider>().sharedMesh=hip;
            for(int i=0;i<4;i++) Batch(panes).Box(new(2+i*2.42f,6,.55f),new(.55f,.52f,.15f));
            // Up to the kerb, not over the road.
            Batch(pave).Box(new(0,.046f,-5.65f),new(33,.048f,11.3f));
            MatthiasEntrance();
            for(int i=0;i<5;i++)
            {
                float x=1+i*2.8f;
                Batch(teal).Box(new(x,1.82f,-.03f),new(2.62f,2.36f,.12f));
                Window(x,1.82f,2.21f,2.02f);
            }
            Block(cream,new(-2.08f,3.28f,-1.58f),new(4.36f,.34f,3.21f));
            Block(teal,new(-.18f,2.09f,-2.85f),new(.18f,4.18f,.18f));
            for(int i=-1;i<=1;i+=2)
            {
                var p=new Vector3(i*10,0,-11);
                Block(iron,p+Vector3.up*.62f,new(12,.08f,.12f));
                for(int j=-19;j<=19;j++)
                    Batch(iron).Box(p+new Vector3(j*.31f,.68f,0),new(.04f,1.32f,.04f));
                Batch(iron).Box(p+Vector3.up*1.29f,new(12,.05f,.06f));
            }
            for(int i=0;i<4;i++) Bicycle(6+i*2.3f,-8);
            for(int i=-2;i<=2;i++)
                Batch(cream).Box(new(i*.86f,.084f,-14.5f),new(.48f,.02f,6));
            for(int i=-1;i<=1;i+=2)
            {
                Block(red,new(8+i*2,1.37f,-6),new(.15f,2.74f,.15f));
                if(i>0)
                {
                    // One rope has snapped. The seat hangs from the other.
                    Batch(iron).Tube(new(8.55f,2.7f,-6),new(8.55f,1.3f,-6),.022f,.022f);
                    Batch(iron).Tube(new(9.45f,2.7f,-6),new(9.47f,2.22f,-5.97f),.022f,.016f);
                    Batch(blue).Box(new(8.6f,.84f,-6),new(.12f,-.94f,.05f),new(.1f,.013f,0),new(0,.02f,.44f));
                    continue;
                }
                foreach(float dx in new[]{-.45f,.45f})
                    Batch(iron).Tube(new(8+i+dx,2.7f,-6),new(8+i+dx,.65f,-6),.022f,.022f);
                Batch(blue).Box(new(8+i,.65f,-6),new(.98f,.1f,.44f));
            }
            Batch(gold).Box(new(8,2.74f,-6),new(4.25f,.2f,.2f));
        }

        void Tree(float x,float z,float scale=1)
        {
            var p=new Vector3(x,0,z);
            if(trees.Count==0) return;
            int index=Mathf.Abs(Mathf.RoundToInt(x*13+z*37));
            var tree=Object.Instantiate(trees[index%trees.Count],frame).transform;
            tree.localPosition=p;
            tree.localRotation=Quaternion.Euler(0,index%360,0);
            tree.localScale=scale<1 ? new Vector3(.66f,1.46f,.66f)*scale : Vector3.one*(1.12f+(index%8)*.081f);
            Solid(p+Vector3.up*2,new(.49f,4,.49f));
        }
        void Wheel(Vector3 c,float radius,Material tyre)
        {
            foreach(int s in new[]{-1,1})
                Batch(tyre).Ring(c,Vector3.forward*s,radius,radius*.89f,0,360,.024f);
            for(int j=0;j<12;j++)
            {
                float a=j*Mathf.PI/6;
                Batch(tyre).Tube(c,c+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius,.007f,.007f,4);
            }
        }
    }
}
