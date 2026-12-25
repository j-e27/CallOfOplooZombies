using System.Collections;
using System.Text;
using UnityEngine;

// Writes down where you can stand, what you can see over and how high the ground is, for every spot
// of the closed-off village. The areas for matches between players are laid out from these files, and
// checked and photographed afterwards.
public partial class VillageWalk
{
    const float SurveyStep=.4f;
    static readonly Vector3 SurveyFrom=new(-60,0,-78),SurveyTo=new(82,0,68);

    IEnumerator SurveyGround()
    {
        yield return null;
        Switch(Mode.Survive);
        // Eight players opens the front door, the north road and the churchyard.
        watch.JoinVersus(NightWatch.Contest.Everyone,8,NightWatch.Battleground.Church);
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
        Debug.Log($"Ground survey {wide}x{deep} finished");
        // Every area for matches between players: closed on all sides, and nobody comes back in a cut-off corner.
        bool ok=true;
        for(int k=1;k<NightWatch.GroundCount;k++)
        {
            var place=(NightWatch.Battleground)k;
            var area=NightWatch.ArenaOf(place);
            watch.JoinVersus(NightWatch.Contest.Teams,area.Most,place);
            watchView.Draw(watch);
            watchView.ShowClosures(place);
            watch.RefreshRoutes();
            var places=watch.SurveyArea(place,out float size);
            Physics.SyncTransforms();
            string way=AreaLeak(area,places,out int cut);
            // The minimap has to show all of it, and every place to come back.
            var chart=new AreaChart(area);
            chart.Work(60000);
            var missing=places.FindAll(p=>!chart.Open(p));
            int off=missing.Count;
            float drawn=chart.Size/size;
            bool good=way=="" && cut==0 && places.Count>=area.Most+4 && size/area.Most>=120 && off==0 && drawn>.85f && drawn<1.4f;
            SaveChart(chart,folder+"Chart"+place+".png");
            ok&=good;
            Debug.Log($"Match area {place} size={size:F0} places={places.Count} cut={cut} leak={way} minimap={drawn:F2} off={off} {string.Join(" ",missing.ConvertAll(p=>$"({p.x:F1} {p.z:F1})"))} passed={good}");
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) continue;
            menuPreview=true;
            SetLight(false);
            // From high above, and then along every fence and wall of boards that belongs to the match.
            var middle=area.Middle;
            view.orthographic=true;view.orthographicSize=place==NightWatch.Battleground.Church?30:21;
            view.transform.SetPositionAndRotation(new Vector3(middle.x,60,middle.z),Quaternion.Euler(90,0,0));
            Capture("Area"+place+".png",1600,1000);
            view.orthographic=false;
            int shot=0;
            foreach(var set in new[]{area.Boards,area.Closures})
            foreach(var (a,b) in set)
            {
                var centre=new Vector3(a.x+b.x,0,a.y+b.y)*.5f;
                var side=Vector3.Cross(new Vector3(b.x-a.x,0,b.y-a.y).normalized,Vector3.up);
                var from=centre;
                // From the side with the most room, inside the area.
                foreach(float s in new[]{-1f,1f})
                {
                    float free=Physics.SphereCast(centre+side*(s*.6f)+Vector3.up*1.5f,.2f,side*s,out var stop,7,1,QueryTriggerInteraction.Ignore)?stop.distance:7;
                    var eye=centre+side*(s*(.4f+free));
                    if(VillageBoundary.Inside(area.Outline,eye.x,eye.z) && (eye-centre).magnitude>(from-centre).magnitude) from=eye;
                }
                view.transform.position=from+Vector3.up*1.6f;
                view.transform.LookAt(centre+Vector3.up);
                Capture($"Area{place}{++shot}.png",1280,720);
            }
        }
        Debug.Log($"Match areas passed={ok}");
        yield return null;
        Application.Quit(ok?0:1);
    }
    static void SaveChart(AreaChart chart,string path)
    {
        var picture=new Texture2D(chart.Across,chart.Down,TextureFormat.RGBA32,false);
        picture.SetPixels32(chart.Paint());
        System.IO.File.WriteAllBytes(path,picture.EncodeToPNG());
        Destroy(picture);
        chart.Clear();
    }
    // Walk everywhere a player can from the first place, and say where that leaves the area.
    static string AreaLeak(NightWatch.Arena area,System.Collections.Generic.List<Vector3> places,out int cut)
    {
        const float Step=.4f;
        const int Solid=1|1<<3|1<<4;
        var seen=new System.Collections.Generic.HashSet<Vector2Int>();
        var open=new System.Collections.Generic.Queue<Vector2Int>();
        var origin=places[0];
        Vector2Int Cell(Vector3 p)=>new(Mathf.RoundToInt((p.x-origin.x)/Step),Mathf.RoundToInt((p.z-origin.z)/Step));
        open.Enqueue(Vector2Int.zero);seen.Add(Vector2Int.zero);
        string leak="";
        while(open.Count>0 && leak=="")
        {
            var c=open.Dequeue();
            foreach(var way in new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down})
            {
                var n=c+way;
                if(!seen.Add(n)) continue;
                var p=origin+new Vector3(n.x*Step,0,n.y*Step);
                if(Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.39f,.3f,Solid,QueryTriggerInteraction.Ignore)){seen.Remove(n);continue;}
                if(!VillageBoundary.Inside(area.Outline,p.x,p.z)){leak=$"({p.x:F1} {p.z:F1})";break;}
                open.Enqueue(n);
            }
        }
        cut=0;
        foreach(var p in places)
        {
            var c=Cell(p);
            bool near=false;
            for(int z=-1;z<=1;z++) for(int x=-1;x<=1;x++) near|=seen.Contains(c+new Vector2Int(x,z));
            if(!near) cut++;
        }
        return leak;
    }
}
