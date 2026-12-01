using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Sets Assets/Tiny/Art/Icon/AppIcon.png (1024×1024, opaque) as the game's icon: the default
    /// icon Unity scales to every platform size (iOS, Android, desktop). Menu: Tiny/Apply App Icon.
    /// </summary>
    public static class TinyAppIcon
    {
        const string IconPath = "Assets/Tiny/Art/Icon/AppIcon.png";

        [MenuItem("Tiny/Apply App Icon")]
        public static void Apply()
        {
            if (AssetImporter.GetAtPath(IconPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.alphaSource = TextureImporterAlphaSource.None;   // App Store icons must be opaque
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) throw new FileNotFoundException(IconPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log("[Tiny] app icon set from " + IconPath);
        }

        public static void ApplyAndQuit()
        {
            try { Apply(); File.WriteAllText("Builds/TinyShots/icon_status.txt", "applied"); }
            catch (System.Exception e) { File.WriteAllText("Builds/TinyShots/icon_status.txt", "error: " + e); }
            EditorApplication.Exit(0);
        }
    }
}
