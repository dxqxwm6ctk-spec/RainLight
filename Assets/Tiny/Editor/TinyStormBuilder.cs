using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using L = Tiny.EditorTools.TinyLevelBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Builds the opening level, "The Storm": straight on from the intro - the little one in
    /// the farmyard grass in a downpour, where to it a tin can is a boulder and a sandbag a
    /// hill. The yard is flooding: water creeps in from behind and keeps coming, so it has to
    /// keep moving. Ahead, a strip of warm light shows under the farmer's shed, which stands on
    /// bricks above the water. It climbs over the farm's clutter (a rusty can, firewood, a
    /// plastic bottle, a sandbag, a flower pot - real scanned props), crosses a puddle on
    /// floating leaves, and crawls in under the shed into the shed level.
    /// Menu: Tiny/Build Storm Level.
    ///
    /// Layout (x = progress; ground y = 0; 1 unit = 10 cm):
    ///   0 start · 5 can · 10 firewood · 15-24 puddle (3 leaves) · 28.5 bottle → 29-35 sandbag
    ///   · 38 can to push → 43 flower pot · 51 lightning · 56 shed on bricks, crawl under · 57.8 → shed level
    /// </summary>
    public static class TinyStormBuilder
    {
        const string ScenePath = "Assets/Tiny/Scenes/TinyStorm.unity";
        const string ShedScene = "Assets/Tiny/Scenes/TinyTestLevel.unity";

        const float PuddleX0 = 15f, PuddleX1 = 24f, WaterY = -0.35f;
        const float CanX = 5f, LogX = 10f;
        const float BottleX = 28.5f, SandbagX0 = 29f, SandbagX1 = 35f, SandbagTop = 1.6f;
        const float PushCanX = 38f, PotX = 44.2f, PotTop = 2.3f;
        const float ShedX = 56f, DoorGap = 1.25f;
        const float ShedYaw = 0f;          // turns the Fab shed so its long side faces the camera
        const string Apoc = "Assets/PlaygroundApocalypse/Prefabs/";

        static Material _mud, _water, _leaf, _vein, _brick, _rain, _splash, _shedWood, _silhouette, _gapGlow, _flood;

        [MenuItem("Tiny/Build Storm Level")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        // Builds the shed level too (so the chain works), captures stills, then plays with the bot.
        public static void BuildAndPlayTest()
        {
            try
            {
                L.Build();
                Build();
                Capture();
                System.IO.File.WriteAllText("Builds/TinyShots/status.txt", "ok");
                System.IO.File.WriteAllText("Builds/TinyShots/autopilot.flag", "1");
                EditorApplication.isPlaying = true;
            }
            catch (System.Exception e)
            {
                System.IO.Directory.CreateDirectory("Builds/TinyShots");
                System.IO.File.WriteAllText("Builds/TinyShots/status.txt", "error: " + e);
                Debug.LogException(e);
            }
        }

        public static void Build()
        {
            AssetDatabase.Refresh();
            TinyPackages.ConvertHdrpMaterials(new[] { "Assets/PlaygroundApocalypse" }.Where(AssetDatabase.IsValidFolder).ToArray());
            L.CreateMaterials();
            CreateMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = new GameObject("Environment").transform;
            var props = new GameObject("Props").transform;
            var logic = new GameObject("Logic").transform;
            var fx = new GameObject("FX").transform;

            // ---------- storm atmosphere ----------
            var night = new Color(0.025f, 0.03f, 0.045f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.085f, 0.1f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.fogColor = night;
            // No skybox: without this, wet surfaces reflect Unity's default bright sky and look grey.
            RenderSettings.reflectionIntensity = 0.12f;

            var sky = L.NewLight("StormSky", LightType.Directional, env, new Color(0.6f, 0.7f, 1f), 0.32f);
            sky.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sky.shadows = LightShadows.Soft;

            // ---------- ground and the puddle ----------
            L.Block("Ground_A", env, new Vector3(-40f, -1f, -14f), new Vector3(PuddleX0, 0f, 7f), _mud);
            L.Block("Ground_B", env, new Vector3(PuddleX1, -1f, -14f), new Vector3(ShedX + 30f, 0f, 7f), _mud);
            L.Block("PuddleBed", env, new Vector3(PuddleX0, -3f, -14f), new Vector3(PuddleX1, -2f, 7f), _mud);
            var water = L.Part(PrimitiveType.Cube, "PuddleWater", env, new Vector3((PuddleX0 + PuddleX1) / 2f, WaterY - 0.01f, -3.5f),
                               new Vector3(PuddleX1 - PuddleX0, 0.02f, 21f), _water);
            water.isStatic = true;
            L.BuildWetRipples("PuddleRipples", env, new Vector3((PuddleX0 + PuddleX1) / 2f, WaterY + 0.005f, -3.5f), new Vector2(PuddleX1 - PuddleX0, 21f), 3f);
            L.Block("BackHedge", env, new Vector3(-40f, -1f, 12f), new Vector3(ShedX + 40f, 30f, 13f), _silhouette);

            // ---------- the farmer's shed, on bricks, light spilling out underneath ----------
            BuildShed(env);

            // ---------- the way there: farm clutter at tiny scale ----------
            // A rusty can lying across the path: the first thing to hop.
            var can = L.Decor("can_rusted", props, new Vector3(CanX, 0f, 0f), 0.7f, 0f, alignLongestTo: 2, maxLength: 1.4f);
            L.AddBoundsCollider(can, 0.7f);
            // A split log of firewood.
            var log = Prop("SM_FireWood_a", props, new Vector3(LogX, 0f, 0f), 1.0f, 0f, alignLongestTo: 2, maxLength: 4f);
            L.AddBoundsCollider(log, 1.0f);

            float[] leafX = { 16.6f, 19.4f, 22.2f };
            foreach (var x in leafX) BuildLeaf(props, x);

            // A plastic bottle is the step up onto a sandbag (too tall to jump from the ground).
            var bottle = Prop("SM_BottlePlastic_SM_PlasticBottle_a", props, new Vector3(BottleX, 0f, 0f), 0.9f, 0f, alignLongestTo: 2, maxLength: 3.2f);
            L.AddBoundsCollider(bottle, 0.9f);
            var bag = Prop("SM_Sendbag_Sandbag_01", props, new Vector3((SandbagX0 + SandbagX1) / 2f, 0f, 0.3f), SandbagTop, 0f, alignLongestTo: 0, maxLength: SandbagX1 - SandbagX0);
            L.AddBoundsCollider(bag, SandbagTop);

            // A can to shove up against the flower pot, then climb: can → pot rim → down the far side.
            var pushCan = new GameObject("Can_Pushable");
            pushCan.transform.SetParent(props);
            pushCan.transform.position = new Vector3(PushCanX, 0f, 0f);
            pushCan.AddComponent<Rigidbody>().isKinematic = true;
            var pcCol = pushCan.AddComponent<BoxCollider>();
            pcCol.center = new Vector3(0f, 0.575f, 0f);
            pcCol.size = new Vector3(0.8f, 1.15f, 0.9f);
            pushCan.AddComponent<Tiny.Pushable>();
            pushCan.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = PotX;
            L.FitVisual("can_rusted", pushCan.transform, new Bounds(new Vector3(PushCanX, 0.575f, 0f), new Vector3(0.85f, 1.15f, 0.85f)), true, 1, L._rust);
            var pot = Prop("SM_Pots_b", props, new Vector3(PotX, 0f, 0f), PotTop, 0f);
            L.AddBoundsCollider(pot, PotTop);

            // ---------- the yard around it: giants in the dark ----------
            Yard(props);

            // ---------- the flood creeping in from behind ----------
            BuildFlood(fx);

            // ---------- player, camera ----------
            var player = L.BuildPlayer(new Vector3(0f, 0.05f, 0f));
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = night;
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 90f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
            var follow = camGo.AddComponent<Tiny.TinyCamera>();
            follow.Target = player;
            follow.MinX = 2f; follow.MaxX = 53f;
            camGo.transform.position = player.transform.position + follow.Offset;

            // ---------- rain + splashes ----------
            BuildRain(fx, camGo.transform.position.x);

            // ---------- lightning ----------
            var lightningGo = new GameObject("Lightning");
            lightningGo.transform.SetParent(fx);
            var thunderSrc = lightningGo.AddComponent<AudioSource>();
            thunderSrc.playOnAwake = false;
            var lightning = lightningGo.AddComponent<Tiny.Lightning>();
            lightning.Sky = sky;
            lightning.Thunder = L.RecordedClip("thunder_rec_close") ?? L.Clip("thunder");
            lightning.ExtraThunder = new[] { L.RecordedClip("thunder_rec_far"), L.RecordedClip("thunder_rec_roll") }
                .Where(c => c != null).ToArray();
            lightning.Source = thunderSrc;

            // ---------- logic ----------
            var spawn = new GameObject("Spawn").transform;
            spawn.SetParent(logic);
            spawn.position = player.transform.position;
            L.Zone("Checkpoint_Puddle", logic, Tiny.ZoneKind.Checkpoint, new Vector3(13f, 1f, 0f), new Vector3(1.5f, 2f, 2f), new Vector3(13f, 0.05f, 0f));
            L.Zone("Checkpoint_Bottle", logic, Tiny.ZoneKind.Checkpoint, new Vector3(25.5f, 1f, 0f), new Vector3(1.5f, 2f, 2f), new Vector3(25.5f, 0.05f, 0f));
            L.Zone("Checkpoint_Can", logic, Tiny.ZoneKind.Checkpoint, new Vector3(36.5f, 1f, 0f), new Vector3(1.5f, 2f, 2f), new Vector3(36.5f, 0.05f, 0f));
            L.Zone("Checkpoint_Pot", logic, Tiny.ZoneKind.Checkpoint, new Vector3(PotX, PotTop + 1f, 0f), new Vector3(1.5f, 2f, 2f), new Vector3(PotX, PotTop + 0.05f, 0f));
            L.Zone("Kill_Puddle", logic, Tiny.ZoneKind.Kill, new Vector3((PuddleX0 + PuddleX1) / 2f, -1.2f, 0f),
                   new Vector3(PuddleX1 - PuddleX0, 0.9f, 6f)).Water = true;
            L.Zone("Kill_Void", logic, Tiny.ZoneKind.Kill, new Vector3(25f, -12f, 0f), new Vector3(160f, 2f, 20f));
            var strike = new GameObject("Strike_RevealShed");
            strike.transform.SetParent(logic);
            strike.transform.position = new Vector3(51.5f, 1f, 0f);
            var sc = strike.AddComponent<BoxCollider>();
            sc.isTrigger = true; sc.size = new Vector3(1f, 3f, 3f);
            strike.AddComponent<Tiny.StrikeTrigger>();
            L.Zone("End_UnderTheShed", logic, Tiny.ZoneKind.End, new Vector3(ShedX + 1.8f, 0.6f, 0f), new Vector3(1.2f, 1.2f, 3f));

            // ---------- sound + game ----------
            var (fade, endText) = L.BuildUi();
            TinyTouchBuilder.Build();   // on-screen buttons on phones
            var gameGo = new GameObject("Game");
            var sounds = gameGo.AddComponent<Tiny.TinySounds>();
            sounds.Steps = new[] { L.Clip("step_1"), L.Clip("step_2"), L.Clip("step_3"), L.Clip("step_4") };
            sounds.Jump = L.Clip("jump"); sounds.Land = L.Clip("land");
            sounds.Scrape = L.Clip("scrape_loop");
            sounds.Rain = L.RecordedClip("rain_loop_rec_b") ?? L.Clip("storm_loop"); sounds.RainVolume = 0.28f;
            sounds.Drone = L.Clip("wind_loop"); sounds.DroneVolume = 0.22f;
            sounds.Death = L.Clip("death"); sounds.EndSwell = L.Clip("end_swell");
            sounds.SplashClip = L.Clip("splash");
            var game = gameGo.AddComponent<Tiny.TinyGame>();
            game.Player = player;
            game.Cam = follow;
            game.Respawn = spawn;
            game.Fade = fade;
            game.EndText = endText;
            game.NextScene = "TinyTestLevel";

            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Scenes")) AssetDatabase.CreateFolder("Assets/Tiny", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new System.Exception($"Could not save {ScenePath}");
            AssetDatabase.Refresh();

            L.SetSceneOrder();   // intro, storm, shed
            Debug.Log($"[Tiny] Storm level built: {ScenePath}");
        }

        // ================= pieces =================

        static void BuildLeaf(Transform parent, float x)
        {
            var leaf = new GameObject($"Leaf_{x:0.0}");
            leaf.transform.SetParent(parent);
            leaf.transform.position = new Vector3(x, WaterY + 0.02f, 0f);
            leaf.AddComponent<Rigidbody>().isKinematic = true;
            var col = leaf.AddComponent<BoxCollider>();
            col.size = new Vector3(2f, 0.12f, 1.4f);
            L.Part(PrimitiveType.Sphere, "Blade", leaf.transform, Vector3.zero, new Vector3(2.15f, 0.07f, 1.25f), _leaf);
            L.Part(PrimitiveType.Cube, "Vein", leaf.transform, new Vector3(0f, 0.035f, 0f), new Vector3(1.9f, 0.025f, 0.06f), _vein);
            var stem = L.Part(PrimitiveType.Cylinder, "Stem", leaf.transform, new Vector3(-1.2f, 0.03f, 0f), new Vector3(0.05f, 0.25f, 0.05f), _vein);
            stem.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            leaf.AddComponent<Tiny.FloatingLeaf>();
            leaf.AddComponent<Tiny.Resettable>();
        }

        // An Apocalypse-pack prop, fitted to a height and stood at bottomCenter.
        static GameObject Prop(string name, Transform parent, Vector3 bottomCenter, float height, float yaw, int alignLongestTo = -1, float maxLength = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Apoc}{name}.prefab");
            var size = maxLength > 0f ? new Vector3(maxLength, height, maxLength) : new Vector3(height * 3f, height, height * 3f);
            var holder = new GameObject(name);
            holder.transform.SetParent(parent);
            holder.transform.position = bottomCenter;
            var v = L.FitPrefab(prefab, name, holder.transform, new Bounds(bottomCenter + Vector3.up * height / 2f, size), true, alignLongestTo, L._block);
            if (v != null) v.transform.RotateAround(bottomCenter, Vector3.up, yaw);
            return holder;
        }

        static void BuildShed(Transform env)
        {
            var glb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tiny/Art/Fab/Simple_Old_Shed/simple_old_shed.glb");
            var holder = new GameObject("Shed");
            holder.transform.SetParent(env);
            // A real garden shed: 2.2 m tall = 22 units. Fitted, turned, then moved so its front
            // edge is at ShedX, its floor DoorGap above the ground and the path runs under it.
            var v = L.FitPrefab(glb, "Shed", holder.transform, new Bounds(new Vector3(0f, 11f, 0f), new Vector3(60f, 22f, 60f)), true, -1, _shedWood);
            v.transform.RotateAround(Vector3.zero, Vector3.up, ShedYaw);
            var b = L.WorldBounds(holder);
            holder.transform.position += new Vector3(ShedX - b.min.x, DoorGap - b.min.y, -2f - b.min.z);
            L.AddBoundsCollider(holder, 30f);
            b = L.WorldBounds(holder);
            Debug.Log($"[Tiny] shed: size {b.size}, from x {b.min.x:0.0} to {b.max.x:0.0}, z {b.min.z:0.0}..{b.max.z:0.0}");

            // Brick piers it stands on (not on the path itself).
            foreach (var px in new[] { b.min.x + 2.5f, b.max.x - 1.5f })
                foreach (var pz in new[] { b.min.z + 0.6f, b.max.z - 1.2f })
                {
                    if (Mathf.Abs(pz) < 1.2f) continue;
                    L.Block("BrickPier", env, new Vector3(px - 1f, 0f, pz - 0.6f), new Vector3(px + 1f, DoorGap, pz + 0.6f), _brick);
                }
            // Warm light from inside, spilling out through the gap under the floor.
            // A second, deeper light under the floor: the gap reads as lit from inside.
            var deep = L.NewLight("UnderFloorLight", LightType.Point, env, new Color(1f, 0.78f, 0.45f), 8f);
            deep.transform.position = new Vector3(ShedX + 5f, 0.5f, 1.5f);
            deep.range = 7f;
            var inside = L.NewLight("InsideBulb", LightType.Point, env, new Color(1f, 0.8f, 0.5f), 14f);
            inside.transform.position = new Vector3(ShedX + 0.4f, 0.6f, 0f);
            inside.range = 6f;
            inside.gameObject.AddComponent<Tiny.LightFlicker>();   // the same dying bulb you'll meet inside
        }

        static void BuildFlood(Transform fx)
        {
            var root = new GameObject("Flood");
            root.transform.SetParent(fx);
            var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "FloodWater";
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(root.transform);
            sheet.transform.position = new Vector3(-25f, -1f, 1f);
            sheet.transform.localScale = new Vector3(30f, 3f, 16f);
            sheet.GetComponent<Renderer>().sharedMaterial = _flood;

            var foam = Particles("FloodFoam", root.transform, new Vector3(-10f, 0.2f, 0f), Quaternion.Euler(-80f, 0f, 0f));
            var m = foam.main;
            m.prewarm = false;
            m.startLifetime = 0.45f; m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f); m.gravityModifier = 1.2f; m.maxParticles = 180;
            m.startColor = new Color(0.78f, 0.84f, 0.95f, 0.55f);
            var em = foam.emission; em.rateOverTime = 80f;
            var sh = foam.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.4f, 10f, 0.05f);
            foam.GetComponent<ParticleSystemRenderer>().sharedMaterial = _splash;

            var flood = root.AddComponent<Tiny.FloodFront>();
            flood.Water = sheet.transform;
            flood.Foam = foam;
            flood.MaxX = ShedX - 2f;
            root.AddComponent<Tiny.Resettable>();
        }

        static void BuildRain(Transform fx, float camX)
        {
            // From just in front of the path to well behind it - never right at the lens, where
            // drops balloon into thick white bars.
            var rain = Particles("Rain", fx, new Vector3(camX, 16f, 5f), Quaternion.Euler(90f, 0f, 0f));
            var m = rain.main;
            m.startLifetime = 1.1f; m.startSpeed = new ParticleSystem.MinMaxCurve(19f, 27f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f); m.maxParticles = 1800;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.76f, 0.9f, 0.1f), new Color(0.75f, 0.8f, 0.92f, 0.22f));
            var em = rain.emission; em.rateOverTime = 1100f;
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(44f, 12f, 0.1f);
            var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-3.5f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1f;
            r.maxParticleSize = 0.004f;
            rain.gameObject.AddComponent<Tiny.FollowCameraX>();

            var splashes = Particles("GroundSplashes", fx, new Vector3(camX, 0.03f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            var sm = splashes.main;
            sm.startLifetime = 0.28f; sm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f); sm.gravityModifier = 1.4f; sm.maxParticles = 250;
            sm.startColor = new Color(0.75f, 0.8f, 0.92f, 0.3f);
            var sem = splashes.emission; sem.rateOverTime = 140f;
            var ssh = splashes.shape; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(40f, 8f, 0.01f);
            var sr = splashes.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = _splash;
            sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = 0.05f; sr.lengthScale = 1.5f;   // droplets, not squares
            splashes.gameObject.AddComponent<Tiny.FollowCameraX>();
        }

        static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _rain;
            return ps;
        }

        static void Yard(Transform props)
        {
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // The farm's clutter, huge in the dark behind the path.
            Prop("SM_WheelBarrow", props, new Vector3(31f, 0f, 6.5f), 6f, 160f);
            Prop("SM_Shovel", props, new Vector3(41f, 0f, 3.2f), 11f, 15f, alignLongestTo: 1);
            Prop("SM_TrashBag", props, new Vector3(-3f, 0f, 4f), 5.5f, 40f);
            Prop("SM_CratesBottle", props, new Vector3(49f, 0f, 4.5f), 3f, -20f);
            Prop("SM_Sendbag_Sandbag_02", props, new Vector3(19.5f, 0f, 6f), 1.6f, 70f);
            Prop("SM_TinCans", props, new Vector3(13f, 0f, 2.8f), 1.2f, 30f);
            Prop("SM_Bottle", props, new Vector3(36f, 0f, 2.6f), 0.8f, 75f, alignLongestTo: 0, maxLength: 3f);
            Prop("SM_FireWood_b", props, new Vector3(7.5f, 0f, 3.4f), 1f, 50f, alignLongestTo: 0, maxLength: 4f);
            Prop("SM_FireWood_c", props, new Vector3(8.6f, 1f, 3.6f), 1f, 20f, alignLongestTo: 0, maxLength: 4f);

            // Plants as trees, rocks as boulders (Poly Haven scans), back from the path.
            (string id, float h)[] back =
            {
                ("fern_02", 9f), ("weed_plant_02", 6f), ("shrub_03", 7f), ("fern_02", 12f), ("rock_09", 4f),
                ("shrub_sorrel_01", 4f), ("weed_plant_02", 8f), ("fern_02", 10f), ("dry_branches_medium_01", 3f), ("shrub_03", 9f),
            };
            for (int i = 0; i < back.Length; i++)
            {
                float x = -6f + i * 6.1f + R(-1f, 1f);
                float z = R(7f, 10f);
                TinyMobileOptimizer.ApplyToHierarchy(L.Decor(back[i].id, props, new Vector3(x, 0f, z), back[i].h, R(0f, 360f), maxLength: 2f * (z - 1f)), 4000, splitByNormal: true, castShadows: false);
            }

            // Real grass clumps (Poly Haven), tall as the little one or taller, behind the path
            // and a few low ones in front so it walks *through* the grass, not past a wall of it.
            var grass = new GameObject("Grass").transform;
            grass.SetParent(props);
            string[] clumps = { "grass_medium_01", "grass_medium_02", "grass_bermuda_01" };
            for (int i = 0; i < 70; i++)
            {
                float x = R(-12f, ShedX - 1f);
                if (x > PuddleX0 - 0.6f && x < PuddleX1 + 0.6f) continue;   // none in the water
                float z = R(1.3f, 6f);
                L.Decor(clumps[rng.Next(clumps.Length)], grass, new Vector3(x, 0f, z), R(1.6f, 3.6f), R(0f, 360f), maxLength: 14f);
            }
            for (int i = 0; i < 14; i++)
            {
                float x = R(-8f, ShedX - 4f);
                if (x > PuddleX0 - 0.6f && x < PuddleX1 + 0.6f) continue;
                L.Decor(clumps[rng.Next(clumps.Length)], grass, new Vector3(x, 0f, R(-2.6f, -1.6f)), R(0.5f, 0.9f), R(0f, 360f), maxLength: 3f);
            }
            TinyMobileOptimizer.ApplyToHierarchy(grass.gameObject, 1200, splitByNormal: true, castShadows: false);
        }

        static void CreateMaterials()
        {
            _mud = TexMat("YardMud", "muddy_tracks", new Vector2(24f, 2f), 0.6f, new Color(0.38f, 0.33f, 0.3f));
            _water = L.Mat("PuddleWater", new Color(0.03f, 0.045f, 0.06f), 0.97f);
            _leaf = L.Mat("Leaf", new Color(0.24f, 0.3f, 0.09f), 0.55f);
            _vein = L.Mat("LeafVein", new Color(0.35f, 0.38f, 0.16f), 0.4f);
            _brick = L.Mat("BedBrick", new Color(0.3f, 0.13f, 0.08f), 0.35f);
            _flood = Transparent(L.Mat("FloodWater", new Color(0.05f, 0.07f, 0.09f, 0.82f), 0.96f));
            _shedWood = L.Mat("ShedWood", new Color(0.13f, 0.095f, 0.07f), 0.25f);
            _silhouette = L.Mat("NightSilhouette", new Color(0.02f, 0.025f, 0.03f), 0.1f);
            _gapGlow = L.Mat("ShedGapGlow", Color.black, 0f, new Color(1f, 0.78f, 0.45f) * 2.2f);
            _rain = ParticleMat("RainStreak");
            _splash = ParticleMat("RainSplash");
        }

        static Material TexMat(string name, string texId, Vector2 tiling, float smoothness, Color tint)
        {
            var m = L.Mat(name, tint, smoothness);
            const string dir = "Assets/Tiny/Art/Textures";
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{texId}/{texId}_diff_1k.jpg");
            string norPath = $"{dir}/{texId}/{texId}_nor_gl_1k.jpg";
            if (AssetImporter.GetAtPath(norPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
            if (diff) m.SetTexture("_BaseMap", diff);
            if (nor) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); }
            m.SetTextureScale("_BaseMap", tiling);
            EditorUtility.SetDirty(m);
            return m;
        }

        // Switch a URP Lit material to alpha-blended transparency (colour alpha = opacity).
        static Material Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ParticleMat(string name)
        {
            string path = $"Assets/Tiny/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            // Transparent, alpha-blended, colour taken from the particles.
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        // Stills for review: key spots, plus one frame with the lightning at full flash.
        static void Capture()
        {
            var cam = Camera.main;
            var follow = cam.GetComponent<Tiny.TinyCamera>();
            (string name, float x, float y)[] spots =
            {
                ("s1_start", 3f, 0f), ("s2_log", LogX, 0f), ("s3_puddle", 19.5f, 0f), ("s4_sandbag", 31f, 0f),
                ("s5_can_pot", 41f, 0f), ("s6_shed", 53f, 0f),
            };
            System.IO.Directory.CreateDirectory("Builds/TinyShots");
            foreach (var s in spots)
            {
                cam.transform.position = new Vector3(s.x, s.y, 0f) + follow.Offset;
                L.Capture(cam, 1280, 720, $"Builds/TinyShots/{s.name}.png");
            }
            var sky = GameObject.Find("StormSky").GetComponent<Light>();
            float baseI = sky.intensity; var baseAmb = RenderSettings.ambientLight;
            sky.intensity = 3.2f; RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.75f);
            cam.transform.position = new Vector3(53f, 0f, 0f) + follow.Offset;
            L.Capture(cam, 1280, 720, "Builds/TinyShots/s7_lightning.png");
            sky.intensity = baseI; RenderSettings.ambientLight = baseAmb;
            follow.SnapTo();
            EditorSceneManager.SaveOpenScenes();
        }
    }
}
