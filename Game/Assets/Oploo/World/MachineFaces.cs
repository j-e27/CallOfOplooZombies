using System.Collections.Generic;
using UnityEngine;

// Every drink machine shares one cabinet. Its sign, emblem and the piece on its roof tell the brands apart from afar.
public sealed partial class WatchView
{
    static readonly Dictionary<Font,Material> letterFaces=new();
    // Lamps behind the signs burn low until the generator runs.
    static readonly List<(Material lamp,float full)> machineLamps=new();

    // Lettering as on the real signs of the village, instead of the font of the computer.
    static TextMesh Lettered(Transform parent,Vector3 position,string text,float size,Color colour,float emission=0)
    {
        var label=Sign(parent,position,text,size,colour,emission);
        var font=NightOverlay.Lettering;
        if(!font || !signFace) return label;
        label.font=font;
        font.RequestCharactersInTexture(text,64);
        Drape(label);
        return label;
    }
    // Each font has an atlas of its own, and the screen uses this one too: it is replaced when it gets full.
    static Material LetterFace(Font font)
    {
        if(letterFaces.TryGetValue(font,out var face) && face) return face;
        Font.textureRebuilt-=NewAtlas;
        Font.textureRebuilt+=NewAtlas;
        return letterFaces[font]=new Material(signFace);
    }
    static void NewAtlas(Font font)
    {
        if(letterFaces.TryGetValue(font,out var face) && face) face.SetTexture("_MainTex",font.material.mainTexture);
    }

    static (int emblem,string name,float size,Color board) Face(string brand)=>brand switch
    {
        "JUGGERNOG"=>(0,"JUGGERNOG",.0175f,new(.50f,.035f,.03f)),
        "OPLOO ORANJE"=>(1,"OPLOO\nORANJE",.0215f,new(.74f,.27f,.02f)),
        "MULE KICK"=>(2,"MULE\nKICK",.0235f,new(.10f,.34f,.14f)),
        "DOUBLE TAP II"=>(3,"DOUBLE\nTAP II",.0215f,new(.62f,.42f,.03f)),
        "DEADSHOT"=>(4,"DEADSHOT",.0195f,new(.12f,.12f,.14f)),
        _=>(5,"QUICK\nREVIVE",.0235f,new(.04f,.25f,.48f))
    };

    static void MachineFace(Transform machine,string brand)
    {
        var (emblem,name,size,_)=Face(brand);
        var ivory=new Color(1,.94f,.80f);
        Lettered(machine,new(.105f,.566f,-.056f),name,size,ivory,.22f).lineSpacing=.84f;
        // The same emblem that the screen shows once you own the drink.
        var ink=new Material(signFace?signFace:new Material(Resources.Load<Shader>("OplooSign")));
        ink.SetTexture("_MainTex",NightOverlay.PerkInk(emblem));
        ink.SetFloat("_Emission",.25f);
        const float half=.125f;
        var plate=new Mesh{name="Emblem"};
        plate.vertices=new Vector3[]{new(-half,-half,0),new(-half,half,0),new(half,half,0),new(half,-half,0)};
        plate.uv=new Vector2[]{new(0,0),new(0,1),new(1,1),new(1,0)};
        plate.colors=new[]{ivory,ivory,ivory,ivory};
        plate.triangles=new[]{0,1,2,0,2,3};
        plate.RecalculateNormals();
        plate.UploadMeshData(true);
        var node=Group(machine,"Emblem",new(-.365f,.566f,-.056f));
        node.gameObject.AddComponent<MeshFilter>().sharedMesh=plate;
        var painter=node.gameObject.AddComponent<MeshRenderer>();
        painter.sharedMaterial=ink;
        painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        Topper(machine,emblem);
    }

    // A piece of sheet metal on the roof, in the outline of the brand. Seen from the front and from behind.
    static void Topper(Transform machine,int kind)
    {
        HouseMesh metal=new(),bright=new();
        const float foot=.86f,deep=.30f;
        var at=new Vector3(0,foot+.27f,deep);
        Vector3 f=Vector3.forward,u=Vector3.up,r=Vector3.right;
        Vector3 P(float x,float y,float z=0)=>at+new Vector3(x,y,z);
        void Plate(HouseMesh mesh,float thick,params Vector2[] outline)
        {
            // Fans from the middle, so only for outlines without deep notches.
            Vector3 O(int i,float z)=>P(outline[i%outline.Length].x,outline[i%outline.Length].y,z);
            for(int i=0;i<outline.Length;i++)
            {
                foreach(float s in new[]{-1f,1f}) mesh.Face(P(0,0,s*thick),O(i,s*thick),O(i+1,s*thick),O(i+1,s*thick),f*s);
                var middle=(O(i,0)+O(i+1,0))*.5f-at;
                mesh.Face(O(i,-thick),O(i+1,-thick),O(i+1,thick),O(i,thick),middle);
            }
        }
        foreach(float s in new[]{-1f,1f}) metal.Tube(new(s*.13f,foot-.10f,deep),new(s*.10f,foot+.06f,deep),.018f,.018f,6);
        switch(kind)
        {
            case 0: // shield
                Plate(metal,.035f,new(-.24f,.24f),new(0,.29f),new(.24f,.24f),new(.23f,-.02f),new(.13f,-.19f),new(0,-.28f),new(-.13f,-.19f),new(-.23f,-.02f));
                Plate(bright,.045f,new(-.18f,.18f),new(0,.22f),new(.18f,.18f),new(.17f,-.01f),new(.10f,-.14f),new(0,-.21f),new(-.10f,-.14f),new(-.17f,-.01f));
                break;
            case 1: // orange with a leaf
            {
                var round=new Vector2[16];
                for(int i=0;i<16;i++) round[i]=new Vector2(Mathf.Cos(i*Mathf.PI/8),Mathf.Sin(i*Mathf.PI/8))*.22f+new Vector2(0,-.03f);
                Plate(bright,.05f,round);
                metal.Tube(P(0,.17f),P(.03f,.27f),.016f,.012f,6);
                metal.Box(P(.10f,.24f),Quaternion.Euler(0,0,24)*r*.17f,Quaternion.Euler(0,0,24)*u*.075f,f*.02f);
                break;
            }
            case 2: // horseshoe
                foreach(float s in new[]{-1f,1f})
                {
                    metal.Ring(P(0,.02f),f*s,.25f,.15f,-45,225,.03f);
                    for(int i=0;i<5;i++)
                    {
                        float a=(-15+i*52.5f)*Mathf.Deg2Rad;
                        bright.Box(P(.2f*Mathf.Cos(a),.02f+.2f*Mathf.Sin(a),s*.034f),Vector3.one*.028f);
                    }
                }
                break;
            case 3: // two rounds
                foreach(float s in new[]{-1f,1f})
                {
                    metal.Tube(P(s*.1f,-.24f),P(s*.1f,-.20f),.082f,.082f,12);
                    bright.Tube(P(s*.1f,-.20f),P(s*.1f,.06f),.074f,.074f,12);
                    metal.Tube(P(s*.1f,.06f),P(s*.1f,.17f),.068f,.05f,12);
                    metal.Tube(P(s*.1f,.17f),P(s*.1f,.27f),.05f,.008f,12);
                }
                break;
            case 4: // sights
                foreach(float s in new[]{-1f,1f})
                {
                    metal.Ring(P(0,0),f*s,.23f,.18f,0,360,.025f);
                    bright.Ring(P(0,0),f*s,.035f,0,0,360,.03f);
                }
                for(int i=0;i<4;i++)
                {
                    var way=Quaternion.Euler(0,0,i*90)*r;
                    metal.Box(at+way*.20f,way*.20f,Vector3.Cross(f,way)*.03f,f*.04f);
                }
                break;
            default: // cross of the first aid
                bright.Box(at,new(.46f,.155f,.07f));
                bright.Box(at,new(.155f,.46f,.07f));
                break;
        }
        var board=new[]{new Color(.50f,.035f,.03f),new(.74f,.27f,.02f),new(.34f,.31f,.26f),new(.60f,.40f,.12f),new(.62f,.06f,.05f),new(.80f,.83f,.84f)}[kind];
        metal.Attach(machine,"Roof piece",Finish(kind is 0 or 1?new Color(.55f,.50f,.40f):new Color(.30f,.29f,.28f),"Graphite"));
        var lamp=Finish(board,"Graphite",.3f);
        machineLamps.Add((lamp,.42f));
        bright.Attach(machine,"Roof emblem",lamp);
    }

    void DrawMachineLamps()
    {
        float level=Mathf.Lerp(.28f,1,powerLevel);
        foreach(var (lamp,full) in machineLamps) if(lamp) lamp.SetFloat("_Glow",full*level);
    }
}
