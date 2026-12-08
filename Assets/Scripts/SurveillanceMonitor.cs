using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed class SurveillanceMonitor : MonoBehaviour
{
    [System.Serializable]
    public struct Feed
    {
        public string id, room;
        public Vector3 position, target;
        public Vector2 map;
        public bool audioOnly;

        public Feed(string id, string room, Vector3 position, Vector3 target, Vector2 map, bool audioOnly = false)
        {
            this.id = id;
            this.room = room;
            this.position = position;
            this.target = target;
            this.map = map;
            this.audioOnly = audioOnly;
        }
    }

    [SerializeField] Feed[] feeds = {
        new("1A","Show Stage",new(2,1.4f,-19),new(-.3f,.1f,-25),new(120,16)),
        new("1B","Dining Area",new(-6,1.9f,-10),new(2,-.5f,-18),new(120,64)),
        new("1C","Pirate Cove",new(4,1.5f,-10),new(8,.2f,-9.5f),new(58,114)),
        new("2A","West Hall",new(4.7f,1.8f,-3),new(4.7f,0,4),new(75,215)),
        new("2B","West Hall Corner",new(4.7f,1.8f,6),new(4.7f,0,1),new(75,264)),
        new("3","Supply Closet",new(6.7f,1.6f,-3.1f),new(8,-.4f,-4.5f),new(14,180)),
        new("4A","East Hall",new(-4.7f,1.8f,-3),new(-4.7f,0,4),new(184,215)),
        new("4B","East Hall Corner",new(-4.7f,1.8f,6),new(-4.7f,0,1),new(184,264)),
        new("5","Backstage",new(14,1.8f,5),new(10,-.4f,3),new(12,66)),
        new("6","Kitchen",new(-11,1.8f,0),new(-11,0,-2),new(239,158),true),
        new("7","Restrooms",new(-17,1.7f,-19),new(-21,0,-23),new(238,75))
    };

    Camera view;
    Vector3 officePosition;
    Quaternion officeRotation;
    float officeFov, switchTime;
    NightIntruder[] intruders = System.Array.Empty<NightIntruder>();
    string outcome;
    bool raised;
    int channel;
    static readonly Color Amber = new Color(.98f,.72f,.32f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ConnectOfficeMonitor()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnOfficeLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnOfficeLoaded;
    }

    static void OnOfficeLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.path != "Assets/Scenes/SampleScene.unity") return;
        var office = Camera.main;
        if (office && office.gameObject.scene.path == "Assets/Scenes/SampleScene.unity"
            && !office.TryGetComponent<SurveillanceMonitor>(out _))
            office.gameObject.AddComponent<SurveillanceMonitor>();
    }

    Quaternion forward;
    float pan, heading, pitch;
    OfficeDoorPanel[] panels = System.Array.Empty<OfficeDoorPanel>();
    bool CanRaiseMonitor => !lookingBehind && Mathf.Abs(Mathf.DeltaAngle(heading, 0)) <= 83f;
    bool lookingBehind;

    void SyncCursor()
    {
        Cursor.lockState = raised || outcome != null ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = raised || outcome != null;
    }

    void OnEnable() => SyncCursor();
    void OnApplicationFocus(bool focused)
    {
        if (focused && isActiveAndEnabled) SyncCursor();
    }

    void Awake()
    {
        view = GetComponent<Camera>();
        forward = transform.rotation;
        var map = GameObject.Find("FNAF1Map_Unity");
        if (map)
        {
            var parts = map.GetComponentsInChildren<Renderer>();
            var controls = new System.Collections.Generic.List<OfficeDoorPanel>();
            void Bind(string plate, string shutter)
            {
                var p = System.Array.Find(parts, r => r.name == plate);
                var d = System.Array.Find(parts, r => r.name == shutter);
                if (p && d) controls.Add(OfficeDoorPanel.Install(p, d));
            }
            Bind("Cube.052", "Cube.053");
            Bind("Cube.060", "Cube.101");
            panels = controls.ToArray();
            if (panels.Length == 2) intruders = NightIntruder.Create(panels[0], panels[1]);
        }
    }

    void LookAround(Keyboard keys)
    {
        if (keys.sKey.wasPressedThisFrame) lookingBehind = !lookingBehind;
        float direction = 0f;
        if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) direction -= 1f;
        if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) direction += 1f;
        var mouse = Mouse.current;
        var delta = mouse?.delta.ReadValue() ?? Vector2.zero;
        if (mouse != null && !lookingBehind)
        {
            var ray = view.ViewportPointToRay(new Vector3(.5f,.5f,0));
            foreach (var panel in panels)
            {
                if (!panel.Hit(ray, out bool upper)) continue;

                if (mouse.leftButton.wasPressedThisFrame) panel.Press(upper);
                break;
            }
        }
        float vertical = (keys.downArrowKey.isPressed ? 1f : 0f) - (keys.upArrowKey.isPressed ? 1f : 0f);
        pitch = Mathf.Clamp(pitch - delta.y * .13f + vertical * 75f * Time.deltaTime, -55f, 55f);
        float mouseDelta = delta.x;
        pan = Mathf.Clamp(pan + mouseDelta * .13f + direction * 95f * Time.deltaTime, -80f, 80f);
        heading = Mathf.MoveTowardsAngle(heading, (lookingBehind ? 180f : 0f) + pan, 420f * Time.deltaTime);
        transform.rotation = Quaternion.AngleAxis(heading, Vector3.up) * forward * Quaternion.Euler(pitch,0,0);
    }

    void Update()
    {
        if (outcome != null) return;
        AdvanceNight();
        if (elapsed >= NightSeconds) { FinishNight("6 AM   /   Shift complete"); return; }
        string watched = raised && !feeds[channel].audioOnly ? feeds[channel].id : null;
        foreach (var intruder in intruders)
            if (intruder.Tick(Time.unscaledDeltaTime, watched))
            {
                FinishNight(intruder.Name + " entered the office");
                return;
            }
        var keys = Keyboard.current;
        if (keys == null) return;
        if (keys.tabKey.wasPressedThisFrame || (raised && keys.escapeKey.wasPressedThisFrame)) Toggle();
        if (!raised) { LookAround(keys); return; }
        if (keys.rightArrowKey.wasPressedThisFrame) Tune((channel + 1) % feeds.Length);
        if (keys.leftArrowKey.wasPressedThisFrame) Tune((channel + feeds.Length - 1) % feeds.Length);
    }

    void FinishNight(string message)
    {
        if (raised) Lower();
        outcome = message;
        SyncCursor();
    }

    void Toggle()
    {
        if (raised) { Lower(); return; }
        if (!CanRaiseMonitor || feeds.Length == 0) return;
        officePosition = transform.position;
        officeRotation = transform.rotation;
        officeFov = view.fieldOfView;
        raised = true;
        SyncCursor();
        Tune(channel);
    }

    void Lower()
    {
        raised = false;
        SyncCursor();
        transform.SetPositionAndRotation(officePosition, officeRotation);
        view.fieldOfView = officeFov;
    }

    void OnDisable()
    {
        if (raised) Lower();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Tune(int index)
    {
        channel = index;
        var feed = feeds[index];
        transform.SetPositionAndRotation(feed.position, Quaternion.LookRotation(feed.target-feed.position));
        view.fieldOfView = 65;
        switchTime = Time.unscaledTime;
    }

    static void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    const float NightSeconds = 360f;
    float elapsed;
    float power = 100f;
    GUIStyle clockStyle, statusStyle;

    void AdvanceNight()
    {
        float step = Mathf.Min(Time.unscaledDeltaTime, NightSeconds - elapsed);
        elapsed += step;
        power = Mathf.Max(0f, power - step * (raised ? .30f : .16f));
    }

    void DrawOfficeHud(float width, float height)
    {
        clockStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
        statusStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        var panel = new Color(.025f,.044f,.052f,.93f);
        int hour = Mathf.FloorToInt(elapsed / 60f);
        Fill(new Rect(width-178,16,162,50),panel);
        GUI.Label(new Rect(width-168,20,65,42),"NIGHT 1",statusStyle);
        GUI.Label(new Rect(width-107,18,82,44),(hour == 0 ? 12 : hour)+" AM",clockStyle);
        Fill(new Rect(16,height-66,160,50),panel);
        GUI.Label(new Rect(28,height-62,142,29),"POWER   "+Mathf.CeilToInt(power)+"%",statusStyle);
        Fill(new Rect(28,height-30,136,5),new Color(.24f,.27f,.27f));
        Fill(new Rect(28,height-30,136*power/100f,5),power <= 20 ? new Color(1,.35f,.22f) : Amber);
    }

    void OnGUI()
    {
        if (outcome != null)
        {
            Fill(new Rect(0,0,Screen.width,Screen.height),Color.black);
            GUI.Box(new Rect(Screen.width/2f-145,Screen.height/2f-40,290,38),outcome);
            if (GUI.Button(new Rect(Screen.width/2f-90,Screen.height/2f+8,180,36),"Restart night"))
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
            return;
        }
        float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
        if (scale <= 0) return;
        var matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
        float w = Screen.width / scale, h = Screen.height / scale;
        if (raised)
        {
            var feed = feeds[channel];
            Fill(new Rect(0,0,w,h), feed.audioOnly ? Color.black : new Color(.04f,.13f,.12f,.24f));
            bool switching = Time.unscaledTime-switchTime < .14f;
            for (int y=0; y<h; y+=5)
                Fill(new Rect(0,y,w,1), switching ? new Color(.8f,.87f,.82f,.38f*Mathf.PerlinNoise(y,Time.unscaledTime*70)) : new Color(0,0,0,.13f));
            Fill(new Rect(20,20,238,52), new Color(.025f,.05f,.06f,.94f));
            Fill(new Rect(20,20,4,52),Amber);
            GUI.Label(new Rect(34,23,220,22),"SECURITY   /   CH "+feed.id);
            GUI.Label(new Rect(34,44,220,22),feed.room.ToUpperInvariant());
            if (feed.audioOnly) GUI.Label(new Rect(w*.38f,h*.46f,220,30),"KITCHEN   /   AUDIO ONLY");
            GUI.BeginGroup(new Rect(w-319,h-387,305,335));
            Fill(new Rect(0,0,305,335),new Color(.024f,.044f,.052f,.94f));
            GUI.Label(new Rect(12,3,130,20),"CAMERA NETWORK");
            Fill(new Rect(143,44,2,143),Color.gray);
            Fill(new Rect(37,91,224,2),Color.gray);
            Fill(new Rect(98,186,111,2),Color.gray);
            foreach (var x in new[]{98,208}) Fill(new Rect(x,186,2,92),Color.gray);
            for (int i=0;i<feeds.Length;i++)
            {
                var p=feeds[i].map;
                var old=GUI.backgroundColor;
                GUI.backgroundColor=i==channel ? Amber : Color.gray;
                if(GUI.Button(new Rect(p.x,p.y+14,48,28),feeds[i].id)) Tune(i);
                GUI.backgroundColor=old;
            }
            GUI.Label(new Rect(123,310,80,22),"OFFICE");
            GUI.EndGroup();
        }
        if (!raised)
        {
            Fill(new Rect(w*.5f-2,h*.5f-2,4,4),new Color(0,0,0,.65f));
            Fill(new Rect(w*.5f-1,h*.5f-1,2,2),Color.white);
        }
        DrawOfficeHud(w,h);
        if (raised && GUI.Button(new Rect(w/2-92,h-40,184,32),"LOWER MONITOR   [TAB]")) Lower();
        else if (!raised && CanRaiseMonitor) GUI.Box(new Rect(w/2-92,h-40,184,32),"CAMERAS   [TAB]");
        GUI.matrix=matrix;
    }
}







