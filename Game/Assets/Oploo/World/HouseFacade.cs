using System.Collections.Generic;
using UnityEngine;

// The starting house as it stands on the Grotestraat: overhanging hipped roof with white eaves,
// brick bands, balustrade over the bay, and the garage and fence at the end of the garden.
public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        // Corners in order around the face. The winding follows the outward direction.
        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward)
        {
            if(Vector3.Dot(Vector3.Cross(b-a,d-a),outward)<0) (b,d)=(d,b);
            Quad(a,b,c,d);
        }

        public void Box(Vector3 c,Vector3 x,Vector3 y,Vector3 z)
        {
            x*=.5f;y*=.5f;z*=.5f;
            foreach(float s in new[]{-1f,1f})
            {
                Face(c+z*s-x-y,c+z*s+x-y,c+z*s+x+y,c+z*s-x+y,z*s);
                Face(c+x*s-y-z,c+x*s+y-z,c+x*s+y+z,c+x*s-y+z,x*s);
                Face(c+y*s-z-x,c+y*s+z-x,c+y*s+z+x,c+y*s-z+x,y*s);
            }
        }
        public void Box(Vector3 c,Vector3 size)
            =>Box(c,Vector3.right*size.x,Vector3.up*size.y,Vector3.forward*size.z);

        public void Tube(Vector3 a,Vector3 b,float start,float end,int sides=8)
        {
            var axis=(b-a).normalized;
            var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
            var y=Vector3.Cross(axis,x);
            Vector3 Radial(int i)
            {
                float angle=i*Mathf.PI*2/sides;
                return x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
            }
            for(int i=0;i<sides;i++)
            {
                Vector3 p=Radial(i),q=Radial(i+1);
                Face(a+p*start,a+q*start,b+q*end,b+p*end,p+q);
                Face(b,b+p*end,b+(p+q)*(end*.5f),b+q*end,axis);
            }
        }

        // Part of a flat ring standing off a wall. Angles run anticlockwise as the viewer sees them.
        public void Ring(Vector3 centre,Vector3 normal,float outer,float inner,float from,float to,float depth)
        {
            var right=Vector3.Cross(normal,Vector3.up);
            int steps=Mathf.CeilToInt((to-from)/18);
            Vector3 Point(int i,float radius,float off)
            {
                float angle=Mathf.Lerp(from,to,(float)i/steps)*Mathf.Deg2Rad;
                return centre+(right*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle))*radius+normal*off;
            }
            for(int i=0;i<steps;i++)
            {
                Vector3 outwards=Point(i,1,0)-centre;
                Face(Point(i,inner,depth),Point(i,outer,depth),Point(i+1,outer,depth),Point(i+1,inner,depth),normal);
                Face(Point(i,outer,0),Point(i,outer,depth),Point(i+1,outer,depth),Point(i+1,outer,0),outwards);
                if(inner>0) Face(Point(i,inner,0),Point(i,inner,depth),Point(i+1,inner,depth),Point(i+1,inner,0),-outwards);
            }
        }

        // Tiles run up the slope. One repeat of HouseTiles covers 1.2 by 1.36 m.
        // Rows of the same roof share an origin, so that their tiles line up.
        public void Slope(Vector3 left,Vector3 right,Vector3 topRight,Vector3 topLeft)=>Slope(left,right,topRight,topLeft,left);
        public void Slope(Vector3 left,Vector3 right,Vector3 topRight,Vector3 topLeft,Vector3 origin)
        {
            Vector3 along=(right-left).normalized;
            Vector3 n=Vector3.Cross(along,topLeft-left).normalized;
            if(n.y<0) n=-n;
            Vector3 rise=Vector3.Cross(along,n);
            if(rise.y<0) rise=-rise;
            int start=vertices.Count;
            Face(left,right,topRight,topLeft,n);
            for(int i=start;i<vertices.Count;i++)
            {
                var p=vertices[i]-origin;
                uv[i]=new Vector2(Vector3.Dot(p,along)/1.2f,Vector3.Dot(p,rise)/1.36f);
            }
        }
    }

    // Eaves and ridge. The surveyed roof lies just underneath.
    const float EaveWest=8.45f,EaveEast=20.4f,EaveSouth=-28.15f,EaveNorth=-14.4f,EaveTop=6.27f;
    static readonly Vector3 RidgeSouth=new(14.25f,9.71f,-23.5f),RidgeNorth=new(14.25f,9.71f,-19.05f);

    void BuildFacade(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        Material Paint(float r,float g,float b)=>Tint(Surface("Ivory"),new Color(r,g,b));
        Vector3 west=Vector3.left,south=Vector3.back,up=Vector3.up;
        var white=new HouseMesh();
        var dark=new HouseMesh();
        var brick=new HouseMesh();

        // ---------- Roof ----------
        var tiles=new HouseMesh();
        Vector3 sw=new(EaveWest,EaveTop,EaveSouth),se=new(EaveEast,EaveTop,EaveSouth);
        Vector3 nw=new(EaveWest,EaveTop,EaveNorth),ne=new(EaveEast,EaveTop,EaveNorth);
        tiles.Slope(se,ne,RidgeNorth,RidgeSouth);
        BreakRoof(tiles);
        tiles.Slope(ne,nw,RidgeNorth,RidgeNorth);
        void Caps(Vector3 a,Vector3 b)
        {
            int count=Mathf.RoundToInt((b-a).magnitude/.38f);
            var step=(b-a)/count;
            for(int i=0;i<count;i++) dark.Tube(a+step*(i-.06f),a+step*(i+1),.105f,.085f);
        }
        Caps(Vector3.Lerp(sw,RidgeSouth,RoofBreak),RidgeSouth);Caps(se,RidgeSouth);Caps(nw,RidgeNorth);Caps(ne,RidgeNorth);
        Caps(RidgeSouth,RidgeNorth);
        var roof=new Material(Surface("Slate")){color=new Color(.6f,.6f,.62f)};
        roof.mainTexture=Resources.Load<Texture2D>("HouseTiles");
        roof.mainTextureScale=Vector2.one;
        roof.SetTexture("_BumpMap",Resources.Load<Texture2D>("HouseTiles_nor"));
        var matt=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
        var sheen=new Color32(0,0,0,56);
        matt.SetPixels32(new[]{sheen,sheen,sheen,sheen});
        matt.Apply(false,true);
        roof.SetTexture("_MetallicGlossMap",matt);
        roof.SetTextureScale("_DetailAlbedoMap",Vector2.one*(1.28f/9));
        tiles.Attach(lookRoot,"Anthracite roof tiles",roof);

        // Boxed eaves on all four sides, with a dark drip edge under the first row of tiles.
        void Eave(float x0,float x1,float z0,float z1)
        {
            white.Box(new((x0+x1)/2,6.12f,(z0+z1)/2),new(x1-x0,.28f,z1-z0));
            dark.Box(new((x0+x1)/2,6.265f,(z0+z1)/2),new(x1-x0+.05f,.025f,z1-z0+.05f));
        }
        // The corner in the bend of the road is gone: see HouseUpstairs.
        Eave(EaveWest,9.3f,-23.05f,EaveNorth);
        Eave(19.2f,EaveEast,EaveSouth,EaveNorth);
        Eave(13.45f,19.2f,EaveSouth,-27.4f);
        Eave(9.3f,19.2f,-15,EaveNorth);
        // The surveyed back wall stops lower than the front one.
        brick.Box(new(19.7f,5.8f,-19.07f),new(.28f,.4f,6.36f));
        brick.Box(new(19.58f,5.92f,-15.45f),Quaternion.Euler(0,22.6f,0)*Vector3.right*.3f,up*.16f,
            Quaternion.Euler(0,-22.6f,0)*Vector3.forward*1.15f);

        // Two rooflights over the street and the vent pipe on the south side.
        var glaze=new HouseMesh();
        var slope=(RidgeSouth-new Vector3(EaveWest,EaveTop,RidgeSouth.z)).normalized;
        var lift=new Vector3(-slope.y,slope.x,0);
        foreach(float z in new[]{-19.05f,-23.75f})
        {
            var c=new Vector3(EaveWest,EaveTop,z)+slope*3.75f;
            dark.Box(c+lift*.03f,Vector3.forward*1.08f,slope*1.24f,lift*.1f);
            white.Box(c+lift*.085f,Vector3.forward*.98f,slope*1.14f,lift*.02f);
            glaze.Box(c+lift*.095f,Vector3.forward*.86f,slope*1.02f,lift*.02f);
        }
        dark.Tube(new(14.6f,8,-25.6f),new(14.6f,8.62f,-25.6f),.075f,.075f,12);
        dark.Tube(new(14.6f,8.6f,-25.6f),new(14.6f,8.78f,-25.6f),.115f,.1f,12);
        glaze.Attach(lookRoot,"Rooflight panes",Surface("Pane"),false);
        glaze.Glaze(lookRoot);

        // ---------- Brickwork ----------
        // Upright courses at sill and lintel height on both storeys and under the eaves.
        void Band(Vector3 a,Vector3 b,float y)
        {
            var centre=(a+b)/2;
            brick.Lintel(new(centre.x,y,centre.z),Vector3.Cross((b-a).normalized,up),(b-a).magnitude);
        }
        const float front=9f,flank=-27.645f;
        // Outline of the bay, from its south corner to its north corner.
        Vector3[] bay={new(9.015f,0,-23.28f),new(8.38f,0,-22.67f),new(8.38f,0,-20.65f),new(9.015f,0,-20.04f)};
        foreach(float y in new[]{.6f,2.808f})
        {
            Band(new(front+.02f,0,-27.6f),new(front+.02f,0,bay[0].z),y);
            for(int i=0;i<3;i++) Band(bay[i],bay[i+1],y);
        }
        Band(new(front+.02f,0,-18),new(front+.02f,0,-14.92f),.6f);
        Band(new(front+.02f,0,bay[3].z),new(front+.02f,0,-14.92f),2.808f);
        foreach(float y in new[]{3.88f,5.765f})
        {
            Band(new(front+.04f,0,y<Upstairs.Stub?-23.85f:-22.95f),new(front+.04f,0,-14.92f),y);
            Band(new(19.3f,0,flank),new(y<Upstairs.Stub?9.04f:13.3f,0,flank),y);
        }
        Band(new(19.3f,0,flank),new(9.04f,0,flank),2.808f);
        brick.Attach(lookRoot,"Soldier bands",Surface("Rose"),false);

        // Balustrade on the bay: corbels, a ledge, open brick piers and a coping.
        var parapet=new HouseMesh();
        for(int i=0;i<3;i++)
        {
            Vector3 along=(bay[i+1]-bay[i]).normalized,n=Vector3.Cross(along,up);
            float length=(bay[i+1]-bay[i]).magnitude;
            var middle=(bay[i]+bay[i+1])/2;
            void Row(float y,float height,float pitch,float width,float depth,float proud)
            {
                int count=Mathf.RoundToInt(length/pitch);
                for(int j=0;j<count;j++)
                    parapet.Box(bay[i]+along*(length*(j+.5f)/count)+up*y+n*(proud-depth/2),along*width,up*height,n*depth);
            }
            void Course(float y,float height,float depth,float proud)
                =>parapet.Box(middle+up*y+n*(proud-depth/2),along*(length+proud*.8f),up*height,n*depth);
            Row(3.49f,.2f,.17f,.09f,.16f,.08f);
            Course(3.625f,.07f,.2f,.1f);
            Row(3.76f,.2f,.2f,.1f,.11f,.05f);
            Course(3.9f,.08f,.2f,.1f);
            Course(3.975f,.07f,.22f,.12f);
        }
        parapet.Attach(lookRoot,"Bay balustrade",Tint(Surface("Rose"),new Color(.70f,.76f,.80f)));
        dark.Face(new(9.05f,3.865f,-23.2f),new(8.42f,3.865f,-22.63f),new(8.42f,3.865f,-20.69f),new(9.05f,3.865f,-20.12f),up);

        // Sills and the round plate at the corner.
        white.Ring(new(9.012f,1.38f,-27.28f),west,.085f,0,0,360,.02f);
        foreach(var w in HouseWindows.Layout())
            dark.Box(w.centre+w.normal*.165f-up*(w.height/2+.03f),Vector3.Cross(up,w.normal)*(w.width+.12f),up*.07f,w.normal*.14f);

        // ---------- Garage ----------
        const float g0=40.51f,g1=45.61f,gable=-27.53f,rear=-19.83f,ridge=43.06f,wall=3.04f,peak=4.61f;
        const float d0=42.42f,d1=45.02f,head=2.44f;
        var block=new HouseMesh();
        void Pier(float x0,float x1,float y0,float y1)
            =>block.Box(new((x0+x1)/2,(y0+y1)/2,gable+.1f),new(x1-x0,y1-y0,.2f));
        Pier(g0,d0,0,head);
        Pier(d1,g1,0,head);
        Pier(g0,g1,head,wall);
        block.Box(new(g0+.1f,wall/2,(gable+rear)/2+.1f),new(.2f,wall,rear-gable-.2f));
        block.Box(new(g1-.1f,wall/2,(gable+rear)/2+.1f),new(.2f,wall,rear-gable-.2f));
        block.Box(new(ridge,wall/2,rear-.1f),new(g1-g0-.4f,wall,.2f));
        foreach(float z in new[]{gable,rear})
            block.Face(new(g0,wall,z),new(ridge,wall,z),new(g1,wall,z),new(ridge,peak,z),z<-25?south:Vector3.forward);
        block.Lintel(new((d0+d1)/2,head+.01f,gable-.002f),south,d1-d0+.2f);
        block.Attach(lookRoot,"Garage brickwork",Tint(Surface("Rose"),new Color(.95f,.98f,.96f)));

        var door=new HouseMesh();
        for(int i=0;i<4;i++)
            door.Profile(new((d0+d1)/2,head*(i+.5f)/4,gable+.13f),south,d1-d0,head/4,(0,0),(.004f,.018f),(.014f,.024f));
        door.Attach(lookRoot,"Garage sectional door",Paint(.13f,.16f,.215f));
        var verge=new HouseMesh();
        foreach(float side in new[]{-1f,1f})
        {
            Vector3 top=new(ridge,4.69f,gable-.09f),foot=new(ridge+side*2.86f,3.02f,gable-.09f);
            var run=foot-top;
            verge.Box((top+foot)/2,run,Vector3.Cross(south,run.normalized)*.21f,Vector3.forward*.07f);
        }
        verge.Attach(lookRoot,"Garage bargeboards",Paint(.20f,.25f,.26f));
        var zinc=new HouseMesh();
        zinc.Tube(new(g1+.03f,.05f,gable-.05f),new(g1+.03f,2.92f,gable-.05f),.045f,.045f,10);
        foreach(float y in new[]{.6f,1.9f}) zinc.Tube(new(g1+.03f,y,gable-.05f),new(g1+.03f,y+.05f,gable-.05f),.054f,.054f,10);
        zinc.Box(new((d0+d1)/2,.03f,gable-.03f),new(d1-d0,.06f,.14f));
        // Cable cabinets against the hedge on the corner.
        zinc.Box(new(14.7f,.46f,-29.12f),new(.42f,.92f,.3f));
        zinc.Box(new(16.05f,.52f,-29.12f),new(.62f,1.04f,.3f));
        zinc.Box(new(16.05f,1.055f,-29.12f),new(.68f,.04f,.36f));
        zinc.Attach(lookRoot,"Zinc pipe and cable cabinets",Paint(.50f,.53f,.54f));
        dark.Box(new(42.3f,3.62f,gable-.07f),new(.2f,.13f,.1f));

        // ---------- Garden fence, standing open beside the garage ----------
        var fence=new HouseMesh();
        for(int i=0;i<13;i++)
            fence.Box(new(38.33f+(i%2==0?.018f:-.018f),1,-27.4f+i*.137f),new(.03f,1.94f,.132f));
        foreach(float y in new[]{.35f,1.65f}) fence.Box(new(38.39f,y,-26.58f),new(.05f,.1f,1.8f));
        fence.Box(new(38.33f,1.99f,-26.58f),new(.12f,.04f,1.82f));
        foreach(float x in new[]{38.33f,40.44f}) fence.Box(new(x,1.07f,-27.5f),new(.17f,2.14f,.18f));
        fence.Attach(lookRoot,"Stained garden fence",Tint(Surface("Timber"),new Color(.25f,.205f,.21f)));

        white.Attach(lookRoot,"White eaves",Paint(.93f,.93f,.91f));
        dark.Attach(lookRoot,"Ridge tiles and sills",Paint(.13f,.13f,.14f),false);

        // ---------- Paving ----------
        // Klinkers up to the front wall, and dark pavers on the drive.
        var klinkers=new HouseMesh();
        klinkers.Face(new(.86f,.108f,-25.5f),new(3.25f,.108f,-16.09f),new(9.2f,.108f,-14.98f),new(9.2f,.108f,-27.46f),up);
        klinkers.Face(new(.86f,.108f,-25.5f),new(5.03f,.108f,-26.48f),new(9.2f,.108f,-27.46f),new(6.42f,.108f,-30.64f),up);
        klinkers.Attach(lookRoot,"Forecourt klinkers",Surface("Pavers"),false);
        var drive=new HouseMesh();
        drive.Face(new(37.5f,.072f,-27.3f),new(42.84f,.072f,-30.88f),new(45.7f,.072f,-31.27f),new(45.7f,.072f,-27.3f),up);
        drive.Face(new(45.7f,.072f,-31.27f),new(48.58f,.072f,-31.66f),new(49.75f,.072f,-30.4f),new(49.75f,.072f,-19.8f),up);
        drive.Face(new(45.7f,.072f,-31.27f),new(49.75f,.072f,-19.8f),new(47.7f,.072f,-19.8f),new(45.7f,.072f,-19.8f),up);
        drive.Attach(lookRoot,"Dark drive pavers",Tint(Surface("Pavers"),new Color(.62f,.62f,.64f)),false);
    }

    // Parts of the baked house that BuildFacade replaces. A rebuilt scene no longer has them.
    static readonly (string batch,Bounds box)[] replaced=
    {
        Old("MillGreen",8.86f,4,-26.6f,9.02f,5.95f,-15.6f),    // shutters
        Old("Ink",8.86f,4,-26.6f,9.02f,5.95f,-15.6f),
        Old("Brass",8.86f,4,-26.6f,9.02f,5.95f,-15.6f),
        Old("Graphite",8.9f,0,-27.45f,9.55f,6.13f,-27.25f),    // downpipes and gutter
        Old("Graphite",8.9f,0,-15.2f,9.55f,6.13f,-15),
        Old("Graphite",9.3f,5.9f,-28,9.53f,6.1f,-14.4f),
        Old("Plinth",8.28f,3.6f,-22.65f,8.44f,3.84f,-20.65f),  // bay parapet
        Old("Rose",8.2f,3.85f,-22.8f,9.2f,3.99f,-20.5f),
        Old("Frame",8.5f,6,-28,19.7f,6.3f,-14.5f),             // eaves and rooflights
        Old("Graphite",11,7.2f,-24.1f,12.4f,8.5f,-18.4f),
        Old("Pane",11,7.2f,-24.1f,12.4f,8.5f,-18.4f),
        Old("Sill",11,7.2f,-24.1f,12.4f,8.5f,-18.4f),
        Old("Rose",9.1f,0,-27.7f,19.4f,6.12f,-27.55f),         // side wall and the ceiling below the second floor
        Old("Render",9.2f,3,-27.55f,19.3f,3.2f,-14.9f),
        Old("Timber",13,1.2f,-15.2f,15.4f,2.7f,-15),           // mirror behind the stair
        Old("Glass",13,1.2f,-15.25f,15.4f,2.7f,-15),
        Old("Amber",14.3f,1.9f,-15.3f,14.9f,2.5f,-15),
        Old("Rose",8.95f,3.05f,-27.55f,9.17f,6.12f,-14.9f),    // front wall of the second floor, and the window in its collapsed corner
        Old("Frame",8.85f,4.05f,-25.75f,9.12f,5.9f,-24.55f),
        Old("Pane",8.85f,4.05f,-25.75f,9.12f,5.9f,-24.55f),
        Old("Linen",8.85f,4.05f,-25.75f,9.12f,5.9f,-24.55f),
        Old("Sill",8.85f,4.05f,-25.75f,9.12f,5.9f,-24.55f),
        Old("Rose",40.4f,0,-27.5f,45.7f,4.7f,-19.7f),          // garage and fence
        Old("Graphite",41.6f,0,-27.5f,44.6f,2.55f,-27.33f),
        Old("SlateTrim",41.6f,0,-27.55f,44.6f,2.6f,-27.45f),
        Old("Sill",45.5f,0,-27.6f,45.75f,3.05f,-27.4f),
        Old("Graphite",38.2f,0,-27.6f,38.45f,2.05f,-25.6f),
        Old("MillRed",23.2f,1.05f,-16.6f,24.1f,1.4f,-16),      // fruit bowl on the island
        Old("Leaf",23.2f,1.05f,-16.6f,24.1f,1.4f,-16),
        Old("Frame",23.3f,1.08f,-16.55f,24,1.14f,-16.05f),
        Old("Amber",23.1f,1.7f,-14.35f,23.4f,1.8f,-14.2f),     // pulls of the two wall units that lost their door
        Old("Amber",24.9f,1.7f,-14.35f,25.3f,1.8f,-14.2f),
        Old("Bronze",13.6f,2.4f,-20.4f,14.4f,2.8f,-19.6f),     // pendants, see HouseInterior
        Old("Ivory",13.6f,2.4f,-20.4f,14.4f,2.8f,-19.6f),
        Old("Bronze",22.6f,2.4f,-18.9f,23.4f,2.8f,-18.1f),
        Old("Ivory",22.6f,2.4f,-18.9f,23.4f,2.8f,-18.1f),
        Old("House",19,0,-22.4f,27.5f,3.2f,-22.3f),            // kitchen wall and its two windows, see KitchenBreach
        Old("Render",19,0,-22.4f,27.5f,3.2f,-22.05f),
        Old("Frame",20.35f,.68f,-22.46f,22.85f,2.64f,-21.9f),
        Old("Frame",23.45f,.68f,-22.46f,25.95f,2.64f,-21.9f),
        Old("Glass",20.35f,.68f,-22.46f,22.85f,2.64f,-21.9f),
        Old("Glass",23.45f,.68f,-22.46f,25.95f,2.64f,-21.9f),
        Old("Linen",20.35f,.68f,-22.46f,22.85f,2.64f,-21.9f),
        Old("Linen",23.45f,.68f,-22.46f,25.95f,2.64f,-21.9f),
        Old("Brass",20.35f,.68f,-22.46f,22.85f,2.64f,-21.9f),
        Old("Brass",23.45f,.68f,-22.46f,25.95f,2.64f,-21.9f),
        Old("Fabric",20.35f,.68f,-22.46f,22.85f,2.64f,-21.9f),
        Old("Fabric",23.45f,.68f,-22.46f,25.95f,2.64f,-21.9f),
        Old("House",9.2f,0,-27.6f,19.27f,3.2f,-27.5f),         // the same for the living room
        Old("Render",9.2f,0,-27.6f,19.27f,3.13f,-27.25f),
        Old("Frame",10.35f,.68f,-27.35f,12.55f,2.64f,-27.1f),
        Old("Frame",16,.68f,-27.35f,18.2f,2.64f,-27.1f),
        Old("Glass",10.35f,.68f,-27.35f,12.55f,2.64f,-27.1f),
        Old("Glass",16,.68f,-27.35f,18.2f,2.64f,-27.1f),
        Old("Frame",10.1f,.7f,-27.95f,11.6f,2.85f,-27.6f),     // old windows beside them, outside
        Old("Frame",16.6f,.7f,-27.95f,18.2f,2.85f,-27.6f),
        Old("Pane",10.1f,.7f,-27.95f,11.6f,2.85f,-27.6f),
        Old("Pane",16.6f,.7f,-27.95f,18.2f,2.85f,-27.6f),
        Old("Linen",10.1f,.7f,-27.95f,11.6f,2.85f,-27.6f),
        Old("Linen",16.6f,.7f,-27.95f,18.2f,2.85f,-27.6f),
        Old("Sill",10.1f,.7f,-27.95f,11.6f,2.85f,-27.6f),
        Old("Sill",16.6f,.7f,-27.95f,18.2f,2.85f,-27.6f),
        Old("*",9.42f,.7f,-17.15f,9.8f,2.1f,-16.1f),           // coats and pictures where the front windows are, see HouseRooms
        Old("*",9.405f,2.02f,-23.4f,9.52f,2.8f,-22.2f),
        Old("*",9.405f,1.47f,-21.2f,9.52f,2.15f,-20.5f),
        Old("Frame",8.9f,2.15f,-19.5f,9.1f,2.7f,-18.05f),      // light above the front door
        Old("Pane",8.9f,2.25f,-19.4f,8.99f,2.65f,-18.1f),
        Old("Timber",11.2f,.09f,-25.1f,11.4f,.12f,-20.9f),     // strips that lay on the rug
        Old("Timber",16.6f,.09f,-25.1f,16.8f,.12f,-20.9f),
        Old("Amber",31.4f,.86f,-22.3f,31.6f,.98f,-19.7f)       // yellow caps on the hurdle at the patio
    };
    static (string,Bounds) Old(string batch,float x0,float y0,float z0,float x1,float y1,float z1)
    {
        var box=new Bounds();
        box.SetMinMax(new(x0,y0-.01f,z0),new(x1,y1,z1));
        return (batch,box);
    }

    // Compacts the index buffer like HouseVerge.PruneTrees.
    // Books that were taken or burnt: most of the upper shelf, and a few below.
    static readonly string[] bindings={"Rug","Ink","Door","Linen","Couch","Plinth"};
    static bool BookGone(int tier,int i)=>tier==2?i>4:(i*7+tier*5)%11<3;
    internal static int StripHouse(string batch,Vector3[] points,int[] indices,int count)
    {
        var boxes=new List<Bounds>();
        for(int tier=0;tier<3;tier++)
            for(int i=0;i<16;i++)
            {
                float y=.22f+tier*.53f,z=-24+i*.159f;
                if(!BookGone(tier,i) || batch!=bindings[(i*5+tier)%6] && batch!="Linen") continue;
                boxes.Add(Old(batch,9.95f,y+.02f,z-.076f,10.12f,y+.49f,z+.076f).Item2);
            }
        foreach(var (name,box) in replaced) if(name==batch || name=="*") boxes.Add(box);
        if(boxes.Count==0) return count;
        int kept=0;
        for(int i=0;i<count;i+=3)
        {
            bool old=false;
            foreach(var box in boxes)
                old|=box.Contains(points[indices[i]]) && box.Contains(points[indices[i+1]]) && box.Contains(points[indices[i+2]]);
            if(old) continue;
            for(int j=0;j<3;j++) indices[kept+j]=indices[i+j];
            kept+=3;
        }
        return kept;
    }
}
