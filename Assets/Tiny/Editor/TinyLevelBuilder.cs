using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Builds the "Tiny" test level: a side-on walk through a giant garden shed.
    /// Menu: Tiny/Build Test Level. Uses Poly Haven props from Assets/Tiny/Art/PolyHaven
    /// when present (Tools/fetch_polyhaven.py), plain blocks otherwise.
    ///
    /// Layout (x = progress, y = up, z = depth; the player lives on z = 0, 1 unit ≈ 10 cm):
    ///   spawn → push the rusty can to the cardboard box → climb → push the screwdriver
    ///   over the gap → cross onto the tool chest → drop down → walk to the light.
    /// </summary>
    public static class TinyLevelBuilder
    {
        const string Art = "Assets/Tiny/Art/PolyHaven";
        const string MatDir = "Assets/Tiny/Materials";
        const string ScenePath = "Assets/Tiny/Scenes/TinyTestLevel.unity";

        // Level numbers (units).
        const float BoxX0 = 12f, BoxX1 = 17.6f, PlatformTop = 2f;
        const float ChestX0 = 21.4f, ChestX1 = 27f;
        const float PlankLength = 4.3f, PlankThick = 0.35f;
        const float LevelEnd = 46f;
        const float DoorX0 = 43.3f, DoorGap = 1.25f;   // player is 1.0 tall, spider ~2

        internal static Material _floor, _wall, _hero, _eyes, _block, _rust, _glow, _outside, _spider, _spiderEyes, _thread,
                        _bulbOn, _bulbOff, _button;

        [MenuItem("Tiny/Build Test Level")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        // Build, then render the camera at key spots of the level into Builds/TinyShots/*.png.
        // Command line: Unity -projectPath . -executeMethod Tiny.EditorTools.TinyLevelBuilder.BuildAndCapture
        public static void BuildAndCapture()
        {
            try
            {
                Build();
                var cam = Camera.main;
                var follow = cam.GetComponent<Tiny.TinyCamera>();
                var spots = new (string name, float x, float y)[]
                {
                    ("1_start", 2f, 0f), ("2_can", 9f, 0f), ("3_box_top", 15f, PlatformTop),
                    ("4_bridge_gap", 19.5f, PlatformTop), ("5_gnome_chest", 24f, PlatformTop), ("6_door", 41f, 0f),
                };
                System.IO.Directory.CreateDirectory("Builds/TinyShots");
                foreach (var s in spots)
                {
                    cam.transform.position = new Vector3(s.x, s.y, 0f) + follow.Offset;
                    Capture(cam, 1280, 720, $"Builds/TinyShots/{s.name}.png");
                }
                // A close look at the spider, posed on the floor for the shot only.
                var spider = Object.FindAnyObjectByType<Tiny.TinySpider>();
                var hidden = spider.transform.position;
                spider.transform.position = new Vector3(33f, 1f, 0f);
                cam.transform.position = new Vector3(34.5f, 0f, 0f) + follow.Offset * 0.6f;
                Capture(cam, 1280, 720, "Builds/TinyShots/7_spider.png");
                spider.transform.position = hidden;
                // Leave the camera where the game starts.
                follow.SnapTo();
                EditorSceneManager.SaveOpenScenes();
                System.IO.File.WriteAllText("Builds/TinyShots/status.txt", "ok");
            }
            catch (System.Exception e)
            {
                System.IO.Directory.CreateDirectory("Builds/TinyShots");
                System.IO.File.WriteAllText("Builds/TinyShots/status.txt", "error: " + e);
                Debug.LogException(e);
            }
        }

        // Build + screenshots, then play the level with the automated play-test bot.
        // Command line: Unity -projectPath . -executeMethod Tiny.EditorTools.TinyLevelBuilder.BuildAndPlayTest
        public static void BuildAndPlayTest()
        {
            BuildAndCapture();
            System.IO.File.WriteAllText("Builds/TinyShots/autopilot.flag", "1");
            EditorApplication.isPlaying = true;
        }

        internal static void Capture(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
        }

        public static void Build()
        {
            AssetDatabase.Refresh();
            CreateMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var env = new GameObject("Environment").transform;
            var props = new GameObject("Props").transform;
            var logic = new GameObject("Logic").transform;

            // ---------- atmosphere ----------
            var fogColor = new Color(0.035f, 0.04f, 0.06f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.07f, 0.08f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.028f;
            RenderSettings.fogColor = fogColor;
            RenderSettings.reflectionIntensity = 0.12f;   // no skybox: stop reflecting the default bright sky

            var moon = NewLight("Moonlight", LightType.Directional, env, new Color(0.55f, 0.65f, 1f), 0.35f);
            moon.transform.rotation = Quaternion.Euler(38f, -25f, 0f);
            moon.shadows = LightShadows.Soft;

            // ---------- floor, pit, walls ----------
            // The floor runs well past the camera so its front edge never shows.
            Block("Floor_A", env, new Vector3(-8f, -1f, -14f), new Vector3(BoxX1, 0f, 6f), _floor);
            Block("Floor_B", env, new Vector3(ChestX0, -1f, -14f), new Vector3(LevelEnd + 4f, 0f, 6f), _floor);
            Block("BackWall", env, new Vector3(-10f, -8f, 6f), new Vector3(LevelEnd + 6f, 22f, 7f), _wall);
            Block("Pit_WallL", env, new Vector3(BoxX1 - 0.4f, -8f, -14f), new Vector3(BoxX1, -1f, 6f), _wall);
            Block("Pit_WallR", env, new Vector3(ChestX0, -8f, -14f), new Vector3(ChestX0 + 0.4f, -1f, 6f), _wall);
            Block("StartWall", env, new Vector3(-9f, 0f, -14f), new Vector3(-8f, 12f, 6f), _wall);

            // ---------- platforms (real props stretched over exact colliders) ----------
            Platform("CardboardBox", "cardboard_box_01", props,
                new Bounds(new Vector3((BoxX0 + BoxX1) / 2f, PlatformTop / 2f, 0.3f), new Vector3(BoxX1 - BoxX0, PlatformTop, 3.4f)));
            Platform("ToolChest", "metal_tool_chest", props,
                new Bounds(new Vector3((ChestX0 + ChestX1) / 2f, PlatformTop / 2f, 0.3f), new Vector3(ChestX1 - ChestX0, PlatformTop, 3.4f)));

            // ---------- puzzle 1: push the can to the box ----------
            var can = new GameObject("RustyCan_Pushable");
            can.transform.SetParent(props);
            can.transform.position = new Vector3(6.5f, 0f, 0f);
            var canRb = can.AddComponent<Rigidbody>();
            canRb.isKinematic = true;
            canRb.interpolation = RigidbodyInterpolation.Interpolate;
            can.AddComponent<Tiny.Pushable>();
            var canCol = can.AddComponent<BoxCollider>();
            canCol.center = new Vector3(0f, 0.5f, 0f);
            canCol.size = new Vector3(0.9f, 1f, 0.9f);
            can.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = BoxX0 + 0.5f;
            FitVisual("can_rusted", can.transform, new Bounds(new Vector3(6.5f, 0.5f, 0f), new Vector3(0.9f, 1f, 0.9f)), false, -1, _rust);

            // ---------- puzzle 2: topple the screwdriver into a bridge ----------
            var plank = new GameObject("Screwdriver_Bridge");
            plank.transform.SetParent(props);
            plank.transform.position = new Vector3(BoxX1 - 0.35f, PlatformTop - PlankThick / 2f, 0f);
            var plankRb = plank.AddComponent<Rigidbody>();
            plankRb.isKinematic = true;
            var plankCol = plank.AddComponent<BoxCollider>();
            plankCol.center = new Vector3(0f, PlankLength / 2f, 0f);
            plankCol.size = new Vector3(PlankThick, PlankLength, 0.9f);
            plank.AddComponent<Tiny.TopplePlank>();
            plank.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = ChestX0 - 1f;   // once crossed, stays down
            FitVisual("flathead_screwdriver", plank.transform,
                new Bounds(plank.transform.position + Vector3.up * PlankLength / 2f, new Vector3(PlankThick * 1.6f, PlankLength, 0.9f)),
                true, 1, _block);

            // ---------- decoration (no colliders unless noted) ----------
            Decor("steel_frame_shelves_01", props, new Vector3(3f, 0f, 3.9f), 15f, 0f);
            Decor("desk_lamp_arm_01", props, new Vector3(15.6f, PlatformTop, 1.4f), 4.5f, 200f);
            // A giant gnome looming behind the tool chest.
            Decor("garden_gnome", props, new Vector3(25.5f, 0f, 4f), 7f, 160f);
            Decor("spray_paint_bottles", props, new Vector3(31f, 0f, 2f), 2.4f, 20f);
            Decor("watering_can_metal_01", props, new Vector3(36f, 0f, 2.8f), 3.2f, -30f);
            // A hammer lying across the path: a small hop.
            var hammer = Decor("wooden_hammer_01", props, new Vector3(30f, 0f, 0f), 0.6f, 0f, alignLongestTo: 0, maxLength: 3f);
            AddBoundsCollider(hammer, 1.0f);
            // A fallen can mid-chase: a second hurdle.
            var hurdle = Decor("can_rusted", props, new Vector3(36f, 0f, 0f), 0.8f, 0f, alignLongestTo: 0, maxLength: 1.5f);
            hurdle.name = "FallenCan_Hurdle";
            AddBoundsCollider(hurdle, 1.0f);

            // ---------- lights ----------
            var lamp = NewLight("LampLight", LightType.Spot, env, new Color(1f, 0.78f, 0.5f), 70f);
            lamp.transform.position = new Vector3(13.8f, PlatformTop + 4.6f, 0.6f);
            lamp.transform.rotation = Quaternion.LookRotation(new Vector3(8.5f, 0f, 0f) - lamp.transform.position);
            // No shadows: the light sits inside the lamp's shade, which would block it.
            lamp.range = 16f; lamp.spotAngle = 75f; lamp.shadows = LightShadows.None;

            var flicker = NewLight("FlickerBulb", LightType.Point, env, new Color(0.7f, 0.85f, 1f), 18f);
            flicker.transform.position = new Vector3(24f, 5f, -0.5f);
            flicker.range = 8f;
            var flick = flicker.gameObject.AddComponent<Tiny.LightFlicker>();
            var buzz = flicker.gameObject.AddComponent<AudioSource>();
            buzz.clip = Clip("buzz_loop");
            buzz.loop = true; buzz.playOnAwake = true; buzz.volume = 0.25f;
            buzz.spatialBlend = 1f; buzz.rolloffMode = AudioRolloffMode.Linear;
            buzz.minDistance = 2f; buzz.maxDistance = 14f;
            flick.Buzz = buzz;

            // The way out: a door with a gap underneath - big enough for you, not for the spider.
            Block("Door", env, new Vector3(DoorX0, DoorGap, -2f), new Vector3(DoorX0 + 1f, 14f, 6f), _wall);
            var crack = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crack.name = "DoorGapGlow";
            Object.DestroyImmediate(crack.GetComponent<Collider>());
            crack.transform.SetParent(env);
            crack.transform.position = new Vector3(DoorX0 + 0.5f, DoorGap - 0.02f, 0.5f);
            crack.transform.localScale = new Vector3(1.02f, 0.04f, 4f);
            crack.GetComponent<Renderer>().sharedMaterial = _glow;
            var outside = GameObject.CreatePrimitive(PrimitiveType.Cube);
            outside.name = "OutsideLight";
            Object.DestroyImmediate(outside.GetComponent<Collider>());
            outside.transform.SetParent(env);
            outside.transform.position = new Vector3(DoorX0 + 3f, 0.01f, 0f);
            outside.transform.localScale = new Vector3(4f, 0.02f, 4f);
            outside.GetComponent<Renderer>().sharedMaterial = _outside;
            var door = NewLight("DoorLight", LightType.Spot, env, new Color(1f, 0.85f, 0.6f), 90f);
            door.transform.position = new Vector3(DoorX0 + 4f, 0.7f, 0f);
            door.transform.rotation = Quaternion.LookRotation(new Vector3(DoorX0 - 6f, 0f, 0f) - door.transform.position);
            door.range = 13f; door.spotAngle = 80f;
            var doorZone = door.gameObject.AddComponent<Tiny.LightZone>();
            doorZone.MinX = DoorX0 - 2.7f; doorZone.MaxX = LevelEnd + 4f; doorZone.FullIntensity = door.intensity;

            BuildLightSwitch(env, props);

            // ---------- player ----------
            var player = BuildPlayer(new Vector3(0f, 0.05f, 0f));

            // ---------- camera ----------
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogColor;
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
            var follow = camGo.AddComponent<Tiny.TinyCamera>();
            follow.Target = player;
            follow.MinX = 2f; follow.MaxX = 44f;
            camGo.transform.position = player.transform.position + follow.Offset;

            // ---------- logic: checkpoints, death, end ----------
            var spawn = new GameObject("Spawn").transform;
            spawn.SetParent(logic);
            spawn.position = player.transform.position;
            Zone("Checkpoint_Box", logic, Tiny.ZoneKind.Checkpoint,
                new Vector3(13.2f, PlatformTop + 1f, 0f), new Vector3(2f, 2f, 2f), new Vector3(13f, PlatformTop + 0.05f, 0f));
            Zone("Checkpoint_Chest", logic, Tiny.ZoneKind.Checkpoint,
                new Vector3(23f, PlatformTop + 1f, 0f), new Vector3(2f, 2f, 2f), new Vector3(23f, PlatformTop + 0.05f, 0f));
            Zone("Kill_Pit", logic, Tiny.ZoneKind.Kill,
                new Vector3((BoxX1 + ChestX0) / 2f, -4f, 0f), new Vector3(ChestX0 - BoxX1, 2f, 6f));
            Zone("Kill_Void", logic, Tiny.ZoneKind.Kill, new Vector3(18f, -12f, 0f), new Vector3(120f, 2f, 20f));
            Zone("End", logic, Tiny.ZoneKind.End, new Vector3(DoorX0 + 2.3f, 1f, 0f), new Vector3(1.5f, 2f, 4f));

            // ---------- the spider ----------
            BuildSpider(props, player, flick);

            // ---------- fade + end card ----------
            var (fade, endText) = BuildUi();
            TinyTouchBuilder.Build();   // on-screen buttons on phones
            var gameGo = new GameObject("Game");
            var sounds = gameGo.AddComponent<Tiny.TinySounds>();
            sounds.Steps = new[] { Clip("step_1"), Clip("step_2"), Clip("step_3"), Clip("step_4") };
            sounds.Jump = Clip("jump"); sounds.Land = Clip("land");
            sounds.Scrape = Clip("scrape_loop"); sounds.Clang = Clip("clang"); sounds.WoodThud = Clip("wood_thud");
            // Indoors: the quietest real rain loop sounds like rain on the roof; synthesized if not downloaded.
            sounds.Rain = RecordedClip("rain_loop_rec_d") ?? Clip("rain_loop"); sounds.Drone = Clip("drone_loop");
            sounds.Death = Clip("death"); sounds.EndSwell = Clip("end_swell");
            sounds.Screeching = Clip("screech"); sounds.ChaseMusic = Clip("chase_loop");
            sounds.SwitchClick = Clip("switch_click");
            var game = gameGo.AddComponent<Tiny.TinyGame>();
            game.Player = player;
            game.Cam = follow;
            game.Respawn = spawn;
            game.Fade = fade;
            game.EndText = endText;

            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Scenes")) AssetDatabase.CreateFolder("Assets/Tiny", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.Exception($"Could not save {ScenePath}");
            AssetDatabase.Refresh();

            SetSceneOrder();
            Debug.Log($"[Tiny] Test level built: {ScenePath}");
        }

        // ================= helpers =================

        // The game's scene order, whichever scene was just rebuilt: the farm intro first (what
        // CI builds and the device launches), then the storm, then the shed.
        internal static void SetSceneOrder()
        {
            string[] story = { "Assets/Tiny/Scenes/TinyFarmIntro.unity", "Assets/Tiny/Scenes/TinyStorm.unity", "Assets/Tiny/Scenes/TinyTestLevel.unity" };
            var list = story.Where(System.IO.File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            list.AddRange(EditorBuildSettings.scenes.Where(s => !story.Contains(s.path) && System.IO.File.Exists(s.path)));
            EditorBuildSettings.scenes = list.ToArray();
        }

        internal static Tiny.TinyPlayer BuildPlayer(Vector3 pos)
        {
            var root = new GameObject("Tiny_Player");
            root.transform.position = pos;
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1f;
            var col = root.AddComponent<CapsuleCollider>();
            col.height = 1f; col.radius = 0.28f; col.center = new Vector3(0f, 0.5f, 0f);
            col.sharedMaterial = NoFriction();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(visual, false);
            body.transform.localPosition = new Vector3(0f, 0.47f, 0f);
            body.transform.localScale = new Vector3(0.52f, 0.45f, 0.48f);
            body.GetComponent<Renderer>().sharedMaterial = _hero;

            foreach (float side in new[] { -1f, 1f })
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = side < 0 ? "EyeL" : "EyeR";
                Object.DestroyImmediate(eye.GetComponent<Collider>());
                eye.transform.SetParent(visual, false);
                eye.transform.localPosition = new Vector3(side * 0.1f, 0.7f, 0.22f);
                eye.transform.localScale = Vector3.one * 0.085f;
                eye.GetComponent<Renderer>().sharedMaterial = _eyes;
            }

            // A faint glow so the hero never vanishes in the dark.
            var glow = NewLight("HeroGlow", LightType.Point, root.transform, new Color(0.9f, 0.85f, 0.7f), 0.6f);
            glow.transform.localPosition = new Vector3(0f, 0.8f, -0.8f);
            glow.range = 2.2f;

            var p = root.AddComponent<Tiny.TinyPlayer>();
            p.Visual = visual;
            return p;
        }

        // Floor button at x≈32.6 + a bare bulb hanging over 31.6..35.6. Step on it: light, then it dies.
        internal static void BuildLightSwitch(Transform env, Transform props)
        {
            const float sx = 32.6f, bulbX = 33.6f;

            var sw = new GameObject("LightSwitch");
            sw.transform.SetParent(props);
            sw.transform.position = new Vector3(sx, 0f, 0f);
            Part(PrimitiveType.Cube, "Base", sw.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0.9f, 0.06f, 0.9f), _wall);
            var cap = Part(PrimitiveType.Cylinder, "Cap", sw.transform, new Vector3(0f, 0.09f, 0f), new Vector3(0.6f, 0.03f, 0.6f), _button);
            var trig = sw.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.5f, 0f);
            trig.size = new Vector3(0.8f, 1f, 1.2f);

            // Wire from the rafters and the bulb.
            var wire = Part(PrimitiveType.Cylinder, "BulbWire", env, new Vector3(bulbX, 9.4f, 0.3f), new Vector3(0.03f, 4.6f, 0.03f), _wall);
            var bulb = Part(PrimitiveType.Sphere, "Bulb", env, new Vector3(bulbX, 4.6f, 0.3f), Vector3.one * 0.35f, _bulbOff);
            var light = NewLight("BulbLight", LightType.Point, env, new Color(1f, 0.82f, 0.55f), 60f);
            light.transform.position = new Vector3(bulbX, 4.3f, 0.3f);
            light.range = 8f;
            light.shadows = LightShadows.None;
            var zone = light.gameObject.AddComponent<Tiny.LightZone>();
            zone.MinX = bulbX - 2f; zone.MaxX = bulbX + 2f; zone.FullIntensity = light.intensity;

            var hum = light.gameObject.AddComponent<AudioSource>();
            hum.clip = Clip("buzz_loop");
            hum.loop = true; hum.playOnAwake = true; hum.volume = 0.35f;
            hum.spatialBlend = 1f; hum.rolloffMode = AudioRolloffMode.Linear; hum.minDistance = 2f; hum.maxDistance = 14f;

            var ls = sw.AddComponent<Tiny.LightSwitch>();
            ls.Bulb = light;
            ls.BulbRenderer = bulb.GetComponent<Renderer>();
            ls.BulbOn = _bulbOn; ls.BulbOff = _bulbOff;
            ls.Cap = cap.transform;
            ls.Hum = hum;
            sw.AddComponent<Tiny.Resettable>();
        }

        // A spider from simple shapes: abdomen, head, six red eyes, fangs, eight two-part legs.
        // Root origin = body centre, BodyHeight (1.0) above the ground; faces +X.
        internal static Tiny.TinySpider BuildSpider(Transform parent, Tiny.TinyPlayer player, Tiny.LightFlicker killLight)
        {
            var root = new GameObject("Spider");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(19.2f, 14f, 0f);   // hidden up in the rafters
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            Part(PrimitiveType.Sphere, "Abdomen", body, new Vector3(-0.8f, 0.2f, 0f), new Vector3(1.55f, 1.2f, 1.3f), _spider);
            Part(PrimitiveType.Sphere, "Head", body, new Vector3(0.25f, 0f, 0f), new Vector3(0.95f, 0.7f, 0.85f), _spider);
            foreach (float s in new[] { -1f, 1f })
            {
                Part(PrimitiveType.Sphere, "Eye", body, new Vector3(0.68f, 0.2f, s * 0.12f), Vector3.one * 0.13f, _spiderEyes);
                Part(PrimitiveType.Sphere, "Eye", body, new Vector3(0.6f, 0.31f, s * 0.26f), Vector3.one * 0.08f, _spiderEyes);
                Part(PrimitiveType.Sphere, "Eye", body, new Vector3(0.7f, 0.07f, s * 0.24f), Vector3.one * 0.07f, _spiderEyes);
                var fang = Part(PrimitiveType.Capsule, "Fang", body, new Vector3(0.72f, -0.22f, s * 0.1f), new Vector3(0.08f, 0.16f, 0.08f), _spider);
                fang.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            }

            var spider = root.AddComponent<Tiny.TinySpider>();
            const float L1 = 1.1f, L2 = 2.0f;
            float[] hipX = { 0.5f, 0.3f, 0.1f, -0.1f };
            float[] fan = { 1.0f, 0.35f, -0.25f, -0.9f };
            for (int i = 0; i < 8; i++)
            {
                int k = i % 4;
                float side = i < 4 ? 1f : -1f;
                var hip = new GameObject($"Hip_{i}").transform;
                hip.SetParent(body, false);
                hip.localPosition = new Vector3(hipX[k], 0f, side * 0.3f);
                var outward = new Vector3(fan[k], 0f, side).normalized;
                hip.localRotation = Quaternion.FromToRotation(Vector3.right, outward) * Quaternion.Euler(0f, 0f, 50f);
                Segment(hip, L1, 0.14f);

                var knee = new GameObject("Knee").transform;
                knee.SetParent(hip, false);
                knee.localPosition = new Vector3(L1, 0f, 0f);
                knee.localRotation = Quaternion.Euler(0f, 0f, -117f);
                Part(PrimitiveType.Sphere, "Joint", knee, Vector3.zero, Vector3.one * 0.17f, _spider);
                Segment(knee, L2, 0.1f);

                spider.Hips[i] = hip;
                spider.Knees[i] = knee;
            }

            var thread = root.AddComponent<LineRenderer>();
            thread.positionCount = 2;
            thread.startWidth = thread.endWidth = 0.03f;
            thread.sharedMaterial = _thread;
            thread.shadowCastingMode = ShadowCastingMode.Off;
            thread.enabled = false;

            var skitter = root.AddComponent<AudioSource>();
            skitter.clip = Clip("skitter_loop");
            skitter.loop = true; skitter.playOnAwake = true; skitter.volume = 0f;
            skitter.spatialBlend = 0.6f; skitter.minDistance = 3f; skitter.maxDistance = 25f;

            spider.Player = player;
            spider.Body = body;
            spider.Thread = thread;
            spider.KillLight = killLight;
            spider.Skitter = skitter;
            root.AddComponent<Tiny.Resettable>();
            return spider;
        }

        internal static void Segment(Transform pivot, float length, float thickness)
        {
            var seg = Part(PrimitiveType.Cylinder, "Segment", pivot, new Vector3(length / 2f, 0f, 0f),
                           new Vector3(thickness, length / 2f, thickness), _spider);
            seg.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        }

        internal static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        internal static (CanvasGroup, Text) BuildUi()
        {
            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            Stretch(fadeGo.GetComponent<RectTransform>());
            var img = fadeGo.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            var group = fadeGo.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.blocksRaycasts = false;

            var textGo = new GameObject("EndText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(fadeGo.transform, false);
            Stretch(textGo.GetComponent<RectTransform>());
            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = "TINY\n<size=28>end of test level</size>";
            text.fontSize = 72;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.85f, 0.82f, 0.75f);
            text.supportRichText = true;
            return (group, text);
        }

        internal static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        internal static GameObject Block(string name, Transform parent, Vector3 min, Vector3 max, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = (min + max) / 2f;
            go.transform.localScale = max - min;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        // Exact box collider for gameplay; the real prop is stretched to fill it.
        internal static void Platform(string name, string assetId, Transform parent, Bounds b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = b.center;
            var col = go.AddComponent<BoxCollider>();
            col.size = b.size;
            go.isStatic = true;
            FitVisual(assetId, go.transform, b, false, -1, _block);
        }

        internal static GameObject Decor(string assetId, Transform parent, Vector3 bottomCenter, float height, float yaw,
                                int alignLongestTo = -1, float maxLength = 0f)
        {
            var size = maxLength > 0f ? new Vector3(maxLength, height, maxLength) : new Vector3(height * 3f, height, height * 3f);
            var b = new Bounds(bottomCenter + Vector3.up * height / 2f, size);
            var holder = new GameObject(assetId);
            holder.transform.SetParent(parent);
            holder.transform.position = bottomCenter;
            var v = FitVisual(assetId, holder.transform, b, true, alignLongestTo, _block);
            if (v != null) v.transform.RotateAround(bottomCenter, Vector3.up, yaw);
            return holder;
        }

        /// <summary>
        /// Instantiates a Poly Haven prop (or a grey block if it isn't downloaded) and fits it into
        /// <paramref name="target"/>: uniform keeps proportions, otherwise it fills the box exactly.
        /// alignLongestTo (0=x, 1=y, 2=z) turns the model so its longest side points that way.
        /// </summary>
        internal static GameObject FitVisual(string assetId, Transform parent, Bounds target, bool uniform, int alignLongestTo, Material fallback)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{assetId}/{assetId}.gltf");
            return FitPrefab(prefab, assetId, parent, target, uniform, alignLongestTo, fallback);
        }

        // Same as FitVisual, for any imported model (e.g. Fab downloads). prefab may be null -> block.
        internal static GameObject FitPrefab(GameObject prefab, string assetId, Transform parent, Bounds target, bool uniform, int alignLongestTo, Material fallback)
        {
            GameObject model;
            if (prefab != null)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(model.GetComponent<Collider>());
                model.GetComponent<Renderer>().sharedMaterial = fallback;
                Debug.LogWarning($"[Tiny] {assetId} not found in {Art} - using a block. Run Tools/fetch_polyhaven.py.");
            }
            model.name = assetId + "_model";

            var wrapper = new GameObject(assetId + "_visual").transform;
            model.transform.SetParent(wrapper, false);

            if (alignLongestTo >= 0)
            {
                var s = WorldBounds(model).size;
                int longest = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
                if (longest != alignLongestTo)
                {
                    // Rotate 90° about the third axis to swap 'longest' and 'alignLongestTo'.
                    int other = 3 - longest - alignLongestTo;
                    var axis = other == 0 ? Vector3.right : other == 1 ? Vector3.up : Vector3.forward;
                    model.transform.localRotation = Quaternion.AngleAxis(90f, axis);
                }
            }

            var b = WorldBounds(model);
            var ratio = new Vector3(target.size.x / Mathf.Max(b.size.x, 1e-4f),
                                    target.size.y / Mathf.Max(b.size.y, 1e-4f),
                                    target.size.z / Mathf.Max(b.size.z, 1e-4f));
            wrapper.localScale = uniform ? Vector3.one * Mathf.Min(ratio.x, ratio.y, ratio.z) : ratio;

            b = WorldBounds(model);
            wrapper.position += new Vector3(target.center.x - b.center.x, target.min.y - b.min.y, target.center.z - b.center.z);
            wrapper.SetParent(parent, true);
            return wrapper.gameObject;
        }

        // A prepared real recording (Tools/prepare_recordings.py), or null if not there.
        internal static AudioClip RecordedClip(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Tiny/Audio/Recorded/{name}.wav");

        internal static AudioClip Clip(string name)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Tiny/Audio/{name}.wav");
            if (c == null) Debug.LogWarning($"[Tiny] Missing sound {name}. Run Tools/make_sfx.py.");
            return c;
        }

        internal static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        internal static void AddBoundsCollider(GameObject holder, float maxHeight)
        {
            var b = WorldBounds(holder);
            var go = new GameObject("Collider");
            go.transform.SetParent(holder.transform, false);
            go.transform.position = b.center;
            var size = b.size;
            size.y = Mathf.Min(size.y, maxHeight);
            go.transform.position = new Vector3(b.center.x, b.min.y + size.y / 2f, 0f);
            go.AddComponent<BoxCollider>().size = new Vector3(size.x, size.y, 1.2f);
        }

        internal static Tiny.TriggerZone Zone(string name, Transform parent, Tiny.ZoneKind kind, Vector3 center, Vector3 size, Vector3? respawn = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = center;
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            var z = go.AddComponent<Tiny.TriggerZone>();
            z.Kind = kind;
            if (respawn.HasValue)
            {
                var p = new GameObject("RespawnPoint").transform;
                p.SetParent(go.transform);
                p.position = respawn.Value;
                z.RespawnPoint = p;
            }
            return z;
        }

        internal static Light NewLight(string name, LightType type, Transform parent, Color color, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            return l;
        }

        internal static void CreateMaterials()
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Tiny", "Materials");
            _floor = Mat("Floor", new Color(0.23f, 0.17f, 0.12f), 0.2f);
            _wall = Mat("Wall", new Color(0.08f, 0.08f, 0.09f), 0.05f);
            _hero = Mat("Hero", new Color(0.04f, 0.04f, 0.045f), 0.35f);
            _block = Mat("Block", new Color(0.45f, 0.43f, 0.4f), 0.2f);
            _rust = Mat("Rust", new Color(0.45f, 0.24f, 0.12f), 0.3f);
            _eyes = Mat("Eyes", Color.black, 0.5f, new Color(1f, 0.92f, 0.65f) * 3f);
            _glow = Mat("DoorGlow", Color.black, 0f, new Color(1f, 0.85f, 0.6f) * 6f);
            _outside = Mat("Outside", new Color(0.5f, 0.42f, 0.3f), 0f, new Color(1f, 0.82f, 0.55f) * 1.6f);
            _spider = Mat("Spider", new Color(0.06f, 0.045f, 0.035f), 0.3f);
            _spiderEyes = Mat("SpiderEyes", Color.black, 0.9f, new Color(1f, 0.08f, 0.04f) * 6f);
            _bulbOn = Mat("BulbOn", new Color(1f, 0.95f, 0.8f), 0.8f, new Color(1f, 0.85f, 0.55f) * 5f);
            _bulbOff = Mat("BulbOff", new Color(0.35f, 0.33f, 0.3f), 0.8f);
            _button = Mat("SwitchButton", new Color(0.55f, 0.08f, 0.06f), 0.4f, new Color(0.5f, 0.05f, 0.03f) * 0.6f);
            _thread = Mat("Thread", new Color(0.75f, 0.75f, 0.8f), 0f, new Color(0.35f, 0.35f, 0.4f));
        }

        // Zero friction on the player so it slides along walls instead of sticking to them mid-jump.
        internal static PhysicsMaterial NoFriction()
        {
            string path = $"{MatDir}/TinyNoFriction.asset";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm == null)
            {
                pm = new PhysicsMaterial("TinyNoFriction");
                AssetDatabase.CreateAsset(pm, path);
            }
            pm.dynamicFriction = 0f;
            pm.staticFriction = 0f;
            pm.frictionCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        // ---------- wet ground from the "Rain drops circles" pack (VRA, Fab): raindrop ripples ----------
        const string RainDir = "Assets/Tiny/Art/Rain";

        static Texture2D RainTexture(string file, bool normal)
        {
            string path = $"{RainDir}/{file}";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (!normal && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // A thin wet film with raindrop ripples over a ground surface (shimmers in play).
        internal static GameObject BuildWetRipples(string name, Transform parent, Vector3 center, Vector2 size, float tiles)
        {
            var n = RainTexture("rain_ripples_normal.jpg", true);
            if (n == null) return null;
            string path = $"{MatDir}/WetRipples_{name}.mat";   // one per surface: each has its own tiling
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent - 50;
            m.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.08f, 0.35f));
            m.SetFloat("_Smoothness", 0.93f);
            m.SetFloat("_Metallic", 0f);
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", 0.9f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTextureScale("_BaseMap", new Vector2(tiles * size.x / Mathf.Max(size.y, 0.01f), tiles));
            EditorUtility.SetDirty(m);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent);
            q.transform.SetPositionAndRotation(center, Quaternion.Euler(90f, 0f, 0f));
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            q.AddComponent<Tiny.RippleShimmer>();
            return q;
        }

        internal static Material Mat(string name, Color color, float smoothness, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.color = color;
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
