#if UNITY_EDITOR
using System.IO;
using System.Text;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Tiny.Testing
{
    // Automated play-test for the Storm level: hop the can and the log, drown once on purpose
    // on a sinking leaf, cross the puddle properly, bottle → sandbag, push the can to the
    // flower pot and climb over, keep ahead of the flood, walk into the lightning and crawl
    // under the shed - then confirm the shed level loads.
    public class TinyStormPilot : MonoBehaviour
    {
        const string Dir = "Builds/TinyShots";
        TinyPlayer _p;
        Transform _can;
        FloodFront _flood;
        readonly StringBuilder _log = new StringBuilder();
        float _t0, _stuckSince, _holdJumpUntil, _stageAt;
        Vector3 _lastPos;
        string _stage = "touch";
        bool _done, _drownTested;
        int _deathsBefore, _strikesBefore;

        void Start()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            Bind();
            _t0 = Time.time;
            Log($"start in scene '{SceneManager.GetActiveScene().name}' player={Fmt(_p.transform.position)}");
            StartCoroutine(TouchTest());
            // Where every solid thing on the path is (x range, top), to explain any surprise.
            foreach (var c in FindObjectsByType<Collider>())
                if (!c.isTrigger && Mathf.Abs(c.bounds.center.z) < 1.5f && c.bounds.size.x < 30f && c.GetComponentInParent<TinyPlayer>() == null)
                    Log($"  solid '{c.transform.parent?.name}/{c.name}': x {c.bounds.min.x:0.00}..{c.bounds.max.x:0.00}  y {c.bounds.min.y:0.00}..{c.bounds.max.y:0.00}");
        }

        void Bind()
        {
            _p = FindAnyObjectByType<TinyPlayer>();
            _can = GameObject.Find("Can_Pushable")?.transform;
            _flood = FindAnyObjectByType<FloodFront>();
            if (_p) _lastPos = _p.transform.position;
        }

        int Deaths { get { TinySounds.PlayCounts.TryGetValue("death", out int d); return d; } }

        // The phone buttons, through the real input system: a virtual touchscreen presses
        // "right" (the little one must walk right) and then "jump" (it must leave the ground).
        IEnumerator TouchTest()
        {
            var tc = FindAnyObjectByType<TouchControls>();
            if (tc == null) { Log("touch test: no TouchControls in the level"); _stage = "walk"; yield break; }
            TinyInput.MoveOverride = null;
            var ts = InputSystem.AddDevice<Touchscreen>();
            // Wait out the level's fade-in (input is off while the game is busy), then let the buttons appear.
            while (TinyGame.Instance != null && (TinyGame.Instance.Busy || !TinyInput.Enabled)) yield return null;
            yield return new WaitForSeconds(0.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Dir, "sp_touch_controls.png"));
            yield return null;
            float x0 = _p.transform.position.x;
            InputSystem.QueueStateEvent(ts, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = tc.ScreenCenter(tc.Right) });
            yield return new WaitForSeconds(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Dir, "sp_touch_right_pressed.png"));
            yield return new WaitForSeconds(0.3f);
            float walked = _p.transform.position.x - x0;
            InputSystem.QueueStateEvent(ts, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = tc.ScreenCenter(tc.Right) });
            yield return new WaitForSeconds(0.3f);
            float y0 = _p.transform.position.y, peak = y0;
            InputSystem.QueueStateEvent(ts, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Began, position = tc.ScreenCenter(tc.Jump) });
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { peak = Mathf.Max(peak, _p.transform.position.y); yield return null; }
            InputSystem.QueueStateEvent(ts, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = tc.ScreenCenter(tc.Jump) });
            yield return new WaitForSeconds(0.6f);
            InputSystem.RemoveDevice(ts);
            bool ok = walked > 0.8f && peak - y0 > 0.5f;
            Log($"touch buttons: right walked {walked:0.00}, jump rose {peak - y0:0.00} -> {(ok ? "OK" : "FAIL")}");
            if (!ok) { Finish(false, "on-screen touch buttons don't move the player"); yield break; }
            Next("walk");
        }

        void Update()
        {
            if (_done || _p == null) return;
            if (_stage == "touch") { _stuckSince = Time.time - _t0; return; }
            float t = Time.time - _t0;
            var pos = _p.transform.position;
            bool waiting = _stage == "drown";
            if ((pos - _lastPos).sqrMagnitude > 0.0004f || waiting) _stuckSince = t;
            _lastPos = pos;

            TinyInput.JumpPressedOverride = false;
            TinyInput.MoveOverride = 1f;
            bool g = _p.Grounded;

            switch (_stage)
            {
                case "walk":
                    if (g && pos.x > 3.85f && pos.x < 4.3f) Jump();              // rusty can
                    if (g && pos.x > 8.55f && pos.x < 9.05f) Jump();             // firewood
                    if (pos.x > 13.5f) Next("puddle");
                    break;

                case "puddle":
                    if (g && pos.x > 14.6f && pos.x < 14.95f) Hop();             // bank -> leaf 1
                    if (!_drownTested && g && pos.x > 16f && pos.x < 17.3f && pos.y < 0f)
                    { _drownTested = true; _deathsBefore = Deaths; _stageAt = t; Next("drown"); break; }
                    if (g && pos.x > 17.2f && pos.x < 17.55f) Hop();             // leaf 1 -> 2
                    if (g && pos.x > 20.0f && pos.x < 20.35f) Hop();             // leaf 2 -> 3
                    if (g && pos.x > 22.8f && pos.x < 23.15f) Hop();             // leaf 3 -> bank
                    if (g && pos.x > 24.3f && pos.y > -0.1f) Next("sandbag");
                    break;

                case "drown":
                    // Stand on the leaf until it sinks under us.
                    TinyInput.MoveOverride = 0f;
                    if (Deaths > _deathsBefore && TinyInput.Enabled && !TinyGame.Instance.Busy)
                    { Log($"drowned on a sinking leaf; respawned at {Fmt(pos)}"); Next("walk"); }
                    else if (t - _stageAt > 6f) { Log("FAIL: leaf never sank"); Next("puddle"); }
                    break;

                case "sandbag":
                    // Ground → bottle → sandbag.
                    if (g && pos.y < 0.3f && pos.x > 27.0f && pos.x < 27.6f) Jump();
                    else if (g && pos.y > 0.6f && pos.y < 1.3f) Jump();
                    if (g && pos.y > 1.4f) Next("push");
                    break;

                case "push":
                    if (_can.position.x >= 40.8f) Next("climb");   // up against the pot (its edge is at 41.4)
                    break;

                case "climb":
                    // Ground → can → flower pot.
                    if (g && pos.y < 0.3f) Jump();
                    else if (g && pos.y > 0.9f && pos.y < 1.5f) Jump();
                    if (g && pos.y > 2.0f) { _strikesBefore = Lightning.Strikes; Next("bed"); }
                    break;

                case "bed":
                    if (pos.x > 52.5f) Log($"lightning strikes since the bed: {Lightning.Strikes - _strikesBefore}");
                    if (pos.x > 52.5f) Next("to door");
                    break;

                case "to door":
                    break;   // keep walking; the End zone fades and loads the shed
            }

            if (_stage == "push" || _stage == "climb")
            {
                if (t - _stageAt > 1f) { _stageAt = t; Log($"  {_stage}: player={Fmt(pos)} grounded={g} can x={(_can ? _can.position.x.ToString("0.00") : "-")}"); }
            }
            if (t - _stuckSince > 8f) Finish(false, $"stuck at {Fmt(pos)} in stage {_stage}");
            else if (t > 110f) Finish(false, "time limit");
        }

        void LateUpdate()
        {
            if (!_done) TinyInput.JumpHeldOverride = Time.time < _holdJumpUntil;
        }

        void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            if (_done) return;
            bool hasPlayer = FindAnyObjectByType<TinyPlayer>() != null;
            Log($"scene loaded: '{s.name}' (player present={hasPlayer})");
            Finish(s.name == "TinyTestLevel" && hasPlayer && _drownTested, "storm level complete, shed level loaded");
        }

        void Jump(float hold = 0.35f) { TinyInput.JumpPressedOverride = true; _holdJumpUntil = Time.time + hold; }
        void Hop() => Jump(0.12f);   // short tap: the leaves are close together

        void Next(string stage)
        {
            Log($"{_stage} -> {stage}  player={Fmt(_p.transform.position)}  flood front={(_flood ? _flood.Front.ToString("0.0") : "-")}");
            Shot(stage);
            _stage = stage;
        }

        void Finish(bool ok, string why)
        {
            _done = true;
            TinyInput.MoveOverride = null;
            TinyInput.JumpHeldOverride = false;
            Log($"{(ok ? "PASS" : "FAIL")}: {why}; time={Time.time - _t0:0.0}s; lightning strikes={Lightning.Strikes}");
            var counts = new System.Collections.Generic.List<string>();
            foreach (var kv in TinySounds.PlayCounts) counts.Add($"{kv.Key}x{kv.Value}");
            counts.Sort();
            Log("sounds played: " + string.Join(", ", counts));
            File.WriteAllText(Path.Combine(Dir, "autopilot.txt"), _log.ToString());
            Invoke(nameof(Quit), 1.5f);
        }

        void Quit() => UnityEditor.EditorApplication.isPlaying = false;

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
            File.WriteAllBytes(Path.Combine(Dir, $"sp_{name.Replace(' ', '_')}.png"), tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
        }

        void Log(string s) => _log.AppendLine($"[{Time.time - _t0,6:0.00}] {s}");
        static string Fmt(Vector3 v) => $"({v.x:0.00}, {v.y:0.00})";
    }
}
#endif
