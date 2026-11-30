using UnityEngine;

namespace RockAndHardPlace
{
    // The solo opponent scouts shots in the same 2D battlefield that the player uses.
    internal sealed class CastleOpponent
    {
        private static readonly float[] Angles = { 55, 48, 60, 63, 44 };
        private const float ThinkTime = 0.55f;
        private const float AimTime = 0.42f;
        private readonly GameManager game;
        private readonly ShotTrajectory trajectory = new ShotTrajectory();
        private float elapsed;
        private int shots;
        private bool hasPlan;
        private Vector2 initialAim;
        private Vector2 plannedAim;

        public CastleOpponent(GameManager game)
        {
            this.game = game;
        }

        public void ResetTurn()
        {
            elapsed = 0;
            hasPlan = false;
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            if (elapsed < ThinkTime) return;

            var turret = game.CurrentTurret;
            if (!hasPlan)
            {
                initialAim = new Vector2(turret.Angle, turret.Power);
                plannedAim = FindShot(turret);
                // Roll before restoring the aim: the trial traces move the barrel.
                if (game.Phase == GamePhase.Combat && Random.value < game.CpuMissChance)
                    plannedAim = Miss(turret, plannedAim);
                turret.SetAim(initialAim.x, initialAim.y);
                BuyUpgrade();
                hasPlan = true;
            }

            float progress = Mathf.Clamp01((elapsed - ThinkTime) / AimTime);
            Vector2 aim = Vector2.Lerp(initialAim, plannedAim, Mathf.SmoothStep(0, 1, progress));
            turret.SetAim(aim.x, aim.y);
            if (progress >= 1 && game.TryFireCpu()) shots++;
        }

        private Vector2 FindShot(Turret turret)
        {
            bool mining = game.Phase == GamePhase.Mining;
            // Start near the usual range, then vary power on either side. Bound the search
            // so turns remain responsive even if a later map makes the target unreachable.
            // Range grows with the square of launch speed, so the first guess scales with the
            // square root of the distance. The factors were measured on the original layout.
            float targetDistance = Mathf.Abs((mining ? game.Mountain.transform.position :
                game.Turrets[0].transform.position).x - turret.transform.position.x);
            float rangePower = (mining ? 2.09f : 2.95f) * Mathf.Sqrt(targetDistance);
            for (int i = 0; i < Angles.Length; i++)
            {
                float angle = Angles[(shots + i) % Angles.Length];
                for (int step = 0; step < 21; step++)
                {
                    float distance = ((step + 1) / 2) * 0.5f;
                    float power = rangePower + (step % 2 == 1 ? distance : -distance);
                    turret.SetAim(angle, power);
                    var hit = trajectory.Trace(turret);
                    if (hit.collider == null || hit.normal.y < 0.5f) continue;
                    if (IsTarget(hit)) return new Vector2(turret.Angle, turret.Power);
                }
            }
            return new Vector2(55, rangePower);
        }

        // Misjudge the power a little, short or long, so the shell lands near the castle
        // instead of on it. Keep the first error the trace confirms is off target.
        private Vector2 Miss(Turret turret, Vector2 aim)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float error = Random.Range(0.8f, 2f) * (Random.value < 0.5f ? -1 : 1);
                turret.SetAim(aim.x, aim.y + error);
                if (!IsTarget(trajectory.Trace(turret))) return new Vector2(turret.Angle, turret.Power);
            }
            return aim; // Every error still hit, so take the hit.
        }

        private bool IsTarget(RaycastHit2D hit) =>
            hit.collider != null && (game.Phase == GamePhase.Mining
                ? game.Mountain.Owns(hit.collider)
                : hit.collider.GetComponentInParent<Turret>() == game.Turrets[0]);

        private void BuyUpgrade()
        {
            // One purchase per turn, using the same ore and prerequisites as a human.
            foreach (var upgrade in CastleUpgrades.Nodes)
                if (game.TryBuyCpuUpgrade(upgrade.Id)) return;
        }
    }
}
