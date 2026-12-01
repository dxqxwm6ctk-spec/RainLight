using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Optimizes heavy imported meshes, textures, and audio clips for smooth mobile (iOS) performance.
    /// </summary>
    public static class TinyMobileOptimizer
    {
        const string OutDir = "Assets/Tiny/Art/OptimizedMeshes";

        public static void ApplyToHierarchy(GameObject root, int maxTrisPerMesh, bool splitByNormal, bool? castShadows = null)
        {
            if (!root) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (castShadows.HasValue)
                    r.shadowCastingMode = castShadows.Value ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;

                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf && mf.sharedMesh && mf.sharedMesh.triangles.Length / 3 > maxTrisPerMesh)
                        mf.sharedMesh = GetOrCreateOptimizedMesh(mf.sharedMesh, maxTrisPerMesh, splitByNormal);
                }
            }
        }

        public static Mesh GetOrCreateOptimizedMesh(Mesh src, int targetTris, bool splitByNormal)
        {
            if (!src) return null;
            int srcTris = src.triangles.Length / 3;
            if (srcTris <= targetTris) return src;

            EnsureFolder(OutDir);
            string safe = Sanitize(src.name);
            string path = $"{OutDir}/{safe}_{src.GetHashCode() & 0xFFFF:X4}_{targetTris}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            var simplified = SimplifyMesh(src, targetTris, splitByNormal);
            if (simplified == null) return src;

            AssetDatabase.CreateAsset(simplified, path);
            return simplified;
        }

        public static Mesh SimplifyMesh(Mesh src, int targetTris, bool splitByNormal)
        {
            var verts = src.vertices;
            if (verts == null || verts.Length == 0) return null;
            var norms = src.normals;
            var uvs = src.uv;
            bool hasNorm = norms != null && norms.Length == verts.Length;
            bool hasUv = uvs != null && uvs.Length == verts.Length;

            int subCount = src.subMeshCount;
            var subTris = new int[subCount][];
            int totalTris = 0;
            for (int s = 0; s < subCount; s++)
            {
                subTris[s] = src.GetTriangles(s);
                totalTris += subTris[s].Length / 3;
            }
            if (totalTris <= targetTris) return null;

            Bounds b = src.bounds;
            Vector3 size = b.size;
            float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z), 1e-4f);
            Vector3 min = b.min;

            int n = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(targetTris * 0.85f)), 8, 180);
            int[] bestRemap = null;
            int bestCount = 0;
            List<int>[] bestSub = null;

            for (int iter = 0; iter < 4; iter++)
            {
                float invCell = n / maxDim;
                var map = new Dictionary<ulong, int>(Mathf.Min(verts.Length, targetTris * 2));
                var remap = new int[verts.Length];
                int count = 0;

                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = verts[i] - min;
                    uint gx = (uint)Mathf.Clamp(Mathf.FloorToInt(p.x * invCell), 0, 65534);
                    uint gy = (uint)Mathf.Clamp(Mathf.FloorToInt(p.y * invCell), 0, 65534);
                    uint gz = (uint)Mathf.Clamp(Mathf.FloorToInt(p.z * invCell), 0, 65534);
                    ulong key = ((ulong)gx) | (((ulong)gy) << 16) | (((ulong)gz) << 32);
                    if (splitByNormal && hasNorm)
                    {
                        Vector3 nm = norms[i];
                        ulong oct = (nm.x >= 0f ? 1UL : 0UL) | (nm.y >= 0f ? 2UL : 0UL) | (nm.z >= 0f ? 4UL : 0UL);
                        key |= oct << 48;
                    }
                    if (!map.TryGetValue(key, out int id))
                    {
                        id = count++;
                        map[key] = id;
                    }
                    remap[i] = id;
                }

                var outSub = new List<int>[subCount];
                int outTris = 0;
                for (int s = 0; s < subCount; s++)
                {
                    var st = subTris[s];
                    var list = new List<int>(Mathf.Min(st.Length, targetTris * 3));
                    for (int t = 0; t < st.Length; t += 3)
                    {
                        int a = remap[st[t]];
                        int c1 = remap[st[t + 1]];
                        int c2 = remap[st[t + 2]];
                        if (a == c1 || c1 == c2 || a == c2) continue;
                        list.Add(a); list.Add(c1); list.Add(c2);
                    }
                    outSub[s] = list;
                    outTris += list.Count / 3;
                }

                bestRemap = remap;
                bestCount = count;
                bestSub = outSub;

                if (outTris >= targetTris * 0.65f && outTris <= targetTris * 1.35f) break;
                float scale = Mathf.Sqrt((float)targetTris / Mathf.Max(outTris, 1));
                int nextN = Mathf.Clamp(Mathf.RoundToInt(n * scale), 6, 260);
                if (nextN == n) break;
                n = nextN;
            }

            if (bestRemap == null || bestCount == 0) return null;

            var accPos = new Vector3[bestCount];
            var accNorm = hasNorm ? new Vector3[bestCount] : null;
            var accUv = hasUv ? new Vector2[bestCount] : null;
            var accCnt = new int[bestCount];

            for (int i = 0; i < verts.Length; i++)
            {
                int id = bestRemap[i];
                accPos[id] += verts[i];
                if (hasNorm) accNorm[id] += norms[i];
                if (hasUv) accUv[id] += uvs[i];
                accCnt[id]++;
            }

            for (int i = 0; i < bestCount; i++)
            {
                float inv = 1f / Mathf.Max(accCnt[i], 1);
                accPos[i] *= inv;
                if (hasNorm) accNorm[i] = accNorm[i].sqrMagnitude > 1e-8f ? accNorm[i].normalized : Vector3.up;
                if (hasUv) accUv[i] *= inv;
            }

            var dst = new Mesh
            {
                name = src.name + "_opt",
                indexFormat = bestCount > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
            };
            dst.vertices = accPos;
            if (hasNorm) dst.normals = accNorm;
            if (hasUv) dst.uv = accUv;
            dst.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++)
                dst.SetTriangles(bestSub[s], s);

            if (!hasNorm) dst.RecalculateNormals();
            dst.RecalculateBounds();
            MeshUtility.Optimize(dst);
            return dst;
        }

        [MenuItem("Tiny/Optimize All & Rebuild Scenes")]
        public static void OptimizeAllAndRebuild()
        {
            OptimizeTexturesAndAudio();
            TinyLevelBuilder.Build();
            TinyStormBuilder.Build();
            TinyWarehouseBuilder.Build();
            TinyMilitaryDepotBuilder.Build();
            TinyFarmBuilder.Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            TinySceneProfiler.Run();
            Debug.Log("[TinyOptimize] Rebuilt all scenes with mobile optimizations.");
        }

        [MenuItem("Tiny/Optimize Textures & Audio for iOS")]
        public static void OptimizeTexturesAndAudio()
        {
            int texChanged = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;

                string lower = path.ToLowerInvariant();
                if (lower.EndsWith(".hdr") || lower.EndsWith(".exr"))
                {
                    var hdrIos = ti.GetPlatformTextureSettings("iPhone");
                    if (!hdrIos.overridden || hdrIos.maxTextureSize != 1024)
                    {
                        hdrIos.name = "iPhone";
                        hdrIos.overridden = true;
                        hdrIos.maxTextureSize = 1024;
                        hdrIos.format = TextureImporterFormat.Automatic;
                        ti.SetPlatformTextureSettings(hdrIos);
                        ti.SaveAndReimport();
                        texChanged++;
                    }
                    continue;
                }
                bool isUiOrIcon = lower.Contains("/icon/") || lower.Contains("/art/ui/");
                bool isNormalOrMask = ti.textureType == TextureImporterType.NormalMap
                    || lower.Contains("_normal") || lower.Contains("_nor_") || lower.Contains("maskmap")
                    || lower.Contains("metallicroughness") || lower.Contains("_n.") || lower.Contains("_m.");
                bool isHero = lower.Contains("shepherd") || lower.Contains("cow") || lower.Contains("handyman")
                    || lower.Contains("wooden_house") || lower.Contains("hdri");

                int targetMax = isUiOrIcon ? 1024 : (isNormalOrMask ? 512 : (isHero ? 1024 : 512));
                var fmt = isUiOrIcon ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;

                var ios = ti.GetPlatformTextureSettings("iPhone");
                if (!ios.overridden || ios.maxTextureSize != targetMax || ios.format != fmt)
                {
                    ios.name = "iPhone";
                    ios.overridden = true;
                    ios.maxTextureSize = targetMax;
                    ios.format = fmt;
                    ios.compressionQuality = 50;
                    ti.SetPlatformTextureSettings(ios);
                    ti.SaveAndReimport();
                    texChanged++;
                }
            }

            int audioChanged = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Tiny/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not AudioImporter ai) continue;
                string full = Path.GetFullPath(path);
                long bytes = File.Exists(full) ? new FileInfo(full).Length : 0;
                if (bytes < 400_000) continue;

                bool isLoop = path.ToLowerInvariant().Contains("loop");
                var targetLoad = isLoop ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
                var def = ai.defaultSampleSettings;
                if (def.loadType != targetLoad || def.compressionFormat != AudioCompressionFormat.Vorbis || def.quality > 0.7f)
                {
                    def.loadType = targetLoad;
                    def.compressionFormat = AudioCompressionFormat.Vorbis;
                    def.quality = 0.65f;
                    ai.defaultSampleSettings = def;
                    ai.SaveAndReimport();
                    audioChanged++;
                }
            }

            Debug.Log($"[TinyOptimize] Updated {texChanged} textures (iPhone ASTC) and {audioChanged} audio clips.");
        }

        static void EnsureFolder(string folder)
        {
            var parts = folder.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static string Sanitize(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return string.IsNullOrEmpty(s) ? "mesh" : s.Replace(" ", "_").Replace(":", "_");
        }
    }
}
