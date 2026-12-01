using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrackEggstendedPlay
{
    /// <summary>Safe access to the one-shot story credits UI so overtime can reuse it.</summary>
    internal static class EndUi
    {
        private static readonly Dictionary<GameEndUI, Vector2> RollRest = new Dictionary<GameEndUI, Vector2>();
        private static readonly HashSet<GameEndUI> Captured = new HashSet<GameEndUI>();
        private static GameObject _blackout;

        internal static CanvasGroup Menu(GameEndUI ui)
        {
            return Field<CanvasGroup>(ui, "menu");
        }

        internal static bool ContentActive(GameEndUI ui)
        {
            GameObject content = Field<GameObject>(ui, "content");
            return content != null && content.activeInHierarchy;
        }

        internal static void EnsureSkipPrompt(GameEndUI ui)
        {
            if (ui == null)
            {
                return;
            }

            Transform existing = FindSkipPrompt(ui);
            if (existing != null)
            {
                existing.name = "EggstendedSkipPrompt_Old";
                UnityEngine.Object.Destroy(existing.gameObject);
            }

            TMP_Text source = Field<TMP_Text>(ui, "speedrunText") ?? Field<TMP_Text>(ui, "endingLabel");
            GameObject prompt = new GameObject("EggstendedSkipPrompt", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(Canvas));
            RectTransform rect = (RectTransform)prompt.transform;
            rect.SetParent(ui.transform, false);
            PlacePrompt(rect);
            Canvas canvas = prompt.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 30000;
            prompt.transform.SetAsLastSibling();

            TextMeshProUGUI text = prompt.GetComponent<TextMeshProUGUI>();
            if (source != null)
            {
                text.font = source.font;
            }
            text.text = "HOLD SPACE TO SKIP";
            text.fontSize = 20f;
            text.color = new Color(1f, 1f, 1f, 0.72f);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            prompt.SetActive(false);
            EggstendedPlayPlugin.Verbose("[Overtime] skip prompt added to the credits.");
        }

        internal static void SetSkipPromptActive(GameEndUI ui, bool active)
        {
            Transform prompt = FindSkipPrompt(ui);
            if (prompt != null)
            {
                prompt.gameObject.SetActive(active);
                if (active)
                {
                    prompt.SetAsLastSibling();
                }
            }
        }

        private static Transform FindSkipPrompt(GameEndUI ui)
        {
            if (ui == null)
            {
                return null;
            }
            Transform[] all = ui.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "EggstendedSkipPrompt")
                {
                    return all[i];
                }
            }
            return null;
        }

        private static void PlacePrompt(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 36f);
            rect.sizeDelta = new Vector2(700f, 40f);
        }

        internal static void CaptureRoll(GameEndUI ui)
        {
            if (ui == null || Captured.Contains(ui))
            {
                return;
            }
            RectTransform roll = Field<RectTransform>(ui, "roll");
            if (roll != null)
            {
                RollRest[ui] = roll.anchoredPosition;
            }
            Captured.Add(ui);
        }

        internal static void DisableMenu(GameEndUI ui)
        {
            CanvasGroup menu = Menu(ui);
            if (menu != null)
            {
                menu.blocksRaycasts = false;
                menu.interactable = false;
            }
        }

        internal static void HideCompletely(GameEndUI ui)
        {
            if (ui == null)
            {
                return;
            }
            ui.StopAllCoroutines();
            SetSkipPromptActive(ui, false);

            GameObject content = Field<GameObject>(ui, "content");
            if (content != null)
            {
                content.SetActive(false);
            }

            CanvasGroup group = Field<CanvasGroup>(ui, "group");
            if (group != null)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
                group.interactable = false;
            }

            CanvasGroup menu = Field<CanvasGroup>(ui, "menu");
            if (menu != null)
            {
                menu.alpha = 0f;
                menu.blocksRaycasts = false;
                menu.interactable = false;
                menu.gameObject.SetActive(false);
            }

            RectTransform roll = Field<RectTransform>(ui, "roll");
            if (roll != null)
            {
                roll.gameObject.SetActive(false);
            }

            CanvasGroup timelapsePanel = Field<CanvasGroup>(ui, "timelapsePanel");
            if (timelapsePanel != null)
            {
                timelapsePanel.alpha = 0f;
                timelapsePanel.blocksRaycasts = false;
                timelapsePanel.gameObject.SetActive(false);
            }
        }

        internal static void ResetForNextRun(GameEndUI ui)
        {
            if (ui == null)
            {
                return;
            }

            HideCompletely(ui);

            // Remove the stat rows built for the previous ending; BuildStatRows appends.
            Transform statsParent = Field<Transform>(ui, "statsParent");
            if (statsParent != null)
            {
                for (int i = statsParent.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.Destroy(statsParent.GetChild(i).gameObject);
                }
            }

            RectTransform roll = Field<RectTransform>(ui, "roll");
            if (roll != null && RollRest.TryGetValue(ui, out Vector2 rest))
            {
                roll.anchoredPosition = rest;
            }

            CanvasGroup rollGroup = Field<CanvasGroup>(ui, "_rollGroup");
            if (rollGroup != null)
            {
                rollGroup.alpha = 0f;
            }

            SetField(ui, "_playing", false);
            SetField(ui, "_timelapseStarted", false);
            SetField(ui, "_timelapseDone", false);
            SetField(ui, "_newBest", false);
            SetField(ui, "_rank", 0);
            SetField(ui, "_names", null);
            SetField(ui, "_values", null);

            FieldInfo rankState = AccessTools.Field(typeof(GameEndUI), "_rankState");
            if (rankState != null)
            {
                rankState.SetValue(ui, Enum.ToObject(rankState.FieldType, 0));
            }
        }

        internal static void Wake()
        {
            GameEndUI ui = UnityEngine.Object.FindAnyObjectByType<GameEndUI>();
            if (ui != null)
            {
                ResetForNextRun(ui);
            }

            GameMenu menu = UnityEngine.Object.FindAnyObjectByType<GameMenu>();
            if (menu != null && menu.IsOpen)
            {
                menu.Close();
            }

            Player local = Player.Local;
            if (local != null)
            {
                // Let the game's own wake routine run first; force it only if it stalls.
                EggstendedPlayPlugin.Instance.StartCoroutine(EnsureAwakeFallback(local));
            }
            else if (EggstendedPlayPlugin.Instance != null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Overtime] no local Player yet; retrying wake.");
                EggstendedPlayPlugin.Instance.StartCoroutine(WakeWhenPlayerExists());
            }

            // If the reset raced a cinematic, the override camera would keep flying.
            StopCinematics();
            // The ending track loops under the credits; fade it out before waking.
            StopEndingMusic();
            // A skipped cooked cutscene never reaches ClearPassOut, so clear its gas.
            BreakManager.instance?.EndGasVisual();
            // The cooked ending closes every opened lab gateway; put the open ones back.
            ReopenLabGateways();
            // Rebuild the exit gate / oven / dispatch box visuals for the next ending.
            EndingProps.ResetClients();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            EyelidUI lids = EyelidUI.Instance;
            if (lids != null)
            {
                lids.Open(1.5f);
            }
            if (EggstendedPlayPlugin.Instance != null)
            {
                EggstendedPlayPlugin.Instance.StartCoroutine(HideBlackoutAfter(1.2f));
            }
        }

        private static IEnumerator EnsureAwakeFallback(Player local)
        {
            FieldInfo asleep = AccessTools.Field(typeof(Player), "_asleepStanding");
            for (int i = 0; i < 180; i++)
            {
                yield return null;
                Player current = Player.Local ?? local;
                if (current == null)
                {
                    continue;
                }
                bool standingAsleep = asleep != null && (bool)asleep.GetValue(current);
                if (!current.IsAsleep && !standingAsleep && !current.IsRagdolled)
                {
                    current.RestoreGameplayInput();
                    yield break;
                }
            }

            Player fallback = Player.Local ?? local;
            if (fallback == null)
            {
                yield break;
            }
            EggstendedPlayPlugin.Log?.LogWarning("[Overtime] wake routine did not clear; forcing the local player awake.");
            asleep?.SetValue(fallback, false);
            if (fallback.IsRagdolled)
            {
                fallback.RecoverFromLocalRagdoll();
            }
            fallback.RestoreGameplayInput();
        }

        private static void StopEndingMusic()
        {
            MusicDirector director = MusicDirector.Instance;
            if (director == null)
            {
                return;
            }
            MethodInfo enterSleep = AccessTools.Method(typeof(MusicDirector), "EnterSleep");
            if (enterSleep != null)
            {
                enterSleep.Invoke(director, null);
                EggstendedPlayPlugin.Verbose("[Overtime] ending music faded out.");
            }
        }

        private static IEnumerator WakeWhenPlayerExists()
        {
            for (int i = 0; i < 300; i++)
            {
                yield return null;
                Player local = Player.Local;
                if (local != null)
                {
                    EggstendedPlayPlugin.Instance.StartCoroutine(EnsureAwakeFallback(local));
                    yield break;
                }
            }
            EggstendedPlayPlugin.Log?.LogError("[Overtime] local Player never appeared; input may still be disabled.");
        }

        internal static void CloseEyes()
        {
            EyelidUI lids = EyelidUI.Instance;
            if (lids != null)
            {
                lids.Close(1f);
            }
        }

        internal static void ShowBlackout()
        {
            if (_blackout == null)
            {
                _blackout = new GameObject("EggstendedBlackout", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                UnityEngine.Object.DontDestroyOnLoad(_blackout);
                Canvas canvas = _blackout.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30000;

                GameObject imageObject = new GameObject("Black", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                imageObject.transform.SetParent(_blackout.transform, false);
                RectTransform rect = (RectTransform)imageObject.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                Image image = imageObject.GetComponent<Image>();
                image.color = Color.black;
                image.raycastTarget = true;
            }
            _blackout.SetActive(true);

            Player local = Player.Local;
            if (local != null && local.IsInputReady)
            {
                local.GameplayInput.Disable();
            }
        }

        internal static void HideBlackout()
        {
            if (_blackout != null)
            {
                _blackout.SetActive(false);
            }
        }

        internal static void ResetBlackout()
        {
            if (_blackout != null)
            {
                UnityEngine.Object.Destroy(_blackout);
                _blackout = null;
            }
        }

        private static IEnumerator HideBlackoutAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            HideBlackout();
        }

        internal static void ReopenLabGateways()
        {
            LabGateway[] gateways = UnityEngine.Object.FindObjectsByType<LabGateway>(FindObjectsSortMode.None);
            for (int i = 0; i < gateways.Length; i++)
            {
                LabGateway gateway = gateways[i];
                if (gateway != null && gateway.HasOpened)
                {
                    gateway.Open();
                }
            }
        }

        internal static void StopCinematics()
        {
            CinematicSequence[] running = UnityEngine.Object.FindObjectsByType<CinematicSequence>(FindObjectsSortMode.None);
            for (int i = 0; i < running.Length; i++)
            {
                if (running[i] != null && running[i].IsPlaying)
                {
                    running[i].Stop();
                }
            }
        }

        private static T Field<T>(GameEndUI ui, string name) where T : class
        {
            if (ui == null)
            {
                return null;
            }
            FieldInfo field = AccessTools.Field(typeof(GameEndUI), name);
            if (field == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning($"[Overtime] GameEndUI field '{name}' not found.");
                return null;
            }
            return field.GetValue(ui) as T;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = AccessTools.Field(target.GetType(), name);
            if (field == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning($"[Overtime] field '{name}' not found on {target.GetType().Name}.");
                return;
            }
            field.SetValue(target, value);
        }
    }
}
