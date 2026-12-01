using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using L = Tiny.EditorTools.TinyLevelBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Renders app-icon candidates (1024×1024) from the real farm intro scene: the house with
    /// its warm windows, a lightning bolt frozen in the sky, rain, and the farmer with his
    /// flashlight on - from three framings. Output: Builds/TinyShots/icon_*.png.
    /// Menu: Tiny/Render App Icons.
    /// </summary>
    public static class TinyIconRenderer
    {
        const string FarmScene = "Assets/Tiny/Scenes/TinyFarmIntro.unity";

        [MenuItem("Tiny/Render App Icons")]
        public static void RenderMenu() => Render(false);

        public static void RenderAndQuit() => Render(true);

        static void Render(bool quit)
        {
            try
            {
                EditorSceneManager.OpenScene(FarmScene, OpenSceneMode.Single);
                Directory.CreateDirectory("Builds/TinyShots");

                var lightning = Object.FindAnyObjectByType<Tiny.Lightning>();
                var sky = lightning ? lightning.Sky : null;
                var house = GameObject.Find("House");
                var farmer = GameObject.Find("Farmer");
                var mainCam = Camera.main;
                var houseB = L.WorldBounds(house);

                // The sky mid-flash: enough light to read the house and the clouds.
                if (sky) sky.intensity = Mathf.Lerp(sky.intensity, lightning.FlashIntensity, 0.42f);
                RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, lightning.FlashAmbient, 0.3f);

                // Rain falling, sparks off.
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                {
                    if (ps.name.Contains("Spark")) { ps.Clear(); continue; }
                    ps.Simulate(3f, true, true);
                }

                // The farmer standing in his idle pose, flashlight on.
                var anim = farmer ? farmer.GetComponentInChildren<Animator>() : null;
                var idle = anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name.Contains("idle")) : null;
                if (idle)
                {
                    AnimationMode.StartAnimationMode();
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(anim.gameObject, idle, 1.2f);
                    AnimationMode.EndSampling();
                }
                var beam = GameObject.Find("TorchBeam");
                if (beam) beam.GetComponent<Light>().enabled = true;

                var camGo = Object.Instantiate(mainCam.gameObject);
                camGo.name = "IconCam";
                foreach (var mb in camGo.GetComponents<MonoBehaviour>())
                    if (!(mb is UnityEngine.Rendering.Universal.UniversalAdditionalCameraData)) Object.DestroyImmediate(mb);
                var cam = camGo.GetComponent<Camera>();
                Object.DestroyImmediate(camGo.GetComponent<AudioListener>());

                var f = farmer.transform;
                Vector3 head = f.position + Vector3.up * 1.62f;
                Vector3 roof = houseB.center + Vector3.up * houseB.extents.y * 0.55f;

                // The camera stays inside the fence (z > -9): the farmer is right in front of the house.
                Vector3 fp = f.position;
                Shot(cam, lightning, "icon_b_wide", fp + f.forward * 5.5f - f.right * 1.6f + Vector3.up * 1.9f,
                     Vector3.Lerp(head, roof, 0.55f), 46f, 0.25f);
                // Aimed at the farmer first, then turned left and up: he lands on the right side,
                // the house and the bolt fill the rest.
                Vector3 chest = fp + Vector3.up * 1.3f;
                ShotAt(cam, lightning, "icon_d_close", fp + new Vector3(-0.9f, 1.3f, -1.25f), chest, 22f, 18f, 70f, -0.3f);
                ShotAt(cam, lightning, "icon_e_inside", fp + new Vector3(-1.8f, 0.8f, -1.25f), chest, 18f, 22f, 72f, -0.25f);

                if (idle) AnimationMode.StopAnimationMode();
                Debug.Log("[Tiny] app icons rendered to Builds/TinyShots/icon_*.png");
                File.WriteAllText("Builds/TinyShots/icon_status.txt", "ok");
            }
            catch (System.Exception e)
            {
                File.WriteAllText("Builds/TinyShots/icon_status.txt", "error: " + e);
                Debug.LogException(e);
            }
            if (quit) EditorApplication.Exit(0);
        }

        static void ShotAt(Camera cam, Tiny.Lightning lightning, string name, Vector3 pos, Vector3 subject, float yawLeft, float pitchUp, float fov, float side)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(subject);
            cam.transform.rotation = Quaternion.AngleAxis(-yawLeft, Vector3.up) * cam.transform.rotation * Quaternion.Euler(-pitchUp, 0f, 0f);
            Shot(cam, lightning, name, pos, pos + cam.transform.forward * 10f, fov, side);
        }

        // One framing: camera, a bolt placed in the upper part of this view (side < 0 = left).
        static void Shot(Camera cam, Tiny.Lightning lightning, string name, Vector3 pos, Vector3 look, float fov, float side)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            cam.fieldOfView = fov;
            cam.aspect = 1f;
            var fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd);
            // Close enough to read big in a small icon: a bolt coming down behind the house.
            var ground = pos + fwd * 42f + right * (side * 34f); ground.y = 0f;
            var top = ground + Vector3.up * 75f + right * (side * -14f) + fwd * 8f;
            LightningBolt bolt = null;
            if (lightning && lightning.BoltCore)
                bolt = LightningBolt.SpawnStill(lightning.transform, lightning.BoltCore, lightning.BoltHalo, top, ground, lightning.BoltWidth * 4.5f);
            L.Capture(cam, 1024, 1024, $"Builds/TinyShots/{name}.png");
            if (bolt) Object.DestroyImmediate(bolt.gameObject);
        }
    }
}
