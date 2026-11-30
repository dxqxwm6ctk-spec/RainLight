using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Imports Fab .unitypackage downloads straight from the Epic Launcher vault (no copy in
    /// Assets), then converts any HDRP materials they bring to URP Lit so they don't render pink.
    /// Menu: Tiny/Import Fab Packages. Headless: -executeMethod ...TinyPackages.ImportThenBuildIntro
    /// </summary>
    public static class TinyPackages
    {
        const string Vault = @"C:\ProgramData\Epic\EpicGamesLauncher\VaultCache\FabLibrary";

        // Which vault listings to import (folder name prefix) and the folder each lands in.
        static readonly (string listing, string landsIn)[] Wanted =
        {
            ("Low_Poly_Cow", "Assets/Shepherd_Valley"),
            ("German_Shepherd", "Assets/GermanShepherd_3DModel"),
            ("Free_Street_Lights_Pack_01", "Assets/Sat Productions"),
        };

        static readonly Queue<string> _queue = new Queue<string>();
        static System.Action _then;

        [MenuItem("Tiny/Import Fab Packages")]
        public static void ImportMenu() => ImportAll(null);

        public static void ImportThenBuildIntro() => ImportAll(TinyFarmBuilder.BuildAndCheck);

        static void ImportAll(System.Action then)
        {
            _then = then;
            _queue.Clear();
            foreach (var (listing, landsIn) in Wanted)
            {
                if (AssetDatabase.IsValidFolder(landsIn)) { Debug.Log($"[Tiny] {listing} already imported"); continue; }
                var dir = Directory.Exists(Vault) ? Directory.GetDirectories(Vault).FirstOrDefault(d => Path.GetFileName(d).StartsWith(listing)) : null;
                var pkg = dir != null ? Directory.GetFiles(dir, "*.unitypackage", SearchOption.AllDirectories).FirstOrDefault() : null;
                if (pkg == null) { Debug.LogWarning($"[Tiny] {listing}: no .unitypackage in the vault yet"); continue; }
                _queue.Enqueue(pkg);
            }
            AssetDatabase.importPackageCompleted += OnDone;
            AssetDatabase.importPackageFailed += OnFailed;
            Next();
        }

        static void Next()
        {
            if (_queue.Count == 0)
            {
                AssetDatabase.importPackageCompleted -= OnDone;
                AssetDatabase.importPackageFailed -= OnFailed;
                ConvertHdrpMaterials(Wanted.Select(w => w.landsIn).Where(AssetDatabase.IsValidFolder).ToArray());
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Tiny] Fab packages imported");
                var then = _then; _then = null;
                then?.Invoke();
                return;
            }
            var pkg = _queue.Dequeue();
            Debug.Log($"[Tiny] importing {pkg}");
            AssetDatabase.ImportPackage(pkg, false);
        }

        static void OnDone(string name)
        {
            // The street-light pack ships its URP version as a package inside the package.
            var inner = AssetDatabase.FindAssets("URP", new[] { "Assets/Sat Productions" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.EndsWith(" URP.unitypackage"));
            if (inner != null && name.Contains("street_lights"))
            {
                Debug.Log("[Tiny] importing the street lights' URP variant");
                _queue.Enqueue(Path.GetFullPath(inner));
            }
            Next();
        }

        static void OnFailed(string name, string error)
        {
            Debug.LogError($"[Tiny] import failed: {name}: {error}");
            Next();
        }

        /// <summary>
        /// HDRP Lit → URP Lit: copies base colour/map and normal map; smoothness from HDRP's value.
        /// Reads the saved properties directly, because once HDRP isn't installed the material's
        /// shader is missing and its normal accessors can't see the old values.
        /// </summary>
        public static void ConvertHdrpMaterials(string[] folders)
        {
            if (folders.Length == 0) return;
            var urp = Shader.Find("Universal Render Pipeline/Lit");
            int n = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Material", folders).Select(AssetDatabase.GUIDToAssetPath))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == urp) continue;
                string shaderName = m.shader ? m.shader.name : "";
                // HDRP packs, and packs made for the old built-in pipeline ("Standard"), both render pink in URP.
                bool standard = shaderName.StartsWith("Standard");
                if (!(standard || shaderName.StartsWith("HDRP") || shaderName.Contains("InternalErrorShader") || shaderName == "")) continue;

                var so = new SerializedObject(m);
                Texture Tex(string prop) => FindTex(so, prop);
                Color? Col(string prop) => FindColor(so, prop);
                float? Flt(string prop) => FindFloat(so, prop);

                var baseMap = Tex("_BaseColorMap") ?? Tex("_MainTex");
                var normal = Tex("_NormalMap") ?? Tex("_BumpMap");
                var baseColor = Col("_BaseColor") ?? Col("_Color") ?? Color.white;
                float smooth = Flt("_Smoothness") ?? Flt("_GlossMapScale") ?? Flt("_Glossiness") ?? 0.4f;
                var metalMap = standard ? Tex("_MetallicGlossMap") : null;
                float metal = Flt("_Metallic") ?? 0f;
                bool transparent = (Flt("_SurfaceType") ?? 0f) > 0.5f;

                m.shader = urp;
                if (baseMap) m.SetTexture("_BaseMap", baseMap);
                m.SetColor("_BaseColor", baseColor);
                if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Smoothness", Mathf.Clamp01(smooth * 0.8f));
                if (standard)
                {
                    m.SetFloat("_Metallic", metal);
                    if (metalMap) { m.SetTexture("_MetallicGlossMap", metalMap); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                }
                if (transparent)
                {
                    m.SetFloat("_Surface", 1f);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                EditorUtility.SetDirty(m);
                n++;
            }
            Debug.Log($"[Tiny] converted {n} HDRP/Standard materials to URP Lit");
        }

        static Texture FindTex(SerializedObject so, string name)
        {
            var envs = so.FindProperty("m_SavedProperties.m_TexEnvs");
            for (int i = 0; envs != null && i < envs.arraySize; i++)
            {
                var e = envs.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("first").stringValue == name)
                    return e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
            }
            return null;
        }

        static Color? FindColor(SerializedObject so, string name)
        {
            var cols = so.FindProperty("m_SavedProperties.m_Colors");
            for (int i = 0; cols != null && i < cols.arraySize; i++)
            {
                var e = cols.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("first").stringValue == name) return e.FindPropertyRelative("second").colorValue;
            }
            return null;
        }

        static float? FindFloat(SerializedObject so, string name)
        {
            var fl = so.FindProperty("m_SavedProperties.m_Floats");
            for (int i = 0; fl != null && i < fl.arraySize; i++)
            {
                var e = fl.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("first").stringValue == name) return e.FindPropertyRelative("second").floatValue;
            }
            return null;
        }
    }
}
