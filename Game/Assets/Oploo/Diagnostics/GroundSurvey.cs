using System.Collections;
using System.Text;
using UnityEngine;

// Writes down where you can stand, what you can see over and how high the ground is, for every spot
// of the closed-off village. The areas for matches between players are laid out from these files.
public partial class VillageWalk
{
    const float SurveyStep=.4f;
    static readonly Vector3 SurveyFrom=new(-60,0,-78),SurveyTo=new(82,0,68);

    IEnumerator SurveyGround()
    {
        yield return null;
        Switch(Mode.Survive);
        // Eight players opens the front door, the north road and the churchyard.
        watch.JoinVersus(NightWatch.Contest.Everyone,8);
        for(int i=0;i<30;i++){watchView.Draw(watch);yield return null;}
        body.enabled=false;
        Physics.SyncTransforms();
        int wide=Mathf.RoundToInt((SurveyTo.x-SurveyFrom.x)/SurveyStep)+1,deep=Mathf.RoundToInt((SurveyTo.z-SurveyFrom.z)/SurveyStep)+1;
        var cells=new StringBuilder();
        var ground=new StringBuilder();
        // Bits: 1 a walker fits, 2 a player is stopped by a closure, 4 the view is blocked for someone
        // who stands, 8 for someone who crouches, 16 inside the outline of the village.
        for(int z=0;z<deep;z++)
        {
            for(int x=0;x<wide;x++)
            {
                var p=SurveyFrom+new Vector3(x*SurveyStep,.08f,z*SurveyStep);
                int bits=0;
                if(HousePaths.WalkerClear(p,.31f)) bits|=1;
                if(Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.39f,.31f,1<<3,QueryTriggerInteraction.Ignore)) bits|=2;
                if(Physics.CheckBox(p+Vector3.up*1.44f,new(.2f,.02f,.2f),Quaternion.identity,1,QueryTriggerInteraction.Ignore)) bits|=4;
                if(Physics.CheckBox(p+Vector3.up*.84f,new(.2f,.02f,.2f),Quaternion.identity,1,QueryTriggerInteraction.Ignore)) bits|=8;
                if(HousePaths.InBounds(p)) bits|=16;
                cells.Append((char)('0'+bits));
                bool floor=Physics.Raycast(p+Vector3.up*1.9f,Vector3.down,out var hit,4,1,QueryTriggerInteraction.Ignore);
                ground.Append(floor?Mathf.RoundToInt(hit.point.y*100).ToString():"-").Append(x+1<wide?" ":"\n");
            }
            cells.Append('\n');
        }
        string folder=System.IO.Directory.Exists("Build/Captures")?"Build/Captures/":"";
        string head=System.FormattableString.Invariant($"{SurveyFrom.x} {SurveyFrom.z} {SurveyStep} {wide} {deep}\n");
        System.IO.File.WriteAllText(folder+"GroundCells.txt",head+cells);
        System.IO.File.WriteAllText(folder+"GroundHeights.txt",head+ground);
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            menuPreview=true;
            // From high above, 80 metres from top to bottom.
            foreach(var (name,x,z) in new[]{("House",20f,-25f),("Mill",-25f,-55f),("Church",28f,43f),("Graves",60f,43f),("Road",5f,5f)})
            {
                transform.position=new Vector3(x,60,z);
                yaw=0;pitch=90;
                LateUpdate();
                view.orthographic=true;view.orthographicSize=name is "House" or "Road"?26:32;
                view.transform.SetPositionAndRotation(new Vector3(x,60,z),Quaternion.Euler(90,0,0));
                Capture("Ground"+name+".png",1600,1000);
                view.orthographic=false;
            }
        }
        Debug.Log($"Ground survey {wide}x{deep} finished");
        yield return null;
        Application.Quit(0);
    }
}
