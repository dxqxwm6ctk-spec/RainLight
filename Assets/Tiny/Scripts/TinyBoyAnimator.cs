using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tiny
{
    /// <summary>
    /// Procedural idle, relaxed arm & finger curl, crouch/hunch, athletic run/sprint,
    /// jump, crate-push, crate-pull, and grab-then-push (TopplePlank) animator
    /// for Cartoon Young Boy Rigged.
    /// </summary>
    public class TinyBoyAnimator : MonoBehaviour
    {
        public Transform ModelRoot;
        public TinyPlayer Player;
        public bool Animate = true;

        [System.Serializable]
        public struct FingerBone
        {
            public Transform Bone;
            public Quaternion Rest;
            public Vector3 CurlAxis;
            public float BaseCurl;
            public float GrabExtra;
        }

        [HideInInspector] public Transform RootBone, Spine1, Spine2, Spine3, Neck, Head;
        [HideInInspector] public Transform ShoulderL, ShoulderR, ArmL, ForeL, HandL, ArmR, ForeR, HandR;
        [HideInInspector] public Transform ThighL, KneeL, FootL, ThighR, KneeR, FootR;

        [HideInInspector] public Vector3 RootBoneRestPos;
        [HideInInspector] public Quaternion Spine1Rest, Spine2Rest, Spine3Rest, NeckRest, HeadRest;
        [HideInInspector] public Quaternion ShoulderLRest, ShoulderRRest, ArmLRest, ForeLRest, HandLRest, ArmRRest, ForeRRest, HandRRest;
        [HideInInspector] public Quaternion ThighLRest, KneeLRest, FootLRest, ThighRRest, KneeRRest, FootRRest;

        [HideInInspector] public Vector3 AxisRightSpine1, AxisRightSpine2, AxisRightSpine3, AxisRightHead;
        [HideInInspector] public Vector3 AxisRightArmL, AxisRightArmR, AxisRightForeL, AxisRightForeR;
        [HideInInspector] public Vector3 AxisUpArmL, AxisUpArmR;
        [HideInInspector] public Vector3 AxisRightThighL, AxisRightThighR, AxisRightKneeL, AxisRightKneeR;
        [HideInInspector] public List<FingerBone> Fingers = new List<FingerBone>();
        [HideInInspector] public bool Initialized;

        float _phase;
        float _pushBlend;
        float _pullBlend;
        float _airBlend;
        float _crouchBlend;

        public void CaptureAndLowerArms(Transform modelRoot, bool animate)
        {
            ModelRoot = modelRoot;
            Animate = animate;

            Transform Find(string n) => modelRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            RootBone = Find("root.x");
            Spine1 = Find("spine_01.x");
            Spine2 = Find("spine_02.x");
            Spine3 = Find("spine_03.x");
            Neck = Find("neck.x");
            Head = Find("head.x");
            ShoulderL = Find("shoulder.l");
            ShoulderR = Find("shoulder.r");
            ArmL = Find("arm_stretch.l");
            ForeL = Find("forearm_stretch.l");
            HandL = Find("hand.l");
            ArmR = Find("arm_stretch.r");
            ForeR = Find("forearm_stretch.r");
            HandR = Find("hand.r");
            ThighL = Find("thigh_stretch.l");
            KneeL = Find("leg_stretch.l");
            FootL = Find("foot.l");
            ThighR = Find("thigh_stretch.r");
            KneeR = Find("leg_stretch.r");
            FootR = Find("foot.r");

            Vector3 ParentAxis(Transform t, Vector3 modelDir) =>
                (t != null && t.parent != null)
                    ? t.parent.InverseTransformDirection(modelRoot.TransformDirection(modelDir)).normalized
                    : Vector3.right;

            // Natural relaxed shoulders & arms hanging with a small gap beside hips (~73 deg down, ~7 deg forward).
            if (ShoulderL != null)
            {
                ShoulderL.localRotation = Quaternion.AngleAxis(8f, ParentAxis(ShoulderL, Vector3.forward)) * ShoulderL.localRotation;
                ShoulderLRest = ShoulderL.localRotation;
            }
            if (ShoulderR != null)
            {
                ShoulderR.localRotation = Quaternion.AngleAxis(-8f, ParentAxis(ShoulderR, Vector3.forward)) * ShoulderR.localRotation;
                ShoulderRRest = ShoulderR.localRotation;
            }
            if (ArmL != null)
            {
                var axisZ = ParentAxis(ArmL, Vector3.forward);
                var axisX = ParentAxis(ArmL, Vector3.right);
                ArmL.localRotation = Quaternion.AngleAxis(-7f, axisX) * Quaternion.AngleAxis(73f, axisZ) * ArmL.localRotation;
                ArmLRest = ArmL.localRotation;
                AxisRightArmL = ParentAxis(ArmL, Vector3.right);
                AxisUpArmL = ParentAxis(ArmL, Vector3.up);
            }
            if (ArmR != null)
            {
                var axisZ = ParentAxis(ArmR, Vector3.forward);
                var axisX = ParentAxis(ArmR, Vector3.right);
                ArmR.localRotation = Quaternion.AngleAxis(-7f, axisX) * Quaternion.AngleAxis(-73f, axisZ) * ArmR.localRotation;
                ArmRRest = ArmR.localRotation;
                AxisRightArmR = ParentAxis(ArmR, Vector3.right);
                AxisUpArmR = ParentAxis(ArmR, Vector3.up);
            }
            if (ForeL != null)
            {
                AxisRightForeL = ParentAxis(ForeL, Vector3.right);
                ForeL.localRotation = Quaternion.AngleAxis(-14f, AxisRightForeL) * ForeL.localRotation;
                ForeLRest = ForeL.localRotation;
            }
            if (ForeR != null)
            {
                AxisRightForeR = ParentAxis(ForeR, Vector3.right);
                ForeR.localRotation = Quaternion.AngleAxis(-14f, AxisRightForeR) * ForeR.localRotation;
                ForeRRest = ForeR.localRotation;
            }

            // Very light wrist relax so hands clear the thighs with a natural small gap.
            if (HandL != null)
            {
                HandL.localRotation = Quaternion.AngleAxis(2f, ParentAxis(HandL, Vector3.forward)) * HandL.localRotation;
                HandLRest = HandL.localRotation;
            }
            if (HandR != null)
            {
                HandR.localRotation = Quaternion.AngleAxis(-2f, ParentAxis(HandR, Vector3.forward)) * HandR.localRotation;
                HandRRest = HandR.localRotation;
            }

            // Soft natural curl on all fingers & thumbs (relaxed resting hand + tightens on grab/push/pull).
            Fingers.Clear();
            void AddFingerChain(string prefix, float sideSign, float[] baseAngles, float[] grabExtras, Vector3 curlModelDir)
            {
                for (int i = 1; i <= 3; i++)
                {
                    var fb = Find($"{prefix}{i}.{(sideSign > 0 ? "l" : "r")}");
                    if (fb == null) continue;
                    var ax = ParentAxis(fb, curlModelDir);
                    float ang = baseAngles[i - 1] * sideSign;
                    fb.localRotation = Quaternion.AngleAxis(ang, ax) * fb.localRotation;
                    Fingers.Add(new FingerBone
                    {
                        Bone = fb,
                        Rest = fb.localRotation,
                        CurlAxis = ax,
                        BaseCurl = ang,
                        GrabExtra = grabExtras[i - 1] * sideSign
                    });
                }
            }

            foreach (float side in new[] { 1f, -1f })
            {
                // Slight progressive natural curl from index -> pinky!
                AddFingerChain("c_index",  side, new[] { 14f, 22f, 16f }, new[] { 24f, 34f, 26f }, Vector3.forward);
                AddFingerChain("c_middle", side, new[] { 18f, 26f, 20f }, new[] { 26f, 36f, 28f }, Vector3.forward);
                AddFingerChain("c_ring",   side, new[] { 22f, 30f, 22f }, new[] { 28f, 36f, 28f }, Vector3.forward);
                AddFingerChain("c_pinky",  side, new[] { 26f, 34f, 24f }, new[] { 28f, 36f, 28f }, Vector3.forward);
                AddFingerChain("c_thumb",  side, new[] { 10f, 16f, 14f }, new[] { 14f, 22f, 20f }, Vector3.right * -side);
            }

            // Natural relaxed hunch/bend across spine and slightly softened knees.
            if (Spine1 != null)
            {
                AxisRightSpine1 = ParentAxis(Spine1, Vector3.right);
                Spine1.localRotation = Quaternion.AngleAxis(5f, AxisRightSpine1) * Spine1.localRotation;
                Spine1Rest = Spine1.localRotation;
            }
            if (Spine2 != null)
            {
                AxisRightSpine2 = ParentAxis(Spine2, Vector3.right);
                Spine2.localRotation = Quaternion.AngleAxis(6f, AxisRightSpine2) * Spine2.localRotation;
                Spine2Rest = Spine2.localRotation;
            }
            if (Spine3 != null)
            {
                AxisRightSpine3 = ParentAxis(Spine3, Vector3.right);
                Spine3.localRotation = Quaternion.AngleAxis(5f, AxisRightSpine3) * Spine3.localRotation;
                Spine3Rest = Spine3.localRotation;
            }
            if (Neck != null) NeckRest = Neck.localRotation;
            if (Head != null)
            {
                AxisRightHead = ParentAxis(Head, Vector3.right);
                Head.localRotation = Quaternion.AngleAxis(-11f, AxisRightHead) * Head.localRotation;
                HeadRest = Head.localRotation;
            }
            if (ThighL != null)
            {
                AxisRightThighL = ParentAxis(ThighL, Vector3.right);
                ThighL.localRotation = Quaternion.AngleAxis(-8f, AxisRightThighL) * ThighL.localRotation;
                ThighLRest = ThighL.localRotation;
            }
            if (KneeL != null)
            {
                AxisRightKneeL = ParentAxis(KneeL, Vector3.right);
                KneeL.localRotation = Quaternion.AngleAxis(15f, AxisRightKneeL) * KneeL.localRotation;
                KneeLRest = KneeL.localRotation;
            }
            if (FootL != null) FootLRest = FootL.localRotation;
            if (ThighR != null)
            {
                AxisRightThighR = ParentAxis(ThighR, Vector3.right);
                ThighR.localRotation = Quaternion.AngleAxis(-8f, AxisRightThighR) * ThighR.localRotation;
                ThighRRest = ThighR.localRotation;
            }
            if (KneeR != null)
            {
                AxisRightKneeR = ParentAxis(KneeR, Vector3.right);
                KneeR.localRotation = Quaternion.AngleAxis(15f, AxisRightKneeR) * KneeR.localRotation;
                KneeRRest = KneeR.localRotation;
            }
            if (FootR != null) FootRRest = FootR.localRotation;
            if (RootBone != null) RootBoneRestPos = RootBone.localPosition;
            Initialized = true;
        }

        void Awake()
        {
            if (Player == null) Player = GetComponentInParent<TinyPlayer>();
            if (!Initialized && ModelRoot != null) CaptureAndLowerArms(ModelRoot, Animate);
        }

        void LateUpdate()
        {
            if (!Initialized || !Animate) return;

            float dt = Time.deltaTime;
            float horizSpeed = 0f;
            bool grounded = true;
            bool pushing = false;
            bool pulling = false;
            bool grabbing = false;
            bool crouching = false;
            bool toppling = false;
            bool repairing = false;
            float toppleProgress = 0f;

            if (Player != null)
            {
                var v = Player.Velocity;
                horizSpeed = new Vector2(v.x, v.z).magnitude;
                grounded = Player.Grounded;
                pushing = Player.IsPushing;
                pulling = Player.IsPulling;
                grabbing = Player.IsGrabbing;
                crouching = Player.IsCrouching || Player.IsRepairing;
                toppling = Player.IsToppling;
                repairing = Player.IsRepairing;
                toppleProgress = Player.ToppleProgress;
            }

            float moveMax = Player != null ? Mathf.Max(Player.MoveSpeed, 0.1f) : 3.5f;
            float run01 = Mathf.Clamp01(horizSpeed / moveMax);
            float pushGoal = (pushing || repairing) ? 1f : (grabbing && !pulling ? 0.9f : 0f);
            float pullGoal = pulling ? 1f : 0f;

            _airBlend = Mathf.MoveTowards(_airBlend, grounded ? 0f : 1f, dt * 11f);
            _pushBlend = Mathf.MoveTowards(_pushBlend, pushGoal, dt * 10f);
            _pullBlend = Mathf.MoveTowards(_pullBlend, pullGoal, dt * 10f);
            _crouchBlend = Mathf.MoveTowards(_crouchBlend, crouching ? 1f : 0f, dt * 10f);
            float workBlend = Mathf.Max(_pushBlend, _pullBlend);

            if (grounded && run01 > 0.05f)
            {
                float rate = Mathf.Lerp(7.2f, 13.5f, Mathf.Clamp01(horizSpeed / (moveMax * 1.15f)));
                if (workBlend > 0.2f) rate *= 0.72f;
                if (_crouchBlend > 0.3f) rate *= 0.8f;
                _phase += dt * rate;
            }
            else if (grounded)
            {
                _phase += dt * 2.2f;
            }

            float s = Mathf.Sin(_phase);
            float c = Mathf.Cos(_phase);

            // Crouch bend & leg stride.
            float crouchHip = _crouchBlend * 38f * (1f - _airBlend);
            float crouchKnee = _crouchBlend * 66f * (1f - _airBlend);
            float stride = Mathf.Lerp(run01 * 52f, run01 * 32f, Mathf.Max(workBlend, _crouchBlend * 0.5f)) * (1f - _airBlend * 0.7f);
            float dirSign = _pullBlend > 0.5f ? -1f : 1f;

            float shoveFactor = toppling ? Mathf.SmoothStep(0f, 1f, (toppleProgress - 0.3f) / 0.5f) : 1f;
            float toppleThighL = toppling ? Mathf.Lerp(-12f, -28f, shoveFactor) : 0f;
            float toppleThighR = toppling ? Mathf.Lerp(8f, 26f, shoveFactor) : 0f;

            float thighLAngle = (toppling ? toppleThighL : (-s * stride * dirSign)) - _airBlend * 32f - _pullBlend * 10f - crouchHip;
            float thighRAngle = (toppling ? toppleThighR : (s * stride * dirSign)) - _airBlend * 14f - _pullBlend * 10f - crouchHip;
            float kneeLAngle = grounded
                ? ((toppling ? 26f : (Mathf.Max(0f, s * dirSign) * run01 * 68f + Mathf.Max(0f, -s * dirSign) * run01 * 18f)) + workBlend * 20f + crouchKnee)
                : 62f;
            float kneeRAngle = grounded
                ? ((toppling ? 16f : (Mathf.Max(0f, -s * dirSign) * run01 * 68f + Mathf.Max(0f, s * dirSign) * run01 * 18f)) + workBlend * 20f + crouchKnee)
                : 35f;

            Apply(ThighL, ThighLRest, thighLAngle, AxisRightThighL);
            Apply(ThighR, ThighRRest, thighRAngle, AxisRightThighR);
            Apply(KneeL, KneeLRest, kneeLAngle, AxisRightKneeL);
            Apply(KneeR, KneeRRest, kneeRAngle, AxisRightKneeR);

            // Arms: relaxed idle sway, brisk bent-arm run, or Grab -> Shove on crates/screwdrivers/planks.
            float armWalkL = s * run01 * 48f + c * (1f - run01) * 2.0f - _crouchBlend * 12f;
            float armWalkR = -s * run01 * 48f - c * (1f - run01) * 2.0f - _crouchBlend * 12f;
            float armMoveL = Mathf.Lerp(armWalkL, -30f, _airBlend);
            float armMoveR = Mathf.Lerp(armWalkR, -30f, _airBlend);

            float pushArmAngle = repairing
                ? (-72f + Mathf.Sin(Time.time * 18f) * 8f)
                : (toppling ? Mathf.Lerp(-86f, -72f, shoveFactor) : -76f);
            float workArmAngle = Mathf.Lerp(pushArmAngle, -60f, _pullBlend);
            float armFinalL = Mathf.Lerp(armMoveL, workArmAngle, workBlend);
            float armFinalR = Mathf.Lerp(armMoveR, repairing ? (-72f - Mathf.Sin(Time.time * 18f) * 8f) : workArmAngle, workBlend);

            float inwardHug = (toppling || grabbing || repairing) ? 14f * workBlend : 0f;
            if (ArmL != null && AxisRightArmL.sqrMagnitude > 1e-4f)
                ArmL.localRotation = Quaternion.AngleAxis(inwardHug, AxisUpArmL) * Quaternion.AngleAxis(armFinalL, AxisRightArmL) * ArmLRest;
            if (ArmR != null && AxisRightArmR.sqrMagnitude > 1e-4f)
                ArmR.localRotation = Quaternion.AngleAxis(-inwardHug, AxisUpArmR) * Quaternion.AngleAxis(armFinalR, AxisRightArmR) * ArmRRest;

            float foreRunBend = -run01 * 48f - _crouchBlend * 16f;
            float forePushBend = toppling ? Mathf.Lerp(-32f, -6f, shoveFactor) : -12f;
            float foreWorkBend = Mathf.Lerp(forePushBend, -34f, _pullBlend);
            float foreFinal = Mathf.Lerp(foreRunBend, foreWorkBend, workBlend);
            Apply(ForeL, ForeLRest, foreFinal, AxisRightForeL);
            Apply(ForeR, ForeRRest, foreFinal, AxisRightForeR);

            // Dynamic finger grip tightening when grabbing/pushing/pulling/toppling!
            float gripFactor = Mathf.Max(workBlend, run01 * 0.25f);
            for (int i = 0; i < Fingers.Count; i++)
            {
                var f = Fingers[i];
                if (f.Bone != null)
                    f.Bone.localRotation = Quaternion.AngleAxis(f.GrabExtra * gripFactor, f.CurlAxis) * f.Rest;
            }

            // Multi-vertebra spine hunch: Run (+12), Crouch (+28), Push/Shove (+24), Pull (-22 backward brace).
            float baseSpine = run01 * 12f + _crouchBlend * 28f + (1f - run01) * s * 1.4f;
            float pushSpine = toppling ? Mathf.Lerp(6f, 26f, shoveFactor) : 22f;
            float workSpine = _pushBlend * pushSpine - _pullBlend * 22f;
            float totalSpine = Mathf.Lerp(baseSpine, workSpine, workBlend);

            Apply(Spine1, Spine1Rest, totalSpine * 0.34f, AxisRightSpine1);
            Apply(Spine2, Spine2Rest, totalSpine * 0.36f, AxisRightSpine2);
            Apply(Spine3, Spine3Rest, totalSpine * 0.30f, AxisRightSpine3);
            Apply(Head, HeadRest, -totalSpine * 0.6f, AxisRightHead);

            if (RootBone != null)
            {
                float runBounce = grounded ? (Mathf.Abs(c) * 0.042f * run01 * (1f - workBlend * 0.7f) * (1f - _crouchBlend * 0.6f)) : 0f;
                float crouchDrop = _crouchBlend * 0.22f * (1f - _airBlend);
                RootBone.localPosition = RootBoneRestPos + Vector3.up * (runBounce - crouchDrop);
            }
        }

        static void Apply(Transform t, Quaternion rest, float angleDeg, Vector3 axis)
        {
            if (t == null || axis.sqrMagnitude < 1e-4f) return;
            t.localRotation = Quaternion.AngleAxis(angleDeg, axis) * rest;
        }
    }
}
