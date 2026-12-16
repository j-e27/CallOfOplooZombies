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
    RectTransform pointer;
    Text[] distances,status;
    Text guidance;
    RectTransform checkpoint,north;
    int[] metres;
    RectTransform current;
    Texture2D tint;
    Font font;
    readonly Color ink=new(.065f,.058f,.052f,1);
    readonly Color amber=new(1,.68f,.32f,1);
    readonly Color muted=new(.83f,.77f,.68f,1);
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
        bool over=RectTransformUtility.RectangleContainsScreenPoint(close.rectTransform,pos,view);
        close.color=over?new Color(.65f,.24f,.06f):new Color(.18f,.15f,.12f);
        return over && pressed;
    }

    public void Show(bool visible,NightWatch run=null)
    {
        if(!overlay && visible) Build();
        if(overlay) overlay.SetActive(visible);
        if(!visible) return;
        Locate();
        for(int i=0;i<zones.Length;i++)
        {
            status[i].text=run==null?"":i switch {
                0=>"OPEN",
                1=>run.StreetOpen?(run.ChurchOpen?"OPEN  /  FULL STREET":"OPEN  /  SOUTH LOOP"):"LOCKED  /  750 PTS",
                2=>run.Powered?"POWER ONLINE":run.MillOpen?"OPEN  /  POWER OFF":"LOCKED  /  1,000 PTS",
                3=>run.ShortcutOpen?"SHORTCUT OPEN":run.ChurchOpen?"OPEN  /  GRAVEYARD":"LOCKED  /  1,500 PTS",
                _=>"EXPLORATION ONLY"
            };
            status[i].color=run!=null && (i==0 || i==1 && run.StreetOpen || i==2 && run.MillOpen || i==3 && run.ChurchOpen)?
                new Color(.51f,.88f,.76f):muted;
        }
        checkpoint.gameObject.SetActive(run!=null && run.StreetOpen && !run.MillOpen);
        north.gameObject.SetActive(run!=null && run.StreetOpen && !run.ChurchOpen);
        guidance.text=run==null?"Straight-line distances to the pins":
            !run.StreetOpen?"Open the front door or garden gate":
            !run.MillOpen?"Amber marks unopened gates":
            !run.Powered?"Find the switch inside the windmill":!run.ChurchOpen?"North gate   /   Sint Matthias":run.Ward?"Sanctuary active":"Churchyard exits   /   North + south";
    }

    public void Locate()
    {
        var pos=transform.position;
        var px=Pixel(pos.x,pos.z);
        pointer.anchoredPosition=new Vector2(px.x,-px.y);
        pointer.localRotation=Quaternion.Euler(0,0,-transform.eulerAngles.y);
        int index=Array.IndexOf(zones,At(pos));
        current.gameObject.SetActive(index>=0);
        if(index>=0) current.anchoredPosition=new Vector2(535,-218-index*70);
        for(int i=0;i<zones.Length;i++)
        {
            int m=Mathf.RoundToInt(zones[i].Distance(pos));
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
        label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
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
            for(int x=Mathf.RoundToInt(crossings[i-1]);x<Mathf.RoundToInt(crossings[i]);x++)
                pixels[(799-row)*480+x]=colour;
        }
    }

    void Build()
    {
        font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        overlay=new GameObject("Village map",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        var canvas=overlay.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=view;
        canvas.planeDistance=.08f;
        var scaler=overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1024,1000);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var panel=Card(overlay.transform,0,0,964,856,ink).rectTransform;
        panel.pivot=panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);
        panel.anchoredPosition=Vector2.zero;
        var photo=Card(panel,28,28,480,800,new Color(.92f,.81f,.67f,1));
        photo.texture=aerial;
        photo.uvRect=new Rect(330f/1200,200f/1200,480f/1200,800f/1200);
        var map=photo.rectTransform;
        var pixels=new Color32[480*800];
        var zoneLayer=Card(map,0,0,480,800,Color.white);
        status=new Text[zones.Length];
        distances=new Text[zones.Length];
        metres=new int[zones.Length];
        current=Card(panel,535,218,404,70,new Color(.29f,.119f,.079f,1)).rectTransform;
        Label(panel,"CALL OF OPLOO ZOMBIES",544,42,390,32,17,amber,bold:true);
        Label(panel,"OPLOO",542,81,390,60,44,Color.white,bold:true);
        Label(panel,"Village centre     /     North up",544,146,390,34,21,muted);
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
            Line(map,point,badge,2.4f,colour);
            Card(map,point.x-4,point.y-4,8,8,colour);
            Card(map,badge.x-17,badge.y-17,34,34,ink);
            Card(map,badge.x-14,badge.y-14,28,28,colour);
            Label(map,(i+1).ToString(),badge.x-14,badge.y-14,28,28,19,ink,TextAnchor.MiddleCenter,true);
            float y=218+70*i;
            Card(panel,544,y,386,1,new Color(.32f,.25f,.19f));
            Card(panel,544,y+19,32,32,colour);
            Label(panel,(i+1).ToString(),544,y+19,32,32,20,ink,TextAnchor.MiddleCenter,true);
            Label(panel,zone.name,590,y+4,262,36,22,colour,bold:true);
            status[i]=Label(panel,"",590,y+38,320,25,15,muted,bold:true);
            distances[i]=Label(panel,"0 m",840,y+8,90,54,19,Color.white,TextAnchor.MiddleRight);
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
        var marker=Label(flag,"MILL",pin.x+41,pin.y+19,65,24,16,amber,bold:true);
        marker.transform.SetParent(checkpoint,true);
        Line(checkpoint,Vector2.zero,new Vector2(3,-39),2,amber);
        gate=NightWatch.Sites[(int)NightWatch.Site.Church];
        pin=Pixel(gate.x,gate.z);
        north=Rect(map,"Church gate",pin.x,pin.y,0,0);
        Card(north,-37,-21,13,13,amber).rectTransform.localRotation=Quaternion.Euler(0,0,45);
        Line(north,Vector2.zero,new Vector2(-30,-20),2,amber);
        Label(north,"NORTH",-108,-34,70,26,16,amber,bold:true);
        guidance=Label(panel,"",544,641,390,38,18,muted);
        close=Card(panel,544,692,386,56,new Color(.18f,.15f,.12f));
        shortcut=Label(panel,"M",548,694,171,52,17,amber,TextAnchor.MiddleCenter,true);
        Label(panel,"Close map",722,694,205,52,21,Color.white,bold:true);
        Label(panel,"PDOK 2026 aerial and street survey",544,774,400,24,16,muted);
        Label(panel,"© 3DBAG by tudelft3d and 3DGI  /  CC BY 4.0",544,800,410,24,16,muted);
        pointer=Rect(map,"Your position",0,0,0,0);
        foreach(float side in new[]{-1f,1f})
            Line(pointer,new Vector2(0,-12),new Vector2(side*10,10),11,ink);
        foreach(float side in new[]{-1f,1f})
            Line(pointer,new Vector2(0,-12),new Vector2(side*10,10),6,Color.white);
    }

    void OnDestroy()
    {
        if(tint) Destroy(tint);
        if(overlay) Destroy(overlay);
    }
}
