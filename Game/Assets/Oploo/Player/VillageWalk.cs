using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public partial class VillageWalk : MonoBehaviour
{
    public Camera view;
    public Light sun;
    public VillageMap map;
    public Material debrisBase;
    WatchView.PartnerRig explorer;
    CharacterController body;
    Vector3 start;
    float pitch = 9, yaw = 90;
    bool sunset,hideLabels,hidePlayer;
    Renderer[] avatar;
    Light[] lamps;
    NightFinish finish;
    internal CompactVillage compactVillage {get; private set;}
    Aftermath aftermath;
    Grade grade;
    Reflections reflections;

    void Awake()
    {
        body = GetComponent<CharacterController>();
        normalFov=view.fieldOfView;
        LoadLook();
        LoadDisplaySettings();
        LoadDifficulty();
        LoadClasses();
        LoadBindings();
        finish=new NightFinish();
        // The compact layout moves every collider it finds, so the church has to stand before it.
        ChurchExterior.Build();
        WatchView.BrickByStreet();
        compactVillage=new CompactVillage();
        aftermath=new Aftermath(debrisBase,view);
        grade=new Grade(transform);
        reflections=new Reflections(transform);
        watchView=new WatchView(this,aftermath);
        finish.Match("Forecourt klinkers","Pavers");
        foreach(var stones in watchView.LiftedStones) finish.Match(stones);
        explorer=new WatchView.PartnerRig(watchView,transform,new Color(.12f,.34f,.32f),0,true);
        avatar=transform.Find("Survivor").GetComponentsInChildren<Renderer>();
        lamps=System.Array.FindAll(FindObjectsByType<Light>(),lamp=>lamp.name=="Porch light");
        start = transform.position;
        SetupParty();
        ApplyWindowTitle();
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 144;
        // Batch runs skip the player's options, so silence them here.
        if(OplooSave.Silent) AudioListener.volume=0;
        LoadOptions();
        if(askedStage!=null && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooBenchmark")>=0) StartCoroutine(LateBenchmark());
        if(VillageBenchmark.PreviewTrees) StartCoroutine(TreeTrial.Preview());
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooHorde")>=0)
        {
            enabled=false;
            StartCoroutine(HordeProfile());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooSquadTest") >= 0)
        {
            enabled=false;
            StartCoroutine(SquadTest());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooTest") >= 0)
        {
            enabled = false;
            // The installer test starts the game in a hidden window, which never has focus.
            Application.runInBackground=true;
            Trial.Begin();
            StartCoroutine(SmokeTest());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooBenchmark") >= 0)
        {
            enabled = false;
            StartCoroutine(AskSharp?Sharpness():AskTwilight?Twilight():Spent.Ask?Standing():AskCosts?Costs():VillageBenchmark.Run(this,body));
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooSurvivalTest") >= 0)
        {
            enabled=false;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooAudioPass")>=0)
                StartCoroutine(AudioPass());
            else
            {
                Trial.Begin();
                Trial.Unknown(System.Array.ConvertAll(Parts,p=>p.name));
                StartCoroutine(Trial.Partial?VerifyParts():VerifySurvival());
            }
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooGround") >= 0)
        {
            enabled=false;
            Trial.Begin();
            StartCoroutine(SurveyGround());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooMap") >= 0)
        {
            enabled=false;
            Trial.Begin();
            StartCoroutine(MapViews());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooPresence") >= 0)
        {
            enabled=false;
            StartCoroutine(PresenceTest());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooRuins") >= 0)
        {
            enabled=false;
            Trial.Begin();
            StartCoroutine(RuinViews());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooClimb") >= 0)
        {
            enabled=false;
            Trial.Begin();
            StartCoroutine(ClimbViews());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooGlass") >= 0)
        {
            enabled=false;
            Trial.Begin();
            StartCoroutine(GlassViews());
        }
        else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oplooFuzz") >= 0)
        {
            enabled=false;
            Trial.Begin();
            StartCoroutine(VerifyFuzz());
        }
        else
        {
            Switch(Mode.Menu);
            RestoreRoom();
            Cursor.lockState = CursorLockMode.None;
            OpenDisplay();
        }
        if(!enabled) SetLight(false);
    }

    internal static void OpenDisplay()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Ignore stale Unity window preferences, but respect explicit launch options.
        if(!Application.isBatchMode && !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            arg=>arg.StartsWith("-screen-",System.StringComparison.OrdinalIgnoreCase)))
            SetDisplay(true);
#endif
    }

    static void SetDisplay(bool full)
    {
        var desktop=Screen.mainWindowDisplayInfo;
        int width=full?desktop.width:desktop.width*3/4;
        int height=full?desktop.height:desktop.height*3/4;
        // Without a graphics card every pixel of the window costs time, also where nothing happens.
        // Windows enlarges the picture to the whole screen, in the same shape.
        if(full && GraphicsLevel.Current.Plain && GraphicsLevel.Software && height>720)
        {
            width=Mathf.RoundToInt(width*360f/height)*2;
            height=720;
        }
        var mode=full?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;
        // The startup screen usually did this already.
        if(Screen.width==width && Screen.height==height && Screen.fullScreenMode==mode) return;
        Screen.SetResolution(width,height,mode);
    }

    System.Collections.IEnumerator SmokeTest()
    {
        yield return null;
        // All surveyed buildings stay in the scene. The new district replaces
        // southwest houses in both Explore and Survival.
        var meshes=FindObjectsByType<MeshCollider>(FindObjectsInactive.Include);
        var survey=System.Array.FindAll(meshes,c=>c.name.StartsWith("BAG ") || c.name=="House");
        var replaced=System.Array.FindAll(survey,c=>CompactVillage.Replaced(c.sharedMesh.bounds.center));
        bool passed=survey.Length==191 && replaced.Length>0 &&
            System.Array.TrueForAll(replaced,c=>!c.gameObject.activeInHierarchy);
        Debug.Log($"Survey buildings={survey.Length} replaced={replaced.Length} passed={passed}");
        foreach(string name in new[]{"Mill skirt roof","Mill hood"})
            passed &= System.Array.Exists(meshes,c=>c.name==name && c.gameObject.activeInHierarchy && c.convex && c.enabled && c.sharedMesh!=null);
        passed &= watchView.CheckCover();
        passed &= map.zones.Length==6 && map.zones[4].name=="De Oude Heerlijkheid";
        passed &= map.zones[0].Distance(start)<.1f && map.zones[4].Distance(new Vector3(1,0,163))<.1f;
        passed &= System.Array.TrueForAll(map.zones[4].outline,p=>p.y>=20 && p.y<=173);
        foreach(var zone in map.zones)
            passed &= map.At(new Vector3(zone.east,0,zone.north))==zone;
        passed &= map.At(new Vector3(5.85f,0,159.54f))==map.zones[4];
        passed &= map.At(new Vector3(0,0,-20))==map.zones[1];
        var door=FindAnyObjectByType<PorchDoor>();
        door.Swing(door.transform.position,.5f);
        passed &= Quaternion.Angle(door.transform.localRotation,Quaternion.identity)>95;
        door.Swing(start,.5f);
        passed &= Quaternion.Angle(door.transform.localRotation,Quaternion.identity)<1;
        passed &= Physics.CheckSphere(new Vector3(0,1,200),.2f,1);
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
        var returned=transform.position;
        void Relocate(Vector3 pos,Quaternion rotation)
        {
            body.enabled=false;
            fallSpeed=0;
            transform.SetPositionAndRotation(pos,rotation);
            body.enabled=true;
        }
        foreach(int hz in new[]{30,60,144})
        {
            Relocate(new Vector3(36,5.08f,-18.5f),Quaternion.identity);
            float dt=1f/hz;
            for(int i=0;i<hz/2;i++) Walk(Vector3.zero,false,dt);
            float halfway=transform.position.y;
            int ticks=hz/2;
            while(!body.isGrounded && ticks<hz*2){Walk(Vector3.zero,false,dt);ticks++;}
            Debug.Log($"Drop {hz}Hz y(0.5s)={halfway:F2} landed={ticks*dt:F3}s y={transform.position.y:F2}");
            passed &= Mathf.Abs(halfway-3.205f)<.09f && ticks*dt>.78f && ticks*dt<.88f &&
                body.isGrounded && fallSpeed==0 && Mathf.Abs(transform.position.y)<.2f;
        }
        var mill=new Vector3(-42.35f,0,-58.1f);
        var stairs=Quaternion.Euler(0,-71,0);
        Relocate(mill+stairs*new Vector3(-12.2f,.12f,0),stairs);
        Steps(Vector3.right,275);
        var gallery=Quaternion.Inverse(stairs)*(transform.position-mill);
        passed &= gallery.y>5.85f && gallery.y<6.12f && gallery.x< -3.4f && gallery.x> -4.85f;
        if(graphics)
        {
            // Look down the stairs with normal camera occlusion. The mill
            // case brings the camera in close enough to hide the avatar.
            yaw=-161;
            pitch=26;
            LateUpdate();
            passed &= !avatar[0].enabled;
            passed &= Capture("Gallery.png");
            yaw=90;
            pitch=9;
        }
        Steps(Vector3.left,200);
        var bottom=Quaternion.Inverse(stairs)*(transform.position-mill);
        passed &= bottom.y<.2f && bottom.x< -11;
        Debug.Log($"OPLOO gallery={gallery} stair return={bottom}");
        passed &= VerifyHouseClimb();
        Trial.Mark("walking",passed);
        Relocate(returned,Quaternion.identity);
        Move(Vector3.zero,0,1f/60);
        var treeTrial=graphics && VillageBenchmark.CompareTrees?new TreeTrial():null;
        void TreeViews(string time)
        {
            if(treeTrial==null) return;
            passed &= treeTrial.Valid;
            foreach(bool cards in new[]{false,true})
            {
                foreach(int z in new[]{-145,-132,-120,-110})
                {
                    treeTrial.Set(cards,z==-110);
                    view.transform.position=new Vector3(12,1.66f,z);
                    view.transform.LookAt(new Vector3(4,4,-72));
                    watchView.DrawVillageLook(Time.time,true);
                    passed &= Capture($"Tree{time}{-z}{(cards?"Card":"Mesh")}.png",1600,900);
                }
            }
            treeTrial.Set(false);
        }
        if(graphics)
        {
            void Shot(string filename,Vector3 position,Vector3 target)
            {
                view.transform.position=position;
                view.transform.LookAt(target);
                watchView.DrawVillageLook(Time.time,true);
                passed &= Capture(filename+".png");
            }
            transform.rotation=Quaternion.Euler(0,yaw,0);
            yield return Reflect();
            passed &= Capture("Oploo-test.png");
            map.Show(true);
            yield return null;
            passed &= map.Visible && Capture("Village-map.png",1600,900);
            map.Pin(2);
            passed &= map.WaypointNote()!=null && Capture("MapPin.png",1024,768);
            map.Pin(2);
            passed &= map.WaypointNote()==null;
            map.Show(false);
            passed &= !map.Visible;
            var street=GameObject.Find("Grotestraat middle");
            var north=GameObject.Find("Grotestraat north");
            var cross=GameObject.Find("Residential cross street");
            if(street && north && cross)
            {
                var blocks=street.GetComponentsInChildren<LODGroup>();
                var crossGroups=cross.GetComponentsInChildren<LODGroup>();
                passed &= crossGroups.Length>0;
                foreach(var group in crossGroups)
                {
                    var levels=group.GetLODs();
                    passed &= levels.Length==2 && levels[0].renderers.Length>0 && levels[1].renderers.Length>0;
                }
                passed &= GameObject.Find("Village street detail").transform.Find("Sill")
                    .GetComponent<MeshFilter>().sharedMesh.isReadable;
                void CompareSill(string layout,Vector3 position,Vector3 target)
                {
                    if(!VillageBenchmark.CompareSill) return;
                    var trial=new VillageBenchmark.SillTrial();
                    Shot("Sill"+layout+"Original",position,target);
                    trial.Split(true);
                    Shot("Sill"+layout+"Split",position,target);
                    trial.Split(false);
                }
                void CrossViews(string suffix)
                {
                    Shot("CrossEast"+suffix,new(49,1.66f,-24),new(55,2.4f,-20));
                    Shot("CrossWest"+suffix,new(-26,1.66f,-26),new(-31,2.4f,-22));
                    Shot("CrossRow"+suffix,new(44,1.66f,-38),new(36,2.7f,-47));
                }
                CrossViews("");
                cross.SetActive(false);
                CrossViews("Baked");
                cross.SetActive(true);
                foreach(var group in crossGroups) group.ForceLOD(1);
                CrossViews("Far");
                foreach(var group in crossGroups) group.ForceLOD(-1);
                passed &= blocks.Length>0 && north.transform.childCount>0;
                var facade=street.GetComponentsInChildren<MeshRenderer>();
                foreach(string part in new[]{"Panelled street doors","Brick lintels","Plinths and thresholds","Painted jambs"})
                    passed &= System.Array.Exists(facade,r=>r.name==part);
                Shot("StreetDoor",new(.6f,1.64f,40.5f),new(-2.83f,1.35f,41.27f));
                Shot("StreetCorner",new(.1f,1.64f,44),new(-2.83f,1.35f,40.8f));
                Shot("Grotestraat",new(1,1.66f,34),new(-3.2f,2.1f,32.6f));
                Shot("GrotestraatFar",new(6,1.66f,12),new(-3.2f,3,33));
                float bias=QualitySettings.lodBias;
                QualitySettings.lodBias=.1f;
                Shot("GrotestraatLowDetail",new(6,1.66f,12),new(-3.2f,3,33));
                QualitySettings.lodBias=bias;
                street.SetActive(false);
                Shot("StreetDoorBaked",new(.6f,1.64f,40.5f),new(-2.83f,1.35f,41.27f));
                Shot("GrotestraatBaked",new(1,1.66f,34),new(-3.2f,2.1f,32.6f));
                Shot("GrotestraatFarBaked",new(6,1.66f,12),new(-3.2f,3,33));
                street.SetActive(true);
                Vector3 eye=new(20.3f,1.66f,120),target=new(23,2.4f,119.5f);
                Shot("GrotestraatNorth",eye,target);
                Vector3 doorEye=new(5.2f,1.64f,113),doorTarget=new(2,1.36f,114.3f);
                Shot("StreetDoorNorth",doorEye,doorTarget);
                CompareSill("Full",doorEye,doorTarget);
                compactVillage.Set(true);
                UpdateWeather();
                watchView.DrawVillageLook(Time.time);
                passed &= watchView.CheckCover();
                passed &= !street.activeSelf && north.transform.position==CompactVillage.Shift;
                passed &= cross.activeInHierarchy && cross.transform.position==Vector3.zero;
                CrossViews("Compact");
                Shot("StreetDoorCompact",doorEye+CompactVillage.Shift,doorTarget+CompactVillage.Shift);
                CompareSill("Compact",doorEye+CompactVillage.Shift,doorTarget+CompactVillage.Shift);
                Shot("HallCompact",new Vector3(16,2.1f,160)+CompactVillage.Shift,new Vector3(1,4.1f,163)+CompactVillage.Shift);
                Shot("GrotestraatSeam",new(5,1.66f,1),new(11,2.2f,.6f));
                Shot("GrotestraatCompact",eye+CompactVillage.Shift,target+CompactVillage.Shift);
                if(VillageBenchmark.CompareGPU)
                {
                    // The drawer uploads changed transforms during PostLateUpdate.
                    // Compare the immediate shot above with the following frame.
                    yield return null;
                    Shot("GpuCompact",doorEye+CompactVillage.Shift,doorTarget+CompactVillage.Shift);
                    Shot("GpuNave",NightWatch.ChurchPoint(6,1.66f,0),NightWatch.ChurchPoint(23,3.4f,0));
                    Shot("GpuMeadow",new(13,1.66f,-128),new(2,1.6f,-100));
                    Shot("GpuTurnBack",NightWatch.ChurchPoint(6,1.66f,0),NightWatch.ChurchPoint(23,3.4f,0));
                }
                compactVillage.Set(false);
                UpdateWeather();
                watchView.DrawVillageLook(Time.time);
                passed &= street.activeSelf && north.transform.position==Vector3.zero;
                if(VillageBenchmark.CompareGPU) yield return null;
            }
            else passed=false;
            Trial.Mark("street pictures",passed);
            Shot("Belfry",new(9,4,135),new(30,14,143));
            Shot("MillDoor",new(-39.6f,1.65f,-51.5f),new(-41,1.4f,-54));
            Shot("StreetSacks",new(10.2f,.85f,-34.95f),new(11.2f,.23f,-36.35f));
            Shot("FloodSacks",new(-10.6f,1.1f,-38.7f),new(-12,.40f,-40.2f));
            Shot("StoneBaskets",new(24.6f,1.38f,-28.7f),new(23,.55f,-31));
            Shot("WaterBarriers",new(14,1.4f,131.2f),new(12,.53f,129));
            Shot("ConcreteBlocks",new(-23,1.45f,-62.4f),new(-25,.6f,-65));
            Shot("VergeEast",new(23,1.66f,-41),new(44,1,-39));
            Shot("VillageOuter",new(25,1.66f,-143),new(17,2,-123));
            Shot("Hall",new(16,2.1f,160),new(1,4.1f,163));
            Shot("House",new(-3,2.45f,-21.2f),new(9,4.2f,-21.2f));
            Shot("HouseFront",new(-3.4f,3.3f,-20.9f),new(9,3.35f,-21.3f));
            Shot("HouseCorner",new(-.5f,2.2f,-33.5f),new(12,3.4f,-25));
            Shot("HouseHole",new(2.2f,1.7f,-29.6f),new(9.6f,3.6f,-25.2f));
            Shot("HouseUpstairs",new(17.5f,4.85f,-18.5f),new(10,4,-25.6f));
            Shot("HouseDrop",new(12.9f,4.85f,-24),new(7.4f,2.6f,-26.2f));
            Shot("HouseStair",new(10.2f,1.7f,-20.5f),new(14.2f,1.6f,-15.4f));
            Shot("HouseBack",new(47,2,-37),new(39.5f,1.9f,-26));
            Shot("HouseWindows",new(6.7f,1.72f,-19.8f),new(8.35f,1.9f,-21.66f));
            Shot("HouseApproach",new(6.05f,1.64f,-20.3f),new(9,1.46f,-18.77f));
            Shot("HouseDoor",new(6.4f,1.64f,-18.55f),new(9,1.48f,-18.77f));
            door.Swing(door.transform.position,.5f);
            Shot("HouseDoorOpen",new(11.9f,1.62f,-18.3f),new(9.2f,1.35f,-18.77f));
            if(VillageBenchmark.CompareGPU)
            {
                // Hold the pose while waiting for the renderer to catch up.
                bool wasEnabled=door.enabled;
                door.enabled=false;
                yield return null;
                door.enabled=wasEnabled;
                Shot("GpuDoorOpen",new(11.9f,1.62f,-18.3f),new(9.2f,1.35f,-18.77f));
            }
            door.Swing(start,.5f);
            Shot("Side",new(7,2,-37),new(20,3,-26));
            Shot("HouseVerge",new(2.4f,1.66f,-37),new(8.7f,3.04f,-30.8f));
            Shot("HouseHedge",new(16,1.65f,-30.64f),new(10.3f,1.26f,-28.8f));
            Shot("HouseKerb",new(4.4f,1.66f,-36.6f),new(6,.52f,-33.95f));
            Shot("HouseCanopy",new(11.9f,1.67f,-30.1f),new(7.12f,3.6f,-31.42f));
            Shot("HouseTreesFar",new(-13,2,-41),new(6,3,-26));
            Shot("Bonnet",new(16.7f,1.54f,-36.6f),new(14.5f,.95f,-32.2f));
            Shot("Convoy",new(-5,1.62f,-27),new(-1.6f,1,-22.3f));
            Shot("HouseStreetWide",new(-4,2.6f,-44),new(6.6f,3.55f,-30.7f));
            // Same view with the cheaper leaf meshes regardless of the quality preset's LOD bias.
            var foliage=GameObject.Find("Village look").GetComponentsInChildren<LODGroup>();
            foreach(var group in foliage) group.ForceLOD(1);
            Shot("HouseStreetLowDetail",new(-4,2.6f,-44),new(6.6f,3.55f,-30.7f));
            foreach(var group in foliage) group.ForceLOD(-1);
            Shot("HouseHedgeInside",new(9.2f,1.66f,-28.02f),new(12,1.5f,-28.54f));
            Shot("Garage",new(50,2,-36),new(41,2,-25));
            Shot("ChapelGarden",new(16,1.8f,148),new(31,4,151));
            Shot("ChurchSide",new(21,2.2f,159),new(35,10,148));
            Shot("ChurchSouth",new(17,2.4f,128),new(36,10,143));
            Shot("Kitchen",new(20,1.9f,-20),new(25,1.5f,-16));
            Shot("Patio",new(34.1f,1.76f,-18.45f),new(27,1.62f,-18.36f));
            Shot("Lounge",new(17,2.1f,-19),new(13,1.2f,-23));
            Shot("Garden",new(28,2.3f,-18.5f),new(39,1,-20));
            Shot("Windmill",new(-13,2,-58),new(-42,10.4f,-58));
            Shot("Sails",new(-32,2,-34),new(-42,10,-58));
            Shot("KorenbloemSign",new(-14.2f,1.8f,-53),new(-42,8.6f,-57.2f));
            Shot("KorenbloemDoor",new(-32.4f,1.7f,-62.8f),new(-42.35f,2.6f,-58.1f));
            Shot("Watermill",new(12,2.2f,-109),new(35,3.4f,-131.5f));
            Shot("WatermillRail",new(36.8f,1.56f,-121.4f),new(40.875f,.88f,-124.95f));
            Shot("WatermillWheel",new(28.5f,1.7f,-126.5f),new(34.5f,2,-131.3f));
            Shot("WatermillDoors",new(55,2.2f,-126),new(41,3.4f,-134));
            Shot("WatermillHoist",new(60,2.6f,-141),new(42,3.6f,-137));
            Shot("WatermillPond",new(14,2.4f,-84),new(18,1.6f,-110));
            Shot("Footbridge",new(12.5f,1.7f,-92.5f),new(3.5f,.6f,-99));
            Shot("Dwarf",new(23.7f,1.35f,-138.6f),new(22.5f,.85f,-137.3f));
            Shot("Church",new(-1,4,138),new(36,14,145));
            Shot("ChurchTower",new(-3,1.66f,136.8f),new(28,17,148));
            Shot("ChurchStatue",new(24.6f,1.66f,158.2f),new(28.07f,1.8f,162.1f));
            Shot("ChurchLawn",new(8,1.66f,150),new(31,5,154));
            TreeViews("Day");
            Trial.Mark("day pictures",passed);
        }
        SetLight(true);
        if(graphics)
        {
            yield return Reflect();
            view.transform.position = new Vector3(-3,2.45f,-21.2f);
            view.transform.LookAt(new Vector3(9,4.2f,-21.2f));
            passed &= Capture("Dusk.png");
            view.transform.position=new(6.4f,1.64f,-18.55f);
            view.transform.LookAt(new Vector3(9,1.48f,-18.77f));
            passed &= Capture("HouseDoorDusk.png");
            view.transform.position=new(2.4f,1.66f,-37);
            view.transform.LookAt(new Vector3(8.7f,3.04f,-30.8f));
            passed &= Capture("HouseVergeDusk.png");
            view.transform.position=new(4.4f,1.66f,-36.6f);
            view.transform.LookAt(new Vector3(6,.52f,-33.95f));
            passed &= Capture("HouseKerbDusk.png");
            view.transform.position=new(29.1f,1.56f,-19.2f);
            view.transform.LookAt(new Vector3(38,.74f,-18.48f));
            passed &= Capture("GardenRain.png");
            TreeViews("Dusk");
        }
        LateUpdate();
        yield return null;
        Trial.Mark("dusk pictures",passed);
        Debug.Log($"OPLOO smoke passed={passed} failed={Trial.Failures} walk={walked} wall={wall} sunset={sunset}");
        Application.Quit(passed?0:1);
    }

    // The rooms and the village are pictured for reflections one frame after the other.
    System.Collections.IEnumerator Reflect()
    {
        for(int i=0;i<12;i++)
        {
            LateUpdate();
            yield return null;
        }
    }

    bool Capture(string filename,int width=960,int height=540)
    {
        var target = RenderTexture.GetTemporary(width,height,24);
        view.targetTexture = target;
        GraphicsLevel.Fit(view);
        if(menuPreview) WatchHud();
        overlay?.CaptureCamera(view);
        map.CaptureCamera(view);
        try {
            Canvas.ForceUpdateCanvases();
            // Avoid submitting 40 extra ray-traced views in a single capture frame.
            view.Render();
        } finally {
            overlay?.CaptureCamera(null);
            map.CaptureCamera(null);
        }
        view.targetTexture = null;
        return SaveCapture(filename,target);
    }

    static bool SaveCapture(string filename,RenderTexture target)
    {
        int width=target.width,height=target.height;
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var frame = new Texture2D(width,height,TextureFormat.RGB24,false);
        frame.ReadPixels(new Rect(0,0,width,height),0,0);
        bool visible = System.Array.Exists(frame.GetPixels32(),pixel=>pixel.r>80);
        RenderTexture.active = previous==target?null:previous;
        RenderTexture.ReleaseTemporary(target);
        // A test launched at the repository root should not dirty the source tree.
        if(System.IO.Directory.Exists("Game/Assets/Oploo"))
        {
            System.IO.Directory.CreateDirectory("Build/Captures");
            filename=System.IO.Path.Combine("Build/Captures",filename);
        }
        // Packing a picture takes longer than drawing it, so that happens beside the test.
        Trial.Write(filename,frame);
        Destroy(frame);
        return visible;
    }

    const float DawnSeconds=.65f, DuskSeconds=3f;
    float nightProgress;
    // Sparrow round atmosphere blend (0 normal .. 1 ember storm). SparrowRound stays set in the
    // break that follows, but that is daytime like any other.
    float sparrowBlend;
    Color baseFog,baseAmbientSky,baseAmbientEquator,baseAmbientGround,baseSunColor;
    float baseFogStart,baseFogEnd,baseSunIntensity;

    // Mode switches and the exploration toggle still set the light immediately.
    void SetLight(bool evening)
    {
        sunset=evening;
        aftermath.Show(evening);
        nightProgress=evening?1:0;
        ApplyLight(nightProgress,true);
    }

    void FadeRoundLight(float dt)
    {
        if(paused || watch.Finished) return;
        // Players hunt each other by daylight, where nobody can hide in the dark.
        sunset=watch.State!=NightWatch.Phase.Break && !watch.Versus;
        float next=Mathf.MoveTowards(nightProgress,sunset?1:0,dt/(sunset?DuskSeconds:DawnSeconds));
        if(next==nightProgress) return;
        nightProgress=next;
        ApplyLight(Mathf.SmoothStep(0,1,next),watch.Versus);
    }

    // Whether this light stays for long. The day between two rounds does not.
    void ApplyLight(float dusk,bool stays=false)
    {
        finish.Set(dusk);
        schoolRoute?.LightAt(dusk);
        aftermath.Dusk=dusk;
        grade?.Apply(dusk,stays);
        foreach(var lamp in lamps) lamp.intensity=2.9f*dusk;
        // The day is one long sunset. OplooSunset.hlsl holds its sky and the same direction of the sun.
        sun.transform.rotation=Quaternion.Euler(Mathf.Lerp(18,8,dusk),-40,0);
        baseSunColor=Color.Lerp(new(1,.74f,.54f),new(1,.66f,.48f),dusk);
        baseSunIntensity=Mathf.Lerp(2.7f,1.12f,dusk);
        // The sky reflection is the daytime one, so metal and wet ground take less of it at night.
        RenderSettings.reflectionIntensity=Mathf.Lerp(1,.8f,dusk);
        Shader.SetGlobalFloat("_OplooDusk",dusk);
        baseFog=Color.Lerp(new(.59f,.32f,.25f),new(.262f,.252f,.228f),dusk);
        baseAmbientSky=Color.Lerp(new(.78f,.70f,.72f),new(.58f,.60f,.64f),dusk);
        baseAmbientEquator=Color.Lerp(new(.82f,.71f,.66f),new(.51f,.55f,.63f),dusk);
        baseAmbientGround=Color.Lerp(new(.60f,.51f,.46f),new(.34f,.32f,.31f),dusk);
        baseFogStart=Mathf.Lerp(43,9,dusk);
        baseFogEnd=Mathf.Lerp(205,108,dusk);
        RenderSettings.fogStartDistance=baseFogStart;
        RenderSettings.fogEndDistance=baseFogEnd;
        sun.color=baseSunColor;
        sun.intensity=baseSunIntensity;
        ApplySparrowAtmosphere();
    }

    // Sparrow round look on top of the day/night base: the fog, sky horizon (OplooSky
    // reads the fog colour), ambient and sun shift to a smoke-red ember haze and the fog
    // closes in a little. The post grade runs the same blend in Grade.Tick.
    void ApplySparrowAtmosphere()
    {
        float h=Mathf.SmoothStep(0f,1f,sparrowBlend);
        // The more of Oploo burns, the browner and thicker the smoke in the streets at night.
        float smoke=Mathf.SmoothStep(0,1,fall/3)*aftermath.Dusk;
        var haze=Color.Lerp(baseFog,new Color(.30f,.215f,.15f),smoke*.55f);
        RenderSettings.fogColor=view.backgroundColor=Color.Lerp(haze,new Color(.32f,.16f,.125f),h);
        float thick=Mathf.Lerp(1,.8f,Mathf.Clamp01(fall-1)*aftermath.Dusk);
        float sight=GraphicsLevel.Current.Sight*Mathf.Min(Mathf.Lerp(1,.8f,h),thick)*Mathf.Lerp(1,.56f,fogBank);
        RenderSettings.fogStartDistance=baseFogStart*sight;
        RenderSettings.fogEndDistance=baseFogEnd*sight;
        // With the fog this close, nothing behind it needs drawing.
        view.farClipPlane=Mathf.Min(500,RenderSettings.fogEndDistance+12);
        RenderSettings.ambientSkyColor=Color.Lerp(baseAmbientSky,new Color(.60f,.46f,.44f),h);
        RenderSettings.ambientEquatorColor=Color.Lerp(baseAmbientEquator,new Color(.58f,.40f,.34f),h);
        RenderSettings.ambientGroundColor=Color.Lerp(baseAmbientGround,new Color(.44f,.29f,.23f),h);
        sun.color=Color.Lerp(baseSunColor,new Color(1f,.48f,.28f),h);
        sun.intensity=Mathf.Lerp(baseSunIntensity,baseSunIntensity*.82f,h)+cloudLight;
    }

    void Update()
    {
        party.Pump();
        CheckIdle();
        party.AutoRetry(mode==Mode.Menu && page==Page.Party);
        if(party.Migrating) return;
        TrackPerformance();
        // The room list follows along while it is on screen, and rests while the game is in the background.
        if(page!=Page.Party || party.live || creatingRoom || party.Mismatch) party.StopScan();
        else if(Application.isFocused) party.Scan(online);
        if(!OplooSave.Scripted)
            party.Presence(party.playing?"In match":party.live?"In room":mode==Mode.Walk?"Exploring":
                mode==Mode.Survive?"Singleplayer":"In menu");
        var key = Keyboard.current;
        var mouse = Mouse.current;
        if (key == null) return;
        if (mouse==null) return;
        if(!mouse.leftButton.isPressed) suppressClick=false;
        if(listening>=0){Listen(key);if(squadMenu && !watch.Finished) SquadFrame(false,false,false,0);return;}
        if(party.live && HandleChat(key)) return;
        if (key.f11Key.wasPressedThisFrame) SetDisplay(!Screen.fullScreen);
        if(key.f10Key.wasPressedThisFrame && !map.Visible && page!=Page.Party){
            if(party.playing){squadMenu=true;Cursor.lockState=CursorLockMode.None;}
            else if(mode!=Mode.Menu && !paused) SetPaused(true);
            Ask(Item.Quit);
            return;
        }
        if(HandleMode(key)) return;
        if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        if (mode==Mode.Walk && Control(Bind.Light).wasPressedThisFrame) SetLight(!sunset);
        if (mode==Mode.Walk && Control(Bind.Labels).wasPressedThisFrame) hideLabels=!hideLabels;
        if(mode==Mode.Walk && Control(Bind.Player).wasPressedThisFrame) hidePlayer=!hidePlayer;
        if (mode==Mode.Walk && Control(Bind.Reload).wasPressedThisFrame)
        {
            body.enabled = false;
            ResetFlight();
            transform.position = start;
            body.enabled = true;
            yaw = 90;
            pitch = 9;
        }
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            var delta = mouse.delta.ReadValue();
            float multiplier=mode==Mode.Survive?watch.AimLook(AimBlend):1;
            if(On(Pref.Invert)) delta.y=-delta.y;
            multiplier*=Mathf.Lerp(1,Value(Pref.Ads)*.01f,AimBlend);
            var look=delta*(sensitivity*.01f*multiplier);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -85, 66);
        }
        transform.rotation = Quaternion.Euler(0,yaw,0);
        bool Held(Bind action)=>Control(action).isPressed && !(suppressClick && bindings[(int)action]==Lmb);
        float Axis(Bind plus,Bind minus)=>(Held(plus)?1:0)-(Held(minus)?1:0);
        var move=new Vector3(Axis(Bind.Right,Bind.Left),0,Axis(Bind.Forward,Bind.Back));
        // BO2 ADS/sprint coupling: ADS wins when both are held (sprint drops), a
        // sprinting player cannot enter ADS, and no sprint starts while aiming.
        if(Control(Bind.Aim).wasPressedThisFrame) toggledAim=!toggledAim;
        if(Control(Bind.Sprint).wasPressedThisFrame)
        {
            // Nobody sprints with a scope at the eye, so there the same key zooms.
            if(Zooming) watch.Zoom(1,true);
            else toggledSprint=!toggledSprint;
        }
        bool wantAim=mode==Mode.Survive && !watch.Drinking && !watchView.Drinking && (On(Pref.Aim)?toggledAim:Held(Bind.Aim)) && Application.isFocused;
        bool reload=mode==Mode.Survive && Control(Bind.Reload).wasPressedThisFrame;
        if(!Held(Bind.Sprint)) waitSprintRelease=false;
        if(reload && watch.Ammo<watch.Capacity && watch.Reserve>0 && !watch.Cooking && watch.MeleeTime<=0)
        {
            toggledSprint=false;
            waitSprintRelease=Held(Bind.Sprint);
        }
        bool sprinting=!waitSprintRelease && (On(Pref.Sprint)?toggledSprint:Held(Bind.Sprint)) && !wantAim && !(mode==Mode.Survive && AimBlend>.5f);
        if(mode==Mode.Survive)
        {
            if(stamina>=.5f) exhausted=false;
            sprinting &= !exhausted && move.sqrMagnitude>.01f && !Held(Bind.Fire) && !watch.Cooking && watch.GrabTime<=0;
            Jumping(Control(Bind.Jump).wasPressedThisFrame);
            Stance(watch.Down || Held(Bind.Crouch),Time.deltaTime);
            sprinting &= !low;
            if(sprinting) watch.CarryWeapon(.095f+watch.AimTime*.25f);
            stamina=Mathf.Clamp01(stamina+Time.deltaTime*(sprinting?(watch.Has(0)?-.125f:-.25f):.33f));
            if(stamina<=0) exhausted=true;
        }
        if(mode==Mode.Walk)
        {
            if(Control(Bind.Jump).wasPressedThisFrame) TapJump(Time.unscaledTime);
            if(flying)
            {
                move.y=(Held(Bind.Jump)?1:0)-(Held(Bind.Crouch)?1:0);
                Fly(move,sprinting,Time.deltaTime);
                return;
            }
        }
        if(mode==Mode.Walk && body.isGrounded) groundAt=Time.time;
        if(party.playing && (watch.Out || watch.Waiting)) {move=stride=Vector3.zero;sprinting=false;}
        forwardKnife=move.z>0;
        squadSprint=sprinting;
        if(mode==Mode.Survive) watch.Sprinting=sprinting;
        Walk(move,sprinting,Time.deltaTime,true);
        if(mode==Mode.Survive) Advance(Control(Bind.Fire).wasPressedThisFrame,reload,
            wantAim && !sprinting);
    }

    bool flying;
    float lastJump=-1;
    void ResetFlight()
    {
        flying=false;
        lastJump=-1;
        fallSpeed=0;
    }
    void TapJump(float now)
    {
        if(now-lastJump<=.32f)
        {
            flying=!flying;
            fallSpeed=0;
            lastJump=-1;
            return;
        }
        lastJump=now;
        if(!flying && body.isGrounded) fallSpeed=-4.2f;
    }
    void Fly(Vector3 input,bool fast,float dt)
    {
        var step=transform.TransformDirection(Vector3.ClampMagnitude(input,1))*(dt*(fast?44:10));
        step.y=Mathf.Min(step.y,80-transform.position.y);
        var flags=body.Move(step);
        if((flags & CollisionFlags.Below)!=0) ResetFlight();
        explorer.Explore(Vector3.zero,dt,0);
    }

    bool low,waitSprintRelease,forwardKnife;
    void Stance(bool crouch,float dt)
    {
        var feet=transform.position;
        low=crouch || low && Physics.CheckCapsule(feet+Vector3.up*.83f,feet+Vector3.up*1.52f,.31f,9,QueryTriggerInteraction.Ignore);
        float height=watch.Down?.88f:low?1.24f:1.84f;
        if(body.height!=height)
        {
            body.height=height;
            body.center=Vector3.up*(height*.5f);
        }
        watch.EyeHeight=Mathf.MoveTowards(watch.EyeHeight,height-.32f-Wading.Depth(feet),dt*6);
        watch.StanceSpread=fallSpeed!=0?1.75f:low?.72f:1;
    }

    float stamina=1;
    bool exhausted;
    // `eased` gives the steps weight. Scripted walks go without, so they cover exact distances.
    public void Walk(Vector3 input, bool sprint, float dt, bool eased=false)
    {
        watchView?.SetMoving(input.magnitude, sprint && input.sqrMagnitude>.01f && (mode==Mode.Survive || mode==Mode.Walk));
        // BO2: while aiming the horizontal speed is the walk speed
        // scaled by the weapon class's ADS multiplier and sprint is dropped. Calls with
        // no aim (AimBlend 0, all scripted movement steps) keep the 3.6 / 7 / 8.4 m/s speeds.
        bool aiming=mode==Mode.Survive && watch!=null && AimBlend>0 && !sprint;
        float speed=sprint ? (mode==Mode.Survive && watch.Has(0)?7.7f:7) : 3.6f;
        if(mode==Mode.Survive)
        {
            speed*=Wading.Pace(transform.position);
            if(!sprint && watch.Reload>0) speed*=NightWatch.ReloadPace;
        }
        if(mode==Mode.Survive && watch.GrabTime>0) speed*=.56f;
        if(low) speed*=.54f;
        if(party.playing && watch.Down) speed=.82f;
        if(aiming) speed*=Mathf.Lerp(1f,watch.AimedSpeed,AimBlend);
        var goal=transform.TransformDirection(input.normalized)*speed;
        if(eased && party.playing && (watch.Out || watch.Waiting)) goal=stride=Vector3.zero;
        var step=eased?Glide(goal,dt):goal*dt;
        if(eased) watchView?.Strafe(Vector3.Dot(stride,transform.right)/7f);
        if(mode==Mode.Survive && watch!=null) step=watch.TakeKnock(step+watch.KnifeStep(dt),dt);
        if(mode==Mode.Survive && watch!=null && step.sqrMagnitude>0)
            step=watch.LimitPlayerStep(transform.position,step);
        Move(step,input.magnitude,dt);
    }

    // Metres per second. Ground adhesion is separate from free fall.
    const float Gravity=15f, TerminalSpeed=45f;
    internal float fallSpeed;

    void Move(Vector3 step,float motion,float dt)
    {
        float next=Mathf.Min(TerminalSpeed,fallSpeed+Gravity*dt);
        float drop=(fallSpeed+next)*.5f*dt;
        if(body.isGrounded && fallSpeed>=0)
        {
            // Follow downward ramps without carrying sprint speed over a ledge.
            drop=Mathf.Max(drop,2*dt);
            float snap=Mathf.Min(body.stepOffset,step.magnitude*1.1f);
            if(snap>drop && Physics.Raycast(transform.position+step+Vector3.up*.1f,Vector3.down,snap+.15f,1,QueryTriggerInteraction.Ignore))
                drop=snap;
        }
        // The house has one continuous ramp. Keep the capsule on it instead of
        // stepping up against the edges of the support blocks during descent.
        var feet=transform.position;
        bool descending=step.x<0 && fallSpeed>=0 && body.isGrounded &&
            feet.x>=Upstairs.StairFoot && feet.x<=Upstairs.WellEast+.3f &&
            Mathf.Abs(feet.z-Upstairs.StairZ)<=Upstairs.StairWidth*.5f &&
            Mathf.Abs(feet.y-Upstairs.Tread(feet.x))<.32f;
        float offset=body.stepOffset;
        if(descending)
        {
            body.stepOffset=0;
            drop=Mathf.Max(drop,-step.x*.7f+body.skinWidth);
        }
        // Yield slightly to other bodies. A teammate can still squeeze past in a doorway.
        if(party.playing && !watch.Out && !watch.Down && !riding)
        {
            Vector3 push=Vector3.zero;
            foreach(var mate in party.people)
            {
                if(mate==party.Local || mate.outOfPlay || mate.down || mate.riding) continue;
                var away=feet-mate.position;
                if(Mathf.Abs(away.y)>1.35f) continue;
                away.y=0;
                float gap=away.magnitude;
                if(gap>=.68f) continue;
                var normal=gap>.001f?away/gap:mate.slot<party.Local.slot?Vector3.right:Vector3.left;
                push+=normal*(.68f-gap)*5;
            }
            step+=Vector3.ClampMagnitude(push,1.8f)*dt;
        }
        var beforeMove=transform.position;
        var flags=body.Move(step+Vector3.down*drop);
        if(descending) body.stepOffset=offset;
        if((flags & CollisionFlags.Below)!=0 && next>3.4f && mode==Mode.Survive)
        {
            watchView.Landed(next);
            dipSpeed-=Mathf.Min(next,11)*.32f;
        }
        fallSpeed=(flags & CollisionFlags.Below)!=0 || next<0 && (flags & CollisionFlags.Above)!=0?0:next;
        if(mode!=Mode.Survive) explorer.Explore(transform.position-beforeMove,dt,Mathf.Clamp01(motion));
    }

    public float FollowRoute(Vector3 target,float heading,float tilt,float dt)
    {
        target.y=transform.position.y;
        yaw=heading;
        pitch=tilt;
        transform.rotation=Quaternion.Euler(0,yaw,0);
        var step=Vector3.ClampMagnitude(target-transform.position,dt*7);
        Move(step,Mathf.Clamp01(step.magnitude/(.001f+3.6f*dt)),dt);
        LateUpdate();
        return (target-transform.position).magnitude;
    }

    bool menuPreview;
    void LateUpdate()
    {
        using(Spent.Music.Auto()) DriveMusic();
        GraphicsLevel.Fit(view);
        using(Spent.Weather.Auto()) UpdateWeather();
        using(Spent.Fall.Auto()) UpdateFall();
        using(Spent.Look.Auto()) watchView.DrawVillageLook(Time.time);
        float sparrowTarget=mode==Mode.Survive && watch!=null && watch.SparrowRound && watch.State!=NightWatch.Phase.Break?1f:0f;
        float sparrowNext=Mathf.MoveTowards(sparrowBlend,sparrowTarget,Time.deltaTime/1.1f);
        if(sparrowNext!=sparrowBlend){sparrowBlend=sparrowNext;ApplySparrowAtmosphere();}
        using(Spent.Mirrors.Auto()) reflections?.Tick(aftermath.Dusk,mode==Mode.Survive);
        TrackDanger(Time.deltaTime);
        using(Spent.Grade.Auto()) if(grade!=null) grade.Tick(view.transform,mode==Mode.Survive && watch!=null?watch.Hurt:0f,Time.deltaTime,sparrowBlend,danger);
        if(mode==Mode.Menu && (enabled || menuPreview))
        {
            float drift=Mathf.Sin(Time.unscaledTime*.16f);
            view.transform.position=new Vector3(-1,1.44f+.025f*drift,138+.36f*drift);
            // Frame the full Sint Matthias tower and spire above the portrait line.
            view.transform.LookAt(new Vector3(36,14,148));
            using(Spent.Fires.Auto()) aftermath.Animate(view.transform,Time.time);
            using(Spent.Hud.Auto()) WatchHud();
            return;
        }
        var pivot = transform.position + Vector3.up*(mode==Mode.Survive?watch.EyeHeight:1.52f);
        // Scripted pictures and spectators keep a steady head.
        bool own=mode==Mode.Survive && enabled && replayEye==null && !watch.Out && !watch.Finished;
        var sway=Vector3.zero;
        float tilted=0;
        if(own) Head(Time.deltaTime,out sway,out tilted);
        else
        {
            HoldStill();
            shownKick=mode==Mode.Survive?watch.Kick:Vector2.zero;
        }
        pivot+=sway;
        var look=Quaternion.Euler(pitch-shownKick.y,yaw+shownKick.x,tilted);
        var offset = mode==Mode.Survive ? Vector3.zero : look*new Vector3(.88f,.15f,-4.75f);
        if (mode!=Mode.Survive && Physics.SphereCast(pivot,.18f,offset.normalized,out var hit,offset.magnitude,1))
            offset = offset.normalized * Mathf.Max(.04f,hit.distance-.06f);
        foreach(var part in avatar) part.enabled=offset.sqrMagnitude>2.56f && !(mode==Mode.Walk && hidePlayer);
        if(party.playing && watch.Finished) PlayKillcam();
        if(replayEye!=null)
        {
            var at=replayEye.position;
            pivot=at+Vector3.up*(((replayEye.pose&128)!=0?.92f:1.52f)-Wading.Depth(at));
            look=Quaternion.Euler(replayEye.pitch,replayEye.yaw,0);
        }
        else if(party.playing && watch.Out)
        {
            if(watch.Versus) KillerCamera(ref pivot,ref look);
            else FollowPartner(ref pivot,ref offset,ref look);
        }
        float tremor=mode==Mode.Survive?watchView.Tremor*watchView.Tremor*(Steady?.35f:1):0;
        float impactPitch=mode==Mode.Survive?watchView.GiantPitch*(Steady?.35f:1):0;
        if(tremor>0 || impactPitch!=0)
        {
            // Heavy blows shake the head, never the aim: shots follow the yaw and pitch.
            float t=Time.time*17;
            look*=Quaternion.Euler(impactPitch+(Mathf.PerlinNoise(t,.3f)-.5f)*3.4f*tremor,
                (Mathf.PerlinNoise(.7f,t)-.5f)*2.4f*tremor,(Mathf.PerlinNoise(t,5.1f)-.5f)*3*tremor);
        }
        view.transform.SetPositionAndRotation(pivot+offset,look);
        using(Spent.Fires.Auto()) aftermath.Animate(view.transform,Time.time);
        if(map.Visible) map.Locate();
        if(enabled || menuPreview) using(Spent.Hud.Auto()) WatchHud();
    }

    string WalkPlace()
    {
        var p=transform.position;
        if(HousePaths.AtSchool(p) || p.z< -200)
        {
            p-=WatchView.SchoolRoute.Offset;
            if(p.x< -201 && p.x> -242 && p.z> -235 && p.z< -201) return "Basisschool Matthias";
            if(p.z> -210 && p.x< -141) return "Deken Schmerlingstraat";
            if(p.x< -242) return "Blauwstraat";
            return "Vloetweg";
        }
        var nearest=map.zones[0];
        foreach(var zone in map.zones)
            if(zone.Distance(p)<nearest.Distance(p)) nearest=zone;
        string place=map.At(p)?.name ?? $"{nearest.name}   ·   {nearest.Distance(p):0} m";
        if(p.x>9.25f && p.x<19.2f && p.z> -27.5f && p.z< -14.95f) place="House  /  Living room";
        if(p.x>=19.2f && p.x<27.4f && p.z> -22.25f && p.z< -13.6f) place="House  /  Kitchen";
        if(p.x>=27.4f && p.x<45.5f && p.z> -27.5f && p.z< -13.25f) place="House  /  East garden";
        return place;
    }
}
