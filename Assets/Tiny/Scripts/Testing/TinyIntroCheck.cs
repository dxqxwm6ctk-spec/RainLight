#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tiny.Testing
{
    // Automated check for the farm intro: lets it play untouched, records frame rate
    // along the way, the strike/power-out, and confirms the Storm level loads after it.
    public class TinyIntroCheck : MonoBehaviour
    {
        readonly StringBuilder _log = new StringBuilder();
        float _t0, _worstFps = 999f, _fpsSum;
        int _frames, _lastSecond = -1;
        bool _done, _sawPowerOut;
        int _titleStep;
        bool _handShot;
        readonly System.Collections.Generic.Dictionary<string, Quaternion> _legStart = new System.Collections.Generic.Dictionary<string, Quaternion>();
        readonly System.Collections.Generic.Dictionary<string, float> _legT = new System.Collections.Generic.Dictionary<string, float>();
        readonly System.Collections.Generic.HashSet<string> _legLogged = new System.Collections.Generic.HashSet<string>();
        readonly System.Collections.Generic.Dictionary<string, FarmAnimal.Phase> _phases = new System.Collections.Generic.Dictionary<string, FarmAnimal.Phase>();
        static readonly float[] ShotTimes = { 11.62f, 13.55f, 14.4f, 15.6f, 16.5f, 17.1f, 18.5f, 19.4f, 20.6f, 22.2f };
        static readonly string[] ShotNames = { "strike", "cow_startle", "cow_rear", "cow_bolts", "dog_barks", "dog_jumps", "dog_runs", "farmer_porch", "farmer_torch", "farmer_walks" };
        readonly bool[] _shot = new bool[10];

        void Shot(string name)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(960, 540, 24) { antiAliasing = 2 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            cam.targetTexture = null;
            RenderTexture.active = null;
            File.WriteAllBytes($"Builds/TinyShots/p_{name}.png", tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
        }

        void Start()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnLoaded;
            _t0 = Time.realtimeSinceStartup;
            Log($"intro started in '{SceneManager.GetActiveScene().name}'");
            string Names(AudioClip[] cs) => cs == null || cs.Length == 0 ? "none" : string.Join(", ", System.Array.ConvertAll(cs, c => c ? c.name : "null"));
            foreach (var a in FindObjectsByType<FarmAnimal>())
                Log($"{a.name} sounds - dread: [{Names(a.UneasyCries)}]  startle: [{Names(a.Cries)}]  end: {(a.EndCry ? a.EndCry.name : "none")}");
            var lightning = FindAnyObjectByType<Lightning>();
            if (lightning) Log($"thunder - close: {(lightning.Thunder ? lightning.Thunder.name : "none")}  others: [{Names(lightning.ExtraThunder)}]");
            foreach (var s in FindObjectsByType<AudioSource>())
                if (s.loop && s.clip) Log($"loop: {s.clip.name} (on {s.name})");
        }

        void Update()
        {
            if (_done) return;
            float t = Time.realtimeSinceStartup - _t0;
            float fps = 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            if (t > 1f) { _worstFps = Mathf.Min(_worstFps, fps); _fpsSum += fps; _frames++; }
            if ((int)t != _lastSecond && (int)t % 5 == 0) { _lastSecond = (int)t; Log($"t={t:0}s fps={fps:0}"); }

            // The title screen first: stills of it (with the UI - a screen capture, not a camera
            // render), then the menu, then New Game.
            var title = TitleScreen.Instance;
            if (title != null && title.isActiveAndEnabled)
            {
                float[] at = { 5.9f, 7.0f, 9.0f, 9.6f, 12.0f };
                if (_titleStep < at.Length && t >= at[_titleStep])
                {
                    switch (_titleStep)
                    {
                        case 0: ScreenCapture.CaptureScreenshot("Builds/TinyShots/p_title_press.png"); Log($"title screen up; lightning strikes so far: {Lightning.Strikes}"); break;
                        case 1: title.OpenMenuForTests(); Log("title: menu opened"); break;
                        case 2: ScreenCapture.CaptureScreenshot("Builds/TinyShots/p_title_menu.png"); break;
                        case 3: title.StartNewGameForTests(); Log($"title: New Game (strikes during the title: {Lightning.Strikes})"); break;
                        case 4: ScreenCapture.CaptureScreenshot("Builds/TinyShots/p_title_leaving.png"); break;
                    }
                    _titleStep++;
                }
            }

            var power = FindAnyObjectByType<PowerOut>();
            if (!_sawPowerOut && power && power.IsOut) { _sawPowerOut = true; Log($"lightning hit the pole, power out at t={t:0.0}s"); }

            // Animal reactions and real in-play stills at the key moments.
            foreach (var a in FindObjectsByType<FarmAnimal>())
            {
                _phases.TryGetValue(a.name, out var last);
                if (a.Current != last) { _phases[a.name] = a.Current; Log($"{a.name}: {last} -> {a.Current} (intro t={IntroDirector.CurrentTime:0.0})"); }
            }
            // Do the legs actually move? Track a leg bone's rotation on each animal while it runs.
            foreach (var a in FindObjectsByType<FarmAnimal>())
            {
                if (a.Current != FarmAnimal.Phase.Run) continue;
                var leg = a.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.ToLower().Contains("leg") || t.name.ToLower().Contains("thigh") || t.name.ToLower().Contains("calf"));
                var anim = a.GetComponentInChildren<Animator>();
                if (leg == null || anim == null) { if (!_legLogged.Contains(a.name)) { _legLogged.Add(a.name); Log($"{a.name}: no leg bone found / no animator"); } continue; }
                if (!_legStart.ContainsKey(a.name)) { _legStart[a.name] = leg.localRotation; _legT[a.name] = t; continue; }
                if (!_legLogged.Contains(a.name) && t - _legT[a.name] > 0.6f)
                {
                    _legLogged.Add(a.name);
                    var st = anim.GetCurrentAnimatorStateInfo(0);
                    Log($"{a.name} legs: bone '{leg.name}' turned {Quaternion.Angle(_legStart[a.name], leg.localRotation):0.0}° in 0.6 s; state Run={st.IsName("Run")} t={st.normalizedTime:0.00} animSpeed={anim.speed:0.00} enabled={anim.enabled} culling={anim.cullingMode} visible={a.GetComponentInChildren<Renderer>()?.isVisible}");
                }
            }

            float it = IntroDirector.CurrentTime;
            // A close look at the farmer's flashlight in his hand, mid-walk.
            if (!_handShot && it >= 21.6f)
            {
                _handShot = true;
                var fl = GameObject.Find("Flashlight");
                var farmer = GameObject.Find("Farmer");
                if (fl && farmer)
                {
                    var go = new GameObject("HandCam");
                    var c = go.AddComponent<Camera>();
                    c.nearClipPlane = 0.02f; c.fieldOfView = 32f;
                    var f = farmer.transform;
                    go.transform.position = fl.transform.position + f.forward * 0.9f + f.right * 0.55f + Vector3.up * 0.25f;
                    go.transform.LookAt(fl.transform.position + Vector3.up * 0.15f);
                    var rt = new RenderTexture(960, 540, 24) { antiAliasing = 2 };
                    c.targetTexture = rt; c.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                    RenderTexture.active = null; c.targetTexture = null;
                    File.WriteAllBytes("Builds/TinyShots/p_farmer_hand.png", tex.EncodeToPNG());
                    Destroy(tex); rt.Release(); Destroy(go);
                    Log($"flashlight parent: {fl.transform.parent?.name}");
                }
            }
            for (int i = 0; i < ShotTimes.Length; i++)
                if (!_shot[i] && it >= ShotTimes[i]) { _shot[i] = true; Shot(ShotNames[i]); }
            if (t > 90f) Finish(false, "intro never handed over");
        }

        void OnLoaded(Scene s, LoadSceneMode m)
        {
            if (_done) return;
            Log($"scene loaded: '{s.name}'");
            Finish(s.name == "TinyStorm" && _sawPowerOut, "intro played through and handed over to the Storm level");
        }

        void Finish(bool ok, string why)
        {
            _done = true;
            Log($"{(ok ? "PASS" : "FAIL")}: {why}; avg fps={(_frames > 0 ? _fpsSum / _frames : 0):0}, worst={_worstFps:0}");
            File.WriteAllText("Builds/TinyShots/autopilot.txt", _log.ToString());
            Invoke(nameof(Quit), 1f);
        }

        void Quit() => UnityEditor.EditorApplication.isPlaying = false;
        void Log(string s) => _log.AppendLine($"[{Time.realtimeSinceStartup - _t0,6:0.00}] {s}");
    }
}
#endif
