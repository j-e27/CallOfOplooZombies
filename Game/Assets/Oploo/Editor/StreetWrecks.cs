using UnityEngine;

public static partial class OplooBuild
{
    static void StreetWrecks()
    {
        var street=new GameObject("Grotestraat • abandoned convoy").transform;
        void Car(Vector3 p,float yaw,string paint,bool van)
        {
            var rot=Quaternion.Euler(0,yaw,0);
            var f=rot*Vector3.forward;
            var x=rot*Vector3.right;
            void Panel(string mat,float a,float b,float z,float w,float h,float d)
                =>Box(mat,p+x*a+up*b+f*z,x*w,up*h,f*d);
            float top=van?2.16f:1.55f;
            Barrier(street,"Abandoned vehicle",p+up*.82f,new(1.95f,1.52f,4.52f),rot);
            Panel("Graphite",0,.44f,0,1.83f,.34f,4.35f);
            Panel(paint,0,.79f,0,1.94f,.57f,4.42f);
            Panel("Ink",0,(top+1)/2,-.44f,1.74f,top-1,2.93f);
            Panel(paint,0,top,-.49f,1.84f,.12f,2.97f);
            Panel("Ink",0,.72f,2.22f,1.13f,.29f,.08f);
            Panel("Gold",0,.54f,2.28f,.47f,.12f,.025f);
            if(van) Panel(paint,0,1.53f,-1.19f,1.9f,1.32f,2.04f);
            foreach(float side in new[]{-1f,1f})
            {
                Panel("Ivory",side*.75f,.85f,2.228f,.34f,.15f,.05f);
                Panel("MillRed",side*.75f,.85f,-2.228f,.32f,.23f,.05f);
                Panel(paint,side*.88f,(top+1)/2,-.05f,.1f,top-1,.12f);
                Panel("Graphite",side*.92f,1.18f,.76f,.28f,.12f,.15f);
                Beam(paint,p+x*side*.87f+f*1.35f+up,p+x*side*.87f+f*.95f+up*top,x,.1f,.1f);
                foreach(float end in new[]{-1f,1f})
                {
                    var hub=p+x*side*.92f+f*end*1.42f+up*.4f;
                    for(int j=0;j<12;j++)
                    {
                        var r=Quaternion.AngleAxis(j*30,x)*up;
                        Box("Ink",hub+r*.26f,x*.23f,r*.24f,Vector3.Cross(r,x)*.21f);
                    }
                    Box("Sill",hub,x*.249f,up*.31f,f*.31f);
                }
            }
        }
        Car(new(-1.6f,.04f,-22.3f),-12,"SlateTrim",true);
        Car(new(14,.05f,-32.2f),78,"MillRed",false);
        Car(new(-1,.03f,22),17,"MillGreen",false);
        Car(new(9,.03f,54),-7,"Sill",true);
        Car(new(7,.03f,94),14,"SlateTrim",false);
        Car(new(20,.03f,124),-22,"MillRed",false);
        for(int i=0;i<5;i++)
        {
            var p=new Vector3(6+i*3,0,9+i*26);
            var tilt=(up+Vector3.right*(i%2==0?.09f:-.27f)).normalized;
            Beam("Graphite",p,p+tilt*4.6f,Vector3.forward,.095f,.095f);
            Beam("Graphite",p+tilt*4.6f,p+tilt*4.6f-Vector3.right*1.2f,up,.09f,.09f);
            Block("Ink",p+tilt*4.6f-Vector3.right*1.24f,new(.62f,.17f,.29f));
            Block("Amber",p+tilt*4.6f-Vector3.right*1.24f-up*.11f,new(.49f,.07f,.23f));
        }
        Car(new(-9,.04f,-47),-17,"MillGreen",false);
        for(int i=0;i<32;i++)
        {
            var p=new Vector3(-1+Mathf.Sin(i*2.7f)*3,.09f,-27-i*.47f);
            var x=Quaternion.Euler(0,i*71,0)*Vector3.right;
            Box(i%3==0?"MillBase":"Graphite",p,x*(.19f+i%4*.06f),up*.08f,Vector3.Cross(x,up)*.13f);
        }
    }
}
