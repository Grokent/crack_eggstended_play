using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Watches the story credits. It finishes when the ending menu appears, or when
    /// Space / gamepad South is held. The host then starts the overtime reset.
    /// </summary>
    internal sealed class CreditsWatcher : MonoBehaviour
    {
        private GameEndUI _ui;
        private float _startedAt;
        private float _held;
        private bool _done;
        private bool _loggedVisible;
        private float _waitingSince;

        internal void Init(GameEndUI ui)
        {
            _ui = ui;
            _startedAt = Time.unscaledTime;
            _held = 0f;
            _done = false;
            _loggedVisible = false;
            _waitingSince = 0f;
        }

        private void Update()
        {
            if (_done || _ui == null)
            {
                return;
            }

            if (Time.unscaledTime < _startedAt + 0.75f)
            {
                return;
            }

            // The cooked ending starts GameEndUI.Play at the same time as the aerial
            // cutscene, so never reset until the reset routine has waited it out.
            // The skip itself is allowed as soon as the credits are actually visible.

            // The credits sequence waits (8 s for Cooked, 3 s for Escaped) after
            // Play() before it fades the content in. Do not skip an invisible roll.
            if (!EndUi.ContentActive(_ui))
            {
                if (_waitingSince <= 0f)
                {
                    _waitingSince = Time.unscaledTime;
                }
                else if (Time.unscaledTime - _waitingSince > 10f)
                {
                    EggstendedPlayPlugin.Log?.LogInfo("[Overtime] still waiting for the credits content to become active.");
                    _waitingSince = Time.unscaledTime;
                }
                _held = 0f;
                return;
            }
            if (!_loggedVisible)
            {
                _loggedVisible = true;
                EndUi.SetSkipPromptActive(_ui, true);
                EggstendedPlayPlugin.Log?.LogInfo("[Overtime] credits content is visible; skip is armed.");
            }

            CanvasGroup menu = EndUi.Menu(_ui);
            if (menu != null && menu.gameObject.activeInHierarchy && (menu.blocksRaycasts || menu.alpha > 0.99f))
            {
                Finish("ending menu");
                return;
            }

            bool held = false;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.isPressed)
            {
                held = true;
            }
            Gamepad gamepad = Gamepad.current;
            if (gamepad != null && gamepad.buttonSouth.isPressed)
            {
                held = true;
            }

            if (held)
            {
                _held += Time.unscaledDeltaTime;
                if (_held >= EggstendedPlayPlugin.CreditsSkipHoldSeconds.Value)
                {
                    Skip();
                }
            }
            else
            {
                _held = 0f;
            }
        }

        private void Skip()
        {
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] credits skipped by the local player.");
            // An explicit skip should cut the aerial shot too; it was the player's call.
            EndUi.StopCinematics();
            EndUi.HideCompletely(_ui);
            Finish("skipped");
        }

        private void Finish(string why)
        {
            if (_done)
            {
                return;
            }
            _done = true;
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] credits finished (" + why + ").");
            EndUi.DisableMenu(_ui);
            EndUi.ShowBlackout();
            EndUi.CloseEyes();

            if (NetworkServer.active)
            {
                OvertimeFlow.ServerCreditsDone();
            }

            Destroy(this);
        }
    }
}
