using UnityEngine;
using UnityEngine.InputSystem;

namespace RockAndHardPlace
{
    public sealed class InputReader : MonoBehaviour
    {
        [Tooltip("Defaults to the GameManager on this object.")]
        [SerializeField] private GameManager gameManager;

        [Header("Actions (from GameControls)")]
        [Tooltip("Arrow-key aim. The WASD aim action is loaded from the same action map.")]
        [SerializeField] private InputActionReference aim;
        [Tooltip("Hold to charge the power bar; release to fire.")]
        [SerializeField] private InputActionReference fire;
        [SerializeField] private InputActionReference upgrade;
        [SerializeField] private InputActionReference restart;
        private MatchMenu matchMenu;
        private InputAction wasdAim;

        private void Awake()
        {
            if (gameManager == null) gameManager = GetComponent<GameManager>();
            matchMenu = FindAnyObjectByType<MatchMenu>();
            wasdAim = aim?.action?.actionMap?.FindAction("WasdAim");
        }

        private void OnEnable() => SetActionsEnabled(true);
        private void OnDisable() => SetActionsEnabled(false);

        private void Update()
        {
            if (gameManager == null || !gameManager.AcceptsKeyboard) return;
            if (matchMenu != null && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                matchMenu.HandleEscape();
                return;
            }
            if (WasPressed(restart) && gameManager.Phase != GamePhase.Title &&
                (matchMenu == null || matchMenu.AllowsRestart))
            {
                gameManager.Restart();
                return;
            }
            if (matchMenu != null && WasPressed(upgrade))
            {
                matchMenu.ToggleUpgrades();
                return;
            }
            if (matchMenu != null && matchMenu.IsOpen)
            {
                gameManager.CancelCharge(); // e.g. U opened the upgrade tree mid-charge
                return;
            }
            if (!gameManager.CanHumanAct) return;
            gameManager.Aim(ReadAxis(wasdAim, aim?.action));
            if (WasPressed(upgrade)) gameManager.TryBuyUpgrade();

            var fireAction = fire?.action;
            if (fireAction == null) return;
            // Checking "still held" rather than "released this frame" means a release can't be missed.
            if (gameManager.IsCharging)
            {
                if (fireAction.IsPressed()) gameManager.UpdateCharge(Time.deltaTime);
                else gameManager.ReleaseCharge();
            }
            else if (fireAction.WasPressedThisFrame()) gameManager.BeginCharge();
        }

        private float ReadAxis(InputAction wasd, InputAction arrows)
        {
            float keyboard = wasd?.ReadValue<float>() ?? 0;
            float arrowKeys = arrows?.ReadValue<float>() ?? 0;
            if (gameManager.Mode == MatchMode.SinglePlayer) return keyboard != 0 ? keyboard : arrowKeys;
            return gameManager.CurrentIndex == 0 && wasd != null ? keyboard : arrowKeys;
        }

        private static bool WasPressed(InputActionReference reference) =>
            reference != null && reference.action.WasPressedThisFrame();

        private void SetActionsEnabled(bool on)
        {
            foreach (var action in new[] { aim?.action, wasdAim, fire?.action, upgrade?.action, restart?.action })
            {
                if (action == null) continue;
                if (on) action.Enable();
                else action.Disable();
            }
        }
    }
}
