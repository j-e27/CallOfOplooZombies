using System.Collections.Generic;
using UnityEngine;
using Opening = System.ValueTuple<UnityEngine.Vector3,UnityEngine.Vector3,float,float,int>;

public sealed partial class WatchView
{
    // Geometry only. These doors sit on solid survey walls and have no access state.
    sealed class StreetBlock
    {
        public readonly List<Opening> windows=new(),doors=new(),plinths=new();

        public int Build(Transform root,Transform detail,Material paint,bool outer)
        {
            var wood=new HouseMesh();
            var trim=new HouseMesh();
            var brass=new HouseMesh();
            var brick=new HouseMesh();
            var baseCourse=new HouseMesh();
            var up=Vector3.up;
            int lintels=0;
            void Header(Vector3 centre,Vector3 normal,float width,float height)
            {
                if(outer) return;
                var bottom=centre+up*(height/2+.012f);
                var edge=Vector3.Cross(up,normal)*(width/2+.07f);
                // Skip low eaves and sloping gables where either end lacks support.
                bool Supported(Vector3 p) => Physics.Raycast(p+up*.21f+normal*.15f,-normal,.18f);
                if(!Supported(bottom-edge) || !Supported(bottom+edge)) return;
                brick.Lintel(bottom,normal,width+.16f);
                lintels++;
            }

            foreach(var (centre,n,w,h,_) in plinths)
            {
                baseCourse.Profile(centre,n,w-.02f,h,(0,0),(0,.037f),(.012f,.049f));
                baseCourse.Profile(centre+up*(h/2+.024f),n,w-.012f,.054f,(0,0),(0,.058f),(.009f,.067f));
            }
            foreach(var (centre,n,w,h,_) in windows) Header(centre,n,w,h);
            foreach(var (centre,n,w,h,_) in doors)
            {
                Header(centre,n,w,h);
                var right=Vector3.Cross(up,n);
                var foot=centre-up*(h/2);
                Vector3 At(float x,float y) => foot+right*x+up*y;
                float inner=w-.15f;
                const float rail=1.72f;
                wood.Profile(At(0,.89f),n,inner,1.66f,(0,.07f),(0,.09f),(.008f,.098f));
                bool divided=Mathf.Sin(centre.z*3.1f)>0;
                foreach(float side in new[]{-1f,1f})
                {
                    trim.Profile(At(side*(w-.075f)/2,h/2),n,.075f,h,(0,.03f),(0,.136f),(.012f,.148f));
                    wood.Profile(At(side*.2f,1.33f),n,.32f,.57f,(0,.097f),(.012f,.119f),
                        (.026f,.119f),(.039f,.104f),(.06f,.116f));
                    if(divided || side<0)
                        wood.Profile(At(divided?side*.2f:0,.47f),n,divided?.32f:.72f,.54f,
                            (0,.097f),(.012f,.119f),(.026f,.119f),(.039f,.104f),(.06f,.116f));
                }
                trim.Profile(At(0,h-.038f),n,inner,.076f,(0,.03f),(0,.136f),(.012f,.148f));
                trim.Profile(At(0,rail),n,inner,.078f,(0,.068f),(0,.13f),(.008f,.138f));
                float lightHeight=h-.11f-rail;
                windows.Add((At(0,rail+.038f+lightHeight/2),n,inner,lightHeight,0));
                bool left=centre.x<0 || Mathf.Sin(centre.z)>0;
                float sideSign=left?-1:1;
                if(left) trim.Profile(At(0,rail+.038f+lightHeight/2),n,.034f,lightHeight,(0,.087f),(0,.117f));
                baseCourse.Profile(At(0,.046f),n,w+.03f,.09f,(0,.03f),(0,.211f),(.013f,.224f));
                brass.Profile(At(sideSign*.377f,.969f),n,.054f,.203f,(0,.096f),(0,.105f),(.004f,.109f));
                brass.Profile(At(sideSign*.377f,1.01f),n,.032f,.032f,(0,.107f),(0,.163f));
                brass.Profile(At(sideSign*.313f,1.01f),n,.157f,.028f,(0,.15f),(0,.175f),(.006f,.181f));
                brass.Profile(At(sideSign*.313f,1.01f),-n,.157f,.028f,(0,-.15f));
                brass.Profile(At(0,.888f),n,.318f,.083f,(0,.096f),(0,.107f),(.008f,.115f));
                wood.Profile(At(0,.888f),n,.28f,.045f,(0,.113f),(0,.118f));
                brass.Profile(At(0,.895f),n,.269f,.029f,(0,.117f),(0,.124f),(.004f,.128f));
            }
            Material Surface(string name) => detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
            wood.Attach(root,"Panelled street doors",paint);
            trim.Attach(root,"Painted jambs",Surface("Ivory"));
            brass.Attach(root,"Levers and mail slots",Surface("Brass"));
            brick.Attach(root,"Brick lintels",Surface("Rose"));
            baseCourse.Attach(root,"Plinths and thresholds",Surface("Plinth"));
            return lintels;
        }
    }
}
