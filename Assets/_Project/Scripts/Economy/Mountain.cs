using UnityEngine;
using UnityEngine.Events;

namespace RockAndHardPlace
{
    [RequireComponent(typeof(MountainEscape))]
    public sealed class Mountain : MonoBehaviour
    {
        [Header("Ore")]
        [Tooltip("Total ore in the mountain at the start.")]
        [SerializeField, Min(1)] private int startingOre = 80;
        [Tooltip("Ore given to the shooter per hit. The last hit gives whatever is left.")]
        [SerializeField, Min(1)] private int orePerHit = 20;

        [Header("Leaving")]
        [Tooltip("Wakes up and runs away relative to the mountain's placed position.")]
        [SerializeField] private MountainEscape escape;

        [Header("Events")]
        [Tooltip("Called after each successful hit. Passes the ore remaining.")]
        [SerializeField] private UnityEvent<int> onMined = new UnityEvent<int>();
        [Tooltip("Called once when the ore runs out, as the leave animation starts.")]
        [SerializeField] private UnityEvent onDepleted = new UnityEvent();
        [Tooltip("Called once when the leave animation finishes.")]
        [SerializeField] private UnityEvent onLeft = new UnityEvent();

        public int StartingOre => startingOre;
        public int OrePerHit => orePerHit;
        public int OreRemaining { get; private set; }
        public bool IsDepleted => OreRemaining <= 0;
        public bool HasLeft => travel == Travel.Away;
        public bool IsBackgroundRunning => HasLeft && escape.IsRunning;

        // Delays count active combat time after the escape or the last cameo ends.
        public const float FirstCameoDelayMin = 2.5f;
        public const float FirstCameoDelayMax = 4.5f;
        public const float RepeatCameoDelayMin = 4f;
        public const float RepeatCameoDelayMax = 8f;

        private enum Travel { Resting, Leaving, Away }
        private Travel travel;
        private float cameoDelay;
        private readonly System.Random cameoRandom = new System.Random();

        private float NextDelay(float min, float max) =>
            Mathf.Lerp(min, max, (float)cameoRandom.NextDouble());

        private void Awake()
        {
            OreRemaining = startingOre;
            if (escape == null) escape = GetComponent<MountainEscape>();
        }

        // True if the collider belongs to this mountain or one of its children.
        public bool Owns(Collider2D hit) => hit != null && hit.transform.IsChildOf(transform);

        // Gives ore to the bank and returns how much was mined.
        public int Mine(OreBank bank)
        {
            if (IsDepleted || bank == null) return 0;
            int mined = Mathf.Min(orePerHit, OreRemaining);
            OreRemaining -= mined;
            bank.Add(mined);
            onMined.Invoke(OreRemaining);
            if (IsDepleted) StartLeaving();
            return mined;
        }

        private void StartLeaving()
        {
            travel = Travel.Leaving;
            foreach (var part in GetComponentsInChildren<Collider2D>(true))
            {
                part.enabled = false;
            }
            onDepleted.Invoke();
            escape.Begin();
        }

        // The escape controller calls this after the mountain disappears into the valley.
        public void OnLeaveFinished()
        {
            if (travel != Travel.Leaving) return;
            travel = Travel.Away;
            cameoDelay = NextDelay(FirstCameoDelayMin, FirstCameoDelayMax);
            gameObject.SetActive(false);
            onLeft.Invoke();
        }

        // Called by the always-active GameManager, even while the mountain is hidden.
        // Cameos are cosmetic: Away is permanent and the colliders are never restored.
        internal void TickBackground(float deltaTime)
        {
            if (!HasLeft || gameObject.activeSelf || deltaTime <= 0) return;
            cameoDelay -= deltaTime;
            if (cameoDelay > 0) return;
            escape.BeginCameo(cameoRandom.Next(2) == 0 ? -1 : 1, cameoRandom.Next(MountainEscape.CameoRouteCount));
            gameObject.SetActive(true);
        }

        internal void OnCameoFinished()
        {
            cameoDelay = NextDelay(RepeatCameoDelayMin, RepeatCameoDelayMax);
            gameObject.SetActive(false);
        }

        internal void StopBackground()
        {
            if (!HasLeft || !gameObject.activeSelf) return;
            escape.CancelCameo();
            gameObject.SetActive(false);
        }
    }
}
