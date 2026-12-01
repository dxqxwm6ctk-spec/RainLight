using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Tiny
{
    public enum TinyToolKind { None, Drill, FuelCan, Fuse }

    /// <summary>
    /// Collectible tool or part (Electric Drill, Gas Can, Power Fuse) with subtle float/spin beacon.
    /// Automatically resets if the player dies before a checkpoint.
    /// </summary>
    public class TinyToolPickup : MonoBehaviour
    {
        public TinyToolKind Kind = TinyToolKind.Drill;
        public string DisplayName = "ELECTRIC DRILL";
        public Transform VisualSpin;
        public float PickupRadius = 1.05f;

        Vector3 _basePos;
        bool _collected;
        Light _beacon;

        void Awake()
        {
            if (VisualSpin == null && transform.childCount > 0) VisualSpin = transform.GetChild(0);
            _basePos = VisualSpin ? VisualSpin.localPosition : Vector3.zero;
            _beacon = GetComponentInChildren<Light>();
        }

        void Update()
        {
            if (_collected) return;
            if (VisualSpin != null)
            {
                VisualSpin.Rotate(Vector3.up, 55f * Time.deltaTime, Space.World);
                VisualSpin.localPosition = _basePos + Vector3.up * (Mathf.Sin(Time.time * 2.6f) * 0.06f);
            }

            var player = TinyGame.Instance ? TinyGame.Instance.Player : null;
            if (player == null || !TinyInput.Enabled) return;
            Vector3 d = player.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= PickupRadius * PickupRadius && Mathf.Abs(player.transform.position.y - transform.position.y) < 1.3f)
            {
                Collect(player);
            }
        }

        void Collect(TinyPlayer player)
        {
            _collected = true;
            player.CollectTool(Kind, DisplayName);
            if (VisualSpin) VisualSpin.gameObject.SetActive(false);
            if (_beacon) _beacon.enabled = false;
            TinySounds.Ended();
            TinyToolHud.ShowMessage($"PICKED UP  {DisplayName}", 2.2f);
        }

        public void OnReset()
        {
            _collected = false;
            if (VisualSpin) VisualSpin.gameObject.SetActive(true);
            if (_beacon) _beacon.enabled = true;
            var player = TinyGame.Instance ? TinyGame.Instance.Player : null;
            player?.RemoveTool(Kind);
        }
    }

    /// <summary>
    /// Repair / refuel / drill station (Generator, Breaker Panel, Gate Lock Bolt).
    /// Requires a specific TinyToolKind; kneeling repair triggers animation, sparks, and activates linked gate.
    /// </summary>
    public class TinyRepairStation : MonoBehaviour
    {
        public TinyToolKind RequiredTool = TinyToolKind.Drill;
        public string PromptMissing = "NEED ELECTRIC DRILL";
        public string PromptAction = "UNBOLTING LOCK...";
        public string DoneMessage = "LOCK RELEASED";
        public float InteractRadius = 1.45f;
        public float RepairDuration = 1.35f;

        public TinyLockedGate LinkedGate;
        public Renderer StatusLamp;
        public Renderer[] CableSegments;
        public Light IndicatorLight;
        public Material MatRed, MatGreen;

        public bool IsFixed { get; private set; }
        bool _working;
        float _denyCooldown;

        void Start() => ApplyVisuals();

        void Update()
        {
            if (IsFixed || _working) return;
            var player = TinyGame.Instance ? TinyGame.Instance.Player : null;
            if (player == null || !TinyInput.Enabled || player.IsRepairing) return;

            Vector3 d = player.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= InteractRadius * InteractRadius && Mathf.Abs(player.transform.position.y - transform.position.y) < 1.4f)
            {
                if (player.HasTool(RequiredTool))
                {
                    // Auto-start when walking right up OR pressing Grab/Use (F/Ctrl/Grab button).
                    if (d.sqrMagnitude <= 1.05f * 1.05f || TinyInput.GrabHeld)
                        StartCoroutine(RepairRoutine(player));
                }
                else if (Time.time > _denyCooldown)
                {
                    _denyCooldown = Time.time + 2.0f;
                    TinySounds.Click();
                    TinyToolHud.ShowMessage(PromptMissing, 2.0f);
                }
            }
            else if (IndicatorLight != null)
            {
                IndicatorLight.intensity = 1.6f + Mathf.Sin(Time.time * 5f) * 0.8f;
            }
        }

        IEnumerator RepairRoutine(TinyPlayer player)
        {
            _working = true;
            TinyToolHud.ShowMessage(PromptAction, RepairDuration);
            player.BeginRepair(transform.position, RepairDuration, RequiredTool);

            float nextClang = 0.25f;
            for (float t = 0f; t < RepairDuration; t += Time.deltaTime)
            {
                if (t >= nextClang)
                {
                    nextClang += 0.42f;
                    TinySounds.Pushing();
                    if (RequiredTool == TinyToolKind.Drill) TinySounds.Click();
                }
                yield return null;
            }

            IsFixed = true;
            _working = false;
            ApplyVisuals();
            TinySounds.PlankHit(true);
            TinyCamera.Shake(0.08f, 0.22f);
            TinyToolHud.ShowMessage(DoneMessage, 2.2f);
            LinkedGate?.NotifyStationFixed();
        }

        void ApplyVisuals()
        {
            var m = IsFixed ? MatGreen : MatRed;
            if (StatusLamp != null && m != null) StatusLamp.sharedMaterial = m;
            if (CableSegments != null)
                foreach (var c in CableSegments)
                    if (c != null && m != null) c.sharedMaterial = m;
            if (IndicatorLight != null)
            {
                IndicatorLight.color = IsFixed ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.25f, 0.2f);
                IndicatorLight.intensity = IsFixed ? 2.4f : 1.8f;
            }
        }

        public void OnReset()
        {
            var game = TinyGame.Instance;
            if (game != null && game.Respawn != null && game.Respawn.position.x > transform.position.x + 2f) return;
            StopAllCoroutines();
            _working = false;
            IsFixed = false;
            ApplyVisuals();
        }
    }

    /// <summary>
    /// Exit shutter or bunker door that stays sealed until all linked TinyRepairStation(s) are repaired.
    /// </summary>
    public class TinyLockedGate : MonoBehaviour
    {
        public TinyRepairStation[] RequiredStations;
        public Vector3 OpenOffset = new Vector3(0f, 2.4f, 0f);
        public float OpenSpeed = 1.6f;

        Vector3 _closedPos;
        bool _isOpen;

        void Awake() => _closedPos = transform.position;

        public void NotifyStationFixed()
        {
            if (RequiredStations == null) return;
            foreach (var s in RequiredStations)
                if (s != null && !s.IsFixed) return;
            _isOpen = true;
            TinyCamera.Shake(0.14f, 0.45f);
            TinySounds.Ended();
            TinyToolHud.ShowMessage("EXIT UNLOCKED", 2.8f);
        }

        void Update()
        {
            Vector3 target = _isOpen ? _closedPos + OpenOffset : _closedPos;
            transform.position = Vector3.MoveTowards(transform.position, target, OpenSpeed * Time.deltaTime);
        }

        public void OnReset()
        {
            _isOpen = false;
            transform.position = _closedPos;
        }
    }

    /// <summary>
    /// Minimalist Rainlight HUD toast & held-tool badge in the top-left safe area.
    /// </summary>
    public class TinyToolHud : MonoBehaviour
    {
        public static TinyToolHud Instance { get; private set; }
        public Text StatusText;
        public Text ToolBadgeText;

        float _msgUntil;
        string _msg = "";

        void Awake() => Instance = this;

        public static void ShowMessage(string msg, float seconds = 2.0f)
        {
            if (Instance == null) return;
            Instance._msg = Spaced(msg);
            Instance._msgUntil = Time.time + seconds;
        }

        public static void SetHeldBadge(IReadOnlyList<TinyToolKind> tools)
        {
            if (Instance == null || Instance.ToolBadgeText == null) return;
            if (tools == null || tools.Count == 0) { Instance.ToolBadgeText.text = ""; return; }
            var names = new List<string>(tools.Count);
            foreach (var t in tools)
                names.Add(t == TinyToolKind.Drill ? "DRILL" : t == TinyToolKind.FuelCan ? "FUEL CAN" : "FUSE");
            Instance.ToolBadgeText.text = Spaced("EQUIPPED : " + string.Join(" + ", names));
        }

        void Update()
        {
            if (StatusText == null) return;
            if (Time.time < _msgUntil)
            {
                StatusText.text = _msg;
                float a = Mathf.Clamp01((_msgUntil - Time.time) * 2.5f);
                var c = StatusText.color; c.a = a; StatusText.color = c;
            }
            else if (!string.IsNullOrEmpty(StatusText.text))
            {
                StatusText.text = "";
            }
        }

        static string Spaced(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s.ToUpperInvariant())
            {
                if (sb.Length > 0) sb.Append(ch == ' ' ? "   " : " ");
                if (ch != ' ') sb.Append(ch);
            }
            return sb.ToString().Replace("    ", "   ");
        }
    }
}
