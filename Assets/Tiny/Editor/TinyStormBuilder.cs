using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using L = Tiny.EditorTools.TinyLevelBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Builds the opening level, "The Storm": a tiny creature lost in a night-time garden in
    /// a downpour. To it the grass is a forest. It crosses a puddle on sinking leaves, times
    /// a run past a gushing gutter, pushes a rubber duck to climb a garden bed, and - as
    /// lightning reveals the shed - slips under its door into the shed level.
    /// Menu: Tiny/Build Storm Level.
    ///
    /// Layout (x = progress; ground y = 0; 1 unit ≈ 10 cm):
    ///   0 start · 7 rock hop · 15-24 puddle (3 leaves) · 29.5 gutter · 35.5 duck → 40-50 raised bed
    ///   · 51 lightning · 56 shed wall, gap under the door · 57.8 → shed level
    /// </summary>
    public static class TinyStormBuilder
    {
        const string ScenePath = "Assets/Tiny/Scenes/TinyStorm.unity";
        const string ShedScene = "Assets/Tiny/Scenes/TinyTestLevel.unity";

        const float PuddleX0 = 15f, PuddleX1 = 24f, WaterY = -0.35f;
        const float GutterX = 29.5f;
        const float BedX0 = 40f, BedX1 = 50f, BedTop = 2f;
        const float ShedX = 56f, DoorGap = 1.25f;

        static Material _mud, _water, _leaf, _vein, _brick, _stream, _rain, _splash, _shedWood, _silhouette, _grass, _gapGlow;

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
            RenderSettings.ambientLight = new Color(0.045f, 0.055f, 0.075f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.fogColor = night;
            // No skybox: without this, wet surfaces reflect Unity's default bright sky and look grey.
            RenderSettings.reflectionIntensity = 0.12f;

            var sky = L.NewLight("StormSky", LightType.Directional, env, new Color(0.6f, 0.7f, 1f), 0.18f);
            sky.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sky.shadows = LightShadows.Soft;

            // ---------- ground, puddle, raised bed ----------
            L.Block("Ground_A", env, new Vector3(-9f, -1f, -14f), new Vector3(PuddleX0, 0f, 7f), _mud);
            L.Block("Ground_B", env, new Vector3(PuddleX1, -1f, -14f), new Vector3(ShedX + 20f, 0f, 7f), _mud);
            L.Block("PuddleBed", env, new Vector3(PuddleX0, -3f, -14f), new Vector3(PuddleX1, -2f, 7f), _mud);
            var water = L.Part(PrimitiveType.Cube, "PuddleWater", env, new Vector3((PuddleX0 + PuddleX1) / 2f, WaterY - 0.01f, -3.5f),
                               new Vector3(PuddleX1 - PuddleX0, 0.02f, 21f), _water);
            water.isStatic = true;
            L.Block("BackHedge", env, new Vector3(-12f, -1f, 9f), new Vector3(ShedX + 30f, 30f, 10f), _silhouette);
            L.Block("StartWall", env, new Vector3(-10f, 0f, -14f), new Vector3(-9f, 14f, 7f), _silhouette);
            L.Block("RaisedBed", env, new Vector3(BedX0, 0f, -3f), new Vector3(BedX1, BedTop, 3f), _brick);

            // ---------- the shed ahead ----------
            L.Block("ShedWall", env, new Vector3(ShedX, DoorGap, -3f), new Vector3(ShedX + 1f, 20f, 9f), _shedWood);
            // The body sits above the gap height too, so you can crawl in under the whole door.
            L.Block("ShedBody", env, new Vector3(ShedX + 1f, DoorGap, -3f), new Vector3(ShedX + 22f, 20f, 9f), _shedWood);
            var roof = L.Block("ShedRoof", env, new Vector3(ShedX - 1f, 19f, -4f), new Vector3(ShedX + 23f, 21f, 10f), _silhouette);
            roof.transform.rotation = Quaternion.Euler(0f, 0f, -6f);
            L.Part(PrimitiveType.Cube, "DoorGapGlow", env, new Vector3(ShedX + 0.5f, DoorGap * 0.5f, 0f),
                             new Vector3(0.9f, DoorGap, 2.4f), _gapGlow);
            var inside = L.NewLight("InsideBulb", LightType.Point, env, new Color(1f, 0.8f, 0.5f), 14f);
            inside.transform.position = new Vector3(ShedX - 0.4f, 0.7f, 0f);
            inside.range = 5f;
            inside.gameObject.AddComponent<Tiny.LightFlicker>();   // the same dying bulb you'll meet inside

            // ---------- puddle: three floating leaves ----------
            float[] leafX = { 16.6f, 19.4f, 22.2f };
            foreach (var x in leafX) BuildLeaf(props, x);

            // ---------- rock hop ----------
            var rock = L.Decor("moon_rock_02", props, new Vector3(7f, 0f, 0f), 1.0f, 30f, alignLongestTo: 0, maxLength: 1.6f);
            L.AddBoundsCollider(rock, 1.0f);

            // ---------- the gutter ----------
            BuildGutter(env, props);

            // ---------- the duck and the raised bed ----------
            var duck = new GameObject("RubberDuck_Pushable");
            duck.transform.SetParent(props);
            duck.transform.position = new Vector3(35.5f, 0f, 0f);
            duck.AddComponent<Rigidbody>().isKinematic = true;
            var duckCol = duck.AddComponent<BoxCollider>();
            duckCol.center = new Vector3(0f, 0.5f, 0f);
            duckCol.size = new Vector3(1f, 1f, 1f);
            duck.AddComponent<Tiny.Pushable>();
            duck.AddComponent<Tiny.Resettable>().KeepAfterCheckpointX = BedX0 + 0.5f;
            var dv = L.FitVisual("rubber_duck_toy", duck.transform, new Bounds(new Vector3(35.5f, 0.55f, 0f), new Vector3(1.2f, 1.1f, 1.2f)), true, -1, L._rust);
            if (dv) dv.transform.RotateAround(duck.transform.position, Vector3.up, -90f);   // face the way you push

            // ---------- the "forest": real plants at giant scale + grass blades ----------
            Forest(props);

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
            L.Zone("Checkpoint_Gutter", logic, Tiny.ZoneKind.Checkpoint, new Vector3(25.5f, 1f, 0f), new Vector3(1.5f, 2f, 2f), new Vector3(25.5f, 0.05f, 0f));
            L.Zone("Checkpoint_Duck", logic, Tiny.ZoneKind.Checkpoint, new Vector3(32.5f, 1f, 0f), new Vector3(1.5f, 2f, 2f), new Vector3(32.5f, 0.05f, 0f));
            L.Zone("Checkpoint_Bed", logic, Tiny.ZoneKind.Checkpoint, new Vector3(41.5f, BedTop + 1f, 0f), new Vector3(1.5f, 2f, 2f), new Vector3(41.5f, BedTop + 0.05f, 0f));
            L.Zone("Kill_Puddle", logic, Tiny.ZoneKind.Kill, new Vector3((PuddleX0 + PuddleX1) / 2f, -1.2f, 0f),
                   new Vector3(PuddleX1 - PuddleX0, 0.9f, 6f)).Water = true;
            L.Zone("Kill_Void", logic, Tiny.ZoneKind.Kill, new Vector3(25f, -12f, 0f), new Vector3(140f, 2f, 20f));
            var strike = new GameObject("Strike_RevealShed");
            strike.transform.SetParent(logic);
            strike.transform.position = new Vector3(51.5f, 1f, 0f);
            var sc = strike.AddComponent<BoxCollider>();
            sc.isTrigger = true; sc.size = new Vector3(1f, 3f, 3f);
            strike.AddComponent<Tiny.StrikeTrigger>();
            L.Zone("End_UnderTheDoor", logic, Tiny.ZoneKind.End, new Vector3(ShedX + 1.8f, 0.6f, 0f), new Vector3(1.2f, 1.2f, 3f));

            // ---------- sound + game ----------
            var (fade, endText) = L.BuildUi();
            var gameGo = new GameObject("Game");
            var sounds = gameGo.AddComponent<Tiny.TinySounds>();
            sounds.Steps = new[] { L.Clip("step_1"), L.Clip("step_2"), L.Clip("step_3"), L.Clip("step_4") };
            sounds.Jump = L.Clip("jump"); sounds.Land = L.Clip("land");
            sounds.Scrape = L.Clip("scrape_loop");
            sounds.Rain = L.RecordedClip("rain_loop_rec_b") ?? L.Clip("storm_loop"); sounds.RainVolume = 0.6f;
            sounds.Drone = L.Clip("wind_loop"); sounds.DroneVolume = 0.4f;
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

            // Storm first, then the shed.
            var rest = EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != ShedScene && System.IO.File.Exists(s.path));
            var list = new[] { new EditorBuildSettingsScene(ScenePath, true) }.ToList();
            if (System.IO.File.Exists(ShedScene)) list.Add(new EditorBuildSettingsScene(ShedScene, true));
            EditorBuildSettings.scenes = list.Concat(rest).ToArray();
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

        static void BuildGutter(Transform env, Transform props)
        {
            // Downspout coming down from the roof edge, gushing in bursts.
            var pipe = L.Part(PrimitiveType.Cylinder, "Downspout", env, new Vector3(GutterX, 11.5f, 0.6f), new Vector3(1.1f, 5f, 1.1f), L._wall);
            var elbow = L.Part(PrimitiveType.Cylinder, "Elbow", env, new Vector3(GutterX, 6.4f, 0.3f), new Vector3(1.1f, 0.6f, 1.1f), L._wall);
            elbow.transform.rotation = Quaternion.Euler(-30f, 0f, 0f);

            var hz = new GameObject("GutterStream");
            hz.transform.SetParent(props);
            hz.transform.position = new Vector3(GutterX, 3f, 0f);
            var trig = hz.AddComponent<BoxCollider>();
            trig.isTrigger = true; trig.size = new Vector3(1.2f, 6f, 2f);

            var stream = L.Part(PrimitiveType.Cylinder, "Stream", hz.transform, Vector3.zero, new Vector3(1.0f, 3f, 1.0f), _stream);
            var drip = L.Part(PrimitiveType.Cylinder, "Drip", hz.transform, Vector3.zero, new Vector3(0.12f, 3f, 0.12f), _stream);

            var splash = Particles("GutterSplash", hz.transform, new Vector3(0f, -2.95f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            var m = splash.main;
            m.startLifetime = 0.5f; m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f); m.gravityModifier = 1.6f; m.maxParticles = 400;
            m.startColor = new Color(0.75f, 0.82f, 0.95f, 0.75f);
            var em = splash.emission; em.rateOverTime = 160f;
            var sh = splash.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = 0.4f;

            var pour = hz.AddComponent<AudioSource>();
            pour.clip = L.Clip("pour_loop");
            pour.loop = true; pour.playOnAwake = true; pour.volume = 0.8f;
            pour.spatialBlend = 1f; pour.rolloffMode = AudioRolloffMode.Linear; pour.minDistance = 3f; pour.maxDistance = 18f;

            var ph = hz.AddComponent<Tiny.PulsingHazard>();
            ph.Stream = stream.transform;
            ph.Drip = drip.transform;
            ph.Splash = splash;
            ph.Pour = pour;
        }

        static void BuildRain(Transform fx, float camX)
        {
            var rain = Particles("Rain", fx, new Vector3(camX, 16f, 1.5f), Quaternion.Euler(90f, 0f, 0f));
            var m = rain.main;
            m.startLifetime = 1.1f; m.startSpeed = 24f; m.startSize = 0.035f; m.maxParticles = 4000;
            m.startColor = new Color(0.7f, 0.76f, 0.9f, 0.26f);
            var em = rain.emission; em.rateOverTime = 2200f;
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(44f, 16f, 0.1f);
            var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-3.5f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1f;
            rain.gameObject.AddComponent<Tiny.FollowCameraX>();

            var splashes = Particles("GroundSplashes", fx, new Vector3(camX, 0.03f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            var sm = splashes.main;
            sm.startLifetime = 0.28f; sm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f); sm.gravityModifier = 1.4f; sm.maxParticles = 800;
            sm.startColor = new Color(0.75f, 0.8f, 0.92f, 0.45f);
            var sem = splashes.emission; sem.rateOverTime = 340f;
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

        static void Forest(Transform props)
        {
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // Background giants (z > 1.5): ferns, flowers like trees, shrubs, rocks, fallen twigs.
            (string id, float h)[] back =
            {
                ("fern_02", 9f), ("flower_empodium", 11f), ("shrub_03", 7f), ("weed_plant_02", 6f), ("fern_02", 12f),
                ("shrub_sorrel_01", 4f), ("rock_09", 5f), ("flower_empodium", 8f), ("fern_02", 10f), ("weed_plant_02", 8f),
                ("shrub_03", 9f), ("dry_branches_medium_01", 3f), ("shrub_sorrel_01", 5f), ("fern_02", 8f),
            };
            for (int i = 0; i < back.Length; i++)
            {
                float x = -4f + i * 3.9f + R(-1f, 1f);
                if (x > BedX0 - 2f && x < BedX1 + 1f) continue;   // keep the raised bed readable
                float z = R(2.5f, 5.5f);
                // Cap the footprint so a big plant never spills forward into the path (z < 1).
                L.Decor(back[i].id, props, new Vector3(x, 0f, z), back[i].h, R(0f, 360f), maxLength: 2f * (z - 1f));
            }
            // On the raised bed.
            L.Decor("planter_pot_clay", props, new Vector3(44.5f, BedTop, 1.6f), 3.8f, 0f);
            L.Decor("shrub_sorrel_01", props, new Vector3(47.5f, BedTop, 1.2f), 3f, 90f);
            // Giant spade stuck in the mud behind the gutter.
            L.Decor("rusted_spade_01", props, new Vector3(26.5f, 0f, 3.4f), 14f, 20f, alignLongestTo: 1);

            // Grass blades: tall thin leaning strips, behind and (sparsely) in front of the path.
            var grassRoot = new GameObject("GrassBlades").transform;
            grassRoot.SetParent(props);
            // Only behind the path: blades in front read as poles and hide the hero.
            for (int i = 0; i < 260; i++)
            {
                float x = R(-8f, ShedX - 1f);
                if (x > PuddleX0 - 0.5f && x < PuddleX1 + 0.5f) continue;   // no grass in the water
                if (x > BedX0 - 0.5f && x < BedX1 + 0.5f) continue;
                float z = R(1.2f, 6f);
                float h = R(1.2f, 6f);
                var blade = L.Part(PrimitiveType.Cube, "Blade", grassRoot, new Vector3(x, h / 2f, z), new Vector3(0.06f, h, 0.02f), _grass);
                blade.transform.RotateAround(new Vector3(x, 0f, z), Vector3.forward, R(-14f, 14f));
                blade.transform.RotateAround(new Vector3(x, 0f, z), Vector3.up, R(0f, 180f));
                blade.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                blade.isStatic = true;
            }
        }

        static void CreateMaterials()
        {
            _mud = L.Mat("Mud", new Color(0.055f, 0.038f, 0.026f), 0.38f);
            _water = L.Mat("PuddleWater", new Color(0.03f, 0.045f, 0.06f), 0.97f);
            _leaf = L.Mat("Leaf", new Color(0.24f, 0.3f, 0.09f), 0.55f);
            _vein = L.Mat("LeafVein", new Color(0.35f, 0.38f, 0.16f), 0.4f);
            _brick = L.Mat("BedBrick", new Color(0.3f, 0.13f, 0.08f), 0.35f);
            _stream = Transparent(L.Mat("GutterWater", new Color(0.75f, 0.82f, 0.92f, 0.38f), 0.95f, new Color(0.1f, 0.13f, 0.18f)));
            _shedWood = L.Mat("ShedWood", new Color(0.13f, 0.095f, 0.07f), 0.25f);
            _silhouette = L.Mat("NightSilhouette", new Color(0.02f, 0.025f, 0.03f), 0.1f);
            _grass = L.Mat("GrassBlade", new Color(0.17f, 0.3f, 0.08f), 0.5f);
            _gapGlow = L.Mat("ShedGapGlow", Color.black, 0f, new Color(1f, 0.78f, 0.45f) * 2.2f);
            _rain = ParticleMat("RainStreak");
            _splash = ParticleMat("RainSplash");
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
                ("s1_start", 3f, 0f), ("s2_puddle", 19.5f, 0f), ("s3_gutter", GutterX, 0f),
                ("s4_duck", 37.5f, 0f), ("s5_bed", 45f, BedTop), ("s6_shed", 53f, 0f),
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
