using System.Collections.Generic;
using UnityEngine;

// What lies beyond the village: dead tree lines and hedgerows, farms with fallen roofs, and the colour of the fields.
// Nothing here has a collider or a shadow. Also the brick of each part of the village.
public sealed partial class WatchView
{
    static bool BeyondVloetweg(float x,float z)=>x< -30 && z< -55;

    void BuildSurroundings(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        foreach(var ground in Object.FindObjectsByType<MeshRenderer>())
            if(ground.sharedMaterial && ground.sharedMaterial.name=="Survey")
                ground.sharedMaterial=Tint(ground.sharedMaterial,new Color(.74f,.60f,.47f));
        var dice=new System.Random(5841);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)dice.NextDouble());
        var up=Vector3.up;
        Material bark=Tint(Surface("Bark"),new Color(.34f,.27f,.23f)),brick=Tint(Surface("House"),new Color(.50f,.40f,.36f)),roof=Tint(Surface("SlateTrim"),new Color(.33f,.27f,.26f));
        // One piece for every eighth of the circle, so that most of it is out of view.
        var wood=new HouseMesh[8];
        var walls=new HouseMesh[8];
        var tiles=new HouseMesh[8];
        for(int i=0;i<8;i++){wood[i]=new();walls[i]=new();tiles[i]=new();}
        int Part(Vector3 p)=>Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(p.z,p.x-15)/(Mathf.PI*2),1)*8)%8;
        // The edge of the fields: an oval around the village, `out_` metres further for a second row.
        Vector3 Oval(float angle,float out_)=>new(15+Mathf.Cos(angle)*(158+out_),-.05f,Mathf.Sin(angle)*(212+out_));

        void Bare(Vector3 p,float high)
        {
            var mesh=wood[Part(p)];
            var lean=new Vector3(R(-.05f,.05f),1,R(-.05f,.05f));
            mesh.Tube(p,p+lean*high*.62f,high*.022f,high*.011f,4);
            int limbs=6+dice.Next(4);
            for(int i=0;i<limbs;i++)
            {
                float a=i*2.4f+R(-.4f,.4f),from=R(.26f,.6f);
                var out_=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var root=p+lean*high*from;
                var elbow=root+(out_*R(.10f,.2f)+up*R(.1f,.2f))*high;
                mesh.Tube(root,elbow,high*.009f,high*.006f,3);
                for(int k=0;k<2;k++) mesh.Tube(elbow,elbow+(out_*R(.03f,.16f)+up*R(.08f,.2f)+new Vector3(R(-.09f,.09f),0,R(-.09f,.09f)))*high,high*.006f,high*.001f,3);
            }
        }
        // A hedgerow run wild, as a strip with a torn top.
        void Row(float a0,float a1,float out_)
        {
            int steps=Mathf.CeilToInt((a1-a0)*190/2.6f);
            Vector3 last=Vector3.zero;
            float high=R(1.2f,3);
            for(int i=0;i<=steps;i++)
            {
                var p=Oval(Mathf.Lerp(a0,a1,i/(float)steps),out_+1.6f*Mathf.Sin(i*.5f));
                float next=i%9==8?.3f:Mathf.Clamp(high+R(-1.1f,1.1f),.7f,3.6f);
                if(i>0 && !BeyondVloetweg(p.x,p.z))
                {
                    var inward=new Vector3(15-p.x,0,-p.z);
                    wood[Part(p)].Face(last,p,p+up*next,last+up*high,inward);
                }
                last=p;high=next;
            }
        }
        for(int i=0;i<26;i++)
        {
            float a=i/26f*Mathf.PI*2+R(-.05f,.05f);
            if(i%4!=1) Row(a,a+R(.1f,.2f),R(-18,26));
        }
        for(int i=0;i<120;i++)
        {
            // Small groups with open field between them.
            float a=(i/6+.5f*((i*7)%6)/6f+R(-.02f,.02f))/20f*Mathf.PI*2;
            var p=Oval(a,(i/6*13)%31-12+R(-6,6));
            if(!BeyondVloetweg(p.x,p.z)) Bare(p,R(7.5f,13));
        }
        // The rest of Oploo lies to the west and the north. Elsewhere only a few farms.
        for(int i=0;i<34;i++)
        {
            float a=i<26?Mathf.Lerp(.28f,1.06f,(i+R(-.3f,.3f))/25)*Mathf.PI:R(1.45f,2.1f)*Mathf.PI;
            var p=Oval(a,R(-26,18));
            if(BeyondVloetweg(p.x,p.z)) continue;
            var turn=Quaternion.LookRotation(new Vector3(15-p.x,0,-p.z))*Quaternion.Euler(0,R(-55,55),0);
            Vector3 x=turn*Vector3.right,z=turn*Vector3.forward;
            float wide=R(4.5f,8.5f),deep=R(3.6f,5),eave=R(2.7f,5.6f),ridge=eave+deep*R(.7f,1);
            int part=Part(p);
            walls[part].Box(p+up*eave*.5f,x*wide*2,up*eave,z*deep*2);
            foreach(float s in new[]{-1f,1f})
            {
                walls[part].Face(p+x*wide*s-z*deep+up*eave,p+x*wide*s+z*deep+up*eave,p+x*wide*s+up*ridge,p+x*wide*s+up*ridge,x*s);
                // On one house in three half of the roof has come down.
                float end=i%3==0?R(-.3f,.4f)*wide:wide+.3f;
                float from=-wide-.3f;
                tiles[part].Face(p+x*from+z*(deep+.35f)*s+up*(eave-.2f),p+x*end+z*(deep+.35f)*s+up*(eave-.2f),p+x*(end-(i%3==0?R(0,1.5f):0))+up*ridge,p+x*from+up*ridge,z*s+up);
            }
            if(i%3==0)
                for(int k=0;k<4;k++)
                    foreach(float s in new[]{-1f,1f})
                    {
                        var q=p+x*wide*(.42f+.16f*k);
                        wood[part].Tube(q+z*deep*s+up*eave,q+up*(ridge-.1f),.09f,.08f,3);
                    }
            if(i%4!=2) walls[part].Box(p+x*wide*.55f+up*(ridge+.2f),x*.8f,up*2,z*.8f);
        }
        var all=Group(lookRoot,"Far fields",Vector3.zero);
        for(int i=0;i<8;i++)
        {
            wood[i].Attach(all,"Far trees",bark,false);
            walls[i].Attach(all,"Far walls",brick,false);
            tiles[i].Attach(all,"Far roofs",roof,false);
        }
    }

    // All surveyed homes carry one brick in three nearly equal tints. Give every street its own: dark and
    // purple around the church, pale along the road east, red-brown in the Grotestraat, yellow-grey in the south.
    internal static void BrickByStreet()
    {
        var made=new Dictionary<(Material,int),Material>();
        foreach(var home in Object.FindObjectsByType<MeshRenderer>())
        {
            if(!home.name.StartsWith("BAG ") || home.name==SurveyMill || home.name==SurveyChurch || home.name==Watermill.Survey) continue;
            var skin=home.sharedMaterials;
            if(skin.Length<2 || !skin[0]) continue;
            var p=home.bounds.center;
            int seed=Mathf.Abs(Mathf.RoundToInt(p.x*7+p.z*131));
            bool grotestraat=Mathf.Abs(p.x-GrotestraatX(p.z))<22 && p.z> -60 && p.z<112;
            int kind=seed%8==3?4:p.z>=112?2:grotestraat?0:p.z<-60?3:1;
            if(!made.TryGetValue((skin[0],kind),out var brick))
            {
                brick=new Material(skin[0]){name=skin[0].name};
                brick.color=kind switch {
                    0=>new(.86f,.64f,.55f),1=>new(1,.91f,.76f),2=>new(.60f,.51f,.52f),3=>new(.86f,.80f,.66f),
                    // Painted white long ago, and dirty since.
                    _=>new(1.55f,1.56f,1.48f)
                };
                made[(skin[0],kind)]=brick;
            }
            skin[0]=brick;
            home.sharedMaterials=skin;
        }
    }
}
