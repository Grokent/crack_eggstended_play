using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Holds world-event scheduling while the claw is placing the egg. PizzaPartyEvent
    /// is a day event: it is planned at the wake minute and begins on the same frame the
    /// hatch starts the replacement delivery. It uses the same EggClawIntro, so its hat
    /// delivery would cancel the egg drop and leave the egg stranded at the claw's start
    /// height. The lock is set on EggClawIntro.Play and cleared when that same delivery
    /// finishes; a timeout covers a cancelled or missing animation.
    /// </summary>
    internal static class EggDeliveryLock
    {
        // Generous ceiling: the full story delivery is roughly 20 s, including the
        // retract. A cancelled animation must never leave events paused forever.
        private const float MaxSeconds = 120f;

        private static int _generation;

        internal static bool Active { get; private set; }

        internal static void Begin(string reason)
        {
            bool wasActive = Active;
            Active = true;
            int generation = ++_generation;
            if (EggstendedPlayPlugin.Instance != null)
            {
                EggstendedPlayPlugin.Instance.StartCoroutine(ClearAfter(generation, MaxSeconds));
            }
            if (!wasActive)
            {
                EggstendedPlayPlugin.Log?.LogInfo($"[Egg] delivery interlock engaged ({reason}); world events held.");
            }
        }

        internal static void Release(string reason)
        {
            if (!Active)
            {
                return;
            }
            Active = false;
            _generation++;
            EggstendedPlayPlugin.Log?.LogInfo($"[Egg] delivery interlock released ({reason}).");
        }

        internal static void ResetForScene()
        {
            Active = false;
            _generation++;
        }

        private static IEnumerator ClearAfter(int generation, float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (!Active || generation != _generation)
            {
                yield break;
            }
            Active = false;
            _generation++;
            EggstendedPlayPlugin.Log?.LogWarning(
                $"[Egg] delivery interlock timed out after {seconds:0} s; world events resumed.");
        }
    }

    [HarmonyPatch(typeof(EventDirector), "Update")]
    internal static class EventDirectorUpdateDuringDeliveryPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            // Server-side scheduling and ticking only. Holding Update leaves the day
            // plan intact, so a due day event starts immediately after the egg settles
            // instead of being dropped or rescheduled.
            return !EggDeliveryLock.Active;
        }
    }

    [HarmonyPatch(typeof(EggClawIntro), "PlayHatDelivery")]
    internal static class EggClawIntroHatDeliveryPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            if (!EggDeliveryLock.Active)
            {
                return true;
            }
            EggstendedPlayPlugin.Log?.LogWarning(
                "[Egg] suppressed the party hat delivery while the egg is being placed.");
            return false;
        }
    }

    [HarmonyPatch(typeof(EggClawIntro), "Finish")]
    internal static class EggClawIntroFinishPatch
    {
        [HarmonyPostfix]
        private static void Postfix(EggClawIntro __instance)
        {
            if (__instance == null)
            {
                return;
            }
            Transform cargo = AccessTools.Field(typeof(EggClawIntro), "_cargo")?.GetValue(__instance) as Transform;
            Transform egg = AccessTools.Field(typeof(EggClawIntro), "_eggRoot")?.GetValue(__instance) as Transform;
            if (egg != null && cargo == egg)
            {
                // A hat delivery that somehow started must not clear an egg lock.
                EggDeliveryLock.Release("egg delivery finished");
            }
        }
    }
}
