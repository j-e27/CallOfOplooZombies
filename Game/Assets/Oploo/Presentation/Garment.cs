using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    readonly Dictionary<string,Mesh> garmentMeshes=new();
    Mesh Garment(string part)
    {
        if(garmentMeshes.TryGetValue(part,out var mesh)) return mesh;
        var m=new WeatheredMesh{roundness=.78f};
        // Rings run from hem to collar. Each gives height, width, depth and forward offset.
        void Rings(params Vector4[] profile)=>m.Loft(5,Vector3.zero,20,profile);
        switch(part)
        {
            case "Jacket":
                Rings(new(-.48f,0,0,0),new(-.47f,.46f,.48f,0),new(-.39f,.48f,.5f,0),
                    new(-.31f,.42f,.44f,0),new(-.26f,.45f,.48f,0),new(-.2f,.4f,.42f,0),
                    new(.21f,.49f,.5f,0),new(.32f,.52f,.45f,0),new(.39f,.42f,.38f,0),
                    new(.4f,.24f,.32f,0),new(.51f,.22f,.31f,0),new(.52f,0,0,0));
                break;
            case "Helmet":
                Rings(new(-.42f,0,0,0),new(-.4f,.5f,.5f,0),new(-.3f,.52f,.52f,0),
                    new(-.22f,.49f,.48f,0),new(.1f,.45f,.44f,-.03f),new(.33f,.34f,.33f,-.05f),new(.42f,0,0,0));
                m.Oval(14,new(0,-.32f,.4f),.42f,.04f,.25f);
                break;
            case "Mask":
                Rings(new(-.5f,0,0,.03f),new(-.45f,.29f,.34f,.1f),new(-.22f,.43f,.42f,.06f),
                    new(.13f,.49f,.49f,0),new(.35f,.44f,.42f,0),new(.5f,0,0,0));
                m.Oval(5,new(0,-.14f,.45f),.16f,.13f,.115f);
                break;
            case "Boot":
                m.roundness=.55f;
                Rings(new(-.5f,0,0,0),new(-.49f,.5f,.5f,0),new(-.32f,.5f,.5f,0),
                    new(-.29f,.47f,.48f,0),new(-.08f,.48f,.47f,0),new(.05f,.46f,.43f,-.04f),
                    new(.26f,.42f,.34f,-.12f),new(.49f,.4f,.27f,-.18f),new(.7f,.44f,.29f,-.18f),
                    new(.73f,0,0,-.18f));
                break;
            case "Glove":
                Rings(new(-.51f,0,0,0),new(-.45f,.34f,.36f,0),new(-.34f,.47f,.46f,0),
                    new(-.16f,.46f,.48f,0),new(.2f,.36f,.38f,0),new(.22f,.4f,.4f,0),
                    new(.3f,.39f,.38f,0),new(.34f,.31f,.32f,0),new(.47f,.36f,.39f,0),new(.52f,0,0,0));
                break;
            default:
                Rings(new(-.48f,0,0,0),new(-.4f,.36f,.38f,0),new(-.32f,.44f,.42f,.01f),
                    new(-.27f,.4f,.39f,0),new(-.23f,.45f,.44f,0),new(-.19f,.42f,.4f,0),
                    new(.18f,.51f,.48f,-.02f),new(.32f,.5f,.45f,0),new(.44f,.38f,.39f,0),new(.5f,0,0,0));
                break;
        }
        mesh=m.FinishMesh(part);
        mesh.subMeshCount=1;
        garmentMeshes.Add(part,mesh);
        return mesh;
    }
}
