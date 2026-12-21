using UnityEngine;

// The blue workman uses the existing weathered atlas and hit skeleton. All dimensions
// here are local to the joint selected by Hollow, in metres.
internal static class Workman
{
    const int Canvas=5,Binding=6,Wool=7,Leather=9,Brass=10,Tape=12,Trim=14;

    public static void Jacket(WeatheredMesh m)
    {
        m.Loft(Canvas,Vector3.zero,24,new(-.145f,0,0,0),new(-.14f,.218f,.154f,0),
            new(-.106f,.221f,.156f,0),new(-.047f,.208f,.15f,0),new(.012f,.211f,.155f,0),
            new(.048f,.188f,.14f,0),new(.08f,.201f,.148f,0),new(.175f,.19f,.142f,0),
            new(.29f,.213f,.15f,0),new(.38f,.239f,.162f,-.006f),new(.443f,.235f,.149f,-.01f),
            new(.482f,.21f,.134f,-.007f),new(.524f,.113f,.102f,0),new(.53f,0,0,0));
        m.Oval(1,new(0,.549f,.046f),.071f,.129f,.074f);
        // Rolled stand collar and a faded safety stripe across the shoulder yoke.
        m.Loft(Binding,Vector3.zero,20,new(.473f,.145f,.128f,0),new(.543f,.123f,.114f,.014f),
            new(.558f,.128f,.117f,.018f),new(.563f,.097f,.089f,.018f),new(.515f,.081f,.073f,.018f));
        m.Loft(Tape,Vector3.zero,24,new(.338f,.232f,.16f,-.004f),new(.365f,.24f,.164f,-.006f));
        m.Loft(Binding,Vector3.zero,24,new(-.145f,.219f,.155f,0),new(-.13f,.222f,.158f,0));
        m.roundness=.22f;
        m.Loft(Binding,Vector3.zero,8,new(-.14f,.017f,.009f,.153f),new(.06f,.018f,.012f,.148f),
            new(.166f,.017f,.013f,.14f),new(.37f,.018f,.01f,.156f),new(.52f,.018f,.012f,.113f));
        for(int i=0;i<6;i++)
            m.Oval(Brass,new(0,-.091f+i*.095f,i==5?.16f:.155f),.007f,.007f,.009f);
        foreach(int s in new[]{-1,1})
        {
            m.rotation=Quaternion.Euler(0,s*21,0);
            m.Oval(Canvas,new(s*.044f,.225f,.17f),.072f,.084f,.018f);
            m.Oval(Binding,new(s*.044f,.277f,.184f),.073f,.026f,.009f);
            m.Oval(Brass,new(s*.044f,.271f,.194f),.007f,.007f,.004f);
            m.Oval(Binding,new(s*.077f,-.013f,.157f),.016f,.074f,.01f,-s*28);
        }
        m.rotation=Quaternion.identity;
        m.roundness=1;
    }

    public static void Cap(WeatheredMesh m)
    {
        m.Loft(Wool,Vector3.zero,24,new(.046f,.101f,.116f,-.004f),new(.115f,.096f,.11f,-.014f),
            new(.146f,.08f,.095f,-.029f),new(.168f,.054f,.066f,-.046f),new(.176f,0,0,-.062f));
        m.Loft(Binding,Vector3.zero,24,new(.041f,.097f,.116f,0),new(.046f,.106f,.122f,0),
            new(.086f,.106f,.123f,-.006f),new(.092f,.098f,.117f,-.008f));
        m.roundness=.24f;
        m.Oval(Trim,new(-.028f,.068f,.115f),.021f,.017f,.006f);
        m.roundness=1;
    }

    public static void Boot(WeatheredMesh m)
    {
        m.roundness=.67f;
        m.Loft(Leather,Vector3.zero,16,new(-.084f,.073f,.14f,.055f),new(-.045f,.076f,.141f,.056f),
            new(-.016f,.075f,.13f,.046f),new(.004f,.067f,.097f,.021f),
            new(.045f,.064f,.078f,0),new(.093f,.071f,.078f,0),new(.098f,0,0,0));
        m.Loft(Binding,Vector3.zero,16,new(-.104f,0,0,.054f),new(-.104f,.076f,.14f,.054f),
            new(-.083f,.08f,.147f,.055f),new(-.076f,.077f,.145f,.055f));
        for(int i=0;i<4;i++)
            m.Oval(Trim,new(0,.017f+i*.015f,.103f-i*.008f),.047f,.004f,.005f);
        m.roundness=1;
    }
}
