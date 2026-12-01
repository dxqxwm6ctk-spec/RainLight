using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using L = Tiny.EditorTools.TinyLevelBuilder;
using W = Tiny.EditorTools.TinyWarehouseBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Builds Level 5 ("TinyDeepStorage"): a Little Nightmares-style deep warehouse aisle
    /// with limited 3D floor depth (Z movement), dynamic corridor/hall camera zones,
    /// XZ pushable crates, and offset depth catwalks over a drainage chasm.
    /// Menu: Tiny/Build Deep Storage Level.
    /// </summary>
    public static class TinyDeepStorageBuilder
    {
        const string ScenePath = "Assets/Tiny/Scenes/TinyDeepStorage.unity";
        const float PitX0 = 31.5f, PitX1 = 37.5f;
        const float DoorX0 = 58.0f, DoorGap = 1.25f, LevelEnd = 63.0f;
        const float MinZ = -2.75f, MaxZ = 2.75f;

        [MenuItem("Tiny/Build Deep Storage Level")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void Build()
        {
            AssetDatabase.Refresh();
            W._matCache.Clear();
            L.CreateMaterials();
            W.CreateMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = new GameObject("Environment").transform;
            var props = new GameObject("Props").transform;
            var logic = new GameObject("Logic").transform;

            // ---------- deep warehouse night mood ----------
            var fogColor = new Color(0.025f, 0.032f, 0.048f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.135f, 0.19f);
            RenderSettings.ambientEquatorColor = new Color(0.06f, 0.07f, 0.095f);
            RenderSettings.ambientGroundColor = new Color(0.025f, 0.025f, 0.03f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.021f;
            RenderSettings.fogColor = fogColor;
            RenderSettings.reflectionIntensity = 0.15f;

            var moon = L.NewLight("SkylightMoon", LightType.Directional, env, new Color(0.55f, 0.7f, 1f), 0.45f);
            moon.transform.rotation = Quaternion.Euler(48f, -18f, 0f);
            moon.shadows = LightShadows.Soft;

            // ---------- deep aisle floor (-3.4 .. +3.4 playable band) & full 360° walls/roof ----------
            L.Block("Floor_A", env, new Vector3(-8f, -1f, -8.5f), new Vector3(PitX0, 0f, 8.5f), W._floor);
            L.Block("Floor_B", env, new Vector3(PitX1, -1f, -8.5f), new Vector3(LevelEnd + 6f, 0f, 8.5f), W._floor);
            L.Block("BackWall", env, new Vector3(-10f, -8f, 7.6f), new Vector3(LevelEnd + 6f, 24f, 8.6f), W._wall);
            L.Block("BackSiding", env, new Vector3(-10f, 10f, 7.4f), new Vector3(LevelEnd + 6f, 24f, 7.6f), W._siding);
            L.Block("FrontWall", env, new Vector3(-10f, -8f, -8.6f), new Vector3(LevelEnd + 6f, 24f, -7.6f), W._wall);
            L.Block("FrontSiding", env, new Vector3(-10f, 10f, -7.6f), new Vector3(LevelEnd + 6f, 24f, -7.4f), W._siding);
            L.Block("Ceiling", env, new Vector3(-10f, 14.5f, -8.6f), new Vector3(LevelEnd + 6f, 15.5f, 8.6f), W._wall);
            L.Block("Pit_WallL", env, new Vector3(PitX0 - 0.4f, -8f, -8.5f), new Vector3(PitX0, -1f, 8.5f), W._wall);
            L.Block("Pit_WallR", env, new Vector3(PitX1, -8f, -8.5f), new Vector3(PitX1 + 0.4f, -1f, 8.5f), W._wall);
            L.Block("StartWall", env, new Vector3(-9f, 0f, -8.5f), new Vector3(-8f, 14.5f, 8.5f), W._wall);

            // Subtle floor lane curbs along Z boundaries so the walkable depth band is unmistakable.
            L.Block("BackCurb", env, new Vector3(-7f, 0f, 3.05f), new Vector3(LevelEnd + 2f, 0.18f, 3.35f), W._wall);
            L.Block("FrontCurb_A", env, new Vector3(-7f, 0f, -3.25f), new Vector3(PitX0, 0.08f, -3.05f), W._wall);
            L.Block("FrontCurb_B", env, new Vector3(PitX1, 0f, -3.25f), new Vector3(LevelEnd + 2f, 0.08f, -3.05f), W._wall);

            // ---------- beat 1: weaving slalom aisle (back -> front -> back) ----------
            W.Platform("StartPallet", "vh1jegi", props, new Bounds(new Vector3(2.0f, 0.25f, 0f), new Vector3(2.4f, 0.5f, 2.2f)));

            // Back lane blocked at x=6.5 -> weave toward front (-Z)
            W.Platform("Slalom_BackWall", "vgyidauaw", props, new Bounds(new Vector3(6.6f, 0.95f, 1.35f), new Vector3(2.8f, 1.9f, 3.0f)));
            W.PropGlb("AFrameBarrier_Derelict", props, new Vector3(6.4f, 0f, -0.35f), 1.6f, 12f);
            W.PropGlb("ConeLarge_Derelict", props, new Vector3(5.0f, 0f, -2.35f), 0.9f, 20f);

            // Front lane blocked at x=12.2 -> weave into back (+Z)
            W.Platform("Slalom_FrontWall", "vhtibbe", props, new Bounds(new Vector3(12.2f, 0.92f, -1.45f), new Vector3(2.8f, 1.84f, 2.8f)));
            W.PropGlb("ExtinguisherPowder_Derelict", props, new Vector3(11.8f, 0f, 0.1f), 1.3f, -25f);

            // ---------- beat 2: depth crate-push puzzle onto high loading dock ----------
            W.Platform("CrateStack_Dock", "vh3lbfy", props, new Bounds(new Vector3(25.2f, 0.85f, 0.5f), new Vector3(4.6f, 1.7f, 3.8f)));
            W.Platform("FrontGuard_Crate", "tdgecegda", props, new Bounds(new Vector3(21.0f, 0.65f, -1.65f), new Vector3(2.4f, 1.3f, 2.1f)));

            var pushCrate = new GameObject("PlasticCrate_Pushable");
            pushCrate.transform.SetParent(props);
            pushCrate.transform.position = new Vector3(18.6f, 0f, 1.55f);
            var pcRb = pushCrate.AddComponent<Rigidbody>();
            pcRb.isKinematic = true;
            pcRb.interpolation = RigidbodyInterpolation.Interpolate;
            pushCrate.AddComponent<Tiny.Pushable>();
            var pcCol = pushCrate.AddComponent<BoxCollider>();
            pcCol.center = new Vector3(0f, 0.475f, 0f);
            pcCol.size = new Vector3(1.05f, 0.95f, 1.0f);
            pushCrate.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = 24.5f;
            W.FitWh("vifpceyaw", pushCrate.transform, new Bounds(new Vector3(18.6f, 0.475f, 1.55f), new Vector3(1.05f, 0.95f, 1.0f)), true);

            // ---------- beat 3: wide grand hall + depth-staggered catwalks over the pit ----------
            W.Platform("Bridge_BackLane", "wdkmabe", props, new Bounds(new Vector3(30.4f, 1.52f, 1.55f), new Vector3(4.4f, 0.35f, 1.45f)));
            L.Block("Bridge_SupportL", env, new Vector3(28.5f, 0f, 1.25f), new Vector3(29.0f, 1.38f, 1.85f), W._wall);
            L.Block("Bridge_SupportR", env, new Vector3(32.0f, -8f, 1.25f), new Vector3(32.5f, 1.38f, 1.85f), W._wall);
            W.Platform("MidPit_Island", "vh1jeck", props, new Bounds(new Vector3(34.5f, 0.72f, -0.15f), new Vector3(2.7f, 1.44f, 2.2f)));
            L.Block("MidPit_Pillar", env, new Vector3(33.7f, -8f, -0.8f), new Vector3(35.3f, 0.55f, 0.5f), W._wall);
            W.Platform("Pit_FrontDock", "vhtibbe", props, new Bounds(new Vector3(39.4f, 0.78f, -1.1f), new Vector3(3.8f, 1.56f, 2.6f)));
            W.Platform("StepDown_Pallet", "vh1jegi", props, new Bounds(new Vector3(42.8f, 0.38f, -0.6f), new Vector3(2.2f, 0.76f, 2.4f)));

            // ---------- beat 4: final tight sprint & rolling shutter exit ----------
            W.Platform("SprintObstacle_A", "tdgecegda", props, new Bounds(new Vector3(47.2f, 0.65f, 1.3f), new Vector3(2.2f, 1.3f, 2.4f)));
            W.Platform("SprintHurdle_Pallet", "vh1jeck", props, new Bounds(new Vector3(52.0f, 0.38f, -0.3f), new Vector3(2.2f, 0.76f, 2.8f)));
            W.PropGlb("SteelBollard_Derelict", props, new Vector3(55.4f, 0f, -1.8f), 2.1f, 0f);
            W.PropGlb("SteelBollard_Derelict", props, new Vector3(55.4f, 0f, 1.8f), 2.1f, 180f);

            // ---------- towering industrial backdrop on BOTH sides for 360° third-person view ----------
            float[] rackXs = { 3f, 14f, 26f, 39f, 51f };
            for (int i = 0; i < rackXs.Length; i++)
            {
                W.PropWh(i % 2 == 0 ? "wbslaikga" : "vhtmaifaw", props, new Vector3(rackXs[i], 0f, 4.8f), 13.5f, i % 2 == 0 ? 0f : 180f, castShadows: false);
                W.PropWh(i % 2 == 0 ? "vhtmaifaw" : "wbslaikga", props, new Vector3(rackXs[i], 0f, -5.0f), 13.5f, i % 2 == 0 ? 180f : 0f, castShadows: false);
            }
            W.PropWh("wbuidixga", props, new Vector3(14.5f, 0f, 4.1f), 3.4f, 0f, castShadows: false);
            W.PropWh("vh2jfjes", props, new Vector3(28.0f, 0f, 3.8f), 7.2f, -10f, castShadows: false);
            W.PropWh("virqcfw", props, new Vector3(44.5f, 0f, 3.5f), 4.0f, 145f, castShadows: false);
            W.PropWh("tewscfuda", props, new Vector3(49.5f, 0f, -2.0f), 1.15f, 20f, castShadows: false);
            W.PropGlb("ForkliftSign_Derelict", env, new Vector3(12.0f, 3.8f, 7.2f), 1.1f, 180f);
            W.PropGlb("ForkliftSign_Derelict", env, new Vector3(47.0f, 3.8f, 7.2f), 1.1f, 180f);

            // ---------- lighting: moody amber aisle beacons + cyan pit contrast ----------
            var bay1 = L.NewLight("BayLamp_Slalom", LightType.Spot, env, new Color(1f, 0.78f, 0.5f), 58f);
            bay1.transform.position = new Vector3(10.5f, 6.8f, 1.2f);
            bay1.transform.rotation = Quaternion.LookRotation(new Vector3(10.5f, 0f, 0.2f) - bay1.transform.position);
            bay1.range = 15f; bay1.spotAngle = 76f; bay1.shadows = LightShadows.None;

            W.PropGlb("DockLight_Derelict", env, new Vector3(21.0f, 5.2f, 6.8f), 1.5f, 180f);
            var bay2 = L.NewLight("BayLamp_Puzzle", LightType.Spot, env, new Color(1f, 0.76f, 0.45f), 68f);
            bay2.transform.position = new Vector3(21.0f, 6.5f, 1.8f);
            bay2.transform.rotation = Quaternion.LookRotation(new Vector3(21.0f, 0f, 0.8f) - bay2.transform.position);
            bay2.range = 16f; bay2.spotAngle = 82f; bay2.shadows = LightShadows.None;

            var pitLamp = L.NewLight("PitLamp_Hall", LightType.Spot, env, new Color(0.68f, 0.84f, 1f), 78f);
            pitLamp.transform.position = new Vector3(34.5f, 8.2f, 1.0f);
            pitLamp.transform.rotation = Quaternion.LookRotation(new Vector3(34.5f, 0f, 0f) - pitLamp.transform.position);
            pitLamp.range = 20f; pitLamp.spotAngle = 88f; pitLamp.shadows = LightShadows.None;

            var bay3 = L.NewLight("BayLamp_Sprint", LightType.Spot, env, new Color(1f, 0.76f, 0.45f), 62f);
            bay3.transform.position = new Vector3(49.5f, 6.6f, 0f);
            bay3.transform.rotation = Quaternion.LookRotation(new Vector3(49.5f, 0f, 0f) - bay3.transform.position);
            bay3.range = 16f; bay3.spotAngle = 78f; bay3.shadows = LightShadows.None;

            // ---------- locked exit shutter doorway (requires Fuse + Electric Drill!) ----------
            L.Block("DoorFrame_L", env, new Vector3(DoorX0 - 0.5f, 0f, -8.5f), new Vector3(DoorX0, 14.5f, -2.1f), W._shutter);
            L.Block("DoorFrame_R", env, new Vector3(DoorX0 - 0.5f, 0f, 2.1f), new Vector3(DoorX0, 14.5f, 8.5f), W._shutter);
            var shutterGo = L.Block("ShutterBlade", env, new Vector3(DoorX0 - 0.4f, 0f, -2.1f), new Vector3(DoorX0 + 0.1f, 9f, 2.1f), W._shutter);
            shutterGo.isStatic = false;
            var lockedShutter = shutterGo.AddComponent<Tiny.TinyLockedGate>();
            lockedShutter.OpenOffset = new Vector3(0f, 2.2f, 0f);
            lockedShutter.OpenSpeed = 1.5f;
            shutterGo.AddComponent<Tiny.Resettable>();
            L.Block("Door_WarmBack", env, new Vector3(DoorX0 + 4.5f, -0.5f, -6f), new Vector3(DoorX0 + 5.5f, 9f, 6f), L._outside);

            var doorLight = L.NewLight("ShutterLight", LightType.Spot, env, new Color(1f, 0.88f, 0.65f), 115f);
            doorLight.transform.position = new Vector3(DoorX0 + 2.8f, 1.0f, 0f);
            doorLight.transform.rotation = Quaternion.LookRotation(new Vector3(DoorX0 - 6f, 0f, 0f) - doorLight.transform.position);
            doorLight.range = 16f; doorLight.spotAngle = 86f; doorLight.shadows = LightShadows.None;
            var dz = doorLight.gameObject.AddComponent<Tiny.LightZone>();
            dz.MinX = DoorX0 - 4f; dz.MaxX = LevelEnd + 4f; dz.FullIntensity = doorLight.intensity;

            // ---------- escape puzzle: Electric Drill (Beat 1) + Power Fuse (Beat 3) -> Breaker & Shutter Lock ----------
            L.SpawnToolPickup(logic, Tiny.TinyToolKind.Drill, "ELECTRIC DRILL", new Vector3(13.8f, 0f, 2.1f));
            L.SpawnToolPickup(logic, Tiny.TinyToolKind.Fuse, "POWER FUSE", new Vector3(41.2f, 0f, -2.1f));
            L.BuildToolProp("SM_HandForklift_01a", "HandForklift_01a", props, new Vector3(45.5f, 0f, -2.2f), 1.35f, 125f, castShadows: false);
            L.BuildToolProp("SM_Cord_01a", "Cord_01a", props, new Vector3(54.5f, 0.02f, 1.2f), 0.12f, 20f, castShadows: false);

            var stBreaker = L.SpawnRepairStation(
                logic, "Station_Breaker", Tiny.TinyToolKind.Fuse,
                "NEED POWER FUSE FOR BREAKER", "INSTALLING POWER FUSE...", "SHUTTER POWER RESTORED",
                new Vector3(53.5f, 0f, 2.1f), new Vector3(DoorX0 - 0.3f, 0f, 1.5f), lockedShutter, isGenerator: false);

            var stShutterLock = L.SpawnRepairStation(
                logic, "Station_ShutterLock", Tiny.TinyToolKind.Drill,
                "NEED ELECTRIC DRILL TO UNBOLT", "UNBOLTING SHUTTER CLAMP...", "SHUTTER UNBOLTED",
                new Vector3(56.5f, 0f, -1.8f), new Vector3(DoorX0 - 0.3f, 0f, -1.4f), lockedShutter, isGenerator: false);

            lockedShutter.RequiredStations = new[] { stBreaker, stShutterLock };

            // ---------- cinematic camera zones (calibrated for PUBG Third-Person) ----------
            W.CameraZone("CamZone_Slalom", logic, new Vector3(8.5f, 2f, 0f), new Vector3(15f, 6f, 9f), zoomIn: 0.25f, pitchOffset: -1.0f);
            W.CameraZone("CamZone_GrandHall", logic, new Vector3(34.5f, 2f, 0f), new Vector3(14f, 8f, 10f), zoomIn: -1.4f, pitchOffset: 4.0f);
            W.CameraZone("CamZone_ExitAlley", logic, new Vector3(51.0f, 2f, 0f), new Vector3(12f, 6f, 9f), zoomIn: 0.35f, pitchOffset: -1.5f);

            // ---------- player (PUBG Third-Person + Depth) & right-shoulder camera ----------
            var player = L.BuildPlayer(new Vector3(0f, 0.05f, 0f));
            player.AllowDepth = true;
            player.ThirdPerson = true;
            player.MinZ = MinZ;
            player.MaxZ = MaxZ;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogColor;
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.08f; cam.farClipPlane = 85f;
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<Tiny.TinyCamera>();
            follow.Target = player;
            follow.ThirdPerson = true;
            follow.ThirdPersonDistance = 2.85f;
            follow.ThirdPersonHeight = 1.18f;
            follow.ThirdPersonPitch = 11f;
            follow.ShoulderOffset = 0.42f;
            follow.ThirdPersonYaw = 90f;
            follow.SnapTo();

            // ---------- checkpoints, hazards, exit ----------
            var spawn = new GameObject("Spawn").transform;
            spawn.SetParent(logic);
            spawn.position = player.transform.position;
            L.Zone("Checkpoint_1", logic, Tiny.ZoneKind.Checkpoint, new Vector3(25.2f, 2.6f, 0.5f), new Vector3(3.2f, 2f, 3.6f), new Vector3(25.2f, 1.85f, 1.1f));
            L.Zone("Checkpoint_2", logic, Tiny.ZoneKind.Checkpoint, new Vector3(39.4f, 2.5f, -1.1f), new Vector3(3.2f, 2f, 3.2f), new Vector3(39.4f, 1.75f, -1.1f));
            L.Zone("Kill_Pit", logic, Tiny.ZoneKind.Kill, new Vector3((PitX0 + PitX1) * 0.5f, -4f, 0f), new Vector3(PitX1 - PitX0, 2f, 12f));
            L.Zone("Kill_Void", logic, Tiny.ZoneKind.Kill, new Vector3(26f, -12f, 0f), new Vector3(160f, 2f, 24f));
            L.Zone("End_DeepStorage", logic, Tiny.ZoneKind.End, new Vector3(DoorX0 + 2.2f, 1f, 0f), new Vector3(1.5f, 2f, 4.2f));

            // ---------- UI, 4-way touch controls, sound & game controller ----------
            var (fade, endText) = L.BuildUi();
            TinyTouchBuilder.Build(depthMode: true);
            var gameGo = new GameObject("Game");
            var sounds = gameGo.AddComponent<Tiny.TinySounds>();
            sounds.Steps = new[] { L.Clip("step_1"), L.Clip("step_2"), L.Clip("step_3"), L.Clip("step_4") };
            sounds.Jump = L.Clip("jump"); sounds.Land = L.Clip("land");
            sounds.Scrape = L.Clip("scrape_loop"); sounds.Clang = L.Clip("clang"); sounds.WoodThud = L.Clip("wood_thud");
            sounds.Rain = L.RecordedClip("rain_loop_rec_d") ?? L.Clip("rain_loop");
            sounds.RainVolume = 0.14f;
            sounds.Drone = L.Clip("drone_loop");
            sounds.DroneVolume = 0.25f;
            sounds.Death = L.Clip("death"); sounds.EndSwell = L.Clip("end_swell");

            var game = gameGo.AddComponent<Tiny.TinyGame>();
            game.Player = player;
            game.Cam = follow;
            game.Respawn = spawn;
            game.Fade = fade;
            game.EndText = endText;
            game.NextScene = "";

            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Scenes")) AssetDatabase.CreateFolder("Assets/Tiny", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.Exception($"Could not save {ScenePath}");
            AssetDatabase.Refresh();
            L.SetSceneOrder();
            Debug.Log($"[Tiny] Deep Storage level built: {ScenePath}");
        }
    }
}
