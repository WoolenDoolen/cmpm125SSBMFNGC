using System;
using UnityEngine;

namespace RockAndHardPlace
{
    // Animate the tilemap hierarchy, rather than a clip with absolute scene coordinates.
    // The root travels; only the body squashes. Collision and turn changes belong to Mountain.
    public sealed class MountainEscape : MonoBehaviour
    {
        public const float WakeDuration = 0.5f;
        public const float CrouchDuration = 0.45f;
        public const float RiseDuration = 1.35f;
        public const float RiseEnd = WakeDuration + CrouchDuration + RiseDuration;
        public const float RunStart = RiseEnd + 0.18f;
        public const float RunDuration = 1.1f;
        public const float Duration = RunStart + RunDuration;
        public const float ReturnRunDuration = 1.25f;
        public const float ReturnDuration = ReturnRunDuration + 0.42f;

        [SerializeField] private Transform body;
        [SerializeField] private Transform frontLeg;
        [SerializeField] private Transform backLeg;
        [SerializeField] private GameObject restingFace;
        [SerializeField] private GameObject awakeFace;
        [Tooltip("Offset from the mountain's feet to the distant bend in the river.")]
        [SerializeField] private Vector3 valleyOffset = new Vector3(2.05f, 4.78f, 10);
        [Tooltip("How far the body lifts when standing, in units. Match the leg height.")]
        [SerializeField, Min(0.1f)] private float rise = 1;

        public bool IsRunning { get; private set; }
        public event Action<Vector3> Footstep;

        private Mountain mountain;
        private Vector3 origin;
        private Vector3 originalScale;
        private Vector3 bodyOrigin;
        private Vector3 bodyScale;
        private Quaternion bodyRotation;
        private Vector3 frontOrigin;
        private Vector3 backOrigin;
        private float elapsed;
        private int lastStep;
        private bool returning;

        private void Awake()
        {
            mountain = GetComponent<Mountain>();
            // Prevent old scene clips from writing to the same root if this is added by hand.
            var legacy = GetComponent<Animator>();
            if (legacy != null) legacy.enabled = false;
        }

        public void Begin()
        {
            if (IsRunning) return;
            origin = transform.localPosition;
            originalScale = transform.localScale;
            if (body != null)
            {
                bodyOrigin = body.localPosition;
                bodyScale = body.localScale;
                bodyRotation = body.localRotation;
            }
            if (frontLeg != null) frontOrigin = frontLeg.localPosition;
            if (backLeg != null) backOrigin = backLeg.localPosition;
            StartMoving(false);
            GameAudio.Play(SoundCue.MountainWake);
        }

        internal void BeginReturn() => StartMoving(true);

        private void StartMoving(bool isReturn)
        {
            returning = isReturn;
            elapsed = 0;
            lastStep = -1;
            SetAwakeFace(true);
            IsRunning = true;
            Apply(returning ? SampleReturn(0, valleyOffset) : Sample(0, valleyOffset));
        }

        private void Update()
        {
            if (!IsRunning || Time.deltaTime <= 0) return;
            float duration = returning ? ReturnDuration : Duration;
            elapsed = Mathf.Min(elapsed + Time.deltaTime, duration);
            var pose = returning ? SampleReturn(elapsed, valleyOffset) : Sample(elapsed, valleyOffset);
            Apply(pose);
            if (returning ? elapsed < ReturnRunDuration : elapsed >= RunStart)
            {
                int step = Mathf.FloorToInt((pose.Stride + Mathf.PI * 0.5f) / Mathf.PI);
                if (step != lastStep)
                {
                    lastStep = step;
                    var foot = step % 2 == 1 ? frontLeg : backLeg;
                    Footstep?.Invoke(foot != null ? foot.TransformPoint(Vector3.down) : transform.position);
                    GameAudio.Play(SoundCue.Footstep, Mathf.Lerp(0.1f, 0.8f, pose.FigureScale));
                }
            }
            if (elapsed < duration) return;
            IsRunning = false;
            if (returning)
            {
                SetAwakeFace(false);
                mountain.OnReturnFinished();
            }
            else mountain.OnLeaveFinished();
        }

        private void SetAwakeFace(bool awake)
        {
            if (restingFace != null) restingFace.SetActive(!awake);
            if (awakeFace != null) awakeFace.SetActive(awake);
        }

        private void Apply(EscapePose pose)
        {
            transform.localPosition = origin + pose.RootOffset;
            transform.localScale = originalScale * pose.FigureScale;
            if (body != null)
            {
                body.localPosition = bodyOrigin + pose.BodyOffset * rise;
                body.localScale = Vector3.Scale(bodyScale, pose.BodyScale);
                body.localRotation = bodyRotation * Quaternion.Euler(0, 0, pose.Lean);
            }
            MoveLeg(frontLeg, frontOrigin, pose.FrontFoot * rise, pose.Extension, rise);
            MoveLeg(backLeg, backOrigin, pose.BackFoot * rise, pose.Extension, rise);
        }

        private static void MoveLeg(Transform leg, Vector3 rest, Vector3 foot, float extension, float rise)
        {
            if (leg == null) return;
            leg.gameObject.SetActive(extension > 0.01f);
            leg.localPosition = new Vector3(rest.x + foot.x, extension * rise + foot.y, rest.z);
            leg.localScale = new Vector3(1, Mathf.Max(0.01f, extension), 1);
        }

        // Kept separate from Transform writes so continuity, travel, and timing can be checked.
        public static EscapePose Sample(float seconds, Vector3 valleyOffset)
        {
            float t = Mathf.Clamp(seconds, 0, Duration);
            var pose = new EscapePose { BodyScale = Vector3.one, FigureScale = 1 };
            if (t < WakeDuration)
            {
                pose.BodyOffset.x = Mathf.Sin(t * 36) * 0.075f * Mathf.Sin(t / WakeDuration * Mathf.PI);
                return pose;
            }
            if (t < WakeDuration + CrouchDuration)
            {
                float u = Mathf.SmoothStep(0, 1, (t - WakeDuration) / CrouchDuration);
                pose.BodyScale = new Vector3(1 + 0.12f * u, 1 - 0.16f * u, 1);
                return pose;
            }
            if (t < RiseEnd)
            {
                float u = Mathf.SmoothStep(0, 1, (t - WakeDuration - CrouchDuration) / RiseDuration);
                pose.BodyScale = Vector3.Lerp(new Vector3(1.12f, 0.84f, 1), Vector3.one, u);
                pose.BodyOffset.y = u;
                pose.Extension = u;
                pose.Lean = 1.5f * u;
                return pose;
            }

            pose.BodyOffset.y = 1;
            pose.Extension = 1;
            if (t < RunStart)
            {
                pose.Lean = Mathf.SmoothStep(1.5f, -5, (t - RiseEnd) / (RunStart - RiseEnd));
                return pose;
            }

            float run = Mathf.Clamp01((t - RunStart) / RunDuration);
            FollowRiver(ref pose, valleyOffset, Mathf.Pow(run, 1.15f));
            float blend = Mathf.SmoothStep(0, 1, run / 0.09f);
            ApplyStride(ref pose, run, blend);
            pose.Lean = -5 - blend * (4 + 2 * Mathf.Sin(pose.Stride));
            return pose;
        }

        public static EscapePose SampleReturn(float seconds, Vector3 valleyOffset)
        {
            float t = Mathf.Clamp(seconds, 0, ReturnDuration);
            var pose = new EscapePose { BodyScale = Vector3.one, FigureScale = 1, BodyOffset = Vector3.up, Extension = 1 };
            if (t < ReturnRunDuration)
            {
                // Come back along the river with fresh strides and a lean toward the foreground.
                float run = t / ReturnRunDuration;
                FollowRiver(ref pose, valleyOffset, Mathf.Pow(1 - run, 1.15f));
                float blend = Mathf.SmoothStep(0, 1, Mathf.Min(run / 0.09f, (1 - run) / 0.14f));
                ApplyStride(ref pose, run, blend);
                pose.Lean = blend * (6 + 2 * Mathf.Sin(pose.Stride));
                return pose;
            }

            float settle = Mathf.SmoothStep(0, 1, (t - ReturnRunDuration) / (ReturnDuration - ReturnRunDuration));
            pose.BodyOffset.y = pose.Extension = 1 - settle;
            float squash = Mathf.Sin(settle * Mathf.PI);
            pose.BodyScale = new Vector3(1 + 0.09f * squash, 1 - 0.12f * squash, 1);
            return pose;
        }

        private static void FollowRiver(ref EscapePose pose, Vector3 valleyOffset, float depth)
        {
            // The camera is orthographic. Scale provides perspective as he follows the
            // river, and depth lets the distant ridges actually hide him at the end.
            pose.RootOffset = valleyOffset * depth;
            pose.RootOffset.x += 0.8f * Mathf.Sin(depth * Mathf.PI);
            pose.FigureScale = Mathf.Pow(0.025f, depth);
        }

        private static void ApplyStride(ref EscapePose pose, float run, float blend)
        {
            pose.Stride = 4.6f * Mathf.PI * 2 * run;
            pose.BodyOffset.y += 0.22f * Mathf.Abs(Mathf.Sin(pose.Stride)) * blend;
            pose.FrontFoot = Foot(pose.Stride) * blend;
            pose.BackFoot = Foot(pose.Stride + Mathf.PI) * blend;
        }

        private static Vector3 Foot(float phase) =>
            new Vector3(0.7f * Mathf.Sin(phase), 0.55f * Mathf.Max(0, Mathf.Cos(phase)), 0);

        public struct EscapePose
        {
            public float FigureScale, Extension, Lean, Stride;
            public Vector3 RootOffset, BodyOffset, BodyScale, FrontFoot, BackFoot;
        }
    }
}
