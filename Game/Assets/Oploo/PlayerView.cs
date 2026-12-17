using UnityEngine;

// First-person view model: two gloved hands and coat sleeves holding the weapon.
// Everything is parented under the blaster so the hands inherit its bob, sway, kick
// and reload dip; DrawViewmodel only layers the hand-only lag on top.
// Geometry is authored in blaster space (weapon models: grip at the origin, muzzle -Z).
public sealed partial class WatchView
{
    Transform viewmodel,offHand;

    void BuildViewmodel(Material sleeve,Material glove,Material trim)
    {
        var cloth=new Material(sleeve){color=sleeve.color*.94f};
        cloth.SetFloat("_Smoothness",.06f);
        var shade=new Material(sleeve){color=sleeve.color*.76f};
        shade.SetFloat("_Smoothness",.06f);
        var cuff=new Material(sleeve){color=Color.Lerp(sleeve.color,new Color(.41f,.43f,.48f),.32f)};
        cuff.SetFloat("_Smoothness",.05f);
        var leather=new Material(glove);
        leather.SetFloat("_Smoothness",.27f);
        var worn=new Material(glove){color=Color.Lerp(glove.color,new Color(.43f,.45f,.52f),.36f)};
        worn.SetFloat("_Smoothness",.11f);

        viewmodel=new GameObject("Hands").transform;
        viewmodel.SetParent(blaster,false);

        Transform Part(Transform parent,string name,Vector3 position,Vector3 size,Material material,PrimitiveType type=PrimitiveType.Sphere,float pitch=0,float yaw=0)
        {
            var part=Shape(parent,name,position,size,material,type);
            part.localRotation=Quaternion.Euler(pitch,yaw,0);
            var skin=part.GetComponent<Renderer>();
            skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows=false;
            return part;
        }
        Transform Tube(Transform parent,string name,Vector3 from,Vector3 to,float width,Material material)
        {
            var tube=Part(parent,name,(from+to)*.5f,new(width,Vector3.Distance(from,to)*.5f,width),material,PrimitiveType.Capsule);
            tube.localRotation=Quaternion.FromToRotation(Vector3.up,to-from);
            return tube;
        }
        Transform Band(Transform parent,string name,Vector3 centre,Vector3 axis,float width,float length,Material material)
        {
            var band=Part(parent,name,centre,new(width,length*.5f,width),material,PrimitiveType.Cylinder);
            band.localRotation=Quaternion.FromToRotation(Vector3.up,axis);
            return band;
        }
        // A forearm leaves the frame: rounded cuff ring and trim band at the wrist,
        // a slimmer sleeve and a darker fold further out.
        void Arm(Transform parent,string name,Vector3 wrist,Vector3 direction,float length,float shaft,float fold,float ring,float stripe)
        {
            direction=direction.normalized;
            Vector3 start=wrist+direction*.035f,elbow=wrist+direction*length,turn=(start+elbow)*.5f;
            Tube(parent,name+" sleeve",start,turn,shaft,cloth);
            Tube(parent,name+" elbow",turn,elbow,fold,shade);
            Band(parent,name+" cuff",wrist+direction*.045f,direction,ring,.042f,cuff);
            Band(parent,name+" trim",wrist+direction*.080f,direction,stripe,.009f,trim);
        }

        // Right hand wrapped around the pistol grip: back of the hand to +X, fingers
        // over the trigger side (-Z), fingertips stacked on the visible left face.
        var grip=new GameObject("Grip hand").transform;
        grip.SetParent(viewmodel,false);
        Part(grip,"Glove back",new(.044f,-.070f,.060f),new(.058f,.086f,.086f),leather,PrimitiveType.Sphere,-12,8);
        Part(grip,"Knuckles",new(.030f,-.064f,-.004f),new(.030f,.086f,.034f),worn);
        Part(grip,"Webbing",new(.010f,-.020f,.060f),new(.046f,.036f,.048f),leather);
        Part(grip,"Thumb",new(-.020f,-.010f,.010f),new(.030f,.030f,.078f),leather,PrimitiveType.Sphere,-8);
        Part(grip,"Wrist",new(.050f,-.094f,.120f),new(.064f,.076f,.072f),leather);
        for(int i=0;i<4;i++)
        {
            float y=-.035f-.0218f*i;
            Part(grip,"Finger",new(.004f,y,-.028f),new(.064f,.024f,.032f),leather);
            Part(grip,"Fingertip",new(-.023f,y,.004f),new(.026f,.023f,.056f),leather);
            Part(grip,"Finger pad",new(-.031f,y,.002f),new(.016f,.019f,.044f),worn);
        }
        Arm(viewmodel,"Right",new(.060f,-.110f,.128f),new(.421f,-.451f,-.787f),.30f,.106f,.134f,.118f,.116f);

        // Left hand cupping the fore-end from below, fingers curling up the far side;
        // kept on its own pivot so it can drift towards the magazine while reloading.
        offHand=new GameObject("Support hand").transform;
        offHand.SetParent(viewmodel,false);
        Part(offHand,"Palm",new(-.006f,-.046f,-.108f),new(.058f,.036f,.090f),leather);
        Part(offHand,"Thumb",new(-.028f,-.020f,-.112f),new(.026f,.026f,.070f),leather,PrimitiveType.Sphere,-6);
        Part(offHand,"Thumb pad",new(-.036f,-.022f,-.114f),new(.016f,.019f,.046f),worn);
        Part(offHand,"Wrist",new(0,-.060f,-.060f),new(.070f,.062f,.070f),leather);
        for(int i=0;i<4;i++)
        {
            float z=-.140f+.024f*i;
            Part(offHand,"Finger",new(.022f,-.026f,z),new(.026f,.056f,.026f),leather);
            Part(offHand,"Fingertip",new(.012f,-.008f,z),new(.028f,.020f,.024f),worn);
        }
        Arm(offHand,"Left",new(0,-.066f,-.048f),new(-.528f,-.500f,-.689f),.22f,.098f,.124f,.110f,.108f);
    }

    // aim 0..1 (hip to sights), bobPhase = WatchView.phase, bobAmount = WatchView bob
    // (0..1), kick 0..1 (state.Cooldown/FireDelay), reloadDip 0..1 (sin of reload progress).
    public void DrawViewmodel(float aim,float bobPhase,float bobAmount,float kick,float reloadDip)
    {
        if(viewmodel==null) return;
        float clock=Time.time;
        float recoil=kick*kick;
        float loose=1-.55f*aim;
        float sway=bobAmount*loose;
        viewmodel.localPosition=new Vector3(
            .009f*Mathf.Sin(bobPhase+.7f)*sway+.003f*Mathf.Sin(clock*1.35f),
            .006f*Mathf.Sin(bobPhase*2+.3f)*sway+.0025f*Mathf.Sin(clock*.92f)-.005f*recoil-.010f*reloadDip,
            .010f*recoil+.012f*reloadDip);
        viewmodel.localRotation=Quaternion.Euler(2.2f*recoil-3f*reloadDip,
            1.4f*Mathf.Sin(bobPhase+.4f)*sway,
            1.8f*Mathf.Sin(bobPhase+1.5f)*sway+1.2f*Mathf.Sin(clock*1.1f)*loose-4f*reloadDip);
        offHand.localPosition=new Vector3(
            -.004f*Mathf.Sin(bobPhase+.9f)*sway,
            .003f*Mathf.Sin(bobPhase*2+.2f)*sway+.003f*recoil-.018f*reloadDip,
            .030f*reloadDip);
    }
}
