using UnityEngine;

public sealed partial class WatchView
{
    readonly Transform[] lids=new Transform[4],reveals=new Transform[4];
    readonly GameObject[] skins=new GameObject[5];
    readonly AudioClip[] voices=new AudioClip[5];
    readonly GameObject[,] previews=new GameObject[4,5];
    readonly int[] displayed=new int[4];
    int gearIndex;
    static Transform Group(Transform parent,string name,Vector3 position)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=position;
        return t;
    }

    void BuildGear(Material iron,Material wood,Material brass,Material[] light)
    {

        var patina=WeatheredMesh.Finish(iron,new[]{"565B63","242731","985A37","AF906A","46576E"},.45f);
        voices[0]=zap;
        for(int i=1;i<5;i++)
        {
            var item=NightWatch.Catalogue[i];
            voices[i]=Tone(item.Name,new[]{0,325,76,185,470}[i],item.Interval+.1f,.42f);
            var t=Group(blaster,item.Name,Vector3.zero);
            skins[i]=t.gameObject;
            skins[i].SetActive(false);
            float length=new[]{0,.39f,.53f,.62f,.48f}[i];
            float width=i==2?.145f:.105f;
            var shell=new WeatheredMesh{rotation=Quaternion.Euler(90,0,0),roundness=i==2?.82f:.38f};
            float r=width*.5f;
            shell.Loft(0,Vector3.zero,20,new(-.198f,0,0,0),new(-.198f,r*.7f,.036f,0),
                new(-.176f,r,.052f,0),new(-.1f,r,.052f,0),new(.02f,r*.85f,.048f,0),
                new(length-.18f,r,.049f,0),new(length-.135f,r*.8f,.039f,0),new(length-.135f,0,0,0));
            for(int j=0;j<4;j++)
            {
                float a=-.164f+.018f*j;
                shell.Loft(j==0?3:1,Vector3.zero,16,new(a,r,.052f,0),new(a+.002f,r+.004f,.056f,0),
                    new(a+.009f,r+.004f,.056f,0),new(a+.011f,r,.052f,0));
            }
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=shell.FinishMesh(item.Name);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{patina,patina};
            for(int side=-1;side<=1;side+=2)
            {
                Shape(t,"Enamel",new(side*width*.5f,0,.03f),new(.016f,.085f,.31f),i==3?wood:brass);
                Shape(t,"Charge",new(side*.039f,.059f,-.066f),new(.014f,.011f,.127f),light[i]);
                for(int j=0;j<i+2;j++)
                    Shape(t,"Fin",new(side*width*.48f,.025f,.047f+j*.047f),new(.031f,.072f,.025f),iron)
                        .localRotation=Quaternion.Euler(22,0,0);
            }
            if(i==2 || i==4)
            {
                for(int j=0;j<12;j++)
                {
                    float a=j*Mathf.PI/6;
                    Shape(t,"Flux",new(.09f*Mathf.Cos(a),.09f*Mathf.Sin(a)-.039f,.19f),
                        new(.025f,.052f,.05f),j%3==0?light[i]:iron).localRotation=Quaternion.Euler(0,0,j*30);
                }
            }
            Shape(t,"Indicator",new(0,.013f,-.202f),new(.044f,.009f,.009f),light[i]);
        }
        for(int i=0;i<3;i++)
        {
            var p=NightWatch.Sites[(int)NightWatch.Site.HouseWall+i];
            Vector3 n=i==0?Vector3.right:i==1?NightWatch.MillRotation*Vector3.right:NightWatch.Aisle;
            var board=Group(root,"Wall • "+NightWatch.Catalogue[1+i].Name,p);
            board.rotation=Quaternion.LookRotation(n);
            Shape(board,"Panel",new(0,0,.064f),new(1.63f,.73f,.088f),iron);
            foreach(int s in new[]{-1,1})
            {
                Shape(board,"Edge",new(0,.326f*s,0),new(1.57f,.017f,.02f),brass);
                Shape(board,"Clip",new(s*.75f,0,0),new(.022f,.59f,.025f),light[i+1]);
            }
            var tint=light[i+1];
            Shape(board,"Profile",Vector3.zero,new(.64f,.14f,.041f),tint);
            Shape(board,"Profile",new(.397f,.033f,0),new(.42f,.055f,.04f),tint);
            Shape(board,"Profile",new(-.37f,0,0),new(.29f,.08f+i*.052f,.04f),tint);
            Shape(board,"Profile",new(-.18f,-.116f,0),new(.089f,.24f,.04f),tint).localRotation=Quaternion.Euler(0,0,-18);
            for(int j=0;j<=i;j++) Shape(board,"Pip",new(.15f+.09f*j,-.18f,0),new(.05f,.05f,.04f),tint);
        }
        for(int i=0;i<4;i++)
        {
            var chest=Group(root,"Random box",NightWatch.Sites[(int)NightWatch.Site.GardenBox+i]-Vector3.up*.24f);
            chest.rotation=Quaternion.Euler(0,i==0?-90:i==1?90:0,0);
            Shape(chest,"Oak",new(0,-.478f,0),new(1.54f,.85f,.68f),wood);
            var block=chest.gameObject.AddComponent<BoxCollider>();
            block.center=new(0,-.45f,0);block.size=new(1.54f,.9f,.68f);
            for(int j=-1;j<=1;j++)
                Shape(chest,"Strap",new(.61f*j,-.473f,0),new(.106f,.86f,.71f),iron);
            lids[i]=Group(chest,"Hinge",new(0,0,.35f));
            Shape(lids[i],"Lid",new(0,.04f,-.35f),new(1.59f,.16f,.74f),iron);
            Shape(chest,"Seam",new(0,-.052f,0),new(1.55f,.041f,.7f),light[4]);
            for(int s=-1;s<=1;s+=2)
            {
                var sign=Group(chest,"Mystery",new(.329f*s,-.41f,-.36f));
                void Stroke(float x,float y,float w,float h)=>Shape(sign,"?",new(x,y,0),new(w,h,.024f),light[3]);
                Stroke(0,.16f,.2f,.046f);Stroke(-.08f,.116f,.044f,.1f);
                Stroke(.08f,.081f,.046f,.16f);Stroke(.04f,0,.12f,.044f);
                Stroke(0,-.042f,.045f,.11f);Stroke(0,-.171f,.045f,.045f);
            }
            reveals[i]=Group(chest,"Prize",new(0,.35f,0));
            for(int j=1;j<skins.Length;j++)
            {
                var preview=Object.Instantiate(skins[j],reveals[i],false);
                preview.transform.localScale=Vector3.one*1.95f;
                previews[i,j]=preview;
            }
        }
    }

    void DrawGear(NightWatch state)
    {
        int selected=System.Array.IndexOf(NightWatch.Catalogue,state.Current);
        if(gearIndex!=selected)
        {
            if(gearIndex!=0) skins[gearIndex].SetActive(false);
            gearIndex=selected;
            if(selected!=0) skins[selected].SetActive(true);
        }
        for(int i=0;i<4;i++)
        {
            var chest=lids[i].parent.gameObject;
            bool live=(int)state.ActiveBox==(int)NightWatch.Site.GardenBox+i;
            chest.SetActive(live);
            if(!live) continue;
            float left=(int)state.Box==(int)NightWatch.Site.GardenBox+i?state.OfferTime:0;
            float open=left<=0?0:Mathf.Clamp01((11.2f-left)*3);
            lids[i].localRotation=Quaternion.Euler(81*open,0,0);
            var prize=reveals[i];
            prize.gameObject.SetActive(open>0);
            if(open==0) continue;
            prize.localPosition=Vector3.up*(.45f*open+.04f*Mathf.Sin(left*5));
            prize.localRotation=Quaternion.Euler(-9,90+32*Mathf.Sin(left*1.8f),14);
            int next=left>10?1+(int)(left*12)%4:System.Array.IndexOf(NightWatch.Catalogue,state.Offer);
            if(displayed[i]==next) continue;
            if(displayed[i]!=0) previews[i,displayed[i]].SetActive(false);
            previews[i,next].SetActive(true);
            displayed[i]=next;
        }
    }
}
