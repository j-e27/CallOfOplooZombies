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
    }
}
