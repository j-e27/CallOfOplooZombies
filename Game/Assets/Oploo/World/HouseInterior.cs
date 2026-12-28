using UnityEngine;

public sealed partial class WatchView
{
    // Match the fixed furniture in Editor/House.cs. All batches are visual only.
    void BuildInterior(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        // The visible shell and furniture remain. Cull small decorative layers together.
        var trim=Group(lookRoot,"House interior detail",Vector3.zero);
        var oak=Surface("Oak");
        var paint=Tint(oak,new Color(.72f,.91f,.83f));
        paint.SetFloat("_Smoothness",.42f);
        var doors=new HouseMesh();
        var edges=new HouseMesh();
        var bulbs=new HouseMesh();
        var back=Vector3.back;

        // Leave the baked pulls proud of the moulding. A second, narrower lip
        // exposes bare oak where hands catch the lower edges of the wall units.
        void Panel(Vector3 centre,Vector3 face,float width,float height)
        {
            doors.Profile(centre,face,width,height,(0,0),(0,.013f),(.006f,.019f),
                (.064f,.019f),(.073f,.01f),(.083f,.01f),(.104f,.015f));
        }
        for(int i=0;i<7;i++)
        {
            float x=20.48f+i*.92f;
            Panel(new(x,2.14f,-14.269f),back,.884f,1.04f);
            edges.Profile(new(x,1.635f,-14.289f),back,.866f,.013f,(0,-.004f),(0,.002f));
            Panel(new(x,.55f,-14.699f),back,.906f,.86f);
        }
        for(int i=0;i<4;i++)
            Panel(new(21.66f+i*.894f,.59f,-16.842f),back,.856f,.766f);
        foreach(int sign in new[]{-1,1})
            Panel(new(23+sign*1.798f,.56f,-16.3f),Vector3.right*sign,.97f,.856f);
        edges.Profile(new(23,.15f,-16.8f),back,3.55f,.08f,(0,0),(0,.018f),(.008f,.026f));
        doors.Attach(trim,"Sage cabinet fronts",paint);

        // Warm task lights under the cabinets. Leave the room pendants and grade alone.
        void Lamp(Vector3 position,float range,float intensity)
        {
            var light=Group(lookRoot,"Interior lamp",position).gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=range;
            light.intensity=intensity;
            light.color=new Color(1,.81f,.58f);
        }
        foreach(float x in new[]{21.6f,24.85f})
        {
            bulbs.Profile(new(x,1.599f,-14.21f),back,2.5f,.031f,(0,-.046f),(0,.046f),(.006f,.052f));
            Lamp(new(x,1.51f,-14.22f),1.95f,.48f);
        }

        // Wrap the squared-off baked seats, backs and arms with soft shells.
        var seats=new HouseMesh();
        var linen=new HouseMesh();
        var rust=new HouseMesh();
        for(int i=-1;i<=1;i++)
        {
            Cushion(seats,new(14+i,.758f,-24.25f),new(.998f,.245f,.93f),Quaternion.identity);
            Cushion(seats,new(14+i,1.032f,-24.637f),new(.998f,.723f,.312f),Quaternion.Euler(-9,0,0));
        }
        foreach(float x in new[]{12.25f,15.75f})
            Cushion(seats,new(x,.818f,-24.39f),new(.395f,.45f,1.25f),Quaternion.identity);
        Cushion(rust,new(12.79f,1.111f,-24.26f),new(.57f,.55f,.24f),Quaternion.Euler(-16,23,12));
        Cushion(linen,new(15.15f,1.108f,-24.32f),new(.6f,.54f,.25f),Quaternion.Euler(-12,-19,-8));
        seats.Attach(trim,"Woven upholstery",Tint(Surface("Fabric"),new Color(.27f,.45f,.46f)));

        // A striped throw, folded over the near arm and gathered at the hem.
        var fold=new (float x,float y)[]{(15.54f,1.04f),(15.67f,1.061f),(15.87f,1.06f),
            (15.937f,1.031f),(15.97f,.964f),(15.98f,.7f),(15.99f,.5f),(16,.48f),
            (16,.435f),(16,.415f),(16,.36f)};
        Vector3 Throw(int row,int column)
        {
            var (x,y)=fold[row];
            float ripple=.015f*Mathf.Sin(column*1.24f+row*.19f)+.008f*Mathf.Sin(column*.7f);
            return new(x+(row>=4?ripple:0),y+(row<4||row>=6?ripple:0),-24.65f+column*.029f+row*.005f);
        }
        for(int r=0;r<fold.Length-1;r++)
            for(int c=0;c<24;c++)
            {
                var cloth=r==6||r==8?rust:linen;
                cloth.Quad(Throw(r,c),Throw(r,c+1),Throw(r+1,c+1),Throw(r+1,c));
            }
        linen.Attach(trim,"Striped throw and cushion",Tint(Surface("Linen"),new Color(.80f,.73f,.60f)));
        rust.Attach(trim,"Madder stripes and cushion",Tint(Surface("Fabric"),new Color(.66f,.30f,.17f)));

        // Letters left beside the book, and a glass hob under the existing pans.
        var paper=new HouseMesh();
        var ink=new HouseMesh();
        void Patch(HouseMesh mesh,Vector3 centre,float width,float depth,float angle)
        {
            var rotation=Quaternion.Euler(0,angle,0);
            var x=rotation*Vector3.right*(width*.5f);
            var z=rotation*Vector3.forward*(depth*.5f);
            mesh.Quad(centre-x-z,centre-x+z,centre+x+z,centre+x-z);
        }
        Patch(paper,new(13.86f,.672f,-22.18f),.31f,.42f,14);
        Patch(paper,new(13.86f,.676f,-22.04f),.244f,.135f,-11);
        Patch(ink,new(13.92f,.679f,-22.04f),.08f,.026f,-11);
        for(int i=0;i<6;i++)
            Patch(ink,new(13.82f-.004f*i,.675f,-22.26f-.016f*i),i==5?.13f:.22f,.006f,14);
        Patch(ink,new(22.39f,1.088f,-16.3f),1.01f,.75f,0);
        paper.Attach(trim,"Unopened post",Surface("Ivory"),false);
        ink.Attach(trim,"Letter print and enamel hob",Surface("Graphite"),false);

        // Reading lamp on the bookcase, with tapered linen shade and turned foot.
        Vector3 axis=new(9.93f,0,-23.85f);
        Vector3 Ring(int k,float y,float radius)
        {
            float a=k*Mathf.PI/16;
            return axis+new Vector3(radius*Mathf.Cos(a),y,radius*Mathf.Sin(a));
        }
        void Band(HouseMesh mesh,float y0,float r0,float y1,float r1)
        {
            for(int k=0;k<32;k++)
                mesh.Quad(Ring(k,y0,r0),Ring(k,y1,r1),Ring(k+1,y1,r1),Ring(k+1,y0,r0));
        }
        Band(edges,1.95f,.145f,1.99f,.127f);
        Band(edges,1.99f,.127f,2.01f,.025f);
        Band(edges,2.01f,.025f,2.37f,.018f);
        Band(bulbs,2.21f,.226f,2.48f,.139f);
        Band(edges,2.2f,.23f,2.218f,.226f);
        Band(edges,2.469f,.144f,2.485f,.14f);
        Lamp(new(9.98f,2.3f,-23.85f),4.6f,1.55f);
        // Use the existing ceramic pot as a candle holder.
        axis=new(13.45f,0,-22.2f);
        Band(bulbs,.864f,.092f,.872f,0);
        Band(bulbs,.872f,.012f,.905f,.018f);
        Band(bulbs,.905f,.018f,.951f,0);
        Lamp(axis+Vector3.up*.985f,2.85f,.86f);
        edges.Attach(trim,"Exposed oak and lamp trim",oak);
        bulbs.Attach(trim,"Lampshade and task lighting",Tint(Surface("Ivory"),new Color(1,.81f,.52f),1.25f));
        FadeOut(trim,.12f);
    }

    // Project the six faces of a subdivided cube onto a rounded box (p-norm).
    static void Cushion(HouseMesh mesh,Vector3 centre,Vector3 size,Quaternion tilt)
    {
        const int steps=10;
        foreach(var normal in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back,Vector3.up,Vector3.down})
        {
            var u=normal.y==0?Vector3.Cross(Vector3.up,normal):Vector3.right;
            var v=Vector3.Cross(normal,u);
            Vector3 Point(int i,int j)
            {
                var p=normal+u*(2f*i/steps-1)+v*(2f*j/steps-1);
                var square=Vector3.Scale(p,p);
                float sum=Vector3.Dot(square,Vector3.Scale(square,square));
                return centre+tilt*Vector3.Scale(size,p)*(.5f/Mathf.Pow(sum,1f/6));
            }
            for(int i=0;i<steps;i++)
                for(int j=0;j<steps;j++)
                    mesh.Quad(Point(i,j),Point(i+1,j),Point(i+1,j+1),Point(i,j+1));
        }
    }
}
