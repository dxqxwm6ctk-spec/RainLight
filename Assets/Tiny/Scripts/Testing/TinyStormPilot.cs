#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tiny.Testing
{
    // Automated play-test for the Storm level: hop the rock, drown once on purpose on a
    // sinking leaf, cross the puddle properly, time the gutter, push the duck and climb,
    // walk into the lightning and under the shed door - then confirm the shed level loads.
    public class TinyStormPilot : MonoBehaviour
    {
        const string Dir = "Builds/TinyShots";
        TinyPlayer _p;
        Transform _duck;
        readonly StringBuilder _log = new StringBuilder();
        float _t0, _stuckSince, _holdJumpUntil, _stageAt;
        Vector3 _lastPos;
        string _stage = "walk";
        bool _done, _drownTested, _waitedForGutter;
        int _deathsBefore, _strikesBefore;

        void Start()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            Bind();
            _t0 = Time.time;
            Log($"start in scene '{SceneManager.GetActiveScene().name}' player={Fmt(_p.transform.position)}");
        }

        void Bind()
        {
            _p = FindAnyObjectByType<TinyPlayer>();
            _duck = GameObject.Find("RubberDuck_Pushable")?.transform;
            if (_p) _lastPos = _p.transform.position;
        }

        int Deaths { get { TinySounds.PlayCounts.TryGetValue("death", out int d); return d; } }

        void Update()
        {
            if (_done || _p == null) return;
            float t = Time.time - _t0;
            var pos = _p.transform.position;
            bool waiting = _stage == "drown" || _stage == "gutter wait";
            if ((pos - _lastPos).sqrMagnitude > 0.0004f || waiting) _stuckSince = t;
            _lastPos = pos;

            TinyInput.JumpPressedOverride = false;
            TinyInput.MoveOverride = 1f;
            bool g = _p.Grounded;

            switch (_stage)
            {
                case "walk":
                    if (g && pos.x > 5.4f && pos.x < 5.9f) Jump();               // rock
                    if (pos.x > 13.5f) Next("puddle");
                    break;

                case "puddle":
                    if (g && pos.x > 14.6f && pos.x < 14.95f) Hop();             // bank -> leaf 1
                    if (!_drownTested && g && pos.x > 16f && pos.x < 17.3f && pos.y < 0f)
                    { _drownTested = true; _deathsBefore = Deaths; _stageAt = t; Next("drown"); break; }
                    if (g && pos.x > 17.2f && pos.x < 17.55f) Hop();             // leaf 1 -> 2
                    if (g && pos.x > 20.0f && pos.x < 20.35f) Hop();             // leaf 2 -> 3
                    if (g && pos.x > 22.8f && pos.x < 23.15f) Hop();             // leaf 3 -> bank
                    if (g && pos.x > 24.3f && pos.y > -0.1f) Next("to gutter");
                    break;

                case "drown":
                    // Stand on the leaf until it sinks under us.
                    TinyInput.MoveOverride = 0f;
                    if (Deaths > _deathsBefore && TinyInput.Enabled && !TinyGame.Instance.Busy)
                    { Log($"drowned on a sinking leaf; respawned at {Fmt(pos)}"); Next("walk"); }
                    else if (t - _stageAt > 6f) { Log("FAIL: leaf never sank"); Next("puddle"); }
                    break;

                case "to gutter":
                    if (pos.x > 27.2f) Next("gutter wait");
                    break;

                case "gutter wait":
                {
                    var h = PulsingHazard.Instance;
                    bool safe = h != null && !h.IsOn && h.TimeUntilOn > 0.85f;
                    if (pos.x < 28.3f && !safe) { TinyInput.MoveOverride = 0f; _waitedForGutter = true; }
                    if (pos.x > 31f) { Log($"passed the gutter (waited={_waitedForGutter})"); Next("duck"); }
                    break;
                }

                case "duck":
                    if (_duck.position.x >= 39.3f) Next("climb");
                    break;

                case "climb":
                    if (g && pos.y < 0.3f) Jump();
                    else if (g && pos.y > 0.8f && pos.y < 1.3f) Jump();
                    if (g && pos.y > 1.8f) { _strikesBefore = Lightning.Strikes; Next("bed"); }
                    break;

                case "bed":
                    if (pos.x > 52.5f) Log($"lightning strikes since the bed: {Lightning.Strikes - _strikesBefore}");
                    if (pos.x > 52.5f) Next("to door");
                    break;

                case "to door":
                    break;   // keep walking; the End zone fades and loads the shed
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
            Log($"{_stage} -> {stage}  player={Fmt(_p.transform.position)}");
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
