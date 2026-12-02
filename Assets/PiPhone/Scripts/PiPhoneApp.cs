using UnityEngine;

namespace PiPhone
{
    /// <summary>
    /// The πPhone in a plain little room: press Play in any scene and it builds itself (camera, lights, a floor and a
    /// wall, the phone in front of you). The phone works as in the game: arrows move, Enter opens or does, Backspace
    /// goes back, up unlocks (Face ID). Here also: drag with the mouse to turn the phone round (the scroll wheel brings
    /// it nearer), D dyes it the next color, Tab puts it away and takes it out, R puts the view back.
    /// </summary>
    public sealed class PiPhoneApp : MonoBehaviour
    {
        // the dyes, in the game's order (DyeColor's colors; one dye on an undyed phone gives exactly that color)
        static readonly uint[] DYES = { Phone.DEFAULT_COLOR, 0xF9FFFE, 0xF9801D, 0xC74EBD, 0x3AB3DA, 0xFED83D, 0x80C71F, 0xF38BAA, 0x474F52,
            0x9D9D97, 0x169C9C, 0x8932B8, 0x3C44AA, 0x835432, 0x5E7C16, 0xB02E26, 0x1D1D21 };
        const float TICK = 0.05f;                                   // 20 ticks a second
        const float DISTANCE = 0.3f;                                // how far in front of you the phone is held (meters)
        public const int FLAT_LAYER = 30;                           // the flat phone: only your view sees it
        public const int SELF_LAYER = 31;                           // you: only the selfie camera sees you

        public Camera view;
        public GameObject phone;
        public Light flash;
        public RenderTexture screen, flatScreen, lensView;
        public Camera lens;
        GameObject flat;
        Material screenMat, flatMat;
        readonly Gui gui = new Gui();
        PhoneFont font;
        float tickTime, yaw, pitch, near;
        float repeatAt;
        KeyCode? held;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<PiPhoneApp>() == null) new GameObject("πPhone").AddComponent<PiPhoneApp>().Build();
        }

        /// <summary>Builds the room, the camera and the phone (once).</summary>
        public void Build()
        {
            if (phone != null) return;
            Phone.Load();
            Sfx.Init(gameObject);
            font = new PhoneFont(Resources.Load<Font>("PiPhone/phone"));
            PhoneHud.Init(font);

            view = Camera.main;
            if (view == null) view = new GameObject("Camera").AddComponent<Camera>();
            view.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            view.fieldOfView = 35;
            view.nearClipPlane = 0.01f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.05f, 0.06f, 0.08f);
            foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) l.intensity = 0.35f;
            if (FindAnyObjectByType<Light>() == null)
            {
                var sun = new GameObject("Light").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 0.35f;
                sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            }
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.2f);
            view.cullingMask = ~(1 << SELF_LAYER);
            Room();
            You();

            screen = new RenderTexture(PhoneHud.SX1 - PhoneHud.SX0, PhoneHud.SY1 - PhoneHud.SY0, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            screen.width *= 4;
            screen.height *= 4;
            screen.filterMode = FilterMode.Bilinear;
            screen.Create();
            flatScreen = new RenderTexture(PhoneHud.W * 4, PhoneHud.H * 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear };
            flatScreen.Create();

            phone = new GameObject("Phone");
            phone.transform.localScale = Vector3.one * 0.001f;      // the model is in millimeters
            phone.AddComponent<MeshFilter>().sharedMesh = PhoneModel.Load();
            screenMat = new Material(Shader.Find("PiPhone/Screen")) { mainTexture = screen };
            phone.AddComponent<MeshRenderer>().sharedMaterials = new[] { new Material(Shader.Find("PiPhone/Body")), screenMat };
            PhoneMedia.Init(this, phone);                           // its speaker

            // the flashlight: from the flash beside the lenses, out of the back (the model's camera block, made_phone_model.py)
            flash = new GameObject("Flashlight").AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.spotAngle = 70;
            flash.range = 10;
            flash.intensity = 4;
            flash.color = new Color(1, 0.96f, 0.86f);
            flash.shadows = LightShadows.Soft;
            flash.transform.SetParent(phone.transform, false);
            flash.transform.localPosition = new Vector3(5.5f, 66.9f, 6);
            flash.transform.localRotation = Quaternion.identity;
            flash.enabled = false;

            // the flat phone (Settings, View: Flat): a picture in the corner of your view, as in the game
            flat = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flat.name = "Flat phone";
            DestroyImmediate(flat.GetComponent<Collider>());
            flatMat = new Material(Shader.Find("PiPhone/Screen")) { mainTexture = flatScreen };
            flat.GetComponent<MeshRenderer>().sharedMaterial = flatMat;
            flat.transform.SetParent(view.transform, false);
            flat.layer = FLAT_LAYER;

            // the phone's camera: renders what its lens sees into the viewfinder (PhoneCamera puts it where the lens is)
            lensView = new RenderTexture((PhoneHud.SX1 - PhoneHud.SX0) * 4, (PhoneHud.SY1 - PhoneHud.SY0) * 4, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear };
            lensView.Create();
            lens = new GameObject("Phone camera").AddComponent<Camera>();
            lens.enabled = false;
            lens.nearClipPlane = 0.012f;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = view.backgroundColor;
            lens.targetTexture = lensView;
            PhoneCamera.lens = lens;
            PhoneCamera.view = lensView;
            Place(0);
        }

        static void Room()
        {
            Shader lit = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit");
            GameObject Slab(string name, Vector3 at, Vector3 size, Color color)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
                o.name = name;
                o.transform.position = at;
                o.transform.localScale = size;
                var r = o.GetComponent<MeshRenderer>();
                r.sharedMaterial = new Material(lit) { color = color };
                if (name.Contains("wall") || name == "Ceiling") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // the sun still comes in
                return o;
            }
            Slab("Floor", new Vector3(0, -0.6f, 1.5f), new Vector3(6, 0.1f, 6), new Color(0.32f, 0.27f, 0.22f));
            Slab("Wall", new Vector3(0, 0.9f, 2.2f), new Vector3(6, 3, 0.1f), new Color(0.75f, 0.76f, 0.78f));
            Slab("Table", new Vector3(0.4f, -0.25f, 1.1f), new Vector3(0.9f, 0.05f, 0.5f), new Color(0.42f, 0.25f, 0.14f));
            Slab("Back wall", new Vector3(0, 0.9f, -1.5f), new Vector3(6, 3, 0.1f), new Color(0.55f, 0.18f, 0.16f));
            Slab("Left wall", new Vector3(-3, 0.9f, 1.5f), new Vector3(0.1f, 3, 6), new Color(0.72f, 0.73f, 0.75f));
            Slab("Right wall", new Vector3(3, 0.9f, 1.5f), new Vector3(0.1f, 3, 6), new Color(0.72f, 0.73f, 0.75f));
            Slab("Ceiling", new Vector3(0, 2.4f, 1.5f), new Vector3(6, 0.1f, 6), new Color(0.85f, 0.85f, 0.86f));
            Slab("Rug", new Vector3(-0.2f, -0.548f, 1.2f), new Vector3(2.2f, 0.005f, 1.4f), new Color(0.6f, 0.12f, 0.14f));

            var lamp = new GameObject("Lamp").AddComponent<Light>();   // a warm light by the tree
            lamp.type = LightType.Point;
            lamp.color = new Color(1, 0.78f, 0.55f);
            lamp.intensity = 1.2f;
            lamp.range = 4;
            lamp.transform.position = new Vector3(-0.6f, 1.2f, 1.0f);

            // a Christmas tree in the corner, so there's something to take a picture of
            Material Mat(Color c, float glow = 0)
            {
                var m = new Material(lit) { color = c };
                if (glow > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * glow);
                }
                return m;
            }
            var tree = new GameObject("Tree").transform;
            tree.position = new Vector3(-1.2f, -0.55f, 1.95f);
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.transform.SetParent(tree, false);
            trunk.transform.localPosition = new Vector3(0, 0.1f, 0);
            trunk.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = Mat(new Color(0.35f, 0.22f, 0.12f));
            Material green = Mat(new Color(0.1f, 0.36f, 0.18f));
            float[][] tiers = { new[] { 0.2f, 0.5f, 0.6f }, new[] { 0.55f, 0.4f, 0.5f }, new[] { 0.88f, 0.29f, 0.42f } };
            foreach (float[] t in tiers)
            {
                var cone = new GameObject("Branches");
                cone.transform.SetParent(tree, false);
                cone.transform.localPosition = new Vector3(0, t[0], 0);
                cone.AddComponent<MeshFilter>().sharedMesh = Cone(t[1], t[2], 24);
                cone.AddComponent<MeshRenderer>().sharedMaterial = green;
            }
            Color[] bright = { new Color(0.9f, 0.15f, 0.15f), new Color(0.95f, 0.75f, 0.2f), new Color(0.2f, 0.45f, 0.95f), new Color(0.85f, 0.85f, 0.9f) };
            var rng = new JavaRandom(1225);
            for (int i = 0; i < 26; i++)
            {
                float h = 0.25f + rng.NextFloat() * 0.85f, r = Mathf.Lerp(0.48f, 0.05f, (h - 0.2f) / 1.1f) * 0.92f, a = rng.NextFloat() * Mathf.PI * 2;
                var bauble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bauble.transform.SetParent(tree, false);
                bauble.transform.localPosition = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                bauble.transform.localScale = Vector3.one * 0.05f;
                bauble.GetComponent<MeshRenderer>().sharedMaterial = Mat(bright[i % bright.Length], 0.6f);
            }
            var star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            star.transform.SetParent(tree, false);
            star.transform.localPosition = new Vector3(0, 1.32f, 0);
            star.transform.localScale = Vector3.one * 0.09f;
            star.GetComponent<MeshRenderer>().sharedMaterial = Mat(new Color(1, 0.85f, 0.3f), 2.5f);
            for (int i = 0; i < 4; i++)                             // presents under it
            {
                var box = Slab("Present", tree.position + new Vector3(0.35f + i * 0.17f - (i > 1 ? 0.5f : 0), 0.07f + (i % 2) * 0.02f, -0.35f + (i > 1 ? 0.2f : 0)),
                    Vector3.one * (0.14f + (i % 2) * 0.05f), bright[i]);
                box.transform.rotation = Quaternion.Euler(0, i * 23, 0);
            }
            for (int i = 0; i < 25; i++)                            // lights along the top of the wall
            {
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "Light bulb";
                float x = -2.6f + i * 0.217f;
                bulb.transform.position = new Vector3(x, 1.3f - Mathf.Abs(Mathf.Sin(i * 0.65f)) * 0.12f, 2.13f);
                bulb.transform.localScale = Vector3.one * 0.035f;
                bulb.GetComponent<MeshRenderer>().sharedMaterial = Mat(bright[i % 3], 3);
            }
        }

        /// <summary>A cone, radius r at its foot, tall h, standing on its foot (for the tree).</summary>
        static Mesh Cone(float r, float h, int sides)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                int k = v.Count;
                v.Add(new Vector3(0, h, 0));
                v.Add(new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r));
                v.Add(new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r));
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
                k = v.Count;
                v.Add(Vector3.zero);
                v.Add(new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r));
                v.Add(new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r));
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>You, where your view is: a head in a Santa hat and a sweater, seen only by the selfie camera.</summary>
        static void You()
        {
            Shader lit = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit");
            var you = new GameObject("You").transform;
            void Part(PrimitiveType type, Vector3 at, Vector3 size, Color color)
            {
                var o = GameObject.CreatePrimitive(type);
                DestroyImmediate(o.GetComponent<Collider>());
                o.layer = SELF_LAYER;
                o.transform.SetParent(you, false);
                o.transform.localPosition = at;
                o.transform.localScale = size;
                var r = o.GetComponent<MeshRenderer>();
                r.sharedMaterial = new Material(lit) { color = color };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Color skin = new Color(0.93f, 0.74f, 0.6f), dark = new Color(0.08f, 0.06f, 0.06f), white = new Color(0.95f, 0.95f, 0.95f);
            Part(PrimitiveType.Sphere, new Vector3(0, -0.03f, -0.05f), new Vector3(0.19f, 0.22f, 0.2f), skin);
            Part(PrimitiveType.Sphere, new Vector3(-0.036f, -0.025f, 0.043f), Vector3.one * 0.024f, dark);
            Part(PrimitiveType.Sphere, new Vector3(0.036f, -0.025f, 0.043f), Vector3.one * 0.024f, dark);
            Part(PrimitiveType.Sphere, new Vector3(0, -0.05f, 0.05f), new Vector3(0.03f, 0.028f, 0.03f), new Color(0.9f, 0.6f, 0.5f));
            Part(PrimitiveType.Cube, new Vector3(0, -0.085f, 0.037f), new Vector3(0.045f, 0.008f, 0.01f), new Color(0.55f, 0.15f, 0.15f));
            Part(PrimitiveType.Sphere, new Vector3(0, 0.05f, -0.06f), new Vector3(0.2f, 0.13f, 0.21f), new Color(0.78f, 0.1f, 0.12f));
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.03f, -0.055f), new Vector3(0.205f, 0.014f, 0.215f), white);
            Part(PrimitiveType.Sphere, new Vector3(0.05f, 0.12f, -0.1f), Vector3.one * 0.05f, white);
            Part(PrimitiveType.Cylinder, new Vector3(0, -0.17f, -0.06f), new Vector3(0.08f, 0.04f, 0.08f), skin);
            Part(PrimitiveType.Capsule, new Vector3(0, -0.42f, -0.08f), new Vector3(0.38f, 0.24f, 0.24f), new Color(0.12f, 0.42f, 0.22f));
        }


        void Update()
        {
            if (phone == null) Build();
            Keys();
            tickTime += Time.deltaTime;
            int steps = 0;
            while (tickTime >= TICK && steps++ < 10)
            {
                tickTime -= TICK;
                Phone.Tick();
            }
            if (tickTime >= TICK) tickTime = 0;
            Place(tickTime / TICK);
            RenderScreen(tickTime / TICK);
        }

        /// <summary>Draws the phone's screen (and the flat phone) into their textures.</summary>
        public void RenderScreen(float partial)
        {
            PhoneModel.Dye(Phone.color);
            if (Phone.open == App.CAMERA && !Phone.away && !PhoneLock.Showing && !PhoneCall.Showing)
            {
                PhoneCamera.Aim(phone.transform);
                lens.Render();
            }
            gui.Begin(screen, PhoneHud.SX0, PhoneHud.SX1, PhoneHud.SY0, PhoneHud.SY1);
            PhoneHud.Screen(gui, partial);
            gui.End();
            if (Phone.view == View.FLAT)
            {
                gui.Begin(flatScreen, 0, PhoneHud.W, 0, PhoneHud.H);
                PhoneHud.Flat(gui, screen, Phone.color);
                gui.End();
            }
            flash.enabled = PhoneFlashlight.Lit && !Phone.away && Phone.view == View.HAND;
        }

        /// <summary>Where the phone is: in front of you (turned as you drag it), or down out of view when put away.</summary>
        public void Place(float partial)
        {
            float outNow = Mathf.Lerp(Phone.outBefore, Phone.outNow, partial);
            outNow = 1 - (1 - outNow) * (1 - outNow);
            float raise = PhoneLock.Raise(partial);
            bool hand = Phone.view == View.HAND;
            phone.SetActive(hand);
            phone.transform.localPosition = view.transform.TransformPoint(new Vector3(0, -(1 - outNow) * 0.25f, DISTANCE - near - raise * 0.06f));
            phone.transform.rotation = view.transform.rotation * Quaternion.Euler(pitch, yaw, 0);
            Vector3 back = phone.transform.forward;                 // the way the phone points, for Maps and Find My
            if (new Vector2(back.x, back.z).sqrMagnitude > 0.01f) Bearing.heading = Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg;
            // the flat phone: as tall as 56% of the view, at its lower right, sliding up as it comes out (PhoneHud.render)
            flat.SetActive(!hand);
            float d = 0.1f, tall = 2 * d * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad), wide = tall * view.aspect;
            float h = tall * 0.56f, w = h * PhoneHud.W / PhoneHud.H, margin = tall * 0.02f;
            flat.transform.localScale = new Vector3(w, h, 1);
            flat.transform.localPosition = new Vector3(wide / 2 - margin - w / 2, -tall / 2 + h / 2 + margin - (1 - outNow) * (h + margin), d);
            flat.transform.localRotation = Quaternion.identity;
        }

        // ---- keys and the mouse ----

        static readonly KeyCode[] REPEATING = { KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Backspace };

        void Keys()
        {
            bool typing = PhoneJollyWord.typingNow;
            foreach (KeyCode k in REPEATING)
            {
                if (Input.GetKeyDown(k))
                {
                    held = k;
                    repeatAt = Time.unscaledTime + 0.5f;
                    Press(k, false);
                }
            }
            if (held != null && Input.GetKey(held.Value) && Time.unscaledTime >= repeatAt)
            {
                repeatAt = Time.unscaledTime + 0.033f;
                Press(held.Value, true);
            }
            if (held != null && !Input.GetKey(held.Value)) held = null;
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (typing)
            {
                PhoneJollyWord.TypeKeys(Input.inputString, false, Input.GetKey(KeyCode.Backspace), enter, Input.GetKeyDown(KeyCode.Escape));
                return;                                             // letters are the guess's, not shortcuts
            }
            if (PhoneTyping.active)                                 // writing a text: the letters are the text's
            {
                bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                string chars = ctrl ? "" : Input.inputString;
                string paste = ctrl && Input.GetKeyDown(KeyCode.V) ? GUIUtility.systemCopyBuffer : null;
                PhoneTyping.Keys(chars, false, enter, Input.GetKeyDown(KeyCode.Escape), Input.GetKeyDown(KeyCode.Tab), paste);
                return;
            }
            if (enter) Phone.Press(Phone.Key.SELECT, false);
            if (Phone.open == App.YAP && !Phone.away && !PhoneLock.locked && !PhoneCall.Showing)   // The Dig: = and - vote
            {
                if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) PhoneYap.Vote(1);
                if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) PhoneYap.Vote(-1);
            }
            if (Input.GetKeyDown(KeyCode.Tab)) Phone.PutAway();
            if (Input.GetKeyDown(KeyCode.D))
            {
                int i = System.Array.IndexOf(DYES, Phone.color & 0xFFFFFF);
                Phone.color = 0xFF000000 | DYES[(i + 1) % DYES.Length];
                Phone.Save();
            }
            if (Input.GetKeyDown(KeyCode.R)) yaw = pitch = near = 0;
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1))
            {
                yaw -= Input.GetAxis("Mouse X") * 4;
                pitch = Mathf.Clamp(pitch + Input.GetAxis("Mouse Y") * 4, -80, 80);
            }
            near = Mathf.Clamp(near + Input.GetAxis("Mouse ScrollWheel") * 0.2f, -0.3f, 0.15f);
        }

        void Press(KeyCode k, bool repeat)
        {
            if (PhoneJollyWord.typingNow)
            {
                if (k == KeyCode.Backspace) PhoneJollyWord.TypeKeys("", true, true, false, false);
                return;
            }
            if (PhoneTyping.active)
            {
                if (k == KeyCode.Backspace) PhoneTyping.Keys("", true, false, false, false, null);
                return;
            }
            switch (k)
            {
                case KeyCode.UpArrow: Phone.Press(Phone.Key.UP, repeat); break;
                case KeyCode.DownArrow: Phone.Press(Phone.Key.DOWN, repeat); break;
                case KeyCode.LeftArrow: Phone.Press(Phone.Key.LEFT, repeat); break;
                case KeyCode.RightArrow: Phone.Press(Phone.Key.RIGHT, repeat); break;
                case KeyCode.Backspace: Phone.Press(Phone.Key.BACK, repeat); break;
            }
        }

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            style.normal.textColor = new Color(1, 1, 1, 0.55f);
            string banner = Phone.away ? PhoneCall.BannerLine() : null;  // a call with the phone away: a banner at the top
            if (banner != null)
            {
                var top = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
                top.normal.textColor = Color.white;
                GUI.Box(new Rect(Screen.width / 2f - 170, 10, 340, 34), "☎  " + banner + (PhoneCall.state == PhoneCall.RINGING ? "   (Tab to answer)" : ""), top);
            }
            string help = PhoneJollyWord.typingNow
                ? "Typing: letters, Backspace, Enter guesses, Esc stops"
                : PhoneTyping.active ? "Writing: type, Backspace, Enter sends, Esc cancels, Tab fills in a name after @, Ctrl+V pastes"
                : Phone.open == App.YAP ? "Arrows move · Enter opens · Backspace back · = and - vote · drag to turn · Tab put away"
                : "Arrows move · Enter opens · Backspace back · ↑ unlocks · drag to turn · scroll nearer · D dye · Tab put away · R reset";
            GUI.Label(new Rect(12, Screen.height - 28, Screen.width - 24, 24), help, style);
        }
    }
}
