using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PiPhone.EditorTools
{
    /// <summary>
    /// The phone's pictures are taken as they are: the game's colors, unconverted (the screen is drawn in the game's
    /// colors and only turned to the display's at the end), smooth, no mipmaps, no compression.
    /// </summary>
    sealed class PiPhoneTextures : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith("Assets/PiPhone/Resources/PiPhone")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = false;
            t.mipmapEnabled = false;
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.alphaIsTransparency = true;
            t.npotScale = TextureImporterNPOTScale.None;
        }
    }

    /// <summary>
    /// Setting the project up, and pictures of the phone without pressing Play (run from the command line:
    /// Unity -batchmode -projectPath . -executeMethod PiPhone.EditorTools.PiPhoneSetup.Shots -quit). The pictures go
    /// to Shots/ in the project folder.
    /// </summary>
    public static class PiPhoneSetup
    {
        const string SCENE = "Assets/PiPhone/PiPhone.unity";

        [MenuItem("πPhone/Set up the scene")]
        public static void Setup()
        {
            AssetDatabase.ImportAsset("Assets/PiPhone/Resources/PiPhone", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            if (!File.Exists(SCENE))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, SCENE);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SCENE, true) };
            KeepShaders();
            AssetDatabase.SaveAssets();
        }

        const string KEEP = "Assets/PiPhone/Resources/PiPhone/Shaders";

        /// <summary>
        /// The code finds its shaders by name (Shader.Find), and a build only has the shaders something in it uses: a
        /// material for each in Resources keeps them in (without it, a build shows a pink room and no phone).
        /// </summary>
        static void KeepShaders()
        {
            Directory.CreateDirectory(KEEP);
            foreach (string name in new[] { "PiPhone/Gui", "PiPhone/Screen", "PiPhone/Body", "Standard" })
            {
                string path = KEEP + "/" + name.Replace('/', '_') + ".mat";
                if (File.Exists(path)) continue;
                Shader shader = Shader.Find(name);
                if (shader == null) Debug.LogWarning("πPhone: no shader " + name);
                else AssetDatabase.CreateAsset(new Material(shader), path);
            }
        }

        public static void Shots()
        {
            Setup();
            EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            var app = new GameObject("πPhone").AddComponent<PiPhoneApp>();
            app.Build();
            Directory.CreateDirectory("Shots");
            Phone.wallpaper = 0;
            PhoneHud.Toast(null);
            Phone.view = View.HAND;

            void Ticks(int n)
            {
                for (int i = 0; i < n; i++) Phone.Tick();
            }
            void Wait() => System.Threading.Thread.Sleep(320);       // past the screens' 220 ms changes
            void Shot(string name)
            {
                app.Place(1);
                app.RenderScreen(1);
                Wait();
                app.RenderScreen(1);
                Save(app.screen, "Shots/" + name + "_screen.png");
                Photo(app.view, "Shots/" + name + ".png");
            }

            World.dayTime = 6000;                                   // noon
            Shot("1_lock");
            Phone.Press(Phone.Key.UP, false);
            Ticks(PhoneLock.FACE + PhoneLock.UNLOCK + 3);
            Shot("2_home");
            foreach (App a in new[] { App.CLOCK, App.WEATHER, App.SETTINGS, App.FLASHLIGHT, App.GUIDE, App.WORD, App.FLAPPY })
            {
                Phone.home = (int)a;
                Phone.Press(Phone.Key.SELECT, false);
                if (a == App.FLASHLIGHT) Phone.Press(Phone.Key.SELECT, false);
                PhoneJollyWord.typingNow = false;
                Shot("3_" + a.ToString().ToLowerInvariant());
                if (a == App.FLASHLIGHT) Phone.Press(Phone.Key.SELECT, false);
                Phone.Press(Phone.Key.BACK, false);
            }
            // Texts: a text comes in (the red dot), the list, the conversation, writing, New Message
            PhoneTexts.Receive(Contacts.Named("Holly"), "omg the snow is SO good today");
            Phone.home = (int)App.TEXTS;
            Shot("8a_home_unread");
            Phone.Press(Phone.Key.SELECT, false);
            Shot("8b_texts");
            Phone.Press(Phone.Key.SELECT, false);
            Shot("8c_texts_holly");
            Phone.Press(Phone.Key.SELECT, false);
            PhoneTyping.Keys("on my way, tell @No", false, false, false, false, null);
            Shot("8d_typing");
            PhoneTyping.Keys("", false, false, false, true, null);
            PhoneTyping.Keys("", false, true, false, false, null);
            Shot("8e_sent");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.RIGHT, false);
            Shot("8f_new_message");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.BACK, false);
            // the Phone app, a call going out, on it, adding someone, behind, coming in
            Phone.home = (int)App.PHONE;
            Phone.Press(Phone.Key.SELECT, false);
            Shot("9a_phone");
            Phone.Press(Phone.Key.SELECT, false);
            Shot("9b_calling");
            System.Threading.Thread.Sleep(7000);
            Ticks(2);
            Shot("9c_call");
            Phone.Press(Phone.Key.RIGHT, false);
            Shot("9d_add");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.DOWN, false);
            Phone.Press(Phone.Key.BACK, false);
            Shot("9e_behind");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.BACK, false);
            PhoneCall.Incoming(Contacts.Named("Noel"));
            Shot("9f_incoming");
            Phone.Press(Phone.Key.BACK, false);
            // the Camera: the viewfinder, a photo taken ("send to #general?"), the selfie camera; Photos; the photo as wallpaper
            Phone.home = (int)App.CAMERA;
            Phone.Press(Phone.Key.SELECT, false);
            Shot("10a_camera");
            Phone.Press(Phone.Key.SELECT, false);
            Shot("10b_taken");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.UP, false);
            Shot("10c_selfie");
            Phone.Press(Phone.Key.SELECT, false);
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.BACK, false);
            Phone.home = (int)App.PHOTOS;
            Phone.Press(Phone.Key.SELECT, false);
            Shot("10d_photos");
            Phone.Press(Phone.Key.RIGHT, false);
            Phone.Press(Phone.Key.SELECT, false);
            Shot("10e_photos_send");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.UP, false);
            Phone.Press(Phone.Key.BACK, false);
            Shot("10f_wallpaper");
            Phone.wallpaper = 0;
            PhoneHud.Toast(null);
            // Maps, zoomed out, with friends sharing; Find My: People, a person's page, Devices
            PhoneFindMy.sharing = true;
            Phone.home = (int)App.MAPS;
            Phone.Press(Phone.Key.SELECT, false);
            Shot("11a_maps");
            Phone.Press(Phone.Key.RIGHT, false);
            Shot("11b_maps_out");
            Phone.Press(Phone.Key.LEFT, false);
            Phone.Press(Phone.Key.LEFT, false);
            Shot("11c_maps_in");
            Phone.Press(Phone.Key.RIGHT, false);
            Phone.Press(Phone.Key.BACK, false);
            Phone.home = (int)App.FIND_MY;
            Phone.Press(Phone.Key.SELECT, false);
            Phone.Press(Phone.Key.DOWN, false);
            Phone.Press(Phone.Key.DOWN, false);
            Shot("11d_findmy");
            Phone.Press(Phone.Key.SELECT, false);
            Shot("11e_findmy_holly");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.RIGHT, false);
            Shot("11f_findmy_devices");
            Phone.Press(Phone.Key.RIGHT, false);
            Phone.Press(Phone.Key.BACK, false);
            PhoneFindMy.sharing = false;
            // Discord: #general, a photo sent; The Dig: the splash, the board, a thread, your post
            Phone.home = (int)App.DISCORD;
            Phone.Press(Phone.Key.SELECT, false);
            Shot("12a_discord");
            Phone.Press(Phone.Key.LEFT, false);
            Phone.Press(Phone.Key.SELECT, false);
            Phone.Press(Phone.Key.SELECT, false);
            Shot("12b_discord_photo");
            Phone.Press(Phone.Key.BACK, false);
            Phone.home = (int)App.YAP;
            Phone.Press(Phone.Key.SELECT, false);
            Ticks(12);
            Shot("13a_dig_splash");
            Ticks(20);
            Shot("13b_dig");
            PhoneYap.Vote(1);
            Phone.Press(Phone.Key.SELECT, false);
            Phone.Press(Phone.Key.DOWN, false);
            Shot("13c_dig_thread");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.RIGHT, false);
            PhoneTyping.Keys("does anyone else hear bells at night", false, true, false, false, null);
            Phone.Press(Phone.Key.SELECT, false);
            Shot("13d_dig_mine");
            Phone.Press(Phone.Key.BACK, false);
            Phone.Press(Phone.Key.BACK, false);
            // Media: nothing on, then a carol playing
            Phone.home = (int)App.MEDIA;
            Phone.Press(Phone.Key.SELECT, false);
            Shot("14a_media");
            Phone.Press(Phone.Key.SELECT, false);
            Shot("14b_media_playing");
            Phone.Press(Phone.Key.LEFT, false);
            Phone.Press(Phone.Key.BACK, false);
            // locked, with a text waiting
            PhoneTexts.Receive(Contacts.Named("Ivy"), "you around? the snowman is done!!");
            PhoneLock.locked = true;
            Shot("1b_lock_note");
            Phone.Press(Phone.Key.UP, false);
            Ticks(PhoneLock.FACE + PhoneLock.UNLOCK + 3);
            Phone.home = 12;                                        // page 2
            Shot("4_page2");
            app.phone.transform.rotation = app.view.transform.rotation * Quaternion.Euler(10, 200, 0);
            Photo(app.view, "Shots/5_back.png");
            Phone.color = 0xFFB02E26;                               // dyed red
            app.RenderScreen(1);
            app.phone.transform.rotation = app.view.transform.rotation * Quaternion.Euler(-12, 30, 0);
            Photo(app.view, "Shots/6_red_turned.png");
            Phone.color = 0xFF000000 | Phone.DEFAULT_COLOR;
            Phone.view = View.FLAT;
            Shot("7_flat");
            Phone.view = View.HAND;
            Debug.Log("πPhone: pictures in " + Path.GetFullPath("Shots"));
        }

        /// <summary>
        /// A Windows build, in Builds/Windows (from the menu, or Unity -batchmode -projectPath . -executeMethod
        /// PiPhone.EditorTools.PiPhoneSetup.BuildWindows -quit). It opens in a 1280 by 800 window you can resize.
        /// </summary>
        [MenuItem("πPhone/Build for Windows")]
        public static void BuildWindows()
        {
            Setup();
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.resizableWindow = true;
            string name = PlayerSettings.productName;
            PlayerSettings.productName = "PiPhone";                 // the app's name, whatever this copy of the project is called
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { SCENE },
                    locationPathName = "Builds/Windows/PiPhone.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None,
                });
                Debug.Log("πPhone build: " + report.summary.result + ", " + report.summary.totalSize / 1024 / 1024 + " MB, in " + Path.GetFullPath("Builds/Windows"));
                if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
            }
            finally
            {
                PlayerSettings.productName = name;
            }
        }

        static void Save(RenderTexture rt, string path)
        {
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static void Photo(Camera cam, string path)
        {
            var rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = 1280f / 800f;
            cam.Render();
            cam.targetTexture = null;
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
        }
    }
}
