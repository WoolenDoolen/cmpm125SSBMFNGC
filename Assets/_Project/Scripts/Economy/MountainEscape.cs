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
        public const int CameoRouteCount = 3;
        public const float CameoScale = 0.08f;
        // Slow only background travel and leg cadence; the first escape is unchanged.
        public const float CameoTravelDuration = RunDuration * 3f;
        public const float CameoStrideDuration = RunDuration * 2f;
        public const float CameoDepth = 8.2f;
        private const float CameoHeight = 3.10f; // world y = 0.10 in the wider Main backdrop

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
        private bool cameo;
        private Vector3[] cameoPath;
        private float cameoDuration;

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
            cameo = false;
            elapsed = 0;
            lastStep = -1;
            SetAwakeFace(true);
            IsRunning = true;
            Apply(Sample(0, valleyOffset));
            GameAudio.Play(SoundCue.MountainWake);
        }

        internal void BeginCameo(int direction, int route)
        {
            cameo = true;
            elapsed = 0;
            SetAwakeFace(true);
            // The existing Main camera is orthographic. Start and finish beyond its
            // edges, allowing for the scaled body and legs, even on wide displays.
            var camera = Camera.main;
            Vector3 center = transform.parent != null ? transform.parent.TransformPoint(origin) : origin;
            float halfWidth = camera != null ? camera.orthographicSize * camera.aspect : 12f;
            float cameraX = camera != null ? camera.transform.position.x : center.x;
            float margin = 6f * CameoScale * Mathf.Abs(originalScale.x) + 1f;
            Vector3 left = new Vector3(cameraX - halfWidth - margin, center.y + CameoHeight, center.z + CameoDepth);
            Vector3 right = new Vector3(cameraX + halfWidth + margin, left.y, left.z);
            if (transform.parent != null)
            {
                left = transform.parent.InverseTransformPoint(left);
                right = transform.parent.InverseTransformPoint(right);
            }
            Vector3 start = (direction > 0 ? left : right) - origin;
            Vector3 end = (direction > 0 ? right : left) - origin;
            cameoPath = BuildCameoPath(start, end, route);
            cameoDuration = GetCameoDuration(cameoPath);
            IsRunning = true;
            Apply(SampleCameo(0, cameoPath, cameoDuration));
        }

        internal void CancelCameo()
        {
            if (cameo) IsRunning = false;
        }

        private void Update()
        {
            if (!IsRunning || Time.deltaTime <= 0) return;
            float duration = cameo ? cameoDuration : Duration;
            elapsed = Mathf.Min(elapsed + Time.deltaTime, duration);
            var pose = cameo ? SampleCameo(elapsed, cameoPath, cameoDuration) : Sample(elapsed, valleyOffset);
            Apply(pose);
            // No wake sound, camera shake, or foreground footstep effects for cameos.
            if (!cameo && elapsed >= RunStart)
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
            if (cameo) mountain.OnCameoFinished();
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
            if (cameo && pose.Facing < 0)
            {
                var scale = transform.localScale;
                scale.x = -scale.x;
                transform.localScale = scale;
            }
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

        // Every route starts and ends offscreen, but takes a different frantic detour.
        // The intermediate heights keep him moving through the meadow, not the sky.
        public static Vector3[] BuildCameoPath(Vector3 start, Vector3 end, int route)
        {
            Vector2[] waypoints;
            switch (route % CameoRouteCount)
            {
                case 0: // overshoot the middle, double back, then bolt away
                    waypoints = new[] { new Vector2(0.38f, 0.15f), new Vector2(0.63f, 0.65f),
                        new Vector2(0.43f, -0.25f), new Vector2(0.79f, 0.1f) };
                    break;
                case 1: // a quick U-turn near the entrance, then a winding dash
                    waypoints = new[] { new Vector2(0.32f, 0.25f), new Vector2(0.19f, -0.35f),
                        new Vector2(0.52f, 0.45f), new Vector2(0.75f, -0.15f) };
                    break;
                default: // almost leave, sprint back, and change his mind again
                    waypoints = new[] { new Vector2(0.46f, -0.2f), new Vector2(0.81f, 0.3f),
                        new Vector2(0.56f, 0.6f), new Vector2(0.83f, -0.25f) };
                    break;
            }
            var path = new Vector3[waypoints.Length + 2];
            path[0] = start;
            path[path.Length - 1] = end;
            for (int i = 0; i < waypoints.Length; i++)
                path[i + 1] = Vector3.Lerp(start, end, waypoints[i].x) + Vector3.up * waypoints[i].y;
            return path;
        }

        private static float PathLength(Vector3[] path)
        {
            float length = 0;
            for (int i = 1; i < path.Length; i++)
                length += Vector3.Distance(path[i - 1], path[i]);
            return length;
        }

        // Longer routes take proportionally longer at the same readable background speed.
        public static float GetCameoDuration(Vector3[] path) => CameoTravelDuration * PathLength(path) /
            Mathf.Max(0.01f, Vector3.Distance(path[0], path[path.Length - 1]));

        public static EscapePose SampleCameo(float seconds, Vector3[] path, float duration)
        {
            float t = Mathf.Clamp(seconds, 0, duration);
            float distance = PathLength(path) * (t / duration);
            int segment = 0;
            while (segment < path.Length - 2)
            {
                float length = Vector3.Distance(path[segment], path[segment + 1]);
                if (distance < length) break;
                distance -= length;
                segment++;
            }
            Vector3 from = path[segment], to = path[segment + 1];
            float u = Mathf.Clamp01(distance / Mathf.Max(0.001f, Vector3.Distance(from, to)));
            Vector3 position = Vector3.Lerp(from, to, u);
            // Smooth the rises and dips, but keep horizontal speed and quick U-turns.
            position.y = Mathf.SmoothStep(from.y, to.y, u);
            var pose = new EscapePose
            {
                BodyScale = Vector3.one,
                FigureScale = CameoScale,
                BodyOffset = Vector3.up,
                Extension = 1,
                RootOffset = position,
                Facing = to.x < from.x ? -1 : 1
            };
            ApplyStride(ref pose, t / CameoStrideDuration, 1);
            pose.Lean = -9 - 2 * Mathf.Sin(pose.Stride);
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
            public int Facing;
            public Vector3 RootOffset, BodyOffset, BodyScale, FrontFoot, BackFoot;
        }
    }
}
