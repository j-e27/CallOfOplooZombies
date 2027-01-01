using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WatchView
{
    // Wrecks is shared with the bodywork in VillageLook. The fire stays aligned
    // with the engine bay, including when the survival map shortens the street.
    static readonly int[] BurningCars={0,1,2,3,4,8,5};
    readonly Transform[] fires=new Transform[BurningCars.Length];
    readonly Light[] fireLights=new Light[BurningCars.Length];
    readonly GameObject[] fireFlames=new GameObject[BurningCars.Length];
    readonly Transform[] fireCards=new Transform[BurningCars.Length];

    internal static Vector3 Bonnet(int car)
    {
        var wreck=Wrecks[car];
        return wreck.p+Quaternion.Euler(0,wreck.yaw,0)*new Vector3(0,Van(car)?1.03f:.86f,1.62f);
    }

    void BuildFlames()
    {
        // One small, seamless 3D noise field for all the engine fires.
        var noise=new Texture3D(32,32,32,TextureFormat.R8,false)
        {
            name="Convective noise",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear
        };
        var bytes=new byte[32*32*32];
        new System.Random(1843).NextBytes(bytes);
        noise.SetPixelData(bytes,0);
        noise.Apply(false,true);
        var material=new Material(Resources.Load<Shader>("OplooFlame"));
        material.SetTexture("_Noise",noise);
        flameLook=material;
        for(int i=0;i<fires.Length;i++)
        {
            int car=BurningCars[i];
            var fire=fires[i]=Group(root,"Engine fire "+car,Bonnet(car));
            fire.rotation=Quaternion.Euler(0,Wrecks[car].yaw,0);
            var volume=Shape(fire,"Flame and smoke",new(0,1.85f,0),new(3.2f,4f,3.2f),material);
            var renderer=volume.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            fireFlames[i]=volume.gameObject;
            fireCards[i]=Decline.Glow(fire);
            fireCards[i].gameObject.SetActive(false);
            var lamp=fireLights[i]=Group(fire,"Firelight",new(0,.37f,0)).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.range=6.2f;
            lamp.shadows=LightShadows.None;
            lamp.color=new Color(1,.43f,.16f);
        }
    }

    void DrawFlames(float time)
    {
        float power=Mathf.Lerp(1.2f,4.2f,Shader.GetGlobalFloat("_OplooDusk"));
        Decline.Flicker(time);
        for(int i=0;i<fires.Length;i++)
        {
            int car=BurningCars[i];
            var fire=fires[i];
            bool visible=car<wreckRoots.Count && wreckRoots[car].gameObject.activeSelf;
            if(fire.gameObject.activeSelf!=visible) fire.gameObject.SetActive(visible);
            if(!visible) continue;
            fire.position=Bonnet(car)+wreckRoots[car].localPosition;
            // Weak computers only get real flames close by, as with the house fires.
            int closer=0;
            float far=(fire.position-actor.position).sqrMagnitude;
            foreach(var other in fires) if(other!=fire && other.gameObject.activeSelf && (other.position-actor.position).sqrMagnitude<far) closer++;
            bool full=closer<GraphicsLevel.Current.Fires;
            if(fireFlames[i].activeSelf!=full){fireFlames[i].SetActive(full);fireCards[i].gameObject.SetActive(!full);}
            if(!full) fireCards[i].rotation=Quaternion.LookRotation(new Vector3(fire.position.x-actor.position.x,0,fire.position.z-actor.position.z)+Vector3.forward*.001f);
            fireLights[i].intensity=power*(.68f+.63f*Mathf.PerlinNoise(i+1.24f,time*5.2f));
        }
    }
}
