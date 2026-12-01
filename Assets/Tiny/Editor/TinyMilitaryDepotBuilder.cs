using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using L = Tiny.EditorTools.TinyLevelBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Builds Level 4 ("TinyMilitaryDepot"): a rain-swept military supply depot using the
    /// vicevoxel Military Supplies URP pack.
    /// Menu: Tiny/Build Military Depot Level.
    /// </summary>
    public static class TinyMilitaryDepotBuilder
    {
        const string ScenePath = "Assets/Tiny/Scenes/TinyMilitaryDepot.unity";
        const string MilPrefabDir = "Assets/vicevoxel/Military Supplies-URP/prefab";

        const float PitX0 = 18.0f, PitX1 = 22.5f;
        const float DoorX0 = 56.0f, DoorGap = 1.25f, LevelEnd = 61.5f;

        [MenuItem("Tiny/Build Military Depot Level")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void Build()
        {
            AssetDatabase.Refresh();
            L.CreateMaterials();

            var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tiny/Materials/WarehouseFloor.mat") ?? L._floor;
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tiny/Materials/WarehouseWall.mat") ?? L._wall;
            var shutterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tiny/Materials/WarehouseShutter.mat") ?? L._wall;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = new GameObject("Environment").transform;
            var props = new GameObject("Props").transform;
            var logic = new GameObject("Logic").transform;
            var fx = new GameObject("FX").transform;

            // ---------- atmosphere ----------
            var fogColor = new Color(0.025f, 0.032f, 0.042f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.14f, 0.18f);
            RenderSettings.ambientEquatorColor = new Color(0.06f, 0.07f, 0.09f);
            RenderSettings.ambientGroundColor = new Color(0.025f, 0.025f, 0.03f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.fogColor = fogColor;
            RenderSettings.reflectionIntensity = 0.15f;

            var moon = L.NewLight("DepotMoon", LightType.Directional, env, new Color(0.55f, 0.7f, 1f), 0.44f);
            moon.transform.rotation = Quaternion.Euler(44f, -22f, 0f);
            moon.shadows = LightShadows.Soft;

            // ---------- concrete apron, trench pit, bunker 360° walls & ceiling ----------
            L.Block("Floor_A", env, new Vector3(-8f, -1f, -9f), new Vector3(PitX0, 0f, 9f), floorMat);
            L.Block("Floor_B", env, new Vector3(PitX1, -1f, -9f), new Vector3(LevelEnd + 6f, 0f, 9f), floorMat);
            L.Block("BackWall", env, new Vector3(-10f, -8f, 7.8f), new Vector3(LevelEnd + 6f, 16.5f, 8.8f), wallMat);
            L.Block("FrontWall", env, new Vector3(-10f, -8f, -8.8f), new Vector3(LevelEnd + 6f, 16.5f, -7.8f), wallMat);
            L.Block("Ceiling", env, new Vector3(-10f, 15.5f, -8.8f), new Vector3(LevelEnd + 6f, 16.5f, 8.8f), wallMat);
            L.Block("Pit_WallL", env, new Vector3(PitX0 - 0.4f, -8f, -9f), new Vector3(PitX0, -1f, 9f), wallMat);
            L.Block("Pit_WallR", env, new Vector3(PitX1, -8f, -9f), new Vector3(PitX1 + 0.4f, -1f, 9f), wallMat);
            L.Block("StartWall", env, new Vector3(-9f, 0f, -9f), new Vector3(-8f, 16f, 9f), wallMat);

            L.Block("BackCurb", env, new Vector3(-7f, 0f, 3.05f), new Vector3(LevelEnd + 2f, 0.16f, 3.35f), wallMat);
            L.Block("FrontCurb_A", env, new Vector3(-7f, 0f, -3.35f), new Vector3(PitX0, 0.12f, -3.05f), wallMat);
            L.Block("FrontCurb_B", env, new Vector3(PitX1, 0f, -3.35f), new Vector3(LevelEnd + 2f, 0.12f, -3.05f), wallMat);

            // ---------- beat 1: ammo crate -> rolling medical cart -> airdrop cargo ----------
            Platform("AmmoStep", "VV_ammo_crate", props, new Bounds(new Vector3(4.2f, 0.375f, 0.1f), new Vector3(2.4f, 0.75f, 2.2f)));
            Platform("AirdropPlatform", "VV_airdrop_001", props, new Bounds(new Vector3(15.75f, 0.975f, 0.2f), new Vector3(4.5f, 1.95f, 3.6f)));

            var cart = new GameObject("MedicalCart_Pushable");
            cart.transform.SetParent(props);
            cart.transform.position = new Vector3(8.5f, 0f, 0f);
            var cartRb = cart.AddComponent<Rigidbody>();
            cartRb.isKinematic = true;
            cartRb.interpolation = RigidbodyInterpolation.Interpolate;
            cart.AddComponent<Tiny.Pushable>();
            var cartCol = cart.AddComponent<BoxCollider>();
            cartCol.center = new Vector3(0f, 0.525f, 0f);
            cartCol.size = new Vector3(1.15f, 1.05f, 1.0f);
            cart.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = 14.0f;
            FitMil("VV_Medical_Cart", cart.transform, new Bounds(new Vector3(8.5f, 0.525f, 0f), new Vector3(1.15f, 1.05f, 1.0f)), true);

            // ---------- beat 2: timber bridge across the trench pit ----------
            const float beamLen = 5.4f, beamThick = 0.35f;
            var bridge = new GameObject("SupplyPlank_Bridge");
            bridge.transform.SetParent(props);
            bridge.transform.position = new Vector3(PitX0 - 0.35f, 1.95f - beamThick * 0.5f, 0f);
            var brRb = bridge.AddComponent<Rigidbody>();
            brRb.isKinematic = true;
            brRb.interpolation = RigidbodyInterpolation.Interpolate;
            bridge.AddComponent<Tiny.TopplePlank>();
            bridge.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = PitX1 + 0.5f;
            var brCol = bridge.AddComponent<BoxCollider>();
            brCol.center = new Vector3(0f, beamLen * 0.5f, 0f);
            brCol.size = new Vector3(beamThick, beamLen, 1.45f);
            var beamPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tiny/Art/Warehouse/wdkmabe/wdkmabe.fbx");
            L.FitPrefab(beamPrefab, "BridgeBeam", bridge.transform, new Bounds(bridge.transform.position + Vector3.up * (beamLen * 0.5f), new Vector3(beamThick * 1.4f, beamLen, 1.45f)), true, 1, L._wall);

            Platform("ShellStackPlatform", "VV_ArtyShellCrateStack", props, new Bounds(new Vector3(24.75f, 0.975f, 0.2f), new Vector3(4.5f, 1.95f, 3.4f)));

            // ---------- beat 3: foot locker step, shell hurdle, petrol canister -> supply crate ----------
            Platform("FootLockerStep", "VV_FootLocker", props, new Bounds(new Vector3(28.7f, 0.45f, 0.1f), new Vector3(2.4f, 0.9f, 2.2f)));

            var shellHurdle = PropMil("VV_ArtyShellTube", props, new Vector3(32.0f, 0f, 0f), 0.9f, 90f, castShadows: true);
            L.AddBoundsCollider(shellHurdle, 0.9f);

            var canister = new GameObject("PetrolCanister_Pushable");
            canister.transform.SetParent(props);
            canister.transform.position = new Vector3(35.5f, 0f, 0f);
            var canRb = canister.AddComponent<Rigidbody>();
            canRb.isKinematic = true;
            canRb.interpolation = RigidbodyInterpolation.Interpolate;
            canister.AddComponent<Tiny.Pushable>();
            var canCol = canister.AddComponent<BoxCollider>();
            canCol.center = new Vector3(0f, 0.525f, 0f);
            canCol.size = new Vector3(0.95f, 1.05f, 0.95f);
            canister.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = 40.5f;
            FitMil("VV_petrolcanister_a", canister.transform, new Bounds(new Vector3(35.5f, 0.525f, 0f), new Vector3(0.95f, 1.05f, 0.95f)), true);

            Platform("SupplyCratePlatform", "VV_Medical_Crate", props, new Bounds(new Vector3(42.25f, 1.0f, 0.2f), new Vector3(4.5f, 2.0f, 3.4f)));

            // ---------- beat 4: weapon crate & ammo box to bunker gate ----------
            Platform("WeaponCrateStep", "VV_Weapon_Supply_Crate", props, new Bounds(new Vector3(47.2f, 0.7f, 0.1f), new Vector3(2.8f, 1.4f, 2.6f)));
            Platform("AmmoBoxStep", "VV_ammobox_001", props, new Bounds(new Vector3(51.4f, 0.4f, 0.1f), new Vector3(2.0f, 0.8f, 2.0f)));

            // ---------- military backdrop ----------
            BuildBackdrop(props);

            // ---------- lighting ----------
            var bay1 = L.NewLight("DepotLamp_1", LightType.Spot, env, new Color(1f, 0.8f, 0.5f), 85f);
            bay1.transform.position = new Vector3(8f, 8f, 0f);
            bay1.transform.rotation = Quaternion.LookRotation(Vector3.down);
            bay1.range = 18f; bay1.spotAngle = 80f; bay1.shadows = LightShadows.None;

            var bay2 = L.NewLight("DepotLamp_2", LightType.Spot, env, new Color(0.75f, 0.88f, 1f), 75f);
            bay2.transform.position = new Vector3(36f, 8f, 0f);
            bay2.transform.rotation = Quaternion.LookRotation(Vector3.down);
            bay2.range = 20f; bay2.spotAngle = 82f; bay2.shadows = LightShadows.None;

            var alarm = L.NewLight("AlarmFlicker", LightType.Point, env, new Color(1f, 0.45f, 0.25f), 16f);
            alarm.transform.position = new Vector3(24.5f, 5.5f, -0.5f);
            alarm.range = 11f; alarm.shadows = LightShadows.None;
            alarm.gameObject.AddComponent<Tiny.LightFlicker>();

            // ---------- locked bunker exit gate (opens after Fuel Generator + Drill Bolt Lock!) ----------
            L.Block("BunkerWall_L", env, new Vector3(DoorX0, 0f, -8.5f), new Vector3(DoorX0 + 1.1f, 16f, -2.5f), shutterMat);
            L.Block("BunkerWall_R", env, new Vector3(DoorX0, 0f, 2.5f), new Vector3(DoorX0 + 1.1f, 16f, 8.5f), shutterMat);
            var gateGo = L.Block("BunkerGate", env, new Vector3(DoorX0, 0f, -2.5f), new Vector3(DoorX0 + 1.1f, 16f, 2.5f), shutterMat);
            gateGo.isStatic = false;
            var lockedGate = gateGo.AddComponent<Tiny.TinyLockedGate>();
            lockedGate.OpenOffset = new Vector3(0f, 2.2f, 0f);
            lockedGate.OpenSpeed = 1.5f;
            gateGo.AddComponent<Tiny.Resettable>();

            var outside = L.Part(PrimitiveType.Cube, "OutsideLight", env, new Vector3(DoorX0 + 3.2f, 0.01f, 0f), new Vector3(4.5f, 0.02f, 5.2f), L._outside);
            outside.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var doorLight = L.NewLight("GateLight", LightType.Spot, env, new Color(1f, 0.88f, 0.65f), 110f);
            doorLight.transform.position = new Vector3(DoorX0 + 3.5f, 0.9f, 0f);
            doorLight.transform.rotation = Quaternion.LookRotation(new Vector3(DoorX0 - 6f, 0f, 0f) - doorLight.transform.position);
            doorLight.range = 16f; doorLight.spotAngle = 86f; doorLight.shadows = LightShadows.None;
            var dz = doorLight.gameObject.AddComponent<Tiny.LightZone>();
            dz.MinX = DoorX0 - 4f; dz.MaxX = LevelEnd + 4f; dz.FullIntensity = doorLight.intensity;

            // ---------- escape puzzle: Fuel Can -> Generator, Electric Drill -> Gate Lock ----------
            L.SpawnToolPickup(logic, Tiny.TinyToolKind.FuelCan, "GAS CANISTER", new Vector3(29.8f, 0f, 2.0f));
            var stGen = L.SpawnRepairStation(
                logic, "Station_Generator", Tiny.TinyToolKind.FuelCan,
                "NEED GAS CANISTER FOR GENERATOR", "REFUELING GENERATOR...", "GENERATOR POWER ONLINE",
                new Vector3(39.5f, 0f, 2.15f), new Vector3(DoorX0, 0f, 1.6f), lockedGate, isGenerator: true);

            L.SpawnToolPickup(logic, Tiny.TinyToolKind.Drill, "ELECTRIC DRILL", new Vector3(46.8f, 0f, -2.1f));
            var stLock = L.SpawnRepairStation(
                logic, "Station_GateBolt", Tiny.TinyToolKind.Drill,
                "NEED ELECTRIC DRILL FOR GATE LOCK", "DRILLING GATE BOLTS...", "GATE BOLTS REMOVED",
                new Vector3(54.8f, 0f, -1.7f), new Vector3(DoorX0, 0f, -1.5f), lockedGate, isGenerator: false);

            lockedGate.RequiredStations = new[] { stGen, stLock };

            // ---------- subtle rain outside the gate & skylight ----------
            BuildRain(fx, 10f);

            // ---------- cinematic camera zones (PUBG Third-Person) ----------
            TinyWarehouseBuilder.CameraZone("CamZone_DepotPit", logic, new Vector3(20.2f, 2f, 0f), new Vector3(9f, 7f, 9f), zoomIn: -1.1f, pitchOffset: 3.5f);

            // ---------- player (Third-Person + Depth) & PUBG right-shoulder camera ----------
            var player = L.BuildPlayer(new Vector3(0f, 0.05f, 0f));
            player.AllowDepth = true;
            player.ThirdPerson = true;
            player.MinZ = -2.85f;
            player.MaxZ = 2.85f;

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

            // ---------- checkpoints, hazards, end ----------
            var spawn = new GameObject("Spawn").transform;
            spawn.SetParent(logic);
            spawn.position = player.transform.position;
            L.Zone("Checkpoint_1", logic, Tiny.ZoneKind.Checkpoint, new Vector3(15.5f, 2.7f, 0f), new Vector3(2.8f, 2f, 3.6f), new Vector3(15.5f, 2.0f, 0f));
            L.Zone("Checkpoint_2", logic, Tiny.ZoneKind.Checkpoint, new Vector3(24.5f, 2.7f, 0f), new Vector3(2.8f, 2f, 3.4f), new Vector3(24.5f, 2.0f, 0f));
            L.Zone("Checkpoint_3", logic, Tiny.ZoneKind.Checkpoint, new Vector3(42.0f, 2.75f, 0f), new Vector3(2.8f, 2f, 3.4f), new Vector3(42.0f, 2.05f, 0f));
            L.Zone("Kill_Pit", logic, Tiny.ZoneKind.Kill, new Vector3((PitX0 + PitX1) * 0.5f, -4f, 0f), new Vector3(PitX1 - PitX0, 2f, 14f));
            L.Zone("Kill_Void", logic, Tiny.ZoneKind.Kill, new Vector3(26f, -12f, 0f), new Vector3(160f, 2f, 24f));
            L.Zone("End_Depot", logic, Tiny.ZoneKind.End, new Vector3(DoorX0 + 2.4f, 1f, 0f), new Vector3(1.5f, 2f, 4.8f));

            // ---------- UI, 4-way touch controls, sound, game ----------
            var (fade, endText) = L.BuildUi();
            TinyTouchBuilder.Build(depthMode: true);
            var gameGo = new GameObject("Game");
            var sounds = gameGo.AddComponent<Tiny.TinySounds>();
            sounds.Steps = new[] { L.Clip("step_1"), L.Clip("step_2"), L.Clip("step_3"), L.Clip("step_4") };
            sounds.Jump = L.Clip("jump"); sounds.Land = L.Clip("land");
            sounds.Scrape = L.Clip("scrape_loop"); sounds.Clang = L.Clip("clang"); sounds.WoodThud = L.Clip("wood_thud");
            sounds.Rain = L.RecordedClip("rain_loop_rec_d") ?? L.Clip("rain_loop");
            sounds.RainVolume = 0.16f;
            sounds.Drone = L.Clip("drone_loop");
            sounds.DroneVolume = 0.25f;
            sounds.Death = L.Clip("death"); sounds.EndSwell = L.Clip("end_swell");

            var game = gameGo.AddComponent<Tiny.TinyGame>();
            game.Player = player;
            game.Cam = follow;
            game.Respawn = spawn;
            game.Fade = fade;
            game.EndText = endText;
            game.NextScene = "TinyDeepStorage";

            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Scenes")) AssetDatabase.CreateFolder("Assets/Tiny", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.Exception($"Could not save {ScenePath}");
            AssetDatabase.Refresh();
            L.SetSceneOrder();
            Debug.Log($"[Tiny] Military Depot level built: {ScenePath}");
        }

        static void BuildBackdrop(Transform props)
        {
            // Heavy military supply backdrop (all simplified, bounded, and non-shadow-casting).
            PropMil("VV_Medical_Crate_Open", props, new Vector3(1.5f, 0f, 2.8f), 1.4f, 15f, maxLength: 2.8f);
            PropMil("VV_Health_Generic", props, new Vector3(3.0f, 0f, 2.4f), 0.85f, -15f, maxLength: 1.8f);
            PropMil("VV_aidbox_001", props, new Vector3(6.2f, 0f, 3.0f), 0.9f, 10f, maxLength: 2.0f);
            PropMil("VV_crate_bomb_rack", props, new Vector3(11.5f, 0f, 5.4f), 4.8f, 0f, maxLength: 5.5f);
            PropMil("VV_Airfield_Crate_1", props, new Vector3(26.0f, 0f, 5.4f), 2.4f, -10f, maxLength: 5.0f);
            PropMil("VV_MilitaryCrate", props, new Vector3(31.5f, 0f, 4.8f), 2.2f, 12f, maxLength: 4.0f);
            PropMil("VV_Airfield_Crate_2", props, new Vector3(38.0f, 0f, 5.4f), 2.4f, 180f, maxLength: 5.0f);
            PropMil("VV_crate_bomb_rack", props, new Vector3(45.5f, 0f, 5.4f), 4.8f, 0f, maxLength: 5.5f);
            PropMil("VV_SilverBullets", props, new Vector3(34.0f, 0f, 3.2f), 1.1f, 20f, maxLength: 2.5f);
            PropMil("VV_grenades", props, new Vector3(49.2f, 0f, 2.8f), 0.85f, -25f, maxLength: 1.8f);
            PropMil("VV_ammo_can_small", props, new Vector3(53.0f, 0f, 2.6f), 0.8f, 15f, maxLength: 1.6f);
            PropMil("VV_ArtyShellCrateFull", props, new Vector3(53.2f, 0f, 4.6f), 1.6f, -10f, maxLength: 3.2f);
            PropMil("VV_CompB", props, new Vector3(13.2f, 0f, 2.8f), 0.95f, 30f, maxLength: 2.0f);

            // Mirror military supplies along the opposite (-Z) side for 360° Third-Person immersion.
            PropMil("VV_MilitaryCrate", props, new Vector3(3.5f, 0f, -4.6f), 2.1f, -20f, maxLength: 4.0f);
            PropMil("VV_crate_bomb_rack", props, new Vector3(12.0f, 0f, -5.4f), 4.8f, 180f, maxLength: 5.5f);
            PropMil("VV_Airfield_Crate_1", props, new Vector3(27.5f, 0f, -5.4f), 2.4f, 170f, maxLength: 5.0f);
            PropMil("VV_Medical_Crate_Open", props, new Vector3(34.5f, 0f, -4.2f), 1.4f, -165f, maxLength: 2.8f);
            PropMil("VV_crate_bomb_rack", props, new Vector3(45.5f, 0f, -5.4f), 4.8f, 180f, maxLength: 5.5f);
            PropMil("VV_Airfield_Crate_2", props, new Vector3(52.5f, 0f, -4.8f), 2.3f, 0f, maxLength: 4.5f);
        }

        static void BuildRain(Transform fx, float camX)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Tiny/Materials/RainStreak.mat")
                   ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Tiny/Materials/FarmRain.mat");
            if (!mat) return;
            var go = new GameObject("Rain");
            go.transform.SetParent(fx, false);
            go.transform.SetPositionAndRotation(new Vector3(camX, 14f, 5f), Quaternion.Euler(90f, 0f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.prewarm = false;
            m.startLifetime = 1.0f; m.startSpeed = new ParticleSystem.MinMaxCurve(18f, 24f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.014f); m.maxParticles = 900;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.76f, 0.9f, 0.1f), new Color(0.75f, 0.8f, 0.92f, 0.22f));
            var em = ps.emission; em.rateOverTime = 600f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(40f, 10f, 0.1f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.055f; r.lengthScale = 1f;
            r.maxParticleSize = 0.004f;
            go.AddComponent<Tiny.FollowCameraX>();
        }

        static void Platform(string name, string prefabId, Transform parent, Bounds b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = b.center;
            go.AddComponent<BoxCollider>().size = b.size;
            go.isStatic = true;
            FitMil(prefabId, go.transform, b, false);
        }

        static GameObject PropMil(string prefabId, Transform parent, Vector3 bottomCenter, float height, float yaw, bool castShadows = false, float maxLength = 0f)
        {
            float span = maxLength > 0f ? maxLength : height * 3.5f;
            var b = new Bounds(bottomCenter + Vector3.up * (height * 0.5f), new Vector3(span, height, span));
            var holder = new GameObject($"Mil_{prefabId}");
            holder.transform.SetParent(parent);
            holder.transform.position = bottomCenter;
            var v = FitMil(prefabId, holder.transform, b, true, castShadows);
            if (v) v.transform.RotateAround(bottomCenter, Vector3.up, yaw);
            return holder;
        }

        static GameObject FitMil(string prefabId, Transform parent, Bounds target, bool uniform, bool castShadows = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{MilPrefabDir}/{prefabId}.prefab");
            var v = L.FitPrefab(prefab, prefabId, parent, target, uniform, -1, L._block);
            TinyMobileOptimizer.ApplyToHierarchy(v, 2200, splitByNormal: true, castShadows: castShadows);
            return v;
        }
    }
}
