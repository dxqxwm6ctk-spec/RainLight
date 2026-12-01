using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using L = Tiny.EditorTools.TinyLevelBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Builds Level 3 ("TinyWarehouse"): an industrial warehouse interior at tiny scale using the
    /// curated Fab/Quixel Warehouse assets in Assets/Tiny/Art/Warehouse.
    /// Menu: Tiny/Build Warehouse Level.
    /// </summary>
    public static class TinyWarehouseBuilder
    {
        const string ScenePath = "Assets/Tiny/Scenes/TinyWarehouse.unity";
        const string WhDir = "Assets/Tiny/Art/Warehouse";
        const string AbDir = "Assets/Tiny/Art/AbandonedProps";
        const string MatDir = "Assets/Tiny/Materials";

        const float PitX0 = 17.5f, PitX1 = 22.0f;
        const float DoorX0 = 56.5f, DoorGap = 1.25f, LevelEnd = 62.0f;

        internal static Material _floor, _wall, _shutter, _siding;
        internal static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();

        [MenuItem("Tiny/Build Warehouse Level")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void Build()
        {
            AssetDatabase.Refresh();
            _matCache.Clear();
            L.CreateMaterials();
            CreateMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = new GameObject("Environment").transform;
            var props = new GameObject("Props").transform;
            var logic = new GameObject("Logic").transform;

            // ---------- industrial warehouse night atmosphere ----------
            var fogColor = new Color(0.03f, 0.036f, 0.05f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.13f, 0.18f);
            RenderSettings.ambientEquatorColor = new Color(0.06f, 0.07f, 0.09f);
            RenderSettings.ambientGroundColor = new Color(0.025f, 0.025f, 0.03f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.fogColor = fogColor;
            RenderSettings.reflectionIntensity = 0.15f;

            var moon = L.NewLight("SkylightMoon", LightType.Directional, env, new Color(0.55f, 0.68f, 1f), 0.42f);
            moon.transform.rotation = Quaternion.Euler(46f, -20f, 0f);
            moon.shadows = LightShadows.Soft;

            // ---------- concrete floor, drainage pit, corrugated walls ----------
            L.Block("Floor_A", env, new Vector3(-8f, -1f, -14f), new Vector3(PitX0, 0f, 10f), _floor);
            L.Block("Floor_B", env, new Vector3(PitX1, -1f, -14f), new Vector3(LevelEnd + 6f, 0f, 10f), _floor);
            L.Block("BackWall", env, new Vector3(-10f, -8f, 8.5f), new Vector3(LevelEnd + 6f, 24f, 9.5f), _wall);
            L.Block("BackSiding", env, new Vector3(-10f, 10f, 8.3f), new Vector3(LevelEnd + 6f, 24f, 8.5f), _siding);
            L.Block("Pit_WallL", env, new Vector3(PitX0 - 0.4f, -8f, -14f), new Vector3(PitX0, -1f, 10f), _wall);
            L.Block("Pit_WallR", env, new Vector3(PitX1, -8f, -14f), new Vector3(PitX1 + 0.4f, -1f, 10f), _wall);
            L.Block("StartWall", env, new Vector3(-9f, 0f, -14f), new Vector3(-8f, 14f, 10f), _wall);

            // ---------- beat 1: loading dock pallets + pushable crate to stack 1 ----------
            Platform("StartPallet", "vh1jegi", props, new Bounds(new Vector3(4.5f, 0.275f, 0.1f), new Vector3(2.8f, 0.55f, 2.6f)));
            Platform("CrateStack_1", "vgyidauaw", props, new Bounds(new Vector3(15.5f, 0.925f, 0.2f), new Vector3(4.0f, 1.85f, 3.2f)));

            var pushCrate = new GameObject("PlasticCrate_Pushable");
            pushCrate.transform.SetParent(props);
            pushCrate.transform.position = new Vector3(9.5f, 0f, 0f);
            var pcRb = pushCrate.AddComponent<Rigidbody>();
            pcRb.isKinematic = true;
            pcRb.interpolation = RigidbodyInterpolation.Interpolate;
            pushCrate.AddComponent<Tiny.Pushable>();
            var pcCol = pushCrate.AddComponent<BoxCollider>();
            pcCol.center = new Vector3(0f, 0.475f, 0f);
            pcCol.size = new Vector3(1.05f, 0.95f, 1.0f);
            pushCrate.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = 14.0f;
            FitWh("vifpceyaw", pushCrate.transform, new Bounds(new Vector3(9.5f, 0.475f, 0f), new Vector3(1.05f, 0.95f, 1.0f)), true);

            // ---------- beat 2: timber beam bridge over the drainage pit ----------
            const float beamLen = 5.4f, beamThick = 0.35f;
            var beam = new GameObject("TimberBeam_Bridge");
            beam.transform.SetParent(props);
            beam.transform.position = new Vector3(PitX0 - 0.35f, 1.85f - beamThick * 0.5f, 0f);
            var bRb = beam.AddComponent<Rigidbody>();
            bRb.isKinematic = true;
            bRb.interpolation = RigidbodyInterpolation.Interpolate;
            beam.AddComponent<Tiny.TopplePlank>();
            beam.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = PitX1 + 0.5f;
            var bCol = beam.AddComponent<BoxCollider>();
            bCol.center = new Vector3(0f, beamLen * 0.5f, 0f);
            bCol.size = new Vector3(beamThick, beamLen, 1.1f);
            FitWh("wdkmabe", beam.transform, new Bounds(beam.transform.position + Vector3.up * (beamLen * 0.5f), new Vector3(beamThick * 1.4f, beamLen, 1.1f)), true, alignLongestTo: 1);

            Platform("CrateStack_2", "vhtibbe", props, new Bounds(new Vector3(24.25f, 0.925f, 0.2f), new Vector3(4.5f, 1.85f, 3.4f)));
            Platform("StepDownPallet", "vh1jeck", props, new Bounds(new Vector3(28.4f, 0.425f, 0.1f), new Vector3(2.8f, 0.85f, 2.6f)));

            // ---------- beat 3: pushable metal drum to tall crate stack & workbench jump ----------
            var drum = new GameObject("MetalDrum_Pushable");
            drum.transform.SetParent(props);
            drum.transform.position = new Vector3(33.5f, 0f, 0f);
            var dRb = drum.AddComponent<Rigidbody>();
            dRb.isKinematic = true;
            dRb.interpolation = RigidbodyInterpolation.Interpolate;
            drum.AddComponent<Tiny.Pushable>();
            var dCol = drum.AddComponent<BoxCollider>();
            dCol.center = new Vector3(0f, 0.575f, 0f);
            dCol.size = new Vector3(1.0f, 1.15f, 1.0f);
            drum.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = 39.0f;
            FitWh("tewscfuda", drum.transform, new Bounds(new Vector3(33.5f, 0.575f, 0f), new Vector3(1.0f, 1.15f, 1.0f)), true);

            Platform("CrateStack_3", "vh3lbfy", props, new Bounds(new Vector3(40.75f, 1.025f, 0.2f), new Vector3(4.5f, 2.05f, 3.4f)));
            Platform("ExitPallet", "vh1jegi", props, new Bounds(new Vector3(46.7f, 0.7f, 0.1f), new Vector3(3.0f, 1.4f, 2.8f)));
            Platform("ExitBox", "tdgecegda", props, new Bounds(new Vector3(51.2f, 0.4f, 0.1f), new Vector3(2.0f, 0.8f, 2.0f)));

            // Playable derelict traffic cone hurdle on the warehouse floor before the drum.
            var coneHurdle = PropGlb("ConeLarge_Derelict", props, new Vector3(30.8f, 0f, 0f), 1.05f, 15f, castShadows: true);
            L.AddBoundsCollider(coneHurdle, 1.05f);

            // ---------- giant warehouse backdrop (no shadow casting to stay fast on iOS) ----------
            BuildBackdrop(props);
            BuildAbandonedHorrorProps(env, props);

            // ---------- overhead warehouse lights ----------
            var lamp1 = L.NewLight("BayLamp_1", LightType.Spot, env, new Color(1f, 0.82f, 0.52f), 85f);
            lamp1.transform.position = new Vector3(8f, 7.5f, 0.2f);
            lamp1.transform.rotation = Quaternion.LookRotation(Vector3.down);
            lamp1.range = 18f; lamp1.spotAngle = 80f; lamp1.shadows = LightShadows.None;
            PropWh("vgyide1aw", env, new Vector3(8f, 7.6f, 0.2f), 1.4f, 0f, castShadows: false);

            var lamp2 = L.NewLight("BayLamp_2", LightType.Spot, env, new Color(1f, 0.84f, 0.58f), 85f);
            lamp2.transform.position = new Vector3(36f, 8.0f, 0.2f);
            lamp2.transform.rotation = Quaternion.LookRotation(Vector3.down);
            lamp2.range = 20f; lamp2.spotAngle = 85f; lamp2.shadows = LightShadows.None;
            PropWh("vgyide1aw", env, new Vector3(36f, 8.1f, 0.2f), 1.4f, 0f, castShadows: false);

            var tube = L.NewLight("TubeFlicker", LightType.Point, env, new Color(0.72f, 0.86f, 1f), 22f);
            tube.transform.position = new Vector3(24f, 6.2f, -0.5f);
            tube.range = 11f; tube.shadows = LightShadows.None;
            var flick = tube.gameObject.AddComponent<Tiny.LightFlicker>();
            var buzz = tube.gameObject.AddComponent<AudioSource>();
            buzz.clip = L.Clip("buzz_loop");
            buzz.loop = true; buzz.playOnAwake = true; buzz.volume = 0.2f;
            buzz.spatialBlend = 1f; buzz.rolloffMode = AudioRolloffMode.Linear; buzz.minDistance = 2f; buzz.maxDistance = 14f;
            flick.Buzz = buzz;
            PropWh("vgyidbkaw", env, new Vector3(24f, 6.5f, 0.5f), 0.5f, 0f, alignLongestTo: 0, maxLength: 6.5f, castShadows: false);

            // ---------- rolling steel shutter exit ----------
            L.Block("RollingShutter", env, new Vector3(DoorX0, DoorGap, -2.5f), new Vector3(DoorX0 + 1.1f, 16f, 7f), _shutter);
            var crack = L.Part(PrimitiveType.Cube, "ShutterGapGlow", env, new Vector3(DoorX0 + 0.55f, DoorGap - 0.02f, 0.5f), new Vector3(1.12f, 0.04f, 4.5f), L._glow);
            crack.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var outside = L.Part(PrimitiveType.Cube, "OutsideLight", env, new Vector3(DoorX0 + 3.2f, 0.01f, 0f), new Vector3(4.5f, 0.02f, 4.5f), L._outside);
            outside.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var doorLight = L.NewLight("ShutterLight", LightType.Spot, env, new Color(1f, 0.88f, 0.65f), 95f);
            doorLight.transform.position = new Vector3(DoorX0 + 4.2f, 0.8f, 0f);
            doorLight.transform.rotation = Quaternion.LookRotation(new Vector3(DoorX0 - 6f, 0f, 0f) - doorLight.transform.position);
            doorLight.range = 14f; doorLight.spotAngle = 82f; doorLight.shadows = LightShadows.None;
            var dz = doorLight.gameObject.AddComponent<Tiny.LightZone>();
            dz.MinX = DoorX0 - 4f; dz.MaxX = LevelEnd + 4f; dz.FullIntensity = doorLight.intensity;

            // ---------- player & camera ----------
            var player = L.BuildPlayer(new Vector3(0f, 0.05f, 0f));
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogColor;
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 85f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
            var follow = camGo.AddComponent<Tiny.TinyCamera>();
            follow.Target = player;
            follow.MinX = 2f; follow.MaxX = 58f;
            camGo.transform.position = player.transform.position + follow.Offset;

            // ---------- cinematic camera zones ----------
            CameraZone("CamZone_Entry", logic, new Vector3(6f, 2f, 0f), new Vector3(11f, 5f, 6f), zoomIn: 1.0f, pitchOffset: 1.0f);
            CameraZone("CamZone_PitReveal", logic, new Vector3(20f, 2f, 0f), new Vector3(11f, 6f, 6f), zoomIn: -1.4f, pitchOffset: 1.5f);

            // ---------- checkpoints, hazards, exit ----------
            var spawn = new GameObject("Spawn").transform;
            spawn.SetParent(logic);
            spawn.position = player.transform.position;
            L.Zone("Checkpoint_1", logic, Tiny.ZoneKind.Checkpoint, new Vector3(15.0f, 2.6f, 0f), new Vector3(2.2f, 2f, 2.2f), new Vector3(15.0f, 1.9f, 0f));
            L.Zone("Checkpoint_2", logic, Tiny.ZoneKind.Checkpoint, new Vector3(24.0f, 2.6f, 0f), new Vector3(2.2f, 2f, 2.2f), new Vector3(24.0f, 1.9f, 0f));
            L.Zone("Checkpoint_3", logic, Tiny.ZoneKind.Checkpoint, new Vector3(40.5f, 2.8f, 0f), new Vector3(2.2f, 2f, 2.2f), new Vector3(40.5f, 2.1f, 0f));
            L.Zone("Kill_Pit", logic, Tiny.ZoneKind.Kill, new Vector3((PitX0 + PitX1) * 0.5f, -4f, 0f), new Vector3(PitX1 - PitX0, 2f, 8f));
            L.Zone("Kill_Void", logic, Tiny.ZoneKind.Kill, new Vector3(26f, -12f, 0f), new Vector3(160f, 2f, 24f));
            L.Zone("End_Warehouse", logic, Tiny.ZoneKind.End, new Vector3(DoorX0 + 2.4f, 1f, 0f), new Vector3(1.5f, 2f, 4f));

            // ---------- UI, touch controls, sound & game controller ----------
            var (fade, endText) = L.BuildUi();
            TinyTouchBuilder.Build();
            var gameGo = new GameObject("Game");
            var sounds = gameGo.AddComponent<Tiny.TinySounds>();
            sounds.Steps = new[] { L.Clip("step_1"), L.Clip("step_2"), L.Clip("step_3"), L.Clip("step_4") };
            sounds.Jump = L.Clip("jump"); sounds.Land = L.Clip("land");
            sounds.Scrape = L.Clip("scrape_loop"); sounds.Clang = L.Clip("clang"); sounds.WoodThud = L.Clip("wood_thud");
            sounds.Rain = L.RecordedClip("rain_loop_rec_d") ?? L.Clip("rain_loop");
            sounds.RainVolume = 0.18f;
            sounds.Drone = L.Clip("drone_loop");
            sounds.DroneVolume = 0.25f;
            sounds.Death = L.Clip("death"); sounds.EndSwell = L.Clip("end_swell");

            var game = gameGo.AddComponent<Tiny.TinyGame>();
            game.Player = player;
            game.Cam = follow;
            game.Respawn = spawn;
            game.Fade = fade;
            game.EndText = endText;
            game.NextScene = "TinyMilitaryDepot";

            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Scenes")) AssetDatabase.CreateFolder("Assets/Tiny", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.Exception($"Could not save {ScenePath}");
            AssetDatabase.Refresh();
            L.SetSceneOrder();
            Debug.Log($"[Tiny] Warehouse level built: {ScenePath}");
        }

        static void BuildBackdrop(Transform props)
        {
            // Giant warehouse racks looming along the back wall.
            float[] rackXs = { 3f, 15f, 28f, 41f, 51f };
            for (int i = 0; i < rackXs.Length; i++)
            {
                string id = i % 2 == 0 ? "wbslaikga" : "vhtmaifaw";
                PropWh(id, props, new Vector3(rackXs[i], 0f, 5.2f), 14f, i % 2 == 0 ? 0f : 180f, castShadows: false);
            }

            // Workbench, stool, ladder, hand truck, lockers, drums & crates behind the path.
            PropWh("wbuidixga", props, new Vector3(11f, 0f, 3.3f), 3.6f, 0f, castShadows: false);
            PropWh("ukknbeyaw", props, new Vector3(12.2f, 0f, 2.3f), 2.4f, 35f, castShadows: false);
            PropWh("ukwteiiaw", props, new Vector3(11.3f, 3.6f, 3.3f), 1.0f, 15f, castShadows: false);
            PropWh("vh2jfjes", props, new Vector3(26.5f, 0f, 3.8f), 7.5f, -12f, castShadows: false);
            PropWh("virqcfw", props, new Vector3(31.5f, 0f, 3.0f), 4.2f, 140f, castShadows: false);
            PropWh("vjhledeaw", props, new Vector3(44.5f, 0f, 4.6f), 8.2f, 0f, castShadows: false);
            PropWh("teraccgda", props, new Vector3(13.2f, 0f, 3.8f), 2.2f, 20f, castShadows: false);
            PropWh("vijnbhf", props, new Vector3(29.8f, 0f, 3.8f), 1.9f, -30f, castShadows: false);
            PropWh("uizhacnga", props, new Vector3(36.0f, 0f, 3.3f), 2.2f, 50f, castShadows: false);
            PropWh("vizqehw", props, new Vector3(37.6f, 0f, 2.9f), 1.4f, 15f, castShadows: false);
            PropWh("tlbjdbova", props, new Vector3(48.5f, 0f, 2.8f), 1.2f, 25f, castShadows: false);
            PropWh("tkwmdexva", props, new Vector3(53.2f, 0f, 2.6f), 1.1f, -20f, castShadows: false);
            PropWh("vifpcdyaw", props, new Vector3(6.8f, 0f, 2.6f), 1.0f, 10f, castShadows: false);
        }

        static void BuildAbandonedHorrorProps(Transform env, Transform props)
        {
            // Derelict industrial horror props from Free Abandoned Industrial Props Sampler.
            PropGlb("ExtinguisherPowder_Derelict", props, new Vector3(1.8f, 0f, 2.2f), 1.45f, 25f);
            PropGlb("AFrameBarrier_Derelict", props, new Vector3(6.4f, 0f, 2.4f), 2.1f, 8f);
            PropGlb("WheelChock_Derelict", props, new Vector3(11.6f, 0f, -1.5f), 0.5f, -35f);
            PropGlb("AFrameBarrier_Derelict", props, new Vector3(16.8f, 0f, 2.2f), 2.1f, -12f);
            PropGlb("ConeLarge_Derelict", props, new Vector3(17.1f, 0f, -1.7f), 1.15f, 40f);
            PropGlb("EuroPallet_Derelict", props, new Vector3(26.5f, 0f, 2.6f), 0.4f, 12f);
            PropGlb("CartonSet_Derelict", props, new Vector3(34.5f, 0f, 2.8f), 1.4f, -15f);
            PropGlb("ExtinguisherPowder_Derelict", props, new Vector3(53.8f, 0f, 2.2f), 1.45f, -20f);

            // Guarding the rolling shutter bay exit: bollards & dock bumper.
            PropGlb("SteelBollard_Derelict", props, new Vector3(54.8f, 0f, -1.7f), 2.2f, 0f);
            PropGlb("SteelBollard_Derelict", props, new Vector3(54.8f, 0f, 2.0f), 2.2f, 180f);
            PropGlb("DockBumper_Derelict", env, new Vector3(DoorX0 - 0.1f, 0.2f, 2.5f), 1.4f, -90f);

            // Wall warning plaques & dock lights along the back wall.
            PropGlb("ForkliftSign_Derelict", env, new Vector3(11.5f, 3.8f, 8.2f), 1.1f, 180f);
            PropGlb("ForkliftSign_Derelict", env, new Vector3(46.5f, 3.8f, 8.2f), 1.1f, 180f);

            PropGlb("DockLight_Derelict", env, new Vector3(19.8f, 5.0f, 7.6f), 1.6f, 180f);
            var dock1 = L.NewLight("DockLamp_Pit", LightType.Spot, env, new Color(1f, 0.72f, 0.42f), 65f);
            dock1.transform.position = new Vector3(19.8f, 4.7f, 6.8f);
            dock1.transform.rotation = Quaternion.LookRotation(new Vector3(19.8f, 0f, 0f) - dock1.transform.position);
            dock1.range = 16f; dock1.spotAngle = 72f; dock1.shadows = LightShadows.None;

            PropGlb("DockLight_Derelict", env, new Vector3(55.0f, 4.8f, 7.6f), 1.6f, 180f);
        }

        internal static void CameraZone(string name, Transform parent, Vector3 center, Vector3 size, float zoomIn, float pitchOffset = 0f, float depthOffset = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = center;
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            var cz = go.AddComponent<Tiny.TinyCameraZone>();
            cz.ZoomIn = zoomIn;
            cz.PitchOffset = pitchOffset;
            cz.DepthOffset = depthOffset;
        }

        internal static GameObject PropGlb(string id, Transform parent, Vector3 bottomCenter, float height, float yaw, bool castShadows = false)
        {
            string path = $"{AbDir}/{id}.glb";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var b = new Bounds(bottomCenter + Vector3.up * (height * 0.5f), new Vector3(height * 4f, height, height * 4f));
            var holder = new GameObject($"AB_{id}");
            holder.transform.SetParent(parent);
            holder.transform.position = bottomCenter;
            var v = L.FitPrefab(prefab, id, holder.transform, b, true, -1, L._block);
            if (v) v.transform.RotateAround(bottomCenter, Vector3.up, yaw);
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return holder;
        }

        internal static void Platform(string name, string id, Transform parent, Bounds b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = b.center;
            go.AddComponent<BoxCollider>().size = b.size;
            go.isStatic = true;
            FitWh(id, go.transform, b, false);
        }

        internal static GameObject PropWh(string id, Transform parent, Vector3 bottomCenter, float height, float yaw, int alignLongestTo = -1, float maxLength = 0f, bool castShadows = true)
        {
            var size = maxLength > 0f ? new Vector3(maxLength, height, maxLength) : new Vector3(height * 3f, height, height * 3f);
            var b = new Bounds(bottomCenter + Vector3.up * (height * 0.5f), size);
            var holder = new GameObject($"WH_{id}");
            holder.transform.SetParent(parent);
            holder.transform.position = bottomCenter;
            var v = FitWh(id, holder.transform, b, true, alignLongestTo, castShadows);
            if (v) v.transform.RotateAround(bottomCenter, Vector3.up, yaw);
            return holder;
        }

        internal static GameObject FitWh(string id, Transform parent, Bounds target, bool uniform, int alignLongestTo = -1, bool castShadows = true)
        {
            string fbxPath = $"{WhDir}/{id}/{id}.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var visual = L.FitPrefab(prefab, id, parent, target, uniform, alignLongestTo, L._block);
            var mat = GetOrCreateWarehouseMaterial(id);
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (mat) r.sharedMaterial = mat;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return visual;
        }

        static Material GetOrCreateWarehouseMaterial(string id)
        {
            if (_matCache.TryGetValue(id, out var cached)) return cached;
            string matPath = $"{MatDir}/WH_{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            string dir = $"{WhDir}/{id}";
            if (AssetDatabase.IsValidFolder(dir))
            {
                var texPaths = AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
                var baseTex = LoadTex(texPaths.FirstOrDefault(p => p.ToLowerInvariant().Contains("basecolor")), false);
                var normTex = LoadTex(texPaths.FirstOrDefault(p => p.ToLowerInvariant().Contains("normal")), true);
                var metalTex = LoadTex(texPaths.FirstOrDefault(p => p.ToLowerInvariant().Contains("metal")), false);
                if (baseTex) { m.SetTexture("_BaseMap", baseTex); m.mainTexture = baseTex; }
                if (normTex) { m.SetTexture("_BumpMap", normTex); m.EnableKeyword("_NORMALMAP"); }
                if (metalTex) { m.SetTexture("_MetallicGlossMap", metalTex); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Metallic", 0.7f); }
                else m.SetFloat("_Metallic", 0.08f);
                m.SetFloat("_Smoothness", 0.35f);
            }
            EditorUtility.SetDirty(m);
            _matCache[id] = m;
            return m;
        }

        static Material SurfaceMat(string name, string id, Vector2 tiling, Color tint, float smoothness)
        {
            string matPath = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            string dir = $"{WhDir}/{id}";
            if (AssetDatabase.IsValidFolder(dir))
            {
                var texPaths = AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
                var baseTex = LoadTex(texPaths.FirstOrDefault(p => p.ToLowerInvariant().Contains("basecolor")), false);
                var normTex = LoadTex(texPaths.FirstOrDefault(p => p.ToLowerInvariant().Contains("normal")), true);
                if (baseTex) { m.SetTexture("_BaseMap", baseTex); m.mainTexture = baseTex; }
                if (normTex) { m.SetTexture("_BumpMap", normTex); m.EnableKeyword("_NORMALMAP"); }
            }
            m.SetColor("_BaseColor", tint);
            m.color = tint;
            m.SetFloat("_Smoothness", smoothness);
            m.SetTextureScale("_BaseMap", tiling);
            m.mainTextureScale = tiling;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D LoadTex(string path, bool normal)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (!normal && ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal static void CreateMaterials()
        {
            _floor = SurfaceMat("WarehouseFloor", "tixmdgdcw", new Vector2(18f, 6f), new Color(0.55f, 0.56f, 0.58f), 0.45f);
            _wall = SurfaceMat("WarehouseWall", "ufouccbo", new Vector2(14f, 4f), new Color(0.45f, 0.46f, 0.48f), 0.25f);
            _shutter = SurfaceMat("WarehouseShutter", "tmnobhhya", new Vector2(2f, 3f), new Color(0.55f, 0.57f, 0.6f), 0.4f);
            _siding = SurfaceMat("WarehouseSiding", "vd3kcjs", new Vector2(16f, 3f), new Color(0.42f, 0.5f, 0.46f), 0.35f);
        }
    }
}
