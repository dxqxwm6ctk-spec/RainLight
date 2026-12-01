using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tiny.EditorTools
{
    public static class TinySceneProfiler
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            foreach (var scenePath in new[]
            {
                "Assets/Tiny/Scenes/TinyFarmIntro.unity",
                "Assets/Tiny/Scenes/TinyStorm.unity",
                "Assets/Tiny/Scenes/TinyTestLevel.unity",
                "Assets/Tiny/Scenes/TinyWarehouse.unity",
                "Assets/Tiny/Scenes/TinyMilitaryDepot.unity",
                "Assets/Tiny/Scenes/TinyDeepStorage.unity"
            })
            {
                if (!File.Exists(scenePath)) continue;
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                sb.AppendLine($"=== {scenePath} ===");
                long totalTris = 0, shadowTris = 0;
                int renderers = 0, skinned = 0;
                var byRoot = new Dictionary<string, (int meshes, long tris)>();

                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!r.gameObject.activeInHierarchy) continue;
                    renderers++;
                    Mesh m = null;
                    if (r is MeshRenderer)
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf) m = mf.sharedMesh;
                    }
                    else if (r is SkinnedMeshRenderer smr)
                    {
                        skinned++;
                        m = smr.sharedMesh;
                    }
                    long tris = m ? m.triangles.Length / 3 : 0;
                    totalTris += tris;
                    if (r.shadowCastingMode != ShadowCastingMode.Off) shadowTris += tris;

                    var root = r.transform;
                    while (root.parent != null && root.parent.parent != null) root = root.parent;
                    string key = root.name;
                    byRoot.TryGetValue(key, out var cur);
                    byRoot[key] = (cur.meshes + 1, cur.tris + tris);
                }

                var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var particles = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                sb.AppendLine($"Renderers: {renderers} (Skinned: {skinned}), Total Tris: {totalTris:N0}, Shadow Caster Tris: {shadowTris:N0}");
                sb.AppendLine($"Lights: {lights.Length} ({string.Join(", ", lights.Select(l => $"{l.name}:{l.type}/sh={l.shadows}/en={l.enabled}"))})");
                sb.AppendLine($"Particles: {particles.Length} ({string.Join(", ", particles.Select(p => $"{p.name}:max={p.main.maxParticles}/rate={p.emission.rateOverTime.constant}"))})");
                foreach (var kv in byRoot.OrderByDescending(k => k.Value.tris).Take(20))
                    sb.AppendLine($"  {kv.Key}: {kv.Value.meshes} renderers, {kv.Value.tris:N0} tris");
                sb.AppendLine();
            }

            Directory.CreateDirectory("Builds/TinyShots");
            File.WriteAllText("Builds/TinyShots/profile.txt", sb.ToString());
            Debug.Log("[TinyProfile]\n" + sb);
        }

        public static void InspectHero()
        {
            const string fbxPath = "Assets/Tiny/Art/Hero/little_dark_ghost_lite.fbx";
            if (AssetImporter.GetAtPath(fbxPath) is ModelImporter mi)
            {
                mi.ExtractTextures("Assets/Tiny/Art/Hero/Textures");
                mi.materialLocation = ModelImporterMaterialLocation.External;
                var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
                foreach (var c in clips) c.loopTime = true;
                if (clips.Length > 0) mi.clipAnimations = clips;
                mi.SaveAndReimport();
            }
            var sb = new System.Text.StringBuilder();
            var all = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (var o in all)
                if (o != null) sb.AppendLine($"{o.GetType().Name}: {o.name}");
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (go)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    sb.AppendLine($"Renderer {r.name} ({r.GetType().Name}): bounds={r.bounds.size} mats=[{string.Join(", ", r.sharedMaterials.Select(m => m ? m.name + ":" + (m.shader ? m.shader.name : "null") : "null"))}]");
            }
            if (AssetDatabase.IsValidFolder("Assets/Tiny/Art/Hero/Textures"))
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Tiny/Art/Hero/Textures" }))
                    sb.AppendLine("Extracted Tex: " + AssetDatabase.GUIDToAssetPath(g));
            Directory.CreateDirectory("Builds/TinyShots");
            File.WriteAllText("Builds/TinyShots/hero_info.txt", sb.ToString());
            Debug.Log("[TinyHero]\n" + sb);
        }

        public static void InspectBoy()
        {
            AssetDatabase.Refresh();
            const string glbPath = "Assets/Tiny/Art/Hero/cartoon_young_boy.glb";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            var sb = new StringBuilder();
            sb.AppendLine($"Loaded={(go != null)}");
            if (go != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    int tris = r is SkinnedMeshRenderer s && s.sharedMesh
                        ? s.sharedMesh.triangles.Length / 3
                        : (r.GetComponent<MeshFilter>()?.sharedMesh?.triangles.Length ?? 0) / 3;
                    sb.AppendLine($"Renderer {r.name} ({r.GetType().Name}) tris={tris} bounds={r.bounds} mats=[{string.Join(", ", r.sharedMaterials.Select(m => m ? m.name + ":" + (m.shader ? m.shader.name : "null") : "null"))}]");
                }
                foreach (var bname in new[] { "root.x", "spine_01.x", "spine_02.x", "head.x", "shoulder.l", "arm_stretch.l", "forearm_stretch.l", "shoulder.r", "arm_stretch.r", "forearm_stretch.r", "thigh_stretch.l", "leg_stretch.l", "thigh_stretch.r", "leg_stretch.r" })
                {
                    var t = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == bname);
                    if (t != null)
                        sb.AppendLine($"Bone {bname}: pos={t.position} fwd={t.forward} right={t.right} up={t.up} localEuler={t.localEulerAngles}");
                }
                Object.DestroyImmediate(inst);
            }
            Directory.CreateDirectory("Builds/TinyShots");
            File.WriteAllText("Builds/TinyShots/boy_info.txt", sb.ToString());
        }

        public static void OptimizeAndVerifyDepot()
        {
            TinyWarehouseBuilder.Build();
            TinyMilitaryDepotBuilder.Build();
            TinyMobileOptimizer.OptimizeTexturesAndAudio();
            TinyLevelBuilder.Build();
            TinyStormBuilder.Build();
            TinyWarehouseBuilder.Build();
            TinyMilitaryDepotBuilder.Build();
            TinyFarmBuilder.Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Run();

            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyMilitaryDepot.unity", OpenSceneMode.Single);
            var cam = Camera.main;
            Directory.CreateDirectory("Builds/TinyShots");
            float[] xs = { 4f, 16f, 25f, 38f, 54f };
            for (int i = 0; i < xs.Length; i++)
            {
                cam.transform.position = new Vector3(xs[i], 2.2f, -9.5f);
                cam.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
                TinyLevelBuilder.Capture(cam, 1280, 720, $"Builds/TinyShots/depot_{i}.png");
            }
        }

        public static void OptimizeAndVerifyWarehouse()
        {
            TinyWarehouseBuilder.Build();
            TinyMobileOptimizer.OptimizeTexturesAndAudio();
            TinyLevelBuilder.Build();
            TinyStormBuilder.Build();
            TinyWarehouseBuilder.Build();
            TinyFarmBuilder.Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Run();

            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyWarehouse.unity", OpenSceneMode.Single);
            var cam = Camera.main;
            Directory.CreateDirectory("Builds/TinyShots");
            float[] xs = { 4f, 16f, 25f, 38f, 54f };
            for (int i = 0; i < xs.Length; i++)
            {
                cam.transform.position = new Vector3(xs[i], 2.2f, -9.5f);
                cam.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
                TinyLevelBuilder.Capture(cam, 1280, 720, $"Builds/TinyShots/wh_{i}.png");
            }
        }

        public static void OptimizeAndVerify()
        {
            TinyMobileOptimizer.OptimizeTexturesAndAudio();
            TinyLevelBuilder.Build();
            TinyStormBuilder.Build();
            TinyFarmBuilder.Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            TinyFarmBuilder.Capture();
            Run();
        }

        public static void VerifyHeroAndRebuildAll()
        {
            TinyMobileOptimizer.OptimizeTexturesAndAudio();
            TinyLevelBuilder.Build();
            TinyStormBuilder.Build();
            TinyFarmBuilder.Build();
            TinyWarehouseBuilder.Build();
            TinyMilitaryDepotBuilder.Build();
            TinyDeepStorageBuilder.Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyFarmIntro.unity", OpenSceneMode.Single);
            TinyFarmBuilder.Capture();
            Directory.CreateDirectory("Builds/TinyShots");

            // Close-up and gameplay view of Tiny_Player in TinyStorm.
            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyStorm.unity", OpenSceneMode.Single);
            var player = GameObject.Find("Tiny_Player");
            var cam = Camera.main;
            if (player != null && cam != null)
            {
                var p = player.transform.position;
                cam.transform.position = p + new Vector3(1.55f, 0.68f, -0.95f);
                cam.transform.LookAt(p + new Vector3(0f, 0.56f, 0f));
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/hero_storm_closeup.png");

                cam.transform.position = p + new Vector3(2.2f, 1.8f, -7.5f);
                cam.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/hero_storm_game.png");
            }

            // Verify Warehouse (2.5D) and MilitaryDepot (PUBG Third-Person)
            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyWarehouse.unity", OpenSceneMode.Single);
            player = GameObject.Find("Tiny_Player");
            cam = Camera.main;
            if (player != null && cam != null)
            {
                var p = player.transform.position;
                cam.transform.position = p + new Vector3(2.2f, 1.7f, -7.5f);
                cam.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/hero_wh.png");
            }

            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyMilitaryDepot.unity", OpenSceneMode.Single);
            cam = Camera.main;
            if (cam != null)
            {
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/hero_depot.png");
                cam.transform.position = new Vector3(36.0f, 2.6f, 0.3f);
                cam.transform.rotation = Quaternion.Euler(14f, 90f, 0f);
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/depot_puzzle_gen.png");
                cam.transform.position = new Vector3(44.2f, 2.2f, -0.5f);
                cam.transform.rotation = Quaternion.Euler(13f, 90f, 0f);
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/depot_puzzle_drill.png");
            }

            // Front close-up and PUBG over-the-shoulder check for Cartoon Young Boy in TinyDeepStorage.
            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyDeepStorage.unity", OpenSceneMode.Single);
            player = GameObject.Find("Tiny_Player");
            cam = Camera.main;
            if (player != null && cam != null)
            {
                var p = player.transform.position;
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/boy_pubg_back.png");
                cam.transform.position = new Vector3(50.5f, 2.4f, 0.0f);
                cam.transform.rotation = Quaternion.Euler(13f, 90f, 0f);
                cam.fieldOfView = 60f;
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/deep_puzzle_exit.png");
                cam.transform.position = p + new Vector3(1.45f, 0.85f, 0.85f);
                cam.transform.LookAt(p + new Vector3(0f, 0.62f, 0f));
                cam.fieldOfView = 45f;
                TinyLevelBuilder.Capture(cam, 1280, 720, "Builds/TinyShots/boy_front_closeup.png");
            }

            Run();
        }

        public static void BuildAndVerifyDeepStorage()
        {
            TinyWarehouseBuilder.Build();
            TinyMilitaryDepotBuilder.Build();
            TinyDeepStorageBuilder.Build();
            TinyMobileOptimizer.OptimizeTexturesAndAudio();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyDeepStorage.unity", OpenSceneMode.Single);
            var cam = Camera.main;
            Directory.CreateDirectory("Builds/TinyShots");
            var shots = new (string name, Vector3 pos, Vector3 euler, float fov)[]
            {
                ("deep_tp_spawn",  new Vector3(-2.75f, 1.72f, -0.42f), new Vector3(11f, 90f, 0f),  60f),
                ("deep_tp_puzzle", new Vector3(15.2f, 1.85f, 0.1f),    new Vector3(12f, 90f, 0f),  60f),
                ("deep_tp_pit",    new Vector3(26.2f, 2.9f, 0.2f),     new Vector3(16f, 90f, 0f),  60f),
                ("deep_tp_exit",   new Vector3(49.5f, 1.85f, -0.4f),   new Vector3(11f, 90f, 0f),  60f),
            };
            foreach (var (name, pos, euler, fov) in shots)
            {
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.Euler(euler);
                cam.fieldOfView = fov;
                TinyLevelBuilder.Capture(cam, 1280, 720, $"Builds/TinyShots/{name}.png");
            }

            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyMilitaryDepot.unity", OpenSceneMode.Single);
            cam = Camera.main;
            var depotShots = new (string name, Vector3 pos, Vector3 euler, float fov)[]
            {
                ("depot_tp_spawn", new Vector3(-2.75f, 1.72f, -0.42f), new Vector3(11f, 90f, 0f), 60f),
                ("depot_tp_pit",   new Vector3(15.0f, 3.0f, -0.42f),   new Vector3(15f, 90f, 0f), 60f),
            };
            foreach (var (name, pos, euler, fov) in depotShots)
            {
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.Euler(euler);
                cam.fieldOfView = fov;
                TinyLevelBuilder.Capture(cam, 1280, 720, $"Builds/TinyShots/{name}.png");
            }
            Run();
        }

        public static void CaptureFarmStills()
        {
            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyFarmIntro.unity", OpenSceneMode.Single);
            TinyFarmBuilder.Capture();
        }

        public static void InspectFarmDetails()
        {
            EditorSceneManager.OpenScene("Assets/Tiny/Scenes/TinyFarmIntro.unity", OpenSceneMode.Single);
            var sb = new StringBuilder();
            foreach (var name in new[] { "Cow", "Dog", "Farmer", "House", "Fence_0", "PowerPoles_0", "StreetLamp" })
            {
                var go = GameObject.Find(name);
                if (!go) continue;
                sb.AppendLine($"--- {name} ---");
                var lod = go.GetComponentInChildren<LODGroup>();
                if (lod)
                {
                    var lods = lod.GetLODs();
                    for (int i = 0; i < lods.Length; i++)
                    {
                        long t = lods[i].renderers.Sum(r =>
                        {
                            var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                            return m ? m.triangles.Length / 3 : 0;
                        });
                        sb.AppendLine($"  LOD{i} (h={lods[i].screenRelativeTransitionHeight:0.00}): {lods[i].renderers.Length} renderers, {t:N0} tris");
                    }
                }
                else
                {
                    var rs = go.GetComponentsInChildren<Renderer>();
                    long total = 0;
                    var top = new List<(string n, int t)>();
                    foreach (var r in rs)
                    {
                        var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                        int t = m ? m.triangles.Length / 3 : 0;
                        total += t;
                        if (t > 1000) top.Add((r.name + ":" + (m ? m.name : ""), t));
                    }
                    sb.AppendLine($"  No LODGroup: {rs.Length} renderers, {total:N0} tris");
                    foreach (var item in top.OrderByDescending(x => x.t).Take(10))
                        sb.AppendLine($"    {item.n}: {item.t:N0} tris");
                }
            }
            Directory.CreateDirectory("Builds/TinyShots");
            File.WriteAllText("Builds/TinyShots/farm_details.txt", sb.ToString());
            Debug.Log("[TinyProfile]\n" + sb);
        }
    }
}
