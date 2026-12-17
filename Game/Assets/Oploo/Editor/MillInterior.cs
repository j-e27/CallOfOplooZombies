using UnityEngine;

public static partial class OplooBuild
{
    // Geometry is rotated by MillGreen. Colliders use the same local axes.
    static void MillInterior(Vector3 c,Transform mill)
    {
        for(int i=0;i<8;i++)
        {
            var rot=Quaternion.Euler(0,45*i,0);
            var n=rot*Vector3.forward;
            var x=rot*Vector3.right;
            void Wall(float offset,float width)
            {
                var centre=n*3.93f+x*offset;
                Barrier(mill,"Mill wall",centre+up*1.26f,new(width,2.52f,.2f),rot);
                Box("Ink",c+centre+up*.24f,x*width,up*.48f,n*.2f);
                Box("Ivory",c+centre+up*1.5f,x*width,up*2.04f,n*.2f);
                Box("Timber",c+centre+up*2.36f-n*.13f,x*width,up*.18f,n*.1f);
            }
            if(i==4)
            {
                foreach(float sign in new[]{-1f,1f})
                {
                    Wall(sign*1.33f,.72f);
                    Box("MillGreen",c+n*3.94f+x*sign+up*1.2f,x*.13f,up*2.4f,n*.31f);
                }
                Box("MillGreen",c+n*3.94f+up*2.42f,x*2.12f,up*.2f,n*.3f);
            }
            else Wall(0,3.35f);
            var beam=n*3.72f+x*1.52f;
            Box("Oak",c+beam+up*1.24f,x*.16f,up*2.48f,n*.16f);
        }
        for(int i=-4;i<=4;i++)
        {
            float span=7.6f-Mathf.Max(0,Mathf.Abs(i)-2)*1.44f;
            Block("Timber",c+new Vector3(i*.81f,2.44f,0),new(.12f,.18f,span));
        }
        for(int i=-14;i<=14;i++)
        {
            float span=7.68f-Mathf.Max(0,Mathf.Abs(i)-6)*.52f;
            Block("Oak",c+new Vector3(i*.263f,.018f,0),new(.258f,.034f,span));
        }
        foreach(float side in new[]{-1f,1f})
        {
            var p=new Vector3(3.21f*side,0,0);
            Barrier(mill,"Mill bench",p+up*.51f,new(.93f,1,2.37f),Quaternion.identity);
            Block("Timber",c+p+up*.49f,new(.8f,.96f,2.22f));
            Block("Oak",c+p+up*.98f,new(.95f,.11f,2.34f));
            for(int j=-1;j<=1;j++)
                Octagon("Brass",c+p+Vector3.forward*j*.62f+up*1.04f,.25f,.23f,.16f);
        }

        // WS-6b: utility-room clutter on the west wall, the west corners and a beam.
        // Kept clear of the power panel at local (0,·,3.2), the Pack site (0,·,-0.9) and the
        // MillWall buy (3.43,·,0), and tucked into the 0.3 m strip the player cannot stand in.
        void LBox(string mat,float x,float y,float z,float w,float h,float d)
            =>Block(mat,c+new Vector3(x,y,z),new Vector3(w,h,d));
        // Peg board on the west wall (inner face x -3.83) with scythe, hammer, sickle and rope.
        LBox("Board",-3.80f,1.45f,0,.05f,.92f,1.9f);
        Beam("Timber",c+new Vector3(-3.752f,1.0f,-.72f),c+new Vector3(-3.752f,1.84f,-.55f),Vector3.right,.045f,.045f);
        Beam("Graphite",c+new Vector3(-3.752f,1.84f,-.55f),c+new Vector3(-3.752f,1.9f,-.02f),Vector3.right,.04f,.014f);
        Beam("Timber",c+new Vector3(-3.75f,1.1f,.22f),c+new Vector3(-3.75f,1.56f,.22f),Vector3.right,.036f,.036f);
        LBox("Graphite",-3.75f,1.6f,.22f,.05f,.075f,.17f);
        LBox("Graphite",-3.75f,1.32f,-.18f,.016f,.3f,.06f);
        LBox("Graphite",-3.75f,1.52f,-.3f,.016f,.06f,.3f);
        LBox("Timber",-3.75f,1.24f,-.22f,.05f,.14f,.07f);
        Disc(c+new Vector3(-3.76f,1.32f,.66f),Vector3.right,.17f,"Linen");
        Disc(c+new Vector3(-3.753f,1.32f,.66f),Vector3.right,.075f,"Ink");
        // Flour sacks (one standing with a tied neck, one lying) and a shovel against the wall.
        void Sack(float x,float z,float w,float h,float d)
        {
            LBox("Linen",x,h*.5f,z,w,h,d);
            LBox("Linen",x,h+.05f,z,w*.42f,.14f,d*.42f);
            LBox("Ink",x,h+.13f,z,w*.22f,.03f,d*.22f);
        }
        Sack(-3.55f,-1.42f,.44f,.56f,.4f);
        LBox("Linen",-3.28f,.18f,-.78f,.42f,.36f,.58f);
        LBox("Linen",-3.28f,.38f,-.5f,.2f,.1f,.16f);
        Sack(-3.6f,1.5f,.4f,.52f,.34f);
        Beam("Timber",c+new Vector3(-3.66f,.05f,-.42f),c+new Vector3(-3.79f,1.34f,-.58f),Vector3.right,.042f,.042f);
        Box("Graphite",c+new Vector3(-3.79f,1.42f,-.6f),Vector3.right*.028f,up*.26f,Vector3.forward*.19f);
        // Hooped barrel in the north-west corner.
        Octagon("Timber",c+new Vector3(-3.35f,0,1.82f),.25f,.215f,.64f);
        Octagon("Graphite",c+new Vector3(-3.35f,.1f,1.82f),.256f,.25f,.04f);
        Octagon("Graphite",c+new Vector3(-3.35f,.5f,1.82f),.224f,.218f,.04f);
        Octagon("Oak",c+new Vector3(-3.35f,.64f,1.82f),.212f,.212f,.022f);
        // Sack hoist: rope and iron hook hanging from the beam at local x -2.43.
        LBox("Linen",-2.43f,2.1f,1.2f,.03f,.52f,.03f);
        LBox("Graphite",-2.43f,1.82f,1.2f,.045f,.1f,.03f);
        LBox("Graphite",-2.43f,1.76f,1.2f,.045f,.03f,.09f);
        LBox("Graphite",-2.43f,1.79f,1.165f,.045f,.06f,.025f);
    }
}
