using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    Transform carousel,whirl,graveMarker;
    Material fairBulbs;
    void BuildFair(Material canvas,Material navy,Material rose,Material bulbs,Material ink,Material rail,Material red,Material gold,Material blue,Material wood)
    {
        fairBulbs=bulbs;
        // Batch the trim, lights and painted panels separately for each moving assembly.
        var pieces=new Dictionary<(Transform,Material),List<CombineInstance>>();
        var cube=Shape(district,"Box template",Vector3.zero,Vector3.one,rail);
        var drum=Shape(district,"Round template",Vector3.zero,Vector3.one,rail,PrimitiveType.Cylinder);
        var boxMesh=cube.GetComponent<MeshFilter>().sharedMesh;
        var roundMesh=drum.GetComponent<MeshFilter>().sharedMesh;
        Transform root=district;
        void Part(Material mat,float x,float y,float z,float w,float h,float d,float roll=0,bool round=false)
        {
            if(!pieces.TryGetValue((root,mat),out var list)) pieces[(root,mat)]=list=new();
            list.Add(new CombineInstance{mesh=round?roundMesh:boxMesh,
                transform=Matrix4x4.TRS(new(x,y,z),Quaternion.Euler(0,0,roll),new(w,round?h*.5f:h,d))});
        }
        void Block(float x,float y,float z,float w,float h,float d)
        {
            var c=root.gameObject.AddComponent<BoxCollider>();
            c.center=new(x,y,z); c.size=new(w,h,d);
        }
        void Type(string text,float x,float y,float z,float size)
            =>Sign(root,new(x,y,z),text,size,Color.white);
        void Row(float x,float y,float z,int n)
        {
            for(int i=0;i<n;i++) Part(i%5==0?blue:bulbs,x+i*.2f,y,z,.083f,.083f,.06f,45);
        }
        root=Group(district,"Tombstone Soda",NightWatch.TombMachine-Vector3.up);
        root.localRotation=Quaternion.Euler(0,65,0);
        Block(0,1,0,1.1f,2,.8f);
        Part(ink,0,1,0,1.1f,2,.8f);
        Part(rose,0,1,-.401f,.98f,1.85f,.04f);
        Part(ink,0,1.86f,0,.84f,.84f,.79f,45);
        Part(navy,0,1.02f,-.43f,.84f,1.68f,.04f);
        Part(rail,0,.56f,-.48f,.64f,.35f,.12f);
        Part(ink,0,.58f,-.55f,.5f,.22f,.04f);
        Part(bulbs,0,1.91f,-.46f,.07f,.47f,.04f);
        Part(bulbs,0,2,-.46f,.32f,.07f,.04f);
        Type("TOMBSTONE\nS O D A",0,1.43f,-.48f,.022f);
        Type("2000",0,.95f,-.48f,.026f);
        root=graveMarker=Group(district,"Dropped gear",Vector3.zero);
        Part(navy,0,.52f,0,.64f,1,.22f);
        Part(blue,0,1.23f,0,.115f,.78f,.11f);
        Part(blue,0,1.35f,0,.55f,.105f,.11f);
        Type("R.I.P.",0,.64f,-.13f,.031f);
        root.gameObject.SetActive(false);

        root=Group(district,"Kermis Oploo / feesttent",new(-9.85f,0,-67));
        // Face the diagonal street from the Kom Thai side of the crossing.
        root.localRotation=Quaternion.Euler(0,107,0);
        Part(wood,0,.04f,0,10,.08f,5);
        Block(0,1.35f,2.45f,10,2.7f,.1f);
        Part(canvas,0,1.35f,2.45f,10,2.7f,.1f);
        foreach(int s in new[]{-1,1})
        {
            if(s==1)
            {
                Block(4.95f,1.35f,0,.1f,2.7f,5);
                Part(canvas,4.95f,1.35f,0,.1f,2.7f,5);
            }
            else
            {
                foreach(float z in new[]{-1.75f,1.75f})
                {
                    Block(-4.95f,1.35f,z,.1f,2.7f,1.5f);
                    Part(canvas,-4.95f,1.35f,z,.1f,2.7f,1.5f);
                }
                Part(canvas,-4.95f,2.49f,0,.1f,.42f,2);
                EmergencyExit(root,wood,rail);
            }
            Block(3*s,1.35f,-2.46f,4,2.7f,.1f);
            Part(canvas,3*s,1.35f,-2.46f,4,2.7f,.1f);
            var roof=Shape(root,"Canvas fly",new(0,3.17f,s*1.25f),new(10.24f,.13f,2.84f),canvas);
            roof.localRotation=Quaternion.Euler(21*s,0,0);
            for(int j=0;j<12;j++) Part(canvas,s*4.97f,2.72f+j*.08f,0,.08f,.1f,5-j*.42f);
            for(int i=0;i<2;i++)
            {
                float x=s*(2+2*i);
                Part(ink,x,1.04f,-2.53f,1.45f,1.24f,.04f);
                for(int k=0;k<16;k++)
                {
                    float t=(k-7.5f)*.09f;
                    float h=Mathf.Sqrt(.73f*.73f-t*t);
                    Part(ink,x+t,1.65f+h*.5f,-2.53f,.092f,h,.04f);
                }
                for(int k=-1;k<=1;k++){
                    Part(canvas,x+k*.36f,1.05f,-2.57f,.033f,1.26f,.03f);
                    Part(canvas,x+k*.25f,1.66f+(k==0?.36f:.25f),-2.57f,.033f,.73f,.03f,-45*k);
                    Part(canvas,x,1.24f+.41f*k,-2.57f,1.46f,.032f,.03f);
                }
            }
            for(int i=1;i<=5;i+=2) Part(rail,s*i,1.35f,-2.57f,.07f,2.7f,.07f);
            Part(bulbs,s*2,2.54f,0,1.6f,.06f,.15f);
        }
        Part(navy,0,2.73f,-2.66f,4.45f,.68f,.09f);
        Type("KERMIS   OPLOO",0,2.74f,-2.72f,.063f);
        Row(-4.9f,2.33f,-2.62f,50);
        Part(navy,0,1.46f,2.36f,4,1.8f,.05f);
        Type("KERMIS  OPLOO\n9 - 11 JUNI",0,1.72f,2.29f,.059f);
        Block(3.35f,.51f,.7f,1.64f,1.02f,.88f);
        Part(wood,0,.55f,1.7f,4,1.1f,.68f);
        Block(0,.55f,1.7f,4,1.1f,.68f);
        Part(rail,0,1.12f,1.7f,4.2f,.08f,.8f);
        for(int i=-5;i<=5;i++)
        {
            var bottle=Fragile(root,"Bar bottle",new(i*.29f,1.31f,1.7f),new(.105f,.32f,.105f));
            var glass=i%2==0?wood:navy;
            Shape(bottle,"Bottle",Vector3.down*.04f,new(.098f,.11f,.098f),glass,PrimitiveType.Cylinder);
            Shape(bottle,"Label",Vector3.down*.05f,new(.1f,.048f,.1f),canvas,PrimitiveType.Cylinder);
            Shape(bottle,"Neck",Vector3.up*.113f,new(.044f,.054f,.044f),glass,PrimitiveType.Cylinder);
        }

        root=Group(district,"Autoscooter",new(-50,0,-69.6f));
        root.localRotation=Quaternion.Euler(0,200,0);
        root.localScale=new(.76f,1,.76f);
        Part(rail,0,.13f,0,8,.26f,5);
        Part(ink,0,3.3f,0,8.35f,.2f,5.25f);
        Part(navy,0,1.7f,2.44f,8,2.92f,.1f);
        Block(0,1.6f,2.44f,8,3.2f,.1f);
        foreach(int s in new[]{-1,1})
        {
            Part(rose,0,.24f,s*2.5f,8,.055f,.05f);
            Part(rose,0,3.34f,s*2.61f,8.4f,.64f,.14f);
            Part(navy,0,3.32f,s*2.71f,4.6f,.59f,.08f);
            for(int j=0;j<4;j++) Part(gold,s*(2.53f+j*.45f),3.34f,-2.72f,.28f,.28f,.06f,45);
            foreach(int k in new[]{-1,1}){
                Part(rail,s*3.85f,1.62f,k*2.34f,.15f,3.24f,.15f);
                Block(s*3.85f,1.62f,k*2.34f,.15f,3.24f,.15f);
            }
            Part(rose,s*4.11f,3.33f,0,.12f,.64f,5.25f);
            for(int i=-12;i<=12;i++) Part(bulbs,s*4.19f,3.1f,i*.2f,.06f,.09f,.09f);
            Row(-4,3.33f+s*.32f,-2.79f,41);
        }
        Type("AUTOSCOOTER",0,3.33f,-2.77f,.078f);
        for(int i=0;i<5;i++)
        {
            float x=(i-2)*1.44f,z=i%2==0?.97f:-.93f;
            Part(ink,x,.42f,z,1.31f,.29f,1.84f,0,true);
            Part(i%2==0?blue:red,x,.63f,z,1.16f,.32f,1.67f,0,true);
            Part(ink,x,.87f,z+.43f,.89f,.52f,.25f);
            Part(rail,x,.89f,z-.25f,.055f,.36f,.055f);
            Part(ink,x,1.07f,z-.25f,.38f,.06f,.38f,0,true);
            Part(rail,x,1.96f,z+.65f,.033f,2.44f,.033f);
            Block(x,.58f,z,1.22f,1.16f,1.71f);
            for(int s=-1;s<=1;s+=2) Part(bulbs,x+s*.23f,.65f,z-.77f,.14f,.09f,.08f);
        }
        // The west stalls follow the curve around the mill. Leave the stair foot
        // between the autoscooter and the claw machines clear for both routes.
        var stalls=new (string title,float x,float z,float yaw)[]{
            ("LIJNTREK",-45.6f,-49.9f,-20),
            ("GEBAK",-51.1f,-54.1f,-64),
            ("SCHIETTENT",-52.2f,-58.1f,-80),
            ("GRIJPKRANEN",-42.35f,-66.8f,210),
            ("SNOEP",-48.8f,-51.15f,-42),
            ("VISKRAAM",-34.6f,-64.7f,53)
        };
        for(int i=0;i<stalls.Length;i++)
        {
            var stall=stalls[i];
            root=Group(district,stall.title,new(stall.x,0,stall.z));
            root.localRotation=Quaternion.Euler(0,stall.yaw,0);
            var trim=i%2==0?rose:navy;
            if(i==2)
            {
                // Keep the firing lane above the counter clear to the target faces.
                Block(0,.52f,0,3,1.04f,1.6f);
                Block(0,1.62f,.74f,3,1.4f,.12f);
                Block(0,2.47f,0,3.15f,.46f,1.88f);
            }
            else Block(0,1.25f,0,3,2.5f,1.6f);
            Part(trim,0,.48f,0,3,.96f,1.6f);
            Part(ink,0,1.62f,.74f,3,1.4f,.12f);
            Part(rail,0,1,-.53f,3.12f,.08f,.7f);
            Part(trim,0,2.47f,0,3.15f,.46f,1.88f);
            for(int j=-1;j<=1;j++){
                if(i==2 && j==0) continue;
                Part(gold,j*1.43f,1.59f,-.71f,.083f,1.32f,.083f);
                if(i!=3) continue;
                Part(rail,j*.84f,1.78f,-.26f,.04f,1,.04f);
                for(int s=-1;s<=1;s+=2) Part(rail,j*.84f+.09f*s,1.32f,-.26f,.036f,.23f,.04f,s*42);
            }
            for(int j=-5;j<=5;j++){
                Part(j%2==0?gold:blue,j*.23f,1.16f,-.15f,.2f,.22f,.2f,0,true);
                Part(j%2==0?canvas:red,j*.27f,2.2f,-.91f,.27f,.18f,.08f);
            }
            if(i==2)
            {
                for(int j=-2;j<=2;j++)
                {
                    var target=Fragile(root,"Knockdown",new(j*.52f,1.47f,.29f),new(.38f,.43f,.16f));
                    target.GetComponent<BoxCollider>().center=Vector3.up*.22f;
                    targets.Add(target);
                    for(int k=0;k<3;k++)
                    {
                        float size=.36f-k*.13f;
                        Shape(target,"Ring",new(0,.22f,-.04f*k),new(size,.021f,size),
                            k==0?canvas:k==1?red:bulbs,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(90,0,0);
                    }
                }
            }
            if(i==1)
            {
                for(int j=-1;j<=1;j++){
                    Part(wood,0,1.58f+j*.29f,.16f,2.72f,.04f,.6f);
                    for(int k=-5;k<=5;k++) Part(j==0?gold:wood,k*.23f,1.68f+j*.29f,.04f,.21f,.14f,.22f,0,true);
                }
            }
            if(i==0)
                for(int j=-5;j<=5;j++) Part(j%2==0?gold:red,j*.23f,1.63f,.1f,.024f,1.27f,.024f,j*3);
            Row(-1.4f,2.73f,-.96f,15);
            Type(stall.title,0,2.48f,-.97f,.046f);
        }
        for(int i=0;i<2;i++)
        {
            root=Group(district,i==0?"Kindermolen":"Snelheidsmolen",i==0?new(-51,0,-63):new(-33.7f,0,-51.6f));
            Block(0,.66f,0,4.24f,1.32f,4.24f);
            Part(navy,0,.22f,0,4.5f,.44f,4.5f,0,true);
            Part(gold,0,.41f,0,4.55f,.08f,4.55f,0,true);
            Part(red,0,1.5f,0,.71f,3,.71f,0,true);
            root=Group(root,"Rotor",Vector3.zero);
            if(i==0) carousel=root; else whirl=root;
            for(int k=0;k<12;k++)
            {
                float a=k*Mathf.PI/6,x=Mathf.Cos(a),z=Mathf.Sin(a);
                Part(k%2==0?red:blue,1.64f*x,.82f,1.64f*z,.71f,.44f,.71f,0,true);
                Part(gold,1.63f*x,1.65f,1.63f*z,.065f,2.36f,.065f);
                Part(ink,1.89f*x,1.12f,1.89f*z,.43f,.32f,.43f,0,true);
                Part(bulbs,2.28f*x,2.72f,2.28f*z,.13f,.13f,.13f,45);
            }
            for(int k=0;k<7;k++)
                Part(k%2==0?rose:gold,0,2.78f+k*.14f,0,4.55f-.62f*k,.16f,4.55f-.62f*k,0,true);
            Part(blue,0,3.91f,0,.33f,.33f,.33f,45);
        }
        root=Group(district,"Trampoline",new(-40.7f,0,-51));
        Block(0,.66f,0,2.95f,1.32f,2.95f);
        Part(blue,0,.73f,0,3.18f,.18f,3.18f,0,true);
        Part(ink,0,.82f,0,2.75f,.07f,2.75f,0,true);
        for(int i=0;i<8;i++)
        {
            float angle=i*Mathf.PI/4;
            float x=1.5f*Mathf.Cos(angle),z=1.5f*Mathf.Sin(angle);
            Part(i%2==0?red:gold,x,1.26f,z,.09f,2.52f,.09f);
            Part(bulbs,x,2.56f,z,.14f,.14f,.14f,45);
        }
        root=Group(district,"Aggregaat",new(-51.8f,0,-49.9f));
        root.localRotation=Quaternion.Euler(0,-42,0);
        Block(0,.63f,0,1.8f,1.26f,1);
        Part(ink,0,.24f,0,1.86f,.45f,1.08f);
        Part(red,0,.85f,0,1.8f,.86f,1);
        for(int j=0;j<7;j++) Part(ink,-.77f+.12f*j,.85f,-.51f,.065f,.58f,.04f);
        Part(rail,.51f,.86f,-.52f,.49f,.31f,.06f);
        Part(bulbs,.62f,.85f,-.56f,.08f,.08f,.03f);
        foreach(var pair in pieces)
        {
            var batch=Group(pair.Key.Item1,"Fair detail",Vector3.zero);
            var mesh=new Mesh{name="Kermis"};
            mesh.CombineMeshes(pair.Value.ToArray());
            batch.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            batch.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key.Item2;
        }
        Object.Destroy(cube.gameObject);
        Object.Destroy(drum.gameObject);
    }
    void DrawFair(NightWatch state)
    {
        if(resetTargets>0 && Time.time>=resetTargets)
        {
            foreach(var target in targets) target.localRotation=Quaternion.identity;
            resetTargets=0;
        }
        fairBulbs.SetFloat("_Glow",state.Powered?2.3f+.44f*Mathf.Sin(Time.time*5):.42f);
        if(state.Powered){
            whirl.Rotate(0,Time.deltaTime*55,0);
            carousel.Rotate(0,-Time.deltaTime*22,0);
        }
        graveMarker.gameObject.SetActive(state.RecoveryTime>0);
        if(state.RecoveryTime>0)
        {
            graveMarker.position=state.Grave;
            graveMarker.rotation=Quaternion.Euler(0,actor.eulerAngles.y,0);
        }
    }
}
