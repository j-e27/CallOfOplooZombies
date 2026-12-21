using UnityEngine;

public sealed partial class WatchView
{
    readonly Transform[] foreFingers=new Transform[4];
    Transform foreGrip,classicGrip,classicPalm,triggerFinger,supportThumb;
    readonly Transform[] supportFingers=new Transform[4];
    Mesh gatheredSleeve;

    // Dimensions in millimetres in the imported model. The right hand is fixed
    // to the grip anchor, the left hand pivots around the magazine floor plate.
    void BuildClassicHands(Material atlas)
    {
        const int hide=OplooGunAtlas.Leather,pad=OplooGunAtlas.Rubber,thread=OplooGunAtlas.Sleeve;
        var limb=new GunLimb();
        // Same unit span as Sleeve.Fit. Gather the cloth behind the wrist band.
        limb.Tube(new[]{Vector3.down,new(0,-.72f,0),new(.02f,-.58f,0),new(0,-.54f,0),
            new(-.02f,-.38f,0),new(0,-.27f,0),new(0,-.23f,0),new(0,.1f,0),new(0,.84f,0),Vector3.up},
            new[]{.42f,.5f,.57f,.48f,.54f,.56f,.49f,.52f,.59f,.55f},null,24,thread);
        gatheredSleeve=limb.Build("Gathered jacket sleeve");
        limb=new GunLimb();
        void Strip(int tile,params Vector4[] rings)
        {
            var path=new Vector3[rings.Length];
            var radii=new float[rings.Length];
            for(int i=0;i<rings.Length;i++)
            {
                path[i]=(Vector3)rings[i]*.001f;
                radii[i]=rings[i].w*.001f;
            }
            limb.Tube(path,radii,null,12,tile);
        }
        Transform Finish(Transform parent,string label,Vector3 pivot)
        {
            var part=Group(parent,label,pivot);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=limb.Build(label);
            var renderer=part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=atlas;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            limb=new GunLimb();
            return part;
        }

        Strip(hide,new(56,-61,-104,37),new(42,-38,-66,40),new(35,-13,-35,39),new(36,0,9,25));
        Strip(hide,new(36,-10,-42,33),new(4,17,-42,23),new(-24,27,-26,16),new(-32,33,12,13),new(-32,33,23,5));
        Strip(pad,new(55,-42,-75,18),new(57,-19,-41,22),new(55,0,-12,13));
        Strip(thread,new(15,-40,-76,2),new(8,-22,-55,2),new(-12,10,-55,2),new(-29,21,-34,2));
        Strip(thread,new(58,-24,-93,2),new(49,-4,-74,2),new(29,13,-57,2),new(12,27,-57,2));
        for(int i=0;i<3;i++)
        {
            float y=9-24*i;
            Strip(hide,new(38,y,-12,15),new(35,y,29,14),new(17,y,43,13),
                new(-11,y,43,13),new(-31,y,29,12),new(-34,y,8+i*4,11),new(-32,y,2+i*4,5));
            Strip(pad,new(41,y,14,9),new(41,y,31,9),new(26,y,45,8));
        }
        classicGrip=Finish(viewmodel,"Classic leather grip",Vector3.zero);
        Strip(hide,new(0,0,0,15),new(-3,4,36,13),new(-7,6,69,12),
            new(-21,6,87,11),new(-41,5,85,10),new(-49,4,81,5));
        Strip(pad,new(7,3,14,8),new(6,7,33,8),new(1,8,50,6));
        triggerFinger=Finish(classicGrip,"Index",new(.038f,.04f,.011f));

        Strip(hide,new(-86,-34,-75,35),new(-64,-14,-44,37),new(-54,5,-12,33),new(-50,25,11,26));
        Strip(pad,new(-88,-28,-58,17),new(-83,-8,-38,17),new(-75,9,-14,12));
        Strip(thread,new(-65,-7,-74,2),new(-49,13,-57,2),new(-44,22,-42,2));
        Strip(thread,new(-92,-12,-59,2),new(-91,0,-35,2),new(-78,18,-20,2));
        classicPalm=Finish(offHand,"Classic support",Vector3.zero);
        Strip(hide,new(0,0,0,18),new(2,26,12,16),new(4,43,37,14),new(6,54,67,12),new(6,54,75,5));
        Strip(pad,new(-8,24,12,8),new(-7,40,37,8),new(-5,47,54,6));
        supportThumb=Finish(classicPalm,"Support thumb",new(-.057f,.017f,-.008f));
        for(int i=0;i<4;i++)
        {
            float reach=49-i*4;
            Strip(hide,new(0,0,0,14),new(19,1,25,13),new(52,1,reach,12),
                new(79,2,reach-6,11),new(94,2,reach-21,10),new(96,2,reach-30,5));
            Strip(pad,new(-6,0,5,9),new(8,0,26,9),new(23,0,37,7));
            supportFingers[i]=Finish(classicPalm,"Support finger",new(-.053f,.043f-i*.022f,.009f));
        }
        // Long-gun cradle, with one pivot per finger along the fore-end.
        Strip(hide,new(-34,-86,-74,35),new(-24,-62,-46,35),new(-9,-47,-9,32),new(-6,-47,27,24));
        Strip(hide,new(-32,-46,-26,20),new(-42,-19,-10,17),new(-43,2,20,13),new(-41,9,47,10));
        Strip(pad,new(-42,-48,-48,14),new(-37,-34,-15,14),new(-32,-37,17,11));
        Strip(thread,new(-59,-79,-71,2),new(-53,-62,-44,2),new(-42,-54,-21,2));
        foreGrip=Finish(offHand,"Fore-end glove",Vector3.zero);
        for(int i=0;i<4;i++)
        {
            Strip(hide,new(0,0,0,13),new(22,4,0,13),new(36,20,0,12),new(36,40-i*3,0,11),new(26,52-i*3,0,7));
            Strip(pad,new(12,-8,0,7),new(26,-3,0,7),new(38,11,0,7));
            foreFingers[i]=Finish(foreGrip,"Fore-end finger",new(0,-.045f,.034f-i*.023f));
        }
    }

    void PoseClassicHands(NightWatch state,float kick,int gun)
    {
        float t=state.Reload>0?1-state.Reload/state.ReloadDuration:0;
        float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        float hold=Ease(0,.12f)*(1-Ease(.81f,.99f));
        float open=4*hold*(1-hold);
        viewmodel.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        triggerFinger.localRotation=Quaternion.Euler(0,hold*19-9*kick,0);
        var feed=magazines[gun];
        var rotation=feed?feed.localRotation:Quaternion.Euler(0,0,-29);
        var plate=feed?armsRoot.InverseTransformPoint(feed.TransformPoint(0,-.155f,-.017f)):new Vector3(-.088f,.063f,.105f);
        var home=new Vector3(.009f,-.035f,-.003f);
        plate+=rotation*new Vector3(.014f,.012f,0);
        offHand.localPosition=Vector3.Lerp(home,plate,hold)+new Vector3(-.039f,-.02f,0)*open;
        offHand.localRotation=Quaternion.Slerp(Quaternion.identity,rotation,hold);
        supportThumb.localRotation=Quaternion.Euler(33*hold,-19*open,0);
        for(int i=0;i<4;i++)
            supportFingers[i].localRotation=Quaternion.Euler(0,hold*13-open*(24+i*3),0);
        leftSleeve.Pose(lens.transform);
        rightSleeve.Pose(lens.transform);
    }
}
