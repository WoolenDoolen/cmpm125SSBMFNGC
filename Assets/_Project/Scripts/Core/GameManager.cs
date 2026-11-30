using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace RockAndHardPlace
{
    public enum GamePhase { Mining, MountainLeaving, Combat, GameOver, Title, MountainReturning }
    public enum MatchMode { TwoPlayer, SinglePlayer }

    public sealed class GameManager : MonoBehaviour
    {
        [Header("Scene references")]
        [Tooltip("Turn order. The first turret goes first.")]
        [SerializeField] private Turret[] turrets;
        [SerializeField] private Mountain mountain;
        [SerializeField] private LootManager lootManager;
        [SerializeField] private bool startFromMenu;

        [Header("Aiming")]
        [Tooltip("Degrees per second while holding the aim input.")]
        [SerializeField, Min(0)] private float angleSpeed = 30;

        [Header("Charge shot")]
        [Tooltip("Seconds for the bar to sweep from minimum to maximum power. It then sweeps back down.")]
        [SerializeField, Min(0.1f)] private float chargeSeconds = 1.1f;

        [Header("Single Player")]
        [Tooltip("Multiplier applied to Red CPU damage after upgrades and loot.")]
        [SerializeField, Range(0.1f, 1f)] private float cpuDamageMultiplier = 0.6f;
        [Tooltip("Chance (0-1) that the Red CPU misses a combat shot on purpose. Mining is unaffected.")]
        [SerializeField, Range(0f, 1f)] private float cpuMissChance = 0.3f;

        [Header("Events")]
        [SerializeField] private UnityEvent<GamePhase> onPhaseChanged = new UnityEvent<GamePhase>();
        [Tooltip("Passes the turret whose turn just started.")]
        [SerializeField] private UnityEvent<Turret> onTurnStarted = new UnityEvent<Turret>();
        [Tooltip("Passes the turret that fired.")]
        [SerializeField] private UnityEvent<Turret> onShotFired = new UnityEvent<Turret>();
        [Tooltip("Passes the winning turret.")]
        [SerializeField] private UnityEvent<Turret> onGameOver = new UnityEvent<Turret>();

        public GamePhase Phase { get; private set; }
        public MatchMode Mode { get; private set; }
        public int CurrentIndex { get; private set; }
        public Turret CurrentTurret => turrets[CurrentIndex];
        public IReadOnlyList<Turret> Turrets => turrets;
        public Mountain Mountain => mountain;
        public Turret Winner { get; private set; }
        public bool ShotActive => activeShell != null;
        public bool IsPaused { get; private set; }
        public bool EasyMode { get; private set; }
        public string LastEvent { get; private set; } = "Shoot the mountain to collect ore.";
        internal Turret LastEventSource { get; private set; }
        public bool HasTurn => Phase == GamePhase.Mining || Phase == GamePhase.Combat;
        internal bool IsMountainMoving => Phase == GamePhase.MountainLeaving || Phase == GamePhase.MountainReturning;
        public bool CanAct => isActiveAndEnabled && HasTurn && !IsPaused && !ShotActive;
        public bool IsCpuTurn => HasTurn && IsCpu(CurrentTurret);
        public bool CanHumanAct => CanAct && !IsCpuTurn;
        public event Action<Vector2> OreImpact;
        internal float CpuMissChance { get => cpuMissChance; set => cpuMissChance = Mathf.Clamp01(value); }
        public bool IsCharging { get; private set; }
        // Power before the current charge began: the last shot's power, marked on the bar.
        public float PreviousPower { get; private set; }
        private float chargeTime;

        private const int CombatShotsBeforeReturn = 5;
        private const string EasyModePreference = "RockAndHardPlace.EasyMode";
        private static MatchMode? modeOnReload;
        private Projectile activeShell;
        private CastleOpponent opponent;
        private int combatShots;
        private int ignoreInputFrame = -1;
        public bool AcceptsKeyboard => Time.frameCount != ignoreInputFrame;

        private void Awake()
        {
            if (turrets == null || turrets.Length < 2 || mountain == null)
            {
                Debug.LogError("GameManager needs at least two Turrets and the Mountain assigned.", this);
                enabled = false;
            }
            Phase = startFromMenu && !modeOnReload.HasValue ? GamePhase.Title : GamePhase.Mining;
            Mode = modeOnReload ?? MatchMode.TwoPlayer;
            modeOnReload = null;
            EasyMode = PlayerPrefs.GetInt(EasyModePreference, 0) != 0;
        }

        private void Start()
        {
            if (Phase == GamePhase.Title) return;
            StartMatch(Mode);
        }

        public void BeginMatch(MatchMode mode = MatchMode.TwoPlayer)
        {
            if (Phase != GamePhase.Title) return;
            IgnoreKeyboardThisFrame();
            StartMatch(mode);
        }

        private void StartMatch(MatchMode mode)
        {
            Mode = mode;
            if (Mode == MatchMode.SinglePlayer) opponent = new CastleOpponent(this);
            SetPhase(GamePhase.Mining);
            onTurnStarted.Invoke(CurrentTurret);
        }

        private void Update()
        {
            if (CanAct && IsCpuTurn) opponent.Tick(Time.deltaTime);
        }

        internal bool IsCpu(Turret turret) => Mode == MatchMode.SinglePlayer && turret == turrets[1];

        internal int HitDamage(Turret turret)
        {
            int damage = turret.Damage;
            return IsCpu(turret) && damage > 0 ? Mathf.Max(1, Mathf.RoundToInt(damage * cpuDamageMultiplier)) : damage;
        }

        public void SetEasyMode(bool enabled)
        {
            EasyMode = enabled;
            PlayerPrefs.SetInt(EasyModePreference, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetPaused(bool paused)
        {
            if (IsPaused == paused) return;
            if (paused) CancelCharge();
            IsPaused = paused;
            Time.timeScale = paused ? 0 : 1;
            IgnoreKeyboardThisFrame();
        }

        public void IgnoreKeyboardThisFrame() => ignoreInputFrame = Time.frameCount;

        private void OnDestroy()
        {
            if (IsPaused) Time.timeScale = 1;
        }

        // Input is -1 to 1; InputReader calls this every frame. Power comes from the charge bar.
        public void Aim(float angleInput)
        {
            if (!CanHumanAct) return;
            CurrentTurret.AdjustAim(angleInput * angleSpeed * Time.deltaTime, 0);
        }

        public bool BeginCharge()
        {
            if (!CanHumanAct || IsCharging) return false;
            var turret = CurrentTurret;
            IsCharging = true;
            chargeTime = 0;
            PreviousPower = turret.Power;
            turret.SetAim(turret.Angle, turret.MinPower);
            return true;
        }

        // Ping-pong: min to max and back, so holding too long doesn't just max out.
        public void UpdateCharge(float deltaTime)
        {
            if (!IsCharging) return;
            if (!CanHumanAct) { CancelCharge(); return; }
            chargeTime += deltaTime;
            var turret = CurrentTurret;
            float sweep = Mathf.PingPong(chargeTime / chargeSeconds, 1);
            turret.SetAim(turret.Angle, Mathf.Lerp(turret.MinPower, turret.MaxPower, sweep));
        }

        public bool ReleaseCharge()
        {
            if (!IsCharging) return false;
            IsCharging = false;
            return TryFire();
        }

        // Ends a charge without firing and restores the power it started from.
        public void CancelCharge()
        {
            if (!IsCharging) return;
            IsCharging = false;
            CurrentTurret.SetAim(CurrentTurret.Angle, PreviousPower);
        }

        public bool TryFire() => CanHumanAct && FireCurrentTurret();

        internal bool TryFireCpu() => CanAct && IsCpuTurn && FireCurrentTurret();

        private bool FireCurrentTurret()
        {
            var shell = CurrentTurret.Fire();
            if (shell == null) return false;
            activeShell = shell;
            shell.Resolved += OnShotResolved;
            onShotFired.Invoke(CurrentTurret);
            GameAudio.Play(SoundCue.Cannon);
            return true;
        }

        public bool TryBuyUpgrade() => TryBuyUpgrade(UpgradeId.ForgedShells);

        public bool TryBuyUpgrade(UpgradeId id) => CanHumanAct && BuyForCurrentTurret(id);

        internal bool TryBuyCpuUpgrade(UpgradeId id) => CanAct && IsCpuTurn && BuyForCurrentTurret(id);

        private bool BuyForCurrentTurret(UpgradeId id)
        {
            if ((uint)id >= CastleUpgrades.Nodes.Count) return false;
            var turret = CurrentTurret;
            var upgrade = CastleUpgrades.Get(id);
            if (turret.Weapon == null || CastleUpgrades.StateFor(upgrade, turret) != UpgradeState.Available ||
                !turret.Bank.TryUnlock(id, upgrade.Cost(turret.Weapon))) return false;
            if (upgrade.HealthBonus > 0) turret.Health.IncreaseMaxHealth(upgrade.HealthBonus);
            SetLastEvent(turret.DisplayName + " unlocked " + upgrade.Name + " (" + upgrade.Effect(turret.Weapon) + ").", turret);
            GameAudio.Play(SoundCue.Upgrade);
            return true;
        }

        public void Restart() => Reload(Mode);
        public void ReturnToTitle() => Reload(null);

        private void Reload(MatchMode? mode)
        {
            SetPaused(false);
            modeOnReload = mode;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // Hook this to Mountain > On Left in the Inspector.
        public void OnMountainLeft()
        {
            if (Phase != GamePhase.MountainLeaving) return;
            SetPhase(GamePhase.Combat);
            SetLastEvent("Mountain cleared. Direct hits now damage kingdoms.");
            NextTurn();
        }

        private void OnMountainReturned()
        {
            SetPhase(GamePhase.Combat);
            SetLastEvent("The mountain is back. Aim over it to hit the other castle.");
            NextTurn();
        }

        private void OnShotResolved(Projectile shell, Collider2D hit)
        {
            shell.Resolved -= OnShotResolved;
            activeShell = null;
            var shooter = shell.Shooter;
            SetLastEvent(shooter.DisplayName + " missed.", shooter);

            if (Phase == GamePhase.Mining && mountain.Owns(hit))
            {
                int mined = mountain.Mine(shooter.Bank);
                if (mined > 0)
                {
                    GameAudio.Play(SoundCue.StoneHit);
                    OreImpact?.Invoke(shell.ImpactPoint);
                }

                string lootMessage = "";
                if (mined > 0 && lootManager != null)
                    lootMessage = lootManager.AwardLoot(shooter);

                string message = shooter.DisplayName + " mined " + mined + " ore.";
                if (!string.IsNullOrEmpty(lootMessage))
                    message += " " + lootMessage;
                SetLastEvent(message, shooter);

                if (mountain.IsDepleted)
                {
                    SetPhase(GamePhase.MountainLeaving);
                    SetLastEvent("The mountain is getting up... " + lootMessage);
                    return;
                }
            }
            else if (Phase == GamePhase.Combat && hit != null)
            {
                var target = hit.GetComponentInParent<Turret>();
                if (target != null && target != shooter)
                {
                    int damage = HitDamage(shooter);
                    target.Health.TakeDamage(damage);
                    GameAudio.Play(SoundCue.KingdomHit);
                    SetLastEvent(shooter.DisplayName + " hit " + target.DisplayName + " for " + damage + ".", shooter);
                    if (target.Health.IsDead)
                    {
                        EndGame(shooter);
                        return;
                    }
                }
                else if (mountain.Owns(hit))
                {
                    SetLastEvent(shooter.DisplayName + " hit the mountain.", shooter);
                    GameAudio.Play(SoundCue.StoneHit);
                }
                else GameAudio.Play(SoundCue.StoneHit, 0.45f);
            }
            else if (hit != null) GameAudio.Play(SoundCue.StoneHit, 0.45f);

            // Count resolved duel shots from both castles, including misses.
            if (Phase == GamePhase.Combat && ++combatShots == CombatShotsBeforeReturn &&
                mountain.TryReturn(OnMountainReturned))
            {
                SetPhase(GamePhase.MountainReturning);
                return;
            }
            NextTurn();
        }

        private void NextTurn()
        {
            CurrentIndex = (CurrentIndex + 1) % turrets.Length;
            opponent?.ResetTurn();
            onTurnStarted.Invoke(CurrentTurret);
        }

        private void EndGame(Turret winner)
        {
            Winner = winner;
            SetPhase(GamePhase.GameOver);
            SetLastEvent(winner.DisplayName + " wins! Press Restart to play again.", winner);
            onGameOver.Invoke(winner);
            GameAudio.Play(SoundCue.Victory);
        }

        private void SetPhase(GamePhase phase)
        {
            Phase = phase;
            onPhaseChanged.Invoke(phase);
        }

        private void SetLastEvent(string message, Turret source = null)
        {
            LastEvent = message;
            LastEventSource = source;
        }
    }
}
