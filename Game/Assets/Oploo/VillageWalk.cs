using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class VillageWalk : MonoBehaviour
{
    public Camera view;
    public Light sun;
    public Transform[] limbs;
    CharacterController body;
    Vector3 start;
    float pitch = 9, yaw = 90, stride;
    bool sunset;
    GUIStyle text;
    Renderer[] avatar;
    readonly string[] places = {"House", "De Korenbloem", "Watermolen", "Sint Matthias", "De Oude Heerlijkheid", "Ons Moe"};
    readonly Vector3[] points = {new(22,0,-20), new(-42,0,-58), new(40,0,-138), new(46,0,150), new(-21,0,169), new(31,0,256)};

    void Awake()
    {
        body = GetComponent<CharacterController>();
        avatar=GetComponentsInChildren<Renderer>();
        start = transform.position;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 144;
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooTest") >= 0)
        {
            enabled = false;
            StartCoroutine(SmokeTest());
        }
        else Cursor.lockState = CursorLockMode.Locked;
        SetLight(false);
    }

    System.Collections.IEnumerator SmokeTest()
    {
        yield return null;
        bool passed = FindObjectsByType<MeshCollider>().Length == 228;
        bool graphics = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        void Steps(Vector3 direction,int frames,bool sprint=false)
        {
            for(int i=0;i<frames;i++) Walk(direction,sprint,1f/60);
        }
        transform.rotation=Quaternion.identity;
        Steps(Vector3.left,150);
        float walked=start.x-transform.position.x;
        passed &= transform.position.x<6;
        Steps(Vector3.right,250,true);
        Vector3 outside=transform.position;
        passed &= outside.x>33 && outside.x<35;
        Steps(Vector3.right,90);
        Steps(Vector3.back,180);
        var gate=transform.position;
        passed &= gate.z< -28;
        Steps(Vector3.forward,180);
        Steps(Vector3.right,130);
        var wall=transform.position;
        passed &= wall.x>44 && wall.x<45.5f;
        Debug.Log($"Street distance={walked} garden={outside} exit={gate} hedge={wall}");
        Steps(Vector3.left,270,true);
        passed &= Mathf.Abs(transform.position.x-start.x)<1;
        if(graphics)
        {
            void Shot(string filename,Vector3 position,Vector3 target)
            {
                view.transform.position=position;
                view.transform.LookAt(target);
                passed &= Capture(filename+".png");
            }
            transform.rotation=Quaternion.Euler(0,yaw,0);
            LateUpdate();
            passed &= Capture("Oploo-test.png");
            Shot("Hall",new(12,2,160),new(1,2.4f,163));
            Shot("Cafe",new(22,3,230),new(28,2.6f,245));
            Shot("Kitchen",new(20,1.9f,-20),new(25,1.5f,-16));
            Shot("Lounge",new(17,2.1f,-19),new(13,1.2f,-23));
            Shot("Garden",new(28,2.3f,-18.5f),new(39,1,-20));
            Shot("Windmill",new(-16,4,-66),new(-42,10,-58));
            Shot("Watermill",new(24,3,-143),new(34,3,-135));
            Shot("Church",new(-1,4,138),new(36,14,145));
        }
        SetLight(true);
        LateUpdate();
        yield return null;
        Debug.Log($"OPLOO smoke passed={passed} walk={walked} wall={wall} sunset={sunset}");
        Application.Quit(passed?0:1);
    }

    bool Capture(string filename)
    {
        var target = RenderTexture.GetTemporary(960,540,24);
        view.targetTexture = target;
        view.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var frame = new Texture2D(960,540,TextureFormat.RGB24,false);
        frame.ReadPixels(new Rect(0,0,960,540),0,0);
        frame.Apply();
        bool visible = System.Array.Exists(frame.GetPixels32(),pixel=>pixel.r>80);
        RenderTexture.active = previous;
        view.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        System.IO.File.WriteAllBytes(filename,frame.EncodeToPNG());
        Destroy(frame);
        return visible;
    }

    void SetLight(bool evening)
    {
        sunset = evening;
        sun.transform.rotation = Quaternion.Euler(evening ? 13 : 52, -40, 0);
        sun.color = evening ? new Color(1,.55f,.29f) : new Color(1,.95f,.86f);
        sun.intensity = evening ? 1.3f : 1.8f;
        RenderSettings.fogColor = view.backgroundColor = evening ? new Color(.73f,.47f,.4f) : new Color(.66f,.81f,.91f);
        RenderSettings.ambientLight = evening ? new Color(.31f,.29f,.38f) : new Color(.72f,.75f,.8f);
    }

    void Update()
    {
        var key = Keyboard.current;
        var mouse = Mouse.current;
        if (key == null || mouse == null) return;
        if (key.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        if (key.f10Key.wasPressedThisFrame) Application.Quit();
        if (key.tKey.wasPressedThisFrame) SetLight(!sunset);
        if (key.rKey.wasPressedThisFrame)
        {
            body.enabled = false;
            transform.position = start;
            body.enabled = true;
            yaw = 90;
            pitch = 9;
        }
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            var delta = mouse.delta.ReadValue();
            yaw += delta.x * .12f;
            pitch = Mathf.Clamp(pitch - delta.y * .12f, -20, 66);
        }
        transform.rotation = Quaternion.Euler(0,yaw,0);
        var move = new Vector3(key.dKey.ReadValue()-key.aKey.ReadValue(),0,key.wKey.ReadValue()-key.sKey.ReadValue());
        Walk(move, key.leftShiftKey.isPressed, Time.deltaTime);
    }

    public void Walk(Vector3 input, bool sprint, float dt)
    {
        var step = transform.TransformDirection(input.normalized) * ((sprint ? 7 : 3.6f)*dt);
        body.Move(step + Vector3.down * (2*dt));
        stride += step.magnitude * 2.4f;
        for(int i=0;i<limbs.Length;i++)
            limbs[i].localRotation = Quaternion.Euler((i==0 || i==3 ? 1 : -1)*Mathf.Sin(stride)*input.magnitude*29,0,0);
    }

    void LateUpdate()
    {
        var pivot = transform.position + Vector3.up*1.52f;
        var look = Quaternion.Euler(pitch,yaw,0);
        var offset = look * new Vector3(.54f,0,-3.6f);
        if (Physics.SphereCast(pivot,.18f,offset.normalized,out var hit,offset.magnitude,1))
            offset = offset.normalized * Mathf.Max(.04f,hit.distance-.06f);
        foreach(var part in avatar) part.enabled=offset.sqrMagnitude>.8f;
        view.transform.SetPositionAndRotation(pivot+offset,look);
    }

    void OnGUI()
    {
        text ??= new GUIStyle(GUI.skin.label) {fontSize=16, alignment=TextAnchor.MiddleCenter};
        int nearest=0;
        for(int i=1;i<points.Length;i++)
            if((transform.position-points[i]).sqrMagnitude < (transform.position-points[nearest]).sqrMagnitude) nearest=i;
        var p=transform.position;
        string place=$"{places[nearest]}   ·   {Vector3.Distance(p,points[nearest]):0} m";
        if(p.x>9.25f && p.x<19.2f && p.z> -27.5f && p.z< -14.95f) place="House  /  Living room";
        if(p.x>=19.2f && p.x<27.4f && p.z> -22.25f && p.z< -13.6f) place="House  /  Kitchen";
        if(p.x>=27.4f && p.x<45.5f && p.z> -27.5f && p.z< -13.25f) place="House  /  East garden";
        GUI.Box(new Rect(14,14,320,40),"");
        GUI.Label(new Rect(14,14,320,40), $"OPLOO   /   {place}",text);
        GUI.Box(new Rect(14,Screen.height-52,680,38),"");
        GUI.Label(new Rect(14,Screen.height-52,680,38),"WASD  Walk    Shift  Sprint    Mouse  Look    T  Light    R  Reset    Esc  Cursor    F10  Exit",text);
    }
}
