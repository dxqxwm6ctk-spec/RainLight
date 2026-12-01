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
    /// Builds the opening cinematic, "The Farm": a realistic farm at night in a storm, at real
    /// (human) scale. The camera drifts in over the fields; lightning hits a power pole and the
    /// farm goes dark window by window; then the camera dives down into the grass beside the
    /// house and finds the tiny hero - and the Storm level begins.
    /// Uses Fab models from Assets/Tiny/Art/Fab when present (house, poles, chain-link fence,
    /// barn, cow, dog) and simple stand-ins otherwise, so it can be rebuilt as downloads arrive.
    /// Menu: Tiny/Build Farm Intro.
    /// </summary>
    public static class TinyFarmBuilder
    {
        const string ScenePath = "Assets/Tiny/Scenes/TinyFarmIntro.unity";
        const string FabDir = "Assets/Tiny/Art/Fab";
        const string TexDir = "Assets/Tiny/Art/Textures";
        // Sky only (no ground, no town lights on the horizon).
        const string HdriPath = "Assets/Tiny/Art/HDRI/qwantani_night_puresky_2k.hdr";

        // Where things are (metres; house at the origin, road in front at z = -14).
        static readonly Vector3 HeroSpot = new Vector3(11f, 0f, 2.3f);
        const float RoadZ = -14f, PoleZ = -19f, FenceZ = -9f;
        const bool TorchFlip = false;   // turn the flashlight model end for end if its lens faces backwards

        static Material _grass, _road, _windowLit, _windowDark, _barnWood, _roof, _rain, _spark, _hero, _eyes, _blade,
                        _boltCore, _boltHalo, _lampGlow;

        [MenuItem("Tiny/Build Farm Intro")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        // Rebuild every Tiny scene (shed, storm, farm intro), then play the intro check.
        public static void BuildAllAndCheck()
        {
            try { TinyLevelBuilder.Build(); TinyStormBuilder.Build(); }
            catch (System.Exception e) { Debug.LogException(e); }
            BuildAndCheck();
        }

        // Build, capture stills along the camera path, then play it once to check it hands over.
        public static void BuildAndCheck()
        {
            try
            {
                Build();
                Capture();
                File.WriteAllText("Builds/TinyShots/status.txt", "ok");
                File.WriteAllText("Builds/TinyShots/autopilot.flag", "1");
                EditorApplication.isPlaying = true;
            }
            catch (System.Exception e)
            {
                Directory.CreateDirectory("Builds/TinyShots");
                File.WriteAllText("Builds/TinyShots/status.txt", "error: " + e);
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
            var farm = new GameObject("Farm").transform;
            var fx = new GameObject("FX").transform;

            // ---------- night sky + storm light ----------
            var night = new Color(0.03f, 0.035f, 0.05f);
            var sky = SkyboxMaterial();
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.125f, 0.17f);
            RenderSettings.ambientEquatorColor = new Color(0.065f, 0.07f, 0.09f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.025f);
            RenderSettings.reflectionIntensity = 0.2f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = night;

            var moon = L.NewLight("StormSky", LightType.Directional, env, new Color(0.6f, 0.68f, 1f), 0.28f);
            moon.transform.rotation = Quaternion.Euler(42f, 35f, 0f);
            moon.shadows = LightShadows.Soft;

            // ---------- ground and road ----------
            Slab("Fields", env, new Vector3(0f, -0.05f, 40f), new Vector3(400f, 0.1f, 400f), _grass);
            Slab("FarmRoad", env, new Vector3(0f, 0.005f, RoadZ), new Vector3(400f, 0.02f, 7f), _road);

            // ---------- the house ----------
            Tiny.FarmAnimal cowAnimal = null, dogAnimal = null;
            var house = Place(Fab("Wooden_House"), "House", farm, new Vector3(0f, 0f, 0f), 6.4f, 180f, null);
            TinyMobileOptimizer.ApplyToHierarchy(house, 2200, splitByNormal: true);
            foreach (var hr in house.GetComponentsInChildren<Renderer>(true))
            {
                hr.gameObject.isStatic = true;
                if (hr.bounds.size.magnitude < 2.0f) hr.shadowCastingMode = ShadowCastingMode.Off;
            }
            var windows = house.GetComponentsInChildren<Renderer>()
                .Where(r => r.sharedMaterials.Any(m => m && m.name.Contains("Window"))).ToArray();
            foreach (var w in windows) w.sharedMaterial = _windowLit;
            var lamp = house.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.sharedMaterials.Any(m => m && m.name.Contains("Lamp")));

            // Warm light inside each window (a few, so it stays cheap on mobile).
            var houseCenter = L.WorldBounds(house).center;
            var lights = new System.Collections.Generic.List<Light>();
            foreach (var w in windows.OrderBy(r => r.bounds.center.x).Where((r, i) => i % 2 == 0).Take(3))
            {
                var b = w.bounds;
                var inward = (houseCenter - b.center); inward.y = 0f;
                var l = L.NewLight("WindowLight", LightType.Point, farm, new Color(1f, 0.72f, 0.42f), 2.4f);
                l.transform.position = b.center + inward.normalized * 0.8f;
                l.range = 6f;
                l.shadows = LightShadows.None;
                lights.Add(l);
            }
            if (lamp)
            {
                var l = L.NewLight("PorchLamp", LightType.Point, farm, new Color(1f, 0.75f, 0.45f), 1.6f);
                l.transform.position = lamp.bounds.center + Vector3.down * 0.15f;
                l.range = 6f;
                l.shadows = LightShadows.None;
                l.gameObject.AddComponent<Tiny.LightFlicker>();
                lights.Add(l);
            }

            // ---------- the barn (stand-in until the Fab barn arrives) ----------
            var barnPrefab = Fab("Old_Barn");
            if (barnPrefab) Place(barnPrefab, "Barn", farm, new Vector3(-27f, 0f, 8f), 8f, 115f, null);
            else BarnStandIn(farm, new Vector3(-27f, 0f, 8f), 25f);

            // ---------- power line along the road ----------
            Transform strikePole = null;
            Vector3 strikePoint = new Vector3(-5f, 7.8f, PoleZ);
            var polePrefab = Fab("Electricity_Pole");
            for (int i = 0; i < 4; i++)
            {
                float x0 = -45f + i * 20f;
                var unit = Place(polePrefab, $"PowerPoles_{i}", farm, new Vector3(x0 + 10f, 0f, PoleZ), 8f, 0f, L._wall);
                TinyMobileOptimizer.ApplyToHierarchy(unit, 500, splitByNormal: true);
                var b = L.WorldBounds(unit);
                if (i == 2) { strikePole = unit.transform; strikePoint = new Vector3(b.min.x + 0.15f, b.max.y - 0.3f, PoleZ); }
            }

            // ---------- chain-link fence between road and yard (only near the camera path: it's heavy) ----------
            var fencePrefab = Fab("Chain_Link_Fence");
            if (fencePrefab)
            {
                for (int i = 0; i < 9; i++)
                {
                    if (i == 6) continue;   // a missing panel: the gap the little one came through
                    var fence = Place(fencePrefab, $"Fence_{i}", farm, new Vector3(-8f + i * 2.9f, 0f, FenceZ), 1.8f, 90f, null);
                    TinyMobileOptimizer.ApplyToHierarchy(fence, 2500, splitByNormal: false, castShadows: false);
                }
            }

            // ---------- trees, shrubs, props (Poly Haven, CC0) ----------
            var rng = new System.Random(5);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // Standing trees behind the farm: leafy ones and a few dead ones for the mood.
            for (int i = 0; i < 6; i++)
                TinyMobileOptimizer.ApplyToHierarchy(L.Decor("jacaranda_tree", farm, new Vector3(R(-45f, 40f), 0f, R(18f, 42f)), R(9f, 13f), R(0f, 360f)), 10000, splitByNormal: false, castShadows: false);
            for (int i = 0; i < 4; i++)
                TinyMobileOptimizer.ApplyToHierarchy(L.Decor("dead_quiver_trunk", farm, new Vector3(R(-35f, 30f), 0f, R(12f, 26f)), R(6f, 9f), R(0f, 360f)), 3500, splitByNormal: true, castShadows: false);
            // Fallen logs lie on the ground (that's what these models are).
            TinyMobileOptimizer.ApplyToHierarchy(L.Decor("dead_tree_trunk", farm, new Vector3(-17f, 0f, 12f), 0.9f, 35f, alignLongestTo: 0, maxLength: 7f), 4000, splitByNormal: true, castShadows: false);
            TinyMobileOptimizer.ApplyToHierarchy(L.Decor("dead_tree_trunk_02", farm, new Vector3(18f, 0f, 14f), 0.9f, -20f, alignLongestTo: 0, maxLength: 6f), 4000, splitByNormal: true, castShadows: false);
            for (int i = 0; i < 6; i++)
                TinyMobileOptimizer.ApplyToHierarchy(L.Decor("fir_sapling", farm, new Vector3(R(-40f, 35f), 0f, R(12f, 34f)), R(4f, 7f), R(0f, 360f)), 3500, splitByNormal: false, castShadows: false);
            for (int i = 0; i < 8; i++)
                TinyMobileOptimizer.ApplyToHierarchy(L.Decor("shrub_02", farm, new Vector3(R(-10f, 12f), 0f, R(-7f, 9f)) + new Vector3(i % 2 == 0 ? -9.5f : 9.5f, 0f, 0f) * 0.4f, R(0.8f, 1.6f), R(0f, 360f)), 8000, splitByNormal: true, castShadows: false);
            TinyMobileOptimizer.ApplyToHierarchy(L.Decor("tree_stump_01", farm, new Vector3(-14f, 0f, -4f), 0.7f, 30f), 4000, splitByNormal: true, castShadows: false);
            TinyMobileOptimizer.ApplyToHierarchy(L.Decor("wooden_barrels_01", farm, new Vector3(-20f, 0f, 2f), 1.2f, 60f), 2500, splitByNormal: true, castShadows: false);

            // Street lamp at the gate (Fab, URP version) - it dies with the rest of the power.
            var lampPrefab = Asset<GameObject>("Assets/Sat Productions/G-01/Street Lights Pack 01/Prefabs/Street_Light_A_01.prefab");
            if (lampPrefab)
            {
                var street = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab);
                street.name = "StreetLamp";
                street.transform.SetParent(farm);
                street.transform.SetPositionAndRotation(new Vector3(9.5f, 0f, -10.6f), Quaternion.Euler(0f, 180f, 0f));
                // Keep a single shadow-free light on the street lamp for mobile performance.
                var lampLightsAll = street.GetComponentsInChildren<Light>();
                for (int li = 0; li < lampLightsAll.Length; li++)
                {
                    var l = lampLightsAll[li];
                    l.shadows = LightShadows.None;
                    if (li > 0) { l.enabled = false; continue; }
                    l.intensity = 700f;
                    l.range = 16f;
                    l.color = new Color(1f, 0.9f, 0.75f);
                    lights.Add(l);
                }
                var heads = street.GetComponentsInChildren<Renderer>()
                    .Where(r => r.sharedMaterials.Any(m => m && (m.name == "Light" || m.name.Contains("Glass")))).ToArray();
                foreach (var h in heads) h.sharedMaterial = _lampGlow;
                windows = windows.Concat(heads).ToArray();
            }

            // Animals (Fab packages, imported by Tiny/Import Fab Packages): calm until the strike.
            bool cow = false, dog = false;
            var cowPrefab = Asset<GameObject>("Assets/Shepherd_Valley/HDRP/Prefabs/P_Cow.prefab");
            if (cowPrefab)
            {
                cow = true;
                var c = Place(cowPrefab, "Cow", farm, new Vector3(-16f, 0f, -1f), 1.5f, 0f, null);
                c.transform.rotation = Quaternion.Euler(0f, -60f, 0f);
                const string ca = "Assets/Shepherd_Valley/HDRP/Animations/Cow/";
                SetController(c, BlendedController("Assets/Tiny/Animation/CowIntro.controller", new[]
                {
                    ("Calm", ca + "A_Cow_Eating_01.fbx", true),
                    ("Startle", ca + "A_Cow_IdleBreak_01.fbx", false),
                    ("Run", ca + "A_Cow_Run_01.fbx", true),
                    ("End", ca + "A_Cow_Idle_01.fbx", true),
                }));
                var a = c.AddComponent<Tiny.FarmAnimal>();
                // A wide, smooth curve round to the barn door; she disappears inside.
                a.Path = new[] { new Vector3(-19f, 0f, 1.5f), new Vector3(-25f, 0f, 2.5f), new Vector3(-31f, 0f, 6f), new Vector3(-33f, 0f, 10.5f) };
                a.Speed = 5.5f; a.Acceleration = 5.5f; a.NominalRunSpeed = 5f; a.TurnRate = 130f; a.LookAhead = 2.2f;
                a.HideAtEnd = true;
                // Startles as the camera cuts to her (strike at 11.5 + 1.8 s): head up, a jolt back, one moo.
                // Real recording only (Tools/prepare_recordings.py); silent until it's been downloaded.
                a.Delay = 1.8f; a.StartleSeconds = 1.3f; a.RearAngle = 4f; a.JumpBack = 0.55f;
                var moos = Takes(n => n.StartsWith("cow_moo_rec"));
                a.Cries = moos.Take(1).ToArray();
                a.CryTimes = new[] { 0.05f };
                // Uneasy before the storm breaks: two other moos, each used once (in between the dog's).
                if (moos.Length > 2)
                {
                    a.UneasyCries = new[] { moos[1], moos[moos.Length - 1] };
                    a.UneasyTimes = new[] { 3.4f, 8.2f };
                    a.UneasyVolume = 0.8f;
                }
                cowAnimal = a;
            }
            var dogPrefab = Asset<GameObject>("Assets/GermanShepherd_3DModel/HDRP/Prefabs/P_GermanShepherd.prefab");
            if (dogPrefab)
            {
                dog = true;
                var d = Place(dogPrefab, "Dog", farm, new Vector3(-10.5f, 0f, -7.6f), 0.65f, 0f, null);
                d.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
                const string da = "Assets/GermanShepherd_3DModel/HDRP/Animations/";
                SetController(d, BlendedController("Assets/Tiny/Animation/DogIntro.controller", new[]
                {
                    ("Calm", da + "A_Breathing.fbx", true),
                    ("Startle", da + "A_Breathing.fbx", true),
                    ("Run", da + "A_Run.fbx", true),
                    ("End", da + "A_Breathing.fbx", true),
                }));
                var a = d.AddComponent<Tiny.FarmAnimal>();
                // Out past the end of the chain-link fence, along the roadside (clear of both fences),
                // and to a stop in the street lamp's pool of light.
                a.Path = new[] { new Vector3(-9.6f, 0f, -10.3f), new Vector3(-4f, 0f, -10.9f), new Vector3(3f, 0f, -11f), new Vector3(8.2f, 0f, -11.2f) };
                a.Speed = 7f; a.Acceleration = 9f; a.NominalRunSpeed = 6.5f; a.TurnRate = 220f; a.LookAhead = 1.6f;
                a.StopDistance = 3f;
                // Startles as the camera cuts to him (11.5 + 4.8 s): flinches back, barks three times, runs, whimpers.
                a.Delay = 4.8f; a.StartleSeconds = 1.5f; a.RearAngle = 3f; a.JumpBack = 0.35f;
                // Real recordings only, and never the same take twice in the whole intro:
                // two different whimpers + one bark for the dread, three other barks for the startle.
                var barks = Takes(n => n.StartsWith("dog_bark_rec"));
                var whimpers = Takes(n => n.StartsWith("dog_whimper_rec"));
                var dread = new System.Collections.Generic.List<AudioClip>();
                var dreadTimes = new System.Collections.Generic.List<float>();
                if (whimpers.Length > 0) { dread.Add(whimpers[0]); dreadTimes.Add(1.2f); }
                if (whimpers.Length > 1) { dread.Add(whimpers[1]); dreadTimes.Add(5.6f); }
                if (barks.Length > 3) { dread.Add(barks[3]); dreadTimes.Add(9.4f); }   // one nervous bark into the dark
                a.UneasyCries = dread.ToArray();
                a.UneasyTimes = dreadTimes.ToArray();
                a.Cries = barks.Take(3).ToArray();
                a.CryTimes = new[] { 0.05f, 0.58f, 1.12f }.Take(a.Cries.Length).ToArray();
                a.EndCry = null;   // no third whimper recorded - better silence than a repeat
                a.UneasyVolume = 1f;
                a.Tremble = 1.4f;
                dogAnimal = a;
            }

            // ---------- the farmer (Fab "Bubba The Handyman", URP) ----------
            // Out front under the porch lamp, watching the storm. When the power dies he
            // looks round, clicks on his flashlight and walks down to the fence to see what
            // happened to the line. Humanoid rig: the pack's own idle and walk clips.
            Tiny.FarmAnimal farmerAnimal = null;
            Vector3 farmerStart = Vector3.zero, farmerEnd = Vector3.zero;
            var farmerPrefab = Asset<GameObject>("Assets/Bubba_The_Handyman/URP/Prefabs/Handyman_Full.prefab");
            if (farmerPrefab)
            {
                var hb = L.WorldBounds(house);
                float fx0 = lamp ? Mathf.Clamp(lamp.bounds.center.x, hb.min.x + 1f, hb.max.x - 1f) : hb.center.x;
                farmerStart = new Vector3(fx0, 0f, hb.min.z - 0.8f);
                var f = Place(farmerPrefab, "Farmer", farm, farmerStart, 1.82f, 0f, null);
                f.transform.rotation = Quaternion.Euler(0f, 195f, 0f);   // facing the road, half toward the pole
                const string fa = "Assets/Bubba_The_Handyman/URP/Animations/";
                var ac = BlendedController("Assets/Tiny/Animation/FarmerIntro.controller", new[]
                {
                    ("Calm", fa + "Handyman_idle_1_animation.fbx", true),
                    ("Startle", fa + "Handyman_idle_1_animation.fbx", true),
                    ("Run", fa + "Handyman_walk_animation.fbx", true),
                    ("End", fa + "Handyman_idle_1_animation.fbx", true),
                });
                SetController(f, ac);
                var a = f.AddComponent<Tiny.FarmAnimal>();
                float stopX = Mathf.Clamp(strikePoint.x + 1.5f, -6f, 6f);
                // Along the inside of the fence toward the struck pole; he stops a step short of the
                // wire and shines the torch across the road at it.
                farmerEnd = new Vector3(stopX, 0f, FenceZ + 1.6f);
                a.Path = new[] { new Vector3(Mathf.Lerp(fx0, stopX, 0.3f), 0f, Mathf.Lerp(farmerStart.z, farmerEnd.z, 0.6f)), farmerEnd };
                // A brisk walk, not a run: the walk cycle sped to his real pace so his feet don't slide.
                var walk = ac.animationClips.FirstOrDefault(c => c && c.name.Contains("walk"));
                float walkSpeed = walk && walk.averageSpeed.magnitude > 0.5f ? walk.averageSpeed.magnitude : 1.4f;
                a.Speed = 1.75f; a.Acceleration = 2.2f; a.NominalRunSpeed = walkSpeed;
                a.TurnRate = 90f; a.LookAhead = 1.2f; a.LeanPerTurn = 0f; a.StopDistance = 1.4f;
                // A man doesn't flinch like an animal: a half step back, a look round, then off he goes.
                a.Delay = 6.8f; a.StartleSeconds = 1.4f; a.JumpBack = 0.12f; a.RearAngle = 0f; a.Tremble = 0f;
                a.Cries = new AudioClip[0]; a.UneasyCries = new AudioClip[0];

                // The flashlight (Poly Haven "Vintage Flashlight", CC0) gripped in his right hand.
                // Placed with the rig posed mid-walk, so while he walks it points ahead of him and
                // the beam - coming out of the lens - swings with his arm like a real torch.
                var anim = f.GetComponentInChildren<Animator>();
                var hand = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                var finger = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : null;
                bool posed = false;
                if (hand && walk)
                {
                    AnimationMode.StartAnimationMode();
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(anim.gameObject, walk, walk.length * 0.25f);
                    AnimationMode.EndSampling();
                    posed = true;
                }
                var palm = hand ? (finger ? Vector3.Lerp(hand.position, finger.position, 0.55f) : hand.position + Vector3.down * 0.05f)
                                : f.transform.TransformPoint(new Vector3(0.3f, 0.95f, 0.15f));
                var torch = new GameObject("Flashlight").transform;
                torch.position = palm;
                L.FitVisual("vintage_flashlight", torch, new Bounds(palm, Vector3.one * 0.26f), true, 2, L._block);
                TinyMobileOptimizer.ApplyToHierarchy(torch.gameObject, 1500, splitByNormal: true, castShadows: false);
                torch.rotation = f.transform.rotation * Quaternion.Euler(10f, TorchFlip ? 180f : 0f, 0f);
                torch.SetParent(hand ? hand : f.transform, true);
                if (posed) AnimationMode.StopAnimationMode();
                var beam = L.NewLight("TorchBeam", LightType.Spot, torch, new Color(1f, 0.93f, 0.8f), 45f);
                beam.transform.localPosition = new Vector3(0f, 0f, TorchFlip ? -0.14f : 0.14f);
                beam.transform.localRotation = Quaternion.Euler(0f, TorchFlip ? 180f : 0f, 0f);
                beam.range = 22f; beam.spotAngle = 40f; beam.innerSpotAngle = 18f;
                beam.shadows = LightShadows.None;
                // A faint cold rim from behind and above (the storm sky), so he reads as a figure
                // in the dark instead of vanishing once the porch lamp dies.
                var rim = L.NewLight("FarmerRim", LightType.Point, f.transform, new Color(0.55f, 0.65f, 0.9f), 1.4f);
                rim.transform.localPosition = new Vector3(-0.6f, 2.4f, -1.4f);
                rim.range = 3.2f;
                rim.shadows = LightShadows.None;
                a.Torch = beam;
                if (hand == null) Debug.LogWarning("[Tiny] farmer: no humanoid right hand - torch held at the hip");
                farmerAnimal = a;
            }

            // ---------- the tiny hero in the grass (end of the shot) ----------
            BuildTinyHero(farm);
            TinyGrass(farm, rng);

            // ---------- rain, lightning, strike ----------
            BuildRain(fx);
            var lightningGo = new GameObject("Lightning");
            lightningGo.transform.SetParent(fx);
            var thunderSrc = lightningGo.AddComponent<AudioSource>();
            thunderSrc.playOnAwake = false;
            var lightning = lightningGo.AddComponent<Tiny.Lightning>();
            lightning.Sky = moon;
            lightning.FlashIntensity = 2.6f;
            lightning.Interval = new Vector2(5f, 9f);
            // Real thunder: the close take for the strike, distant/rolling takes for the rest.
            var thunders = Takes(n => n.StartsWith("thunder_rec"));
            lightning.Thunder = thunders.FirstOrDefault(c => c.name.EndsWith("close")) ?? L.Clip("thunder");
            lightning.ExtraThunder = thunders.Where(c => !c.name.EndsWith("close")).ToArray();
            lightning.Source = thunderSrc;
            lightning.BoltCore = _boltCore;
            lightning.BoltHalo = _boltHalo;
            lightning.BoltWidth = 0.28f;
            lightning.DistantBolts = true;
            var impact = L.NewLight("StrikeFlash", LightType.Point, fx, new Color(0.8f, 0.85f, 1f), 60f);
            impact.range = 30f;
            impact.enabled = false;
            lightning.ImpactLight = impact;

            var strikeTarget = new GameObject("StrikeTarget").transform;
            strikeTarget.SetParent(fx);
            strikeTarget.position = strikePoint;

            var sparks = BuildSparks(fx, strikePoint);
            var zapGo = new GameObject("Zap");
            zapGo.transform.SetParent(fx);
            zapGo.transform.position = strikePoint;
            var zap = zapGo.AddComponent<AudioSource>();
            zap.clip = L.Clip("zap"); zap.playOnAwake = false; zap.spatialBlend = 0.5f; zap.maxDistance = 80f;

            var power = new GameObject("Power").AddComponent<Tiny.PowerOut>();
            power.transform.SetParent(farm);
            power.Lights = lights.ToArray();
            power.Glowing = windows;
            power.Dark = _windowDark;
            if (cowAnimal) cowAnimal.Trigger = power;
            if (dogAnimal) dogAnimal.Trigger = power;
            if (farmerAnimal) farmerAnimal.Trigger = power;

            // ---------- camera + path ----------
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.01f; cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing;
            var path = camGo.AddComponent<Tiny.CinematicPath>();
            // Shots: wide farm → the pole (strike at 11.5) → CUT cow startles and bolts → CUT dog
            // barks and runs → CUT over the fence → down into the grass to the tiny hero.
            var keys = new[]
            {
                K(0f,     new Vector3(-30f, 14f, -42f),  new Vector3(0f, 2f, 0f), 45f),
                K(7f,     new Vector3(-22f, 11f, -38f),  new Vector3(0f, 3f, 0f), 42f),
                K(11f,    new Vector3(-10f, 6f, -31f),   strikePoint + Vector3.down * 1.5f, 40f),
                K(13f,    new Vector3(-7.5f, 5.2f, -30f), new Vector3(-2f, 4f, -10f), 38f),
                // The cow (grazing at -16,0,-1): low and close for the startle, then the camera
                // stays put and pans with her as she bolts for the barn (tracking target 0).
                K(13.05f, new Vector3(-19.4f, 0.9f, -0.8f), new Vector3(-16.6f, 1.25f, -0.6f), 42f, cut: true, track: 0, trackHeight: 1.1f),
                K(14.6f,  new Vector3(-19.6f, 1.0f, -1.3f), new Vector3(-17.5f, 1.0f, 0.4f), 44f, track: 0, trackHeight: 1.0f),
                K(16f,    new Vector3(-20.4f, 1.5f, -2.6f), new Vector3(-27f, 0.9f, 4f), 48f, track: 0, trackHeight: 0.9f),
                // The dog (at -10.5,0,-7.6): dog's-eye level, then panning with him along the fence (target 1).
                K(16.05f, new Vector3(-12.1f, 0.4f, -9.7f), new Vector3(-10.4f, 0.55f, -7.9f), 42f, cut: true, track: 1, trackHeight: 0.5f),
                K(17.6f,  new Vector3(-12.2f, 0.5f, -10.1f), new Vector3(-10.4f, 0.5f, -7.9f), 44f, track: 1, trackHeight: 0.45f),
                K(19f,    new Vector3(-11.6f, 1.1f, -13f), new Vector3(-3f, 0.4f, -10.8f), 48f, track: 1, trackHeight: 0.4f),
            }.ToList();
            float t0 = 19.05f;
            if (farmerAnimal)
            {
                // The farmer (target 2): in the dark under the dead porch lamp, he looks round,
                // the flashlight clicks on and he walks toward the camera, down to the fence.
                // The camera waits inside the fence, past where he'll stop, and he walks toward it.
                Vector3 fs = farmerStart, fe = farmerEnd;
                Vector3 camAt = fe + new Vector3(-2.8f, 1.45f, -1.0f);
                keys.Add(K(19.05f, camAt,                              fs + new Vector3(0f, 1.4f, 0f), 30f, cut: true, track: 2, trackHeight: 1.45f));
                keys.Add(K(20.9f,  camAt + new Vector3(-0.1f, 0f, 0.05f), fs + new Vector3(0f, 1.4f, 0f), 34f, track: 2, trackHeight: 1.4f));
                keys.Add(K(22.6f,  camAt + new Vector3(-0.25f, 0f, 0.1f), fe + new Vector3(0f, 1.3f, 0f), 40f, track: 2, trackHeight: 1.35f));
                Debug.Log($"[Tiny] farmer: start {fs}, stop {fe}, camera {camAt}");
                t0 = 22.65f;
            }
            // Over the fence and down into the garden.
            keys.Add(K(t0,         new Vector3(6f, 3.5f, -16f),   new Vector3(9.5f, 1f, 0f), 40f, cut: true));
            keys.Add(K(t0 + 3.45f, HeroSpot + new Vector3(-1f, 0.9f, -6.3f), HeroSpot + new Vector3(0f, 0.15f, -0.3f), 42f));
            keys.Add(K(t0 + 6.95f, HeroSpot + new Vector3(-0.15f, 0.08f, -0.6f), HeroSpot + new Vector3(0f, 0.04f, 0f), 40f));
            path.Keys = keys.ToArray();
            path.Targets = new[] { cowAnimal ? cowAnimal.transform : null, dogAnimal ? dogAnimal.transform : null, farmerAnimal ? farmerAnimal.transform : null };
            path.Apply(cam, 0f);

            // ---------- sound bed + weather ----------
            var bed = new GameObject("Ambience");
            bed.transform.SetParent(fx);
            // Real recordings (Assets/Tiny/Audio/Recorded, CC0) when present, synthesized otherwise.
            var recordedRain = Recorded(c => c.StartsWith("rain_loop_rec"));
            var rainSrc = Loop(bed, recordedRain, "storm_loop", 0.08f);
            var windSrc = Loop(bed, null, "wind_loop", 0.05f);
            var weather = fx.gameObject.AddComponent<Tiny.WeatherSystem>();
            weather.BaseRate = 1500f;
            weather.Rain = GameObject.Find("Rain").GetComponent<ParticleSystem>();
            weather.RainSound = rainSrc;
            weather.WindSound = windSrc;
            // Raindrop rings on the wet road and the path by the house.
            L.BuildWetRipples("RoadRipples", env, new Vector3(0f, 0.02f, RoadZ), new Vector2(160f, 7f), 7f);
            L.BuildWetRipples("PathRipples", env, new Vector3(0f, 0.015f, FenceZ + 1.4f), new Vector2(30f, 2.6f), 2.6f);

            // ---------- glow (bloom), film tone mapping, vignette ----------
            BuildPostFx(env);

            // ---------- director ----------
            var (fade, endText) = L.BuildUi();
            endText.gameObject.SetActive(false);
            var director = new GameObject("IntroDirector").AddComponent<Tiny.IntroDirector>();
            director.Path = path;
            director.Cam = cam;
            director.Fade = fade;
            director.Sparks = sparks;
            director.StrikeTarget = strikeTarget;
            director.Zap = zap;
            director.Power = power;
            director.StrikeAt = 11.5f;

            // ---------- the title screen over the first shot ----------
            director.WaitForTitle = true;
            TinyTitleBuilder.Build(cam, director, lights.Count > 0 ? lights[0].transform.position : houseCenter);

            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Scenes")) AssetDatabase.CreateFolder("Assets/Tiny", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new System.Exception($"Could not save {ScenePath}");
            AssetDatabase.Refresh();

            L.SetSceneOrder();   // intro first, then the levels
            Debug.Log($"[Tiny] Farm intro built: {ScenePath} (barn: {(barnPrefab ? "Fab" : "stand-in")}, cow: {(cow ? "yes" : "no")}, dog: {(dog ? "yes" : "no")})");
        }

        // ================= pieces =================

        static Tiny.CinematicPath.Key K(float t, Vector3 p, Vector3 look, float fov, bool cut = false, int track = -1, float trackHeight = 0f) =>
            new Tiny.CinematicPath.Key { Time = t, Position = p, LookAt = look, Fov = fov, Cut = cut, Track = track, TrackHeight = trackHeight };

        static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        // Why would an animal slide instead of walking? Report the Animator setup and whether
        // each state's clip actually binds to bones that exist under the Animator.
        static string AnimDiag(string objectName)
        {
            var go = GameObject.Find(objectName);
            if (go == null) return $"{objectName}: not in scene";
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) return $"{objectName}: NO ANIMATOR";
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"{objectName}: animator on '{anim.name}', avatar={(anim.avatar ? anim.avatar.name + (anim.avatar.isValid ? " valid" : " INVALID") : "none")}, culling={anim.cullingMode}, controller={(anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "none")}");
            var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            sb.AppendLine($"  skinned meshes: {skinned.Length}, bones in first: {(skinned.Length > 0 ? skinned[0].bones.Length : 0)}");
            if (anim.runtimeAnimatorController)
                foreach (var clip in anim.runtimeAnimatorController.animationClips.Distinct())
                {
                    var binds = AnimationUtility.GetCurveBindings(clip);
                    int found = binds.Select(b => b.path).Distinct().Count(p => anim.transform.Find(p) != null || p == "");
                    int total = binds.Select(b => b.path).Distinct().Count();
                    sb.AppendLine($"  clip '{clip.name}' ({clip.length:0.00}s, legacy={clip.legacy}): {binds.Length} curves on {total} paths, {found} paths found under the animator");
                    foreach (var p in binds.Select(b => b.path).Distinct().Where(p => anim.transform.Find(p) == null && p != "").Take(3))
                        sb.AppendLine($"    missing: {p}");
                    if (binds.Length > 0) sb.AppendLine($"    sample path: {binds[0].path}");
                }
            var firstBones = anim.GetComponentsInChildren<Transform>().Take(8).Select(t => AnimationUtility.CalculateTransformPath(t, anim.transform));
            sb.AppendLine($"  hierarchy: {string.Join(" | ", firstBones)}");
            return sb.ToString();
        }

        // One controller per animal with named states (Calm/Startle/Run/End) that the
        // animal cross-fades between - no pops when it changes what it's doing.
        static RuntimeAnimatorController BlendedController(string path, (string state, string fbx, bool loop)[] states)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Animation")) AssetDatabase.CreateFolder("Assets/Tiny", "Animation");
            AssetDatabase.DeleteAsset(path);
            var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ac.layers[0].stateMachine;
            foreach (var (state, fbx, loop) in states)
            {
                SetLoop(fbx, loop);
                var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
                var s = sm.AddState(state);
                s.motion = clip;
                if (clip == null) Debug.LogWarning($"[Tiny] no animation clip in {fbx}");
            }
            sm.defaultState = sm.states[0].state;
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            return ac;
        }

        static void SetLoop(string fbx, bool loop)
        {
            if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) return;
            var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            bool changed = false;
            foreach (var c in clips)
                if (c.loopTime != loop) { c.loopTime = loop; changed = true; }
            if (!changed) return;
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
        }

        static void SetController(GameObject holder, RuntimeAnimatorController ac)
        {
            var anim = holder.GetComponentInChildren<Animator>();
            if (anim == null)
            {
                // Some packs (the cow) ship a prefab with no Animator at all - add one on the
                // model root, which is where the clips' bone paths start from.
                // Pick the level whose descendants match the most clip bone paths.
                var skinned = holder.GetComponentInChildren<SkinnedMeshRenderer>();
                var paths = ac.animationClips.SelectMany(c => AnimationUtility.GetCurveBindings(c)).Select(b => b.path)
                              .Where(p => p != "").Distinct().ToArray();
                Transform best = holder.transform; int bestHits = -1;
                for (var t = skinned ? skinned.transform : holder.transform; t != null; t = t.parent)
                {
                    int hits = paths.Count(p => t.Find(p) != null);
                    if (hits > bestHits) { best = t; bestHits = hits; }
                    if (t == holder.transform) break;
                }
                anim = best.gameObject.AddComponent<Animator>();
                Debug.Log($"[Tiny] added an Animator to '{best.name}' ({bestHits}/{paths.Length} bone paths match; the pack's prefab had none)");
            }
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // keep the legs moving even at the edge of frame
        }

        // Distinct takes for a sound: every real recording that matches first, then the
        // synthesized variants - never the same clip twice in the list.
        static AudioClip[] Takes(System.Func<string, bool> match, params string[] synthesized)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            const string dir = "Assets/Tiny/Audio/Recorded";
            if (AssetDatabase.IsValidFolder(dir))
                list.AddRange(AssetDatabase.FindAssets("t:AudioClip", new[] { dir })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => match(Path.GetFileNameWithoutExtension(p).ToLowerInvariant()))
                    .OrderBy(p => p)
                    .Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)));
            list.AddRange(synthesized.Select(L.Clip));
            return list.Where(c => c != null).Distinct().ToArray();
        }

        static GameObject Fab(string folderPrefix)
        {
            if (!AssetDatabase.IsValidFolder(FabDir)) return null;
            foreach (var dir in AssetDatabase.GetSubFolders(FabDir).Where(d => Path.GetFileName(d).StartsWith(folderPrefix)))
            {
                var file = AssetDatabase.FindAssets("t:GameObject", new[] { dir })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => p.EndsWith(".gltf") || p.EndsWith(".glb") || p.EndsWith(".fbx"));
                if (file != null) return AssetDatabase.LoadAssetAtPath<GameObject>(file);
            }
            return null;
        }

        // Fit a model to a height (keeps proportions), stand it at bottomCenter, turn it by yaw.
        static GameObject Place(GameObject prefab, string name, Transform parent, Vector3 bottomCenter, float height, float yaw, Material fallback)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent);
            holder.transform.position = bottomCenter;
            var target = new Bounds(bottomCenter + Vector3.up * height / 2f, new Vector3(height * 20f, height, height * 20f));
            var v = L.FitPrefab(prefab, name, holder.transform, target, true, -1, fallback ?? L._block);
            v.transform.RotateAround(bottomCenter, Vector3.up, yaw);
            return holder;
        }

        static void Slab(string name, Transform parent, Vector3 center, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.isStatic = true;
        }

        static void BarnStandIn(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("Barn_StandIn").transform;
            root.SetParent(parent);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
            L.Part(PrimitiveType.Cube, "Walls", root, new Vector3(0f, 3f, 0f), new Vector3(10f, 6f, 14f), _barnWood);
            var r1 = L.Part(PrimitiveType.Cube, "RoofL", root, new Vector3(-2.6f, 7.2f, 0f), new Vector3(6.2f, 0.3f, 14.6f), _roof);
            r1.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
            var r2 = L.Part(PrimitiveType.Cube, "RoofR", root, new Vector3(2.6f, 7.2f, 0f), new Vector3(6.2f, 0.3f, 14.6f), _roof);
            r2.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            L.Part(PrimitiveType.Cube, "Door", root, new Vector3(-5.02f, 2.2f, 0f), new Vector3(0.05f, 4.4f, 4f), _roof);
        }

        static void BuildTinyHero(Transform parent)
        {
            var hero = new GameObject("TinyHero").transform;
            hero.SetParent(parent);
            hero.position = HeroSpot;
            hero.rotation = Quaternion.Euler(0f, 200f, 0f);   // glancing toward the camera
            if (!L.BuildHeroVisual(hero, 0.104f, _eyes, animate: false))
            {
                L.Part(PrimitiveType.Capsule, "Body", hero, new Vector3(0f, 0.047f, 0f), new Vector3(0.052f, 0.045f, 0.048f), _hero);
                foreach (float s in new[] { -1f, 1f })
                    L.Part(PrimitiveType.Sphere, "Eye", hero, new Vector3(s * 0.01f, 0.07f, 0.022f), Vector3.one * 0.0085f, _eyes);
            }
            var glow = L.NewLight("HeroGlow", LightType.Point, hero, new Color(0.9f, 0.86f, 0.75f), 0.11f);
            glow.transform.localPosition = new Vector3(0f, 0.085f, 0.15f);
            glow.range = 0.4f;
        }

        // Grass at the hero's scale, so the last shot reads as "tiny".
        // Combined into a single mesh (1 draw call instead of 420).
        static void TinyGrass(Transform parent, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var root = new GameObject("TinyGrass").transform;
            root.SetParent(parent);

            var tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tempCube);

            var combines = new System.Collections.Generic.List<CombineInstance>(420);
            for (int i = 0; i < 420; i++)
            {
                var off = new Vector3(R(-1.6f, 1.6f), 0f, R(-0.9f, 1.8f));
                if (off.magnitude < 0.12f) continue;   // keep the hero clear
                var p = HeroSpot + off;
                float h = R(0.05f, 0.3f);
                var tilt = Quaternion.AngleAxis(R(-15f, 15f), Vector3.forward);
                var yaw = Quaternion.AngleAxis(R(0f, 180f), Vector3.up);
                var rot = yaw * tilt;
                var center = p + rot * (Vector3.up * (h * 0.5f));
                combines.Add(new CombineInstance
                {
                    mesh = cubeMesh,
                    transform = Matrix4x4.TRS(center, rot, new Vector3(0.006f, h, 0.002f))
                });
            }
            var combinedMesh = new Mesh { name = "TinyGrass_Combined" };
            combinedMesh.CombineMeshes(combines.ToArray(), true, true);
            combinedMesh.RecalculateBounds();
            MeshUtility.Optimize(combinedMesh);
            if (!AssetDatabase.IsValidFolder("Assets/Tiny/Art/OptimizedMeshes"))
                AssetDatabase.CreateFolder("Assets/Tiny/Art", "OptimizedMeshes");
            const string grassMeshPath = "Assets/Tiny/Art/OptimizedMeshes/TinyGrass_Combined.asset";
            AssetDatabase.DeleteAsset(grassMeshPath);
            AssetDatabase.CreateAsset(combinedMesh, grassMeshPath);

            var bladesGo = new GameObject("GrassBlades");
            bladesGo.transform.SetParent(root);
            bladesGo.AddComponent<MeshFilter>().sharedMesh = combinedMesh;
            var br = bladesGo.AddComponent<MeshRenderer>();
            br.sharedMaterial = _blade;
            br.shadowCastingMode = ShadowCastingMode.Off;
            bladesGo.isStatic = true;

            TinyMobileOptimizer.ApplyToHierarchy(L.Decor("shrub_sorrel_01", root, HeroSpot + new Vector3(0.35f, 0f, 0.25f), 0.12f, 40f), 2500, splitByNormal: true, castShadows: false);
            TinyMobileOptimizer.ApplyToHierarchy(L.Decor("fern_02", root, HeroSpot + new Vector3(-0.6f, 0f, 0.8f), 0.45f, 120f), 3500, splitByNormal: true, castShadows: false);
            TinyMobileOptimizer.ApplyToHierarchy(L.Decor("moon_rock_02", root, HeroSpot + new Vector3(0.25f, 0f, -0.15f), 0.07f, 10f), 1000, splitByNormal: true, castShadows: false);
        }

        static void BuildRain(Transform fx)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(fx);
            go.transform.SetPositionAndRotation(new Vector3(0f, 14f, 0f), Quaternion.Euler(90f, 0f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.prewarm = true;
            // Mixed drop sizes and speeds: streak lengths vary like real rain, not a grid of sticks.
            m.startLifetime = 1.4f; m.startSpeed = new ParticleSystem.MinMaxCurve(13f, 19f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.013f); m.maxParticles = 2400;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.76f, 0.9f, 0.12f), new Color(0.75f, 0.8f, 0.92f, 0.26f));
            var em = ps.emission; em.rateOverTime = 1500f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(50f, 50f, 0.1f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-2.5f); vel.y = new ParticleSystem.MinMaxCurve(0f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _rain;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1f;
            r.maxParticleSize = 0.004f;   // drops right by the lens can't balloon into thick bars
            go.AddComponent<Tiny.FollowCamera>().Offset = new Vector3(0f, 12f, 8f);

            // Drops bursting on the ground around where the camera looks.
            var sp = new GameObject("GroundSplashes");
            sp.transform.SetParent(fx);
            sp.transform.SetPositionAndRotation(new Vector3(0f, 0.03f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            var sps = sp.AddComponent<ParticleSystem>();
            var sm = sps.main;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = 0.25f; sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.028f); sm.gravityModifier = 1.5f; sm.maxParticles = 350;
            sm.startColor = new Color(0.75f, 0.8f, 0.92f, 0.4f);
            var sem = sps.emission; sem.rateOverTime = 200f;
            var ssh = sps.shape; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(24f, 24f, 0.01f);
            var sr = sp.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = _rain;
            sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = 0.04f; sr.lengthScale = 1.4f;
            var spf = sp.AddComponent<Tiny.FollowCamera>(); spf.Offset = new Vector3(0f, 0f, 9f); spf.KeepY = true;
        }

        static ParticleSystem BuildSparks(Transform fx, Vector3 at)
        {
            var go = new GameObject("PoleSparks");
            go.transform.SetParent(fx);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            // Electric, not fire: tiny white-hot sparks that streak, cool to orange, and bounce.
            m.loop = false; m.playOnAwake = false; m.duration = 1.5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            m.gravityModifier = 1.4f; m.maxParticles = 900;
            m.startColor = new Color(1f, 0.95f, 0.85f, 1f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, 380), new ParticleSystem.Burst(0.12f, 160),
                new ParticleSystem.Burst(0.35f, 90), new ParticleSystem.Burst(0.8f, 40),
            });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.12f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 1f, 1f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0.35f), 0.35f), new GradientColorKey(new Color(0.9f, 0.3f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var collision = ps.collision; collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.bounce = 0.35f; collision.dampen = 0.3f; collision.lifetimeLoss = 0.15f;
            var trails = ps.trails; trails.enabled = true;
            trails.ratio = 0.6f; trails.lifetime = 0.12f; trails.widthOverTrail = 0.5f;
            trails.inheritParticleColor = true; trails.dieWithParticles = true;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _spark;
            r.trailMaterial = _spark;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        static AudioSource Loop(GameObject host, AudioClip preferred, string fallbackClip, float volume)
        {
            var s = host.AddComponent<AudioSource>();
            s.clip = preferred ? preferred : L.Clip(fallbackClip);
            s.loop = true; s.playOnAwake = true; s.volume = volume;
            return s;
        }

        static AudioClip Recorded(System.Func<string, bool> match)
        {
            const string dir = "Assets/Tiny/Audio/Recorded";
            if (!AssetDatabase.IsValidFolder(dir)) return null;
            return AssetDatabase.FindAssets("t:AudioClip", new[] { dir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => match(Path.GetFileNameWithoutExtension(p).ToLowerInvariant()))
                .OrderBy(p => p)
                .Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p))
                .FirstOrDefault(c => c != null);
        }

        static void BuildPostFx(Transform parent)
        {
            const string path = "Assets/Tiny/Materials/FarmPostFx.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(1.3f);
            bloom.scatter.Override(0.72f);
            var tone = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);
            var vig = profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vig.intensity.Override(0.32f);
            vig.smoothness.Override(0.45f);
            var color = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            color.postExposure.Override(0.85f);   // ACES darkens night scenes; lift it back
            color.saturation.Override(-18f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("PostFx");
            go.transform.SetParent(parent);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;
        }

        // ================= materials =================

        static void CreateMaterials()
        {
            _grass = TexMat("FarmGrass", "sparse_grass", new Vector2(120f, 120f), 0.25f, new Color(0.55f, 0.62f, 0.5f));
            _road = TexMat("FarmRoad", "muddy_tracks", new Vector2(80f, 1.4f), 0.55f, new Color(0.6f, 0.55f, 0.5f));
            _windowLit = L.Mat("WindowLit", new Color(0.3f, 0.22f, 0.12f), 0.9f, new Color(1f, 0.7f, 0.38f) * 2.2f);
            _windowDark = L.Mat("WindowDark", new Color(0.02f, 0.025f, 0.03f), 0.95f);
            _lampGlow = L.Mat("StreetLampGlow", new Color(0.9f, 0.85f, 0.75f), 0.8f, new Color(1f, 0.9f, 0.72f) * 6f);
            _barnWood = L.Mat("BarnWood", new Color(0.22f, 0.07f, 0.05f), 0.2f);
            _roof = L.Mat("BarnRoof", new Color(0.09f, 0.08f, 0.08f), 0.3f);
            _hero = L._hero;
            _eyes = L._eyes;
            _blade = L.Mat("TinyBlade", new Color(0.13f, 0.22f, 0.07f), 0.45f);
            _rain = ParticleMat("FarmRain", Color.white);
            _rain.SetFloat("_CameraFadingEnabled", 0f);
            _rain.DisableKeyword("_FADING_ON");
            _spark = Additive(ParticleMat("PoleSpark", new Color(4f, 3.4f, 2.4f)));
            _boltCore = Additive(ParticleMat("BoltCore", new Color(6f, 6.4f, 8f)));
            _boltHalo = Additive(ParticleMat("BoltHalo", new Color(0.1f, 0.12f, 0.22f)));
        }

        // Light adds up (glows) instead of covering what's behind it.
        static Material Additive(Material m)
        {
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material TexMat(string name, string texId, Vector2 tiling, float smoothness, Color tint)
        {
            var m = L.Mat(name, tint, smoothness);
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texId}/{texId}_diff_1k.jpg");
            string norPath = $"{TexDir}/{texId}/{texId}_nor_gl_1k.jpg";
            if (AssetImporter.GetAtPath(norPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
            if (diff) { m.SetTexture("_BaseMap", diff); m.mainTexture = diff; }
            if (nor) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); }
            m.SetTextureScale("_BaseMap", tiling);
            m.mainTextureScale = tiling;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SkyboxMaterial()
        {
            string path = "Assets/Tiny/Materials/NightSky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(m, path);
            }
            var hdr = AssetDatabase.LoadAssetAtPath<Texture>(HdriPath);
            if (hdr) m.SetTexture("_MainTex", hdr);
            m.SetFloat("_Exposure", 0.16f);
            m.SetColor("_Tint", new Color(0.42f, 0.46f, 0.56f));   // stormy: cold and muted
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ParticleMat(string name, Color color)
        {
            string path = $"Assets/Tiny/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================= review stills =================

        internal static void Capture()
        {
            var cam = Camera.main;
            var path = cam.GetComponent<Tiny.CinematicPath>();
            var sky = GameObject.Find("StormSky").GetComponent<Light>();
            var power = Object.FindAnyObjectByType<Tiny.PowerOut>();
            var rain = GameObject.Find("FX/Rain")?.GetComponent<ParticleSystem>()
                       ?? Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).FirstOrDefault(p => p.name == "Rain");
            Directory.CreateDirectory("Builds/TinyShots");

            var target = GameObject.Find("StrikeTarget").transform.position;
            var fx = GameObject.Find("FX").transform;

            void Shot(string name, float t, bool flash = false, bool powerOff = false, Vector3? boltTo = null, float boltWidth = 0.28f)
            {
                path.Apply(cam, t);
                rain.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y + 12f, cam.transform.position.z + 8f);
                rain.Simulate(1.5f, true, true);
                float baseI = sky.intensity; var baseAmb = RenderSettings.ambientSkyColor;
                if (flash) { sky.intensity = 2.6f; RenderSettings.ambientSkyColor = new Color(0.5f, 0.55f, 0.7f); }
                if (powerOff) { foreach (var l in power.Lights) l.enabled = false; foreach (var g in power.Glowing) g.sharedMaterial = power.Dark; }
                // A bolt drawn for the still only (its coroutine doesn't advance in the editor).
                Tiny.LightningBolt bolt = null;
                if (boltTo.HasValue)
                {
                    Random.InitState(7);
                    var top = boltTo.Value + new Vector3(-6f, 55f, 12f);
                    bolt = Tiny.LightningBolt.Spawn(fx, _boltCore, _boltHalo, top, boltTo.Value, boltWidth);
                }
                L.Capture(cam, 1280, 720, $"Builds/TinyShots/f_{name}.png");
                if (bolt) Object.DestroyImmediate(bolt.gameObject);
                sky.intensity = baseI; RenderSettings.ambientSkyColor = baseAmb;
                if (powerOff) foreach (var l in power.Lights) l.enabled = true;
            }

            Shot("00_wide", 0f, flash: true, boltTo: new Vector3(60f, 0f, 140f), boltWidth: 1.1f);
            Shot("06_approach", 6f);
            Shot("11_strike", 11.6f, flash: true, boltTo: target);
            Shot("14_power_out", 14f, powerOff: true);
            Shot("18_over_fence", 18f, powerOff: true);
            Shot("21_garden", 21.5f, powerOff: true);
            Shot("25_tiny_hero", 25f, powerOff: true);

            // Close-ups of the Fab additions, to check scale and materials.
            void CloseUp(string name, string objectName, Vector3 offset)
            {
                var go = GameObject.Find(objectName);
                if (go == null) return;
                var b = L.WorldBounds(go);
                cam.transform.position = b.center + offset;
                cam.transform.LookAt(b.center);
                cam.fieldOfView = 40f;
                L.Capture(cam, 960, 540, $"Builds/TinyShots/x_{name}.png");
            }
            float baseSky = sky.intensity;
            sky.intensity = 1.2f;   // lit enough to judge materials
            CloseUp("cow", "Cow", new Vector3(2.5f, 1.2f, -3.5f));
            CloseUp("dog", "Dog", new Vector3(1.2f, 0.6f, -1.8f));
            CloseUp("farmer", "Farmer", new Vector3(1.6f, 1.5f, -2.6f));
            var fl = GameObject.Find("Flashlight");
            if (fl) { cam.transform.position = fl.transform.position + new Vector3(0.35f, 0.15f, -0.45f); cam.transform.LookAt(fl.transform.position); cam.fieldOfView = 35f; L.Capture(cam, 960, 540, "Builds/TinyShots/x_flashlight.png"); }
            CloseUp("street_lamp", "StreetLamp", new Vector3(-4f, 0.5f, -7f));
            sky.intensity = baseSky;
            File.WriteAllText("Builds/TinyShots/x_anim.txt", AnimDiag("Cow") + "\n" + AnimDiag("Dog") + "\n" + AnimDiag("Farmer"));
            var lampLights = GameObject.Find("StreetLamp")?.GetComponentsInChildren<Light>();
            File.WriteAllText("Builds/TinyShots/x_info.txt",
                (lampLights == null ? "no street lamp" : string.Join("\n", lampLights.Select(l => $"{l.name}: {l.type} intensity={l.intensity} range={l.range} enabled={l.enabled} units={l.lightUnit}"))) +
                $"\ncow bounds={(GameObject.Find("Cow") ? L.WorldBounds(GameObject.Find("Cow")).size.ToString() : "-")}" +
                $"\ndog bounds={(GameObject.Find("Dog") ? L.WorldBounds(GameObject.Find("Dog")).size.ToString() : "-")}");

            // Restore the scene exactly as saved.
            foreach (var g in power.Glowing) g.sharedMaterial = _windowLit;
            path.Apply(cam, 0f);
            EditorSceneManager.SaveOpenScenes();
        }
    }
}
