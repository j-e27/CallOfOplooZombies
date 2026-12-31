using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WatchView
{
    // Villages that burn beyond the edge of the map. OplooPlume keeps them on the horizon.
    static void BuildHorizon(Transform parent)
    {
        // Compass bearing in degrees, then half the width and the height as a share of the distance.
        (float bearing,float wide,float high)[] fires={(24,.20f,.46f),(71,.12f,.27f),(118,.26f,.58f),(196,.15f,.36f),(237,.24f,.52f),(301,.13f,.30f)};
        var corners=new Vector3[fires.Length*4];
        var place=new Vector4[corners.Length];
        var indices=new int[fires.Length*6];
        for(int i=0;i<fires.Length;i++)
        {
            var (bearing,wide,high)=fires[i];
            float angle=bearing*Mathf.Deg2Rad;
            for(int j=0;j<4;j++)
            {
                corners[i*4+j]=new(j%2*2-1,j/2,Mathf.Repeat(i*.381f+.13f,1));
                place[i*4+j]=new(Mathf.Sin(angle),Mathf.Cos(angle),wide*1.6f,high);
            }
            int k=i*4,at=i*6;
            indices[at]=k;indices[at+1]=k+1;indices[at+2]=k+2;
            indices[at+3]=k+1;indices[at+4]=k+3;indices[at+5]=k+2;
        }
        // The shader decides where the columns stand, so the mesh always counts as in view.
        var mesh=new Mesh{name="Smoke on the horizon",vertices=corners,tangents=place,triangles=indices,
            bounds=new Bounds(Vector3.zero,Vector3.one*4000)};
        var smoke=new Material(Resources.Load<Shader>("OplooPlume")){name="Smoke on the horizon"};
        smoke.SetTexture("_Clouds",LookClouds());
        var node=Group(parent,"Smoke on the horizon",Vector3.zero).gameObject;
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        var painter=node.AddComponent<MeshRenderer>();
        painter.sharedMaterial=smoke;
        painter.shadowCastingMode=ShadowCastingMode.Off;
        painter.receiveShadows=false;
        painter.lightProbeUsage=LightProbeUsage.Off;
        painter.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }

    // Sirens from tools/make_sirens.py. They get a voice of their own, because they last too long
    // to share one with the shots.
    AudioSource siren;
    AudioLowPassFilter sirenMuffle;
    float sirenTimer=40,sirenLevel;
    void FarSirens(float dt,bool inside)
    {
        if(siren==null)
        {
            siren=Group(root,"Far siren",Vector3.zero).gameObject.AddComponent<AudioSource>();
            siren.playOnAwake=false;
            siren.dopplerLevel=0;
            siren.spatialBlend=0;
            sirenMuffle=siren.gameObject.AddComponent<AudioLowPassFilter>();
        }
        sirenTimer-=dt;
        if(sirenTimer<=0 && !siren.isPlaying)
        {
            var clip=bank.Pick("amb_siren");
            sirenTimer=Random.Range(55f,120f)+(clip?clip.length:0);
            if(clip)
            {
                siren.clip=clip;
                siren.pitch=Random.Range(.95f,1.03f);
                siren.panStereo=Random.Range(-.55f,.55f);
                sirenLevel=Random.Range(.035f,.06f);
                siren.Play();
            }
        }
        if(!siren.isPlaying) return;
        siren.volume=effectsGain*sirenLevel*(inside?.45f:1);
        sirenMuffle.cutoffFrequency=inside?700:5000;
    }
}
