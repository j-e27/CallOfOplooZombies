using UnityEngine;

internal sealed partial class HouseVerge
{
    void Residential()
    {
        // The small paving remnants stop along the southern edge of the road.
        // Follow the bend rather than carrying a straight path across the asphalt.
        var paving=new Batch();
        var edging=new Batch();
        var weeds=new Batch();
        var hedge=new Batch();
        var sparse=new Batch();
        void Strip(Batch batch,Vector3 start,Vector3 end,float width,float y)
        {
            var half=Vector3.Cross(up,(end-start).normalized)*width*.5f;
            start.y=end.y=y;
            if(batch==edging)
            {
                var side=half.normalized;
                batch.Quad(start+half,end+half,end+half-up*y,start+half-up*y,side,side,(end-start).magnitude,.12f);
                batch.Quad(end-half,start-half,start-half-up*y,end-half-up*y,-side,-side,(end-start).magnitude,.12f);
            }
            batch.Quad(start-half,end-half,end+half,start+half,up,up,
                Vector3.Distance(start,end)*.65f,width*.65f);
        }
        void Border(Vector3 a,Vector3 b)
        {
            var along=(b-a).normalized;
            var side=Vector3.Cross(up,along);
            for(float t=.12f;t<(b-a).magnitude;t+=.19f)
            {
                var point=a+along*t;
                float height=.62f+.09f*Mathf.Sin(3*t)+Range(-.04f,.05f);
                for(int i=0;i<6;i++)
                {
                    var n=i%2==0?side:-side;
                    hedge.Clip(point+n*.12f+up*(height*(.18f+.13f*i)),n,.21f,random);
                }
                hedge.Clip(point+up*height,up,.2f,random);
                sparse.Clip(point+side*.1f+up*.34f,side,.36f,random);
                sparse.Clip(point-side*.1f+up*.34f,-side,.36f,random);
            }
            Leaves("Front gardens",hedge,sparse,clipped);
            hedge=new Batch();
            sparse=new Batch();
        }
        var a=new Vector3(17,0,-41.51f);
        var b=new Vector3(81,0,-34.85f);
        var dir=(b-a).normalized;
        var edge=Vector3.Cross(up,dir);
        Strip(paving,a,b,1.58f,.119f);
        Strip(edging,a-edge*.79f,b-edge*.79f,.14f,.126f);
        Strip(edging,a+edge*.79f,b+edge*.79f,.085f,.123f);
        for(int i=0;i<175;i++)
        {
            var p=Vector3.Lerp(a,b,Range(0,1))+edge*Range(.87f,1.16f);
            float h=Range(.085f,.24f);
            for(int j=0;j<3;j++) weeds.Card(p+up*h*.53f,Radial(j*1.04f)*h*.64f,up*h*.57f,up);
        }
        foreach(var (x,z) in new[]{(19f,-49f),(46f,-46.8f),(52f,-48f),(68f,-48f)})
        {
            var start=a+dir*Vector3.Dot(new Vector3(x,0,z)-a,dir);
            Strip(paving,start+edge*.8f,new(x,0,z),1.14f,.087f);
        }
        // The front doors on the other side of the road and in the west, from the door to the road.
        foreach(var (door,corner,road) in new[]{(new Vector2(53.9f,-19.2f),new Vector2(52.8f,-19.1f),-30.05f),
            (new Vector2(64.95f,-13.7f),new Vector2(66.1f,-13.85f),-30.05f),(new Vector2(-58.5f,-17),new Vector2(-57,-16.75f),-25.3f)})
        {
            Strip(paving,new(door.x,0,door.y),new(corner.x+.57f*Mathf.Sign(corner.x-door.x),0,corner.y),1.14f,.086f);
            Strip(paving,new(corner.x,0,corner.y),new(corner.x,0,road),1.14f,.087f);
        }
        Border(new(54.1f,0,-28.4f),new(58.8f,0,-28.2f));
        Border(new(60.8f,0,-28.5f),new(64.9f,0,-28.3f));
        Border(new(67.3f,0,-28.2f),new(72,0,-27.8f));
        Border(new(-62.4f,0,-24.4f),new(-58.3f,0,-24.4f));
        Border(new(-55.7f,0,-24.4f),new(-51.6f,0,-24.4f));
        Border(new(30,0,-43.1f),new(40,0,-42.1f));
        Border(new(54,0,-40.7f),new(64,0,-39.7f));
        Border(new(-38,0,-27),new(-32,0,-26.4f));
        Border(new(55,0,-25),new(61,0,-25.6f));
        paving.Attach(root,"Residential paving",Surface("Footway"));
        edging.Attach(root,"Pavement edging",Surface("Kerb"));
        var grass=new Material(Surface("OplooFoliageGrass"));
        grass.SetColor("_BaseColor",new Color(.44f,.49f,.41f));
        weeds.Attach(root,"Grass at paving",grass);
    }
}
