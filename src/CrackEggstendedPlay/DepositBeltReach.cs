using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// The deposit machine picks buckets up with a small trigger box on the conveyor
    /// entrance (`DepositMachine.detectionTrigger`). The box is about 0.98 x 1.33 m
    /// (world), which makes the bucket have to be dropped almost on the belt. This
    /// widens that trigger horizontally by `[Deposit] BeltReachExtra` metres on each
    /// side, so the same magnetic pickup reaches slightly farther. Vertical reach is
    /// untouched, and 0 restores the vanilla behaviour exactly.
    /// </summary>
    internal static class DepositBeltReach
    {
        private static readonly FieldInfo TriggerField =
            AccessTools.Field(typeof(DepositMachine), "detectionTrigger");

        internal static void Apply(DepositMachine machine)
        {
            if (machine == null)
            {
                return;
            }
            float extra = EggstendedPlayPlugin.BeltReachExtra != null
                ? EggstendedPlayPlugin.BeltReachExtra.Value
                : 0f;
            if (extra <= 0f)
            {
                return;
            }

            MonoBehaviour trigger = TriggerField?.GetValue(machine) as MonoBehaviour;
            if (trigger == null || trigger.GetComponent<DepositBeltReachMarker>() != null)
            {
                return;
            }

            Collider[] colliders = trigger.GetComponentsInChildren<Collider>(true);
            int changed = 0;
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null || !collider.isTrigger)
                {
                    continue;
                }

                Vector3 scale = collider.transform.lossyScale;
                float sx = Mathf.Max(0.01f, Mathf.Abs(scale.x));
                float sz = Mathf.Max(0.01f, Mathf.Abs(scale.z));

                if (collider is BoxCollider box)
                {
                    // 2 * extra adds `extra` metres to each side of the box.
                    box.size += new Vector3(2f * extra / sx, 0f, 2f * extra / sz);
                    changed++;
                }
                else if (collider is SphereCollider sphere)
                {
                    sphere.radius += extra / Mathf.Max(sx, sz);
                    changed++;
                }
                else if (collider is CapsuleCollider capsule)
                {
                    capsule.radius += extra / Mathf.Max(sx, sz);
                    changed++;
                }
            }

            if (changed == 0)
            {
                EggstendedPlayPlugin.Log?.LogWarning(
                    "[Deposit] no resizable pickup trigger found; belt reach unchanged.");
                return;
            }

            // OnEnable runs again whenever the machine is re-enabled; the marker keeps
            // the box from growing a second time in the same scene instance.
            trigger.gameObject.AddComponent<DepositBeltReachMarker>();
            EggstendedPlayPlugin.Log?.LogInfo(
                "[Deposit] conveyor pickup reach +" + extra.ToString("0.##") +
                " m per side (" + changed + " trigger collider(s)).");
        }
    }

    /// <summary>Marks a pickup trigger that already received the reach extension.</summary>
    internal sealed class DepositBeltReachMarker : MonoBehaviour
    {
    }

    [HarmonyPatch(typeof(DepositMachine), "OnEnable")]
    internal static class DepositBeltReachPatch
    {
        [HarmonyPostfix]
        private static void Postfix(DepositMachine __instance)
        {
            DepositBeltReach.Apply(__instance);
        }
    }
}
