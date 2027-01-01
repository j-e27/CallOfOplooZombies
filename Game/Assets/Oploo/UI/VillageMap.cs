using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// North-up chart in the same 480 x 800 pixel crop as Oploo-map.html.
public sealed class VillageMap : MonoBehaviour
{
    [Serializable]
    public class Zone
    {
        public string name,colour;
        public float east,north;
        public Vector2[] outline;
        public float Distance(Vector3 p) => new Vector2(p.x-east,p.z-north).magnitude;
        public bool Contains(Vector3 position)
        {
            var p=Pixel(position.x,position.z);
            bool inside=false;
            for(int i=0;i<outline.Length;i++)
            {
                var a=outline[i];
                var b=outline[(i+1)%outline.Length];
                if((a.y>p.y)!=(b.y>p.y) && p.x<a.x+(b.x-a.x)*(p.y-a.y)/(b.y-a.y))
                    inside=!inside;
            }
            return inside;
        }
    }

    [Serializable]
    public class Plan { public Zone[] zones; }

    public Zone[] zones;
    public Texture2D aerial;
    public Camera view;
    GameObject overlay;
    RectTransform pointer,waypoint,rowPin,school;
    static Vector2 South(float x,float z)=>new(12+2.05f*(x+205),132-2.05f*(z+56));
    RectTransform[] zoneRows;
    Vector2[] badges;
    int destination=-1;
    public void ClearWaypoint()=>destination=-1;

    public string WaypointNote()
    {
        if(destination<0) return null;
        var zone=zones[destination];
        var target=Destination(destination);
        Vector3 delta=new Vector3(target.x,transform.position.y,target.y)-transform.position;
        if(delta.sqrMagnitude<9) return zone.name+"   •   Arrived";
        float angle=Vector3.SignedAngle(transform.forward,delta,Vector3.up);
        string dir=Mathf.Abs(angle)<16?"Ahead":Mathf.Abs(angle)>145?"Behind":angle<0?"Left":"Right";
        return $"{zone.name}   •   {dir}   {delta.magnitude:0} m";
    }
    internal void Pin(int index)
    {
        destination=index==destination?-1:index;
        Locate();
    }
    Text[] distances,status;
    Text guidance,pinHint;
    Vector2 Destination(int index)=>compact && index<Centres.Length?Centres[index]:new Vector2(zones[index].east,zones[index].north);
    void StepPin(int step)
    {
        if(destination<0) destination=step>0?-1:zones.Length;
        destination=(destination+step+zones.Length)%zones.Length;
        Locate();
    }
    RectTransform checkpoint,north,plan,boxPin;
    Text boxCaption;
    bool compact;
    // Pixels per metre on the quarantine chart, which runs from the church down to the Watermolen.
    const float Chart=2.6f,ChartX=207,ChartY=270;
    static Vector2 LocalPin(float x,float z)=>new(ChartX+Chart*x,ChartY-Chart*z);
    static readonly Vector2[] Centres={new(14,-18.5f),new(2,1),new(-42.35f,-58.1f),new(18.9f,33.02f),new(-9.57f,52.78f)};
    int[] metres;
    RectTransform current;
    Texture2D tint,perimeter;
    Font font;
    readonly Color ink=new(.03f,.042f,.066f,1);
    readonly Color amber=new(1,.735f,.31f);
    readonly Color muted=new(.69f,.735f,.79f);
    static Vector2 Pixel(float east,float north) => new(240+2*east,400-2*north);
    public bool Visible => overlay && overlay.activeSelf;

    public Zone At(Vector3 position)
    {
        foreach(var zone in zones)
            if(zone.Contains(position)) return zone;
        return null;
    }

    RawImage close;
    Text shortcut;
    public void CloseKey(string key)=>shortcut.text=key;
    public bool CloseClicked(Vector2 pos,bool pressed)
    {
        int count=zones.Length;
        var keys=UnityEngine.InputSystem.Keyboard.current;
        var pad=UnityEngine.InputSystem.Gamepad.current;
        if(pad?.buttonEast.wasPressedThisFrame==true) return true;
        if(pad?.dpad.down.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true)
        {
            pinHint.text="D-pad   Pin destination     X   Clear     B   Close";
            StepPin(pad.dpad.down.wasPressedThisFrame?1:-1);
        }
        if(pad?.buttonWest.wasPressedThisFrame==true){ClearWaypoint();Locate();}
        for(int i=0;i<count;i++)
        {
            bool hover=RectTransformUtility.RectangleContainsScreenPoint(zoneRows[i],pos,null);
            distances[i].color=hover || destination==i?amber:Color.white;
            if(pressed && hover || keys!=null && keys[UnityEngine.InputSystem.Key.Digit1+i].wasPressedThisFrame) Pin(i);
        }
        bool over=RectTransformUtility.RectangleContainsScreenPoint(close.rectTransform,pos,null);
        close.color=over?Theme.Haze:Theme.Sign;
        return over && pressed;
    }

    internal void CaptureCamera(Camera camera)
    {
        if(!Visible) return;
        var canvas=overlay.GetComponent<Canvas>();
        canvas.renderMode=camera?RenderMode.ScreenSpaceCamera:RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera=camera;
    }

    public void Show(bool visible,NightWatch run=null)
    {
        if(!overlay && visible){
            Build();
            foreach(var graphic in overlay.GetComponentsInChildren<Graphic>(true)) graphic.material=NightOverlay.Foreground;
        }
        if(overlay) overlay.SetActive(visible);
        if(!visible) return;
        if(compact!=(run!=null)) ClearWaypoint();
        compact=run!=null;
        pinHint.text="Select a row or press its number to pin or clear.";
        plan.gameObject.SetActive(compact);
        if(compact)
        {
            var box=NightWatch.Sites[(int)run.ActiveBox];
            var pin=LocalPin(box.x,box.z);
            boxPin.anchoredPosition=new(pin.x,-pin.y);
            boxCaption.text="Weapon box: "+run.BoxName;
        }
        Locate();
        for(int i=0;i<zones.Length;i++)
        {
            status[i].text=run==null?"":i switch {
                0=>"Open",
                1=>run.StreetOpen?(run.ChurchOpen?"Open, full street":"Open, south loop"):"Locked, 750 points",
                2=>run.Powered?"Power is on":run.MillOpen?"Open, power is off":"Locked, 1,000 points",
                3=>run.ShortcutOpen?"Shortcut open":run.ChurchOpen?"Open, graveyard":"Locked, 1,500 points",
                4=>run.ChurchOpen?"Open, Pack-a-Punch":"Opens with church",
                5 when run.giant.Open=>"Open",
                5 when !run.Versus=>$"Locked, {Giant.GateCost:N0} points",
                _=>"Only when exploring"
            };
            status[i].color=run!=null && (i==0 || i==1 && run.StreetOpen || i==2 && run.MillOpen || (i==3 || i==4) && run.ChurchOpen || i==5 && run.giant.Open)?
                new Color(.51f,.88f,.76f):muted;
        }
        checkpoint.gameObject.SetActive(run!=null && run.StreetOpen && !run.MillOpen);
        north.gameObject.SetActive(run!=null && run.StreetOpen && !run.ChurchOpen);
        guidance.text=run==null?"Straight-line distances to the pins":
            !run.StreetOpen?"Next: open the front door or garden gate":
            !run.MillOpen?"Next: south gate to De Korenbloem":
            !run.Powered?"Find the switch inside the windmill":!run.ChurchOpen?"Next: north gate to Sint Matthias":run.Revives>0?$"Quick Revives left: {run.Revives}":"The churchyard has a north and a south exit";
    }

    public void Locate()
    {
        var pos=transform.position;
        var px=compact?LocalPin(pos.x,pos.z):Pixel(pos.x,pos.z);
        bool south=HousePaths.AtSchool(pos) || pos.z< -200 || pos.z< -74 && pos.x< -17;
        school.gameObject.SetActive(south);
        if(south) px=South(pos.x,pos.z);
        waypoint.gameObject.SetActive(destination>=0 && !south);
        rowPin.gameObject.SetActive(destination>=0);
        if(destination>=0)
        {
            var target=Destination(destination);
            var badge=compact?LocalPin(target.x,target.y):badges[destination];
            waypoint.anchoredPosition=new Vector2(badge.x,-badge.y);
            rowPin.anchoredPosition=new Vector2(524,-253-destination*70);
        }
        pointer.anchoredPosition=new Vector2(px.x,-px.y);
        pointer.localRotation=Quaternion.Euler(0,0,-transform.eulerAngles.y);
        int index=compact?(pos.z<VillageBoundary.Weir?5:pos.x< -3 && pos.z>40?4:pos.z>26?3:pos.z< -37.4f?2:pos.z< -12.6f && pos.x>8 && pos.z> -28?0:1):Array.IndexOf(zones,At(pos));
        current.gameObject.SetActive(index>=0 && !south);
        if(index>=0) current.anchoredPosition=new Vector2(561,-278-index*70);
        for(int i=0;i<zones.Length;i++)
        {
            int m=Mathf.RoundToInt(Vector2.Distance(Destination(i),new(pos.x,pos.z)));
            if(m==metres[i]) continue;
            metres[i]=m;
            distances[i].text=m+" m";
        }
    }

    static RectTransform Rect(Transform parent,string label,float x,float y,float width,float height)
    {
        var rect=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.pivot=rect.anchorMin=rect.anchorMax=Vector2.up;
        rect.anchoredPosition=new Vector2(x,-y);
        rect.sizeDelta=new Vector2(width,height);
        return rect;
    }

    static RawImage Card(Transform parent,float x,float y,float w,float h,Color colour)
    {
        var image=Rect(parent,"Panel",x,y,w,h).gameObject.AddComponent<RawImage>();
        image.color=colour;
        image.raycastTarget=false;
        return image;
    }

    Text Label(Transform parent,string caption,float x,float y,float w,float h,int size,Color colour,
        TextAnchor anchor=TextAnchor.MiddleLeft,bool bold=false)
    {
        var label=Rect(parent,caption,x,y,w,h).gameObject.AddComponent<Text>();
        label.font=font;
        label.fontSize=size;
        // Strong labels use the condensed cut; Barlow SemiBold must not be emboldened again.
        if(bold && size>=26 && NightOverlay.Head) label.font=NightOverlay.Head;
        label.text=caption;
        label.color=colour;
        label.alignment=anchor;
        label.raycastTarget=false;
        return label;
    }

    static void Line(Transform parent,Vector2 from,Vector2 to,float width,Color colour)
    {
        var delta=to-from;
        var line=Card(parent,0,0,delta.magnitude+.8f,width,colour).rectTransform;
        line.pivot=new Vector2(0,.5f);
        line.anchoredPosition=new Vector2(from.x,-from.y);
        line.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
    }

    // At most six fills, computed only on first open. Even/odd scan lines
    // allow concave courtyards without triangulating the survey at runtime.
    static void Fill(Color32[] pixels,Vector2[] poly,Color colour)
    {
        colour.a=.29f;
        var crossings=new List<float>(poly.Length);
        for(int row=0;row<800;row++)
        {
            crossings.Clear();
            float y=row+.5f;
            for(int i=0;i<poly.Length;i++)
            {
                var a=poly[i];
                var b=poly[(i+1)%poly.Length];
                if((a.y>y)==(b.y>y)) continue;
                crossings.Add(a.x+(y-a.y)*(b.x-a.x)/(b.y-a.y));
            }
            crossings.Sort();
            for(int i=1;i<crossings.Count;i+=2)
            for(int x=Mathf.Max(0,Mathf.RoundToInt(crossings[i-1]));x<Mathf.Min(480,Mathf.RoundToInt(crossings[i]));x++)
                pixels[(799-row)*480+x]=colour;
        }
    }

    void Build()
    {
        font=NightOverlay.Body;
        overlay=new GameObject("Village map",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        var canvas=overlay.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect=true;
        canvas.planeDistance=.08f;
        var scaler=overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1024,910);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        canvas.sortingOrder=100;
        var shade=Card(overlay.transform,0,0,0,0,new Color(.01f,.015f,.02f,.8f)).rectTransform;
        shade.anchorMin=Vector2.zero; shade.anchorMax=Vector2.one;
        shade.offsetMin=shade.offsetMax=Vector2.zero;
        var panel=Card(overlay.transform,0,0,964,856,ink).rectTransform;
        panel.pivot=panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);
        panel.anchoredPosition=Vector2.zero;
        var photo=Card(panel,28,28,480,800,new Color(.75f,.74f,.72f,1));
        photo.texture=aerial;
        photo.uvRect=new Rect(330f/1200,200f/1200,480f/1200,800f/1200);
        var map=photo.rectTransform;
        var pixels=new Color32[480*800];
        var zoneLayer=Card(map,0,0,480,800,Color.white);
        status=new Text[zones.Length];
        distances=new Text[zones.Length];
        metres=new int[zones.Length];
        zoneRows=new RectTransform[zones.Length];
        badges=new Vector2[zones.Length];
        void PinIcon(RectTransform parent)
        {
            Card(parent,-8,-10,16,16,amber);
            Card(parent,-4,-6,8,8,ink);
            Line(parent,new Vector2(0,5),new Vector2(0,13),4,amber);
        }
        rowPin=Rect(panel,"Pinned row",0,0,0,0);
        PinIcon(rowPin);
        current=Rect(panel,"Current district",0,0,0,0);
        void PlayerIcon(RectTransform parent)
        {
            foreach(float sign in new[]{-1f,1f})
                Line(parent,new Vector2(0,-7),new Vector2(sign*6,5),4,Color.white);
        }
        PlayerIcon(current);
        PlayerIcon(Rect(panel,"Here",819,64,0,0));
        Label(panel,"You",837,48,100,32,17,Theme.Chalk,bold:true);
        PinIcon(Rect(panel,"Pin",819,103,0,0));
        Label(panel,"Pinned",837,87,100,32,17,amber,bold:true);
        // The same place-name sign that heads every other page.
        Card(panel,544,44,243,88,Theme.Chalk);
        Card(panel,548.4f,48.4f,234.2f,79.2f,Theme.Sign);
        var title=Label(panel,"Oploo",544,40,243,88,54,Theme.Chalk,TextAnchor.MiddleCenter,true);
        if(NightOverlay.Lettering) title.font=NightOverlay.Lettering;
        Label(panel,"Village destinations    /    North is up",544,140,390,32,18,muted);
        pinHint=Label(panel,"Select a row or press its number to pin or clear.",544,173,398,38,16,Theme.Chalk);
        for(int i=0;i<zones.Length;i++)
        {
            var zone=zones[i];
            ColorUtility.TryParseHtmlString(zone.colour,out var colour);
            Fill(pixels,zone.outline,colour);
            for(int j=0;j<zone.outline.Length;j++)
                Line(map,zone.outline[j],zone.outline[(j+1)%zone.outline.Length],2,colour);
            var point=Pixel(zone.east,zone.north);
            // Offset badges leave the actual landmark and player visible.
            int side=point.x<250?-1:1;
            var badge=point+new Vector2(side*49,-22);
            badges[i]=badge;
            Line(map,point,badge,2.4f,colour);
            Card(map,point.x-4,point.y-4,8,8,colour);
            Card(map,badge.x-17,badge.y-17,34,34,ink);
            Card(map,badge.x-14,badge.y-14,28,28,colour);
            Label(map,(i+1).ToString(),badge.x-14,badge.y-14,28,28,19,ink,TextAnchor.MiddleCenter,true);
            float y=218+70*i;
            zoneRows[i]=Rect(panel,"Destination",535,y,404,70);
            Card(panel,544,y,386,1,Theme.Line);
            Card(panel,544,y+19,32,32,colour);
            Label(panel,(i+1).ToString(),544,y+19,32,32,20,ink,TextAnchor.MiddleCenter,true);
            Label(panel,zone.name,590,y+4,262,36,22,colour,bold:true);
            status[i]=Label(panel,"",590,y+38,305,25,17,muted,bold:true);
            distances[i]=Label(panel,"0 m",840,y+8,90,54,22,Color.white,TextAnchor.MiddleRight,true);
        }
        tint=new Texture2D(480,800,TextureFormat.RGBA32,false);
        tint.SetPixels32(pixels);
        tint.Apply(false,true);
        zoneLayer.texture=tint;
        Card(map,13,738,127,49,ink);
        Label(map,"50 m",25,740,100,28,19,Color.white);
        Card(map,25,773,100,4,Color.white);
        var gate=NightWatch.Sites[(int)NightWatch.Site.Mill];
        var pin=Pixel(gate.x,gate.z);
        checkpoint=Card(map,pin.x,pin.y,15,15,amber).rectTransform;
        checkpoint.pivot=new Vector2(.5f,.5f);
        checkpoint.localRotation=Quaternion.Euler(0,0,45);
        var flag=checkpoint.parent;
        checkpoint.anchoredPosition+=new Vector2(26,-30);
        var marker=Label(flag,"Mill",pin.x+41,pin.y+19,65,24,16,amber,bold:true);
        marker.transform.SetParent(checkpoint,true);
        Line(checkpoint,Vector2.zero,new Vector2(3,-39),2,amber);
        gate=NightWatch.Sites[(int)NightWatch.Site.Church];
        pin=Pixel(gate.x,gate.z);
        north=Rect(map,"Church gate",pin.x,pin.y,0,0);
        Card(north,-37,-21,13,13,amber).rectTransform.localRotation=Quaternion.Euler(0,0,45);
        Line(north,Vector2.zero,new Vector2(-30,-20),2,amber);
        Label(north,"North",-108,-34,70,26,16,amber,bold:true);
        guidance=Label(panel,"",544,641,390,38,18,muted);
        close=Card(panel,544,692,386,56,Theme.Sign);
        shortcut=Label(panel,"M",548,694,171,52,17,amber,TextAnchor.MiddleCenter,true);
        Label(panel,"Close map",722,694,205,52,21,Color.white,bold:true);
        Label(panel,"PDOK 2026 aerial and street survey",544,774,400,24,16,muted);
        Label(panel,"© 3DBAG by tudelft3d and 3DGI  /  CC BY 4.0",544,800,410,24,16,muted);
        plan=Card(map,0,0,480,800,new Color(.047f,.076f,.09f)).rectTransform;
        Label(plan,"Quarantine zone",22,12,440,48,21,amber,bold:true);
        // Two unscaled survey strips meet at the shortened street.
        void Strip(float top,float bottom,float dx,float dz)
        {
            var layer=Card(plan,0,LocalPin(0,top).y,480,(top-bottom)*Chart,new Color(.66f,.69f,.72f));
            layer.texture=aerial;
            layer.uvRect=new Rect((285-ChartX/Chart+dx)/600,(300+bottom+dz)/600,480/Chart/600,(top-bottom)/600);
        }
        Strip(81,-3,11,110);Strip(-3,-155,0,0);
        // Bake one transparent chart overlay from the same banks and fence lines.
        Array.Clear(pixels,0,pixels.Length);
        void Sector(Vector2[] outline,int zone)
        {
            ColorUtility.TryParseHtmlString(zones[zone].colour,out var colour);
            Fill(pixels,Array.ConvertAll(outline,p=>LocalPin(p.x,p.y)),colour);
        }
        Sector(VillageBoundary.Bank,2);
        Sector(VillageBoundary.Grotestraat,2);
        Sector(VillageBoundary.Street,1);
        Sector(VillageBoundary.Meadow,2);
        ColorUtility.TryParseHtmlString(zones[0].colour,out var house);
        ColorUtility.TryParseHtmlString(zones[3].colour,out var church);
        house.a=church.a=.29f;
        for(int row=0;row<800;row++)
        for(int col=0;col<480;col++)
        {
            int index=(799-row)*480+col;
            if(pixels[index].a==0) continue;
            float x=(col+.5f-ChartX)/Chart,z=(ChartY-row-.5f)/Chart;
            if(z>26) pixels[index]=church;
            else if(x>9 && z> -28 && z< -12.6f) pixels[index]=house;
        }
        perimeter=new Texture2D(480,800,TextureFormat.RGBA32,false);
        perimeter.SetPixels32(pixels);
        perimeter.Apply(false,true);
        Card(plan,0,0,480,800,Color.white).texture=perimeter;
        for(int i=0;i<zones.Length;i++)
        {
            var target=i<Centres.Length?Centres[i]:new Vector2(zones[i].east,zones[i].north);
            var p=LocalPin(target.x,target.y);
            if(i==4) p.x+=10;
            ColorUtility.TryParseHtmlString(zones[i].colour,out var colour);
            Card(plan,p.x-14,p.y-14,28,28,colour);
            Label(plan,(i+1).ToString(),p.x-14,p.y-14,28,28,18,ink,TextAnchor.MiddleCenter,true);
        }
        for(int i=(int)NightWatch.Site.Oranje;i<=(int)NightWatch.Site.Deadshot;i++)
        {
            var p=LocalPin(NightWatch.Sites[i].x,NightWatch.Sites[i].z);
            if(i==(int)NightWatch.Site.Deadshot) p.x+=10;
            Label(plan,"+",p.x-13,p.y-16,26,32,28,new Color(.58f,1,.72f),TextAnchor.MiddleCenter,true);
        }
        foreach(var site in new[]{NightWatch.Meal,NightWatch.TombMachine})
        {
            var p=LocalPin(site.x,site.z);
            Label(plan,"+",p.x-13,p.y-16,26,32,28,new Color(.58f,1,.72f),TextAnchor.MiddleCenter,true);
        }
        var punch=LocalPin(NightWatch.Sites[(int)NightWatch.Site.Pack].x,NightWatch.Sites[(int)NightWatch.Site.Pack].z);
        Label(plan,"P",punch.x-13,punch.y-16,26,32,28,new Color(1,.78f,.4f),TextAnchor.MiddleCenter,true);
        foreach(var stop in Shuttle.Posts)
        {
            if(stop.x< -120) continue;
            var p=LocalPin(stop.x,stop.z);
            Card(plan,p.x-11,p.y-11,22,22,new Color(1,.735f,.31f));
            Label(plan,"B",p.x-11,p.y-11,22,22,16,ink,TextAnchor.MiddleCenter,true);
        }
        var bench=LocalPin(Watermill.BenchEnd.x,Watermill.BenchEnd.z);
        Label(plan,"T",bench.x-13,bench.y-16,26,32,28,new Color(1,.62f,.3f),TextAnchor.MiddleCenter,true);
        boxPin=Rect(plan,"Weapon box",0,0,0,0);
        Card(boxPin,-11,-11,22,22,new Color(.27f,.61f,1));
        Label(boxPin,"?",-11,-11,22,22,17,Color.white,TextAnchor.MiddleCenter,true);
        boxCaption=Label(plan,"",22,674,445,38,19,new Color(.47f,.79f,1),bold:true);
        Label(plan,"+   Perk machine    P   Pack-a-Punch    B   Bus stop    T   Tôntje",22,718,420,34,17,new Color(.58f,1,.72f),bold:true);
        Label(plan,"Tinted areas mark the playable perimeter.",22,752,448,32,16,muted);
        school=Card(map,0,0,480,800,ink).rectTransform;
        Label(school,"Vloetweg   /   Local sites",24,24,430,54,30,Theme.Chalk,bold:true);
        Label(school,"North is up    /    B   Route 23 to Sint Matthias",24,80,440,32,17,muted);
        var corner=WatchView.SchoolRoute.Along(23);
        var fork=WatchView.SchoolRoute.Along(23,-17);
        var bend=WatchView.SchoolRoute.Along(46.67f,-17);
        Line(school,South(corner.x,corner.z),South(fork.x,fork.z),14,Theme.Track);
        Line(school,South(-16,-74),South(-23,-79),14,Theme.Track);
        Line(school,South(-23,-79),South(-39,-79),14,Theme.Track);
        Line(school,South(-36,-67),South(-37,-79),8,Theme.Track);
        Line(school,South(-39,-79),South(-175,-180),14,Theme.Track);
        Line(school,South(fork.x,fork.z),South(bend.x,bend.z),14,Theme.Track);
        Line(school,South(bend.x,bend.z),South(-175,bend.z),14,Theme.Track);
        Line(school,South(-175,-180),South(-175,bend.z),14,Theme.Track);
        void Key(int index,string place,Vector3 point)
        {
            var p=South(point.x,point.z);
            Card(school,p.x-11,p.y-11,22,22,amber);
            Label(school,index.ToString(),p.x-11,p.y-11,22,22,16,ink,TextAnchor.MiddleCenter,true);
            Label(school,index+"    "+place,26+(index-1)/4*224,570+(index-1)%4*45,218,40,17,Theme.Chalk);
        }
        Key(1,"Marc Ermens",WatchView.SchoolRoute.Along(48,-7.3f));
        Key(2,"Wielertroon",WatchView.SchoolRoute.Monument);
        Key(3,"Super+",WatchView.SchoolRoute.Along(68,-9));
        Key(4,"De Neije Waard",WatchView.SchoolRoute.Along(69,10));
        Key(5,"Cafetaria",WatchView.SchoolRoute.Along(82,10));
        Key(6,"AVIA",WatchView.SchoolRoute.Along(107,8));
        Key(7,"Huisarts + Quick Revive",WatchView.SchoolRoute.Along(135,15));
        Key(8,"Basisschool Matthias",new Vector3(-222,0,-218)+WatchView.SchoolRoute.Offset);
        var busPost=Shuttle.Posts[2];
        var busPin=South(busPost.x,busPost.z);
        Card(school,busPin.x-11,busPin.y-11,22,22,Theme.Chalk);
        Label(school,"B",busPin.x-11,busPin.y-11,22,22,16,ink,TextAnchor.MiddleCenter,true);
        waypoint=Rect(map,"Pinned destination",0,0,0,0);
        PinIcon(Rect(waypoint,"Destination pin",0,-31,0,0));
        pointer=Rect(map,"Your position",0,0,0,0);
        foreach(float side in new[]{-1f,1f})
            Line(pointer,new Vector2(0,-16),new Vector2(side*13,12),14,ink);
        foreach(float side in new[]{-1f,1f})
            Line(pointer,new Vector2(0,-16),new Vector2(side*13,12),8,Color.white);
    }

    void OnDestroy()
    {
        if(tint) Destroy(tint);
        if(perimeter) Destroy(perimeter);
        if(overlay) Destroy(overlay);
    }
}