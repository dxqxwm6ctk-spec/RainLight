#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEngine;

namespace Tiny.Testing
{
    // Automated play-test: drives the player through the test level the way a person
    // would (push the can, climb, topple the screwdriver, cross, hop the hammer, reach
    // the door) and writes what happened to Builds/TinyShots/autopilot.txt.
    // Only starts when the editor drops Builds/TinyShots/autopilot.flag - never in normal play.
    public class TinyAutoPilot : MonoBehaviour
    {
        const string Dir = "Builds/TinyShots";
        const float TimeLimit = 75f;

        TinyPlayer _p;
        Transform _can, _plank;
        readonly StringBuilder _log = new StringBuilder();
        float _t0;
        int _deaths;
        string _stage = "walk to can";
        bool _done;
        Vector3 _lastPos;
        float _stuckSince;
        bool _testedCatch;
        float _hesitateAt, _caughtAfter, _minGap = 99f;
        int _deathsBefore;
        TinySpider.State _lastSpiderState = TinySpider.State.Hidden;

        bool _lastBlocked;
        int _lastSwitchUses;

        void LogSpiderChanges()
        {
            var sp = TinySpider.Instance;
            if (sp == null) return;
            if (LightSwitch.TimesUsed != _lastSwitchUses)
            {
                _lastSwitchUses = LightSwitch.TimesUsed;
                Log($"light switch ON (player x={_p.transform.position.x:0.00}, spider gap {sp.DistanceToPlayer:0.00})");
                Shot("light on");
            }
            if (sp.Blocked != _lastBlocked)
            {
                _lastBlocked = sp.Blocked;
                Log($"spider {(sp.Blocked ? "HELD BY LIGHT" : "released")} at x={sp.transform.position.x:0.00} (gap {sp.DistanceToPlayer:0.00})");
                if (sp.Blocked) Shot("spider held by light");
            }
            if (sp.Current == _lastSpiderState) return;
            Log($"spider: {_lastSpiderState} -> {sp.Current} at x={sp.transform.position.x:0.00} (gap {sp.DistanceToPlayer:0.00})");
            if (sp.Current == TinySpider.State.Rearing) Shot("spider reveal");
            _lastSpiderState = sp.Current;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string flag = Path.Combine(Dir, "autopilot.flag");
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (sceneName.Contains("Intro"))
                new GameObject("TinyIntroCheck").AddComponent<TinyIntroCheck>();
            else if (sceneName.Contains("Storm"))
                new GameObject("TinyStormPilot").AddComponent<TinyStormPilot>();
            else
                new GameObject("TinyAutoPilot").AddComponent<TinyAutoPilot>();
        }

        void Start()
        {
            _p = FindAnyObjectByType<TinyPlayer>();
            _can = GameObject.Find("RustyCan_Pushable")?.transform;
            _plank = GameObject.Find("Screwdriver_Bridge")?.transform;
            _t0 = Time.time;
            _lastPos = _p.transform.position;
            Log($"start player={Fmt(_p.transform.position)} can={Fmt(_can.position)}");
        }

        void Update()
        {
            if (_done || _p == null) return;
            float t = Time.time - _t0;
            var pos = _p.transform.position;

            TinySounds.PlayCounts.TryGetValue("death", out _deaths);
            if ((pos - _lastPos).sqrMagnitude > 0.0004f || _stage == "hesitate") _stuckSince = t;
            _lastPos = pos;

            TinyInput.JumpPressedOverride = false;
            TinyInput.JumpHeldOverride = false;
            TinyInput.MoveOverride = 1f;

            switch (_stage)
            {
                case "walk to can":
                    if (_can.position.x >= 11.3f) { Next("can at box"); }
                    break;
                case "can at box":
                    // Hop onto the can, then onto the box.
                    if (_p.Grounded && pos.y < 0.3f) Jump();
                    else if (_p.Grounded && pos.y > 0.8f && pos.y < 1.3f) Jump();
                    if (_p.Grounded && pos.y > 1.8f) Next("on box");
                    break;
                case "on box":
                    if (Vector3.Angle(_plank.up, Vector3.up) > 80f) Next("bridge down");
                    break;
                case "bridge down":
                    if (pos.x > 22f && pos.y > 1.8f && _p.Grounded) Next("on chest");
                    break;
                case "on chest":
                    LogSpiderChanges();
                    if (pos.y < 0.3f && _p.Grounded && pos.x > 27f)
                    {
                        if (!_testedCatch) { _testedCatch = true; _hesitateAt = t; _deathsBefore = _deaths; Next("hesitate"); }
                        else Next("run");
                    }
                    break;
                case "hesitate":
                    // Stand still and let the spider come: it must catch us.
                    LogSpiderChanges();
                    TinyInput.MoveOverride = 0f;
                    if (_deaths > _deathsBefore && TinyInput.Enabled && !TinyGame.Instance.Busy)
                    {
                        Log($"caught by spider after {_caughtAfter:0.0}s standing still; respawned at {Fmt(pos)}");
                        Next("on chest");
                    }
                    else if (_deaths > _deathsBefore && _caughtAfter == 0f) _caughtAfter = t - _hesitateAt;
                    else if (t - _hesitateAt > 6f) { Log("FAIL: spider never caught a player standing still"); Next("run"); }
                    break;
                case "run":
                    LogSpiderChanges();
                    var sp = TinySpider.Instance;
                    if (sp && sp.Current == TinySpider.State.Chasing) _minGap = Mathf.Min(_minGap, sp.DistanceToPlayer);
                    if (_p.Grounded && pos.x > 28.0f && pos.x < 29.2f) Jump();   // hammer
                    if (_p.Grounded && pos.x > 33.9f && pos.x < 34.7f) Jump();   // fallen can
                    break;
            }

            if (_stage == "run") LogSpiderChanges();
            if (pos.x > 46f && _stage == "run")
                Finish(_deaths == _deathsBefore + 1, $"escaped under the door; closest the spider got: {_minGap:0.00}");
            else if (t - _stuckSince > 6f) Finish(false, $"stuck for 6 s at {Fmt(pos)}");
            else if (t > TimeLimit) Finish(false, "time limit");
        }

        float _holdJumpUntil;

        // Press and hold for 0.35 s, like a person going for a full jump.
        void Jump()
        {
            TinyInput.JumpPressedOverride = true;
            _holdJumpUntil = Time.time + 0.35f;
        }

        void LateUpdate()
        {
            if (!_done) TinyInput.JumpHeldOverride = Time.time < _holdJumpUntil;
        }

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
            Log($"{(ok ? "PASS" : "FAIL")}: {why}; deaths={_deaths}; time={Time.time - _t0:0.0}s; stage={_stage}");
            var sp = TinySpider.Instance;
            if (sp) Log($"final: player={Fmt(_p.transform.position)} grounded={_p.Grounded}; spider={Fmt(sp.transform.position)} state={sp.Current} blocked={sp.Blocked}");
            var counts = new System.Collections.Generic.List<string>();
            foreach (var kv in TinySounds.PlayCounts) counts.Add($"{kv.Key}x{kv.Value}");
            counts.Sort();
            Log("sounds played: " + (counts.Count > 0 ? string.Join(", ", counts) : "none"));
            Shot(ok ? "end" : "fail");
            File.WriteAllText(Path.Combine(Dir, "autopilot.txt"), _log.ToString());
            Invoke(nameof(Quit), 0.5f);
        }

        void Quit() => UnityEditor.EditorApplication.isPlaying = false;

        void Shot(string name)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(960, 540, 24) { antiAliasing = 2 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            cam.targetTexture = null;
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Dir, $"ap_{name.Replace(' ', '_')}.png"), tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
        }

        void Log(string s) => _log.AppendLine($"[{Time.time - _t0,6:0.00}] {s}");

        static string Fmt(Vector3 v) => $"({v.x:0.00}, {v.y:0.00})";
    }
}
#endif
