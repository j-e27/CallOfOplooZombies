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
    float pitch = 16, yaw = -12, stride;
    bool sunset;
    GUIStyle text;
    readonly string[] places = {"House", "De Korenbloem", "Watermolen", "Sint Matthias", "De Oude Heerlijkheid", "Ons Moe"};
    readonly Vector3[] points = {new(22,0,-20), new(-42,0,-58), new(40,0,-138), new(46,0,150), new(-21,0,169), new(31,0,256)};

    void Awake()
    {
        body = GetComponent<CharacterController>();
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
        for(int i=0;i<60;i++) Walk(Vector3.forward,false,1f/60);
        float walked = transform.position.z-start.z;
        for(int i=0;i<60;i++) Walk(Vector3.back,true,1f/60);
        passed &= walked>3 && transform.position.z < start.z-2;
        for(int i=0;i<60;i++) Walk(Vector3.forward,false,1f/60);
        for(int i=0;i<120;i++) Walk(Vector3.right,true,1f/60);
        var wall = transform.position;
        passed &= transform.position.x>6 && transform.position.x<10;
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            transform.position = start;
            LateUpdate();
            passed &= Capture("Oploo-test.png");
            view.transform.position = new Vector3(-16,4,-66);
            view.transform.LookAt(new Vector3(-42,10,-58));
            passed &= Capture("Windmill.png");
            view.transform.position = new Vector3(24,3,-143);
            view.transform.LookAt(new Vector3(34,3,-135));
            passed &= Capture("Watermill.png");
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
        bool visible = frame.GetPixel(480,510).maxColorComponent > .15f;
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
            yaw = -12;
            pitch = 16;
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
        view.transform.SetPositionAndRotation(pivot+offset,look);
    }

    void OnGUI()
    {
        text ??= new GUIStyle(GUI.skin.label) {fontSize=16, alignment=TextAnchor.MiddleCenter};
        int nearest=0;
        for(int i=1;i<points.Length;i++)
            if((transform.position-points[i]).sqrMagnitude < (transform.position-points[nearest]).sqrMagnitude) nearest=i;
        GUI.Box(new Rect(14,14,320,40),"");
        GUI.Label(new Rect(14,14,320,40), $"OPLOO   /   {places[nearest]}   ·   {Vector3.Distance(transform.position,points[nearest]):0} m",text);
        GUI.Box(new Rect(14,Screen.height-52,680,38),"");
        GUI.Label(new Rect(14,Screen.height-52,680,38),"WASD  Walk    Shift  Sprint    Mouse  Look    T  Light    R  Reset    Esc  Cursor    F10  Exit",text);
    }
}
