using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WatchView
{
    // One world-space mask for all ground materials. Rebuild only when the street
    // layout changes. Eight samples per metre keeps the wheel shadows soft.
    const int Density=8,Width=96*Density,Length=256*Density;
    readonly List<(MeshFilter source,MeshFilter overlay)> weathered=new();
    Texture2D contact;
    Material streetDirt;

    void WeatherStreets(Transform detail)
    {
        contact=new Texture2D(Width,Length,TextureFormat.R8,true,true)
        {
            name="Street contact",wrapMode=TextureWrapMode.Clamp
        };
        var shader=Resources.Load<Shader>("OplooWeathering");
        void Coat(int kind,params string[] names)
        {
            var finish=new Material(shader){name="Street weathering "+kind};
            finish.SetTexture("_Noise",LookClouds());
            finish.SetTexture("_Contact",contact);
            finish.SetVector("_Area",new Vector4(1f/96,1f/256,.5f,80f/256));
            finish.SetFloat("_Kind",kind);
            if(kind==0) streetDirt=finish;
            foreach(string name in names)
            {
                var source=detail.Find(name);
                if(!source || !source.TryGetComponent<MeshFilter>(out var filter)) continue;
                var layer=Group(lookRoot,"Weathered "+name,source.position);
                layer.rotation=source.rotation;
                layer.localScale=source.lossyScale;
                weathered.Add((filter,layer.gameObject.AddComponent<MeshFilter>()));
                var renderer=layer.gameObject.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.sharedMaterial=finish;
            }
        }
        Coat(0,"Pavers","Footway","Drive","Parking","Cycle","Asphalt","Cobble","Kerb");
        Coat(1,"Grass");
        Coat(2,"House","Brick","Clay","MillBase","Plinth","Rose");
        UpdateWeathering();
    }

    void UpdateWeathering()
    {
        foreach(var pair in weathered)
        {
            if(pair.overlay.sharedMesh==pair.source.sharedMesh) continue;
            pair.overlay.sharedMesh=pair.source.sharedMesh;
            if(Thin.On) Thin.Show(pair.overlay,pair.overlay.sharedMesh,true);
        }
        var pixels=contact.GetPixelData<byte>(0);
        for(int i=0;i<pixels.Length;i++) pixels[i]=0;
        for(int wreck=0;wreck<wreckRoots.Count;wreck++)
        {
            var shell=wreckRoots[wreck];
            if(!shell || !shell.gameObject.activeInHierarchy) continue;
            // The heat of a burning car blackened the ground around it in an uneven ring.
            bool burnt=System.Array.IndexOf(BurningCars,wreck)>=0;
            var car=shell.GetComponentInChildren<MeshCollider>().transform;
            var p=car.position;
            int x0=Mathf.RoundToInt((p.x+48)*Density),z0=Mathf.RoundToInt((p.z+80)*Density);
            int radius=4*Density;
            for(int z=Mathf.Max(0,z0-radius);z<=Mathf.Min(Length-1,z0+radius);z++)
            for(int x=Mathf.Max(0,x0-radius);x<=Mathf.Min(Width-1,x0+radius);x++)
            {
                var local=car.InverseTransformPoint(new Vector3((x+.5f)/Density-48,p.y,(z+.5f)/Density-80));
                float a=Mathf.Abs(local.x),b=Mathf.Abs(local.z);
                float body=Mathf.Max(0,a-.62f),end=Mathf.Max(0,b-1.64f);
                float shade=.74f*Mathf.Exp(-3.2f*(body*body+end*end));
                float side=a-.8f,axle=b-1.38f;
                shade+=.36f*Mathf.Exp(-19*(side*side+axle*axle));
                if(burnt)
                {
                    float way=Mathf.Atan2(local.z*.6f,local.x),reach=1.15f+.28f*Mathf.Sin(way*3+wreck)+.17f*Mathf.Sin(way*7+wreck*2.3f);
                    shade+=.62f*(1-Mathf.SmoothStep(.35f,1,Mathf.Sqrt(body*body+end*end)/reach));
                }
                int index=z*Width+x;
                pixels[index]=(byte)Mathf.Max(pixels[index],Mathf.Min(255,255*shade));
            }
        }
        contact.Apply();
    }
}
