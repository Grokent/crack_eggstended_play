using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// The deposit machine picks buckets up with a small trigger box on the conveyor
    /// entrance (`DepositMachine.detectionTrigger`). The box is about 0.98 x 1.33 m
    /// (world), which makes the bucket have to be dropped almost on the belt. This
    /// widens that trigger horizontally by `[Deposit] BeltReachExtra` metres on each
    /// side and adds a short-radius server scan so the magnetic pull is uniform in every
    /// horizontal direction. Vertical reach is untouched, and 0 restores the vanilla
    /// trigger size.
    ///
    /// It also grants a configurable pickup grace period after the player's badge is
    /// pulled from the reader, so a bucket already on its way to the belt is not stranded.
    /// Both behaviours are enabled by default under [Deposit].
    /// </summary>
    internal static class DepositBeltReach
    {
        private const float DefaultBadgeGraceSeconds = 30f;

        private static readonly FieldInfo TriggerField =
            AccessTools.Field(typeof(DepositMachine), "detectionTrigger");

        private static readonly FieldInfo BadgeReaderField =
            AccessTools.Field(typeof(DepositMachine), "badgeReader");

        private static readonly Dictionary<int, float> GraceUntil = new Dictionary<int, float>();
        private static readonly Dictionary<int, bool> LastBadge = new Dictionary<int, bool>();

        internal static void Apply(DepositMachine machine)
        {
            if (machine == null)
            {
                return;
            }
            if (EggstendedPlayPlugin.BeltPickupEnabled != null &&
                !EggstendedPlayPlugin.BeltPickupEnabled.Value)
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
            if (trigger.GetComponent<DepositBeltMagnet>() == null)
            {
                trigger.gameObject.AddComponent<DepositBeltMagnet>();
            }
            EggstendedPlayPlugin.Log?.LogInfo(
                "[Deposit] conveyor pickup reach +" + extra.ToString("0.##") +
                " m per side (" + changed + " trigger collider(s)).");
        }

        internal static void OnBadgeChanged(DepositMachine machine)
        {
            if (machine == null)
            {
                return;
            }
            int id = machine.GetInstanceID();
            bool hasBadge = HasBadge(machine);
            bool hadBadge = LastBadge.TryGetValue(id, out bool previous) && previous;
            LastBadge[id] = hasBadge;
            if (hasBadge)
            {
                GraceUntil.Remove(id);
                return;
            }
            float grace = GraceSeconds();
            if (hadBadge && grace > 0f)
            {
                GraceUntil[id] = Time.time + grace;
                EggstendedPlayPlugin.Log?.LogInfo(
                    "[Deposit] badge removed; pickup remains active for " +
                    grace.ToString("0") + " s.");
            }
        }

        internal static bool HasBadge(DepositMachine machine)
        {
            BadgeReader reader = BadgeReaderField?.GetValue(machine) as BadgeReader;
            return reader != null && reader.HasBadgeAuthoritative;
        }

        private static float GraceSeconds()
        {
            return EggstendedPlayPlugin.BadgeGraceSeconds != null
                ? Mathf.Max(0f, EggstendedPlayPlugin.BadgeGraceSeconds.Value)
                : DefaultBadgeGraceSeconds;
        }

        internal static bool BadgeGraceActive(DepositMachine machine)
        {
            if (machine == null || GraceSeconds() <= 0f)
            {
                return false;
            }
            int id = machine.GetInstanceID();
            if (!GraceUntil.TryGetValue(id, out float until))
            {
                return false;
            }
            if (Time.time < until)
            {
                return true;
            }
            GraceUntil.Remove(id);
            return false;
        }
    }

    /// <summary>Marks a pickup trigger that already received the reach extension.</summary>
    internal sealed class DepositBeltReachMarker : MonoBehaviour
    {
    }

    /// <summary>
    /// Server-side sphere scan around the enlarged pickup box. The box itself is
    /// symmetric, but its placement can leave one side against the machine body or a
    /// wall; the sphere makes the pickup reach uniform in every horizontal direction.
    /// </summary>
    internal sealed class DepositBeltMagnet : MonoBehaviour
    {
        private static readonly Collider[] Hits = new Collider[32];
        private static MethodInfo _handleTrigger;

        private DepositMachine _machine;
        private Collider _trigger;
        private float _nextScan;

        private void Awake()
        {
            _machine = GetComponentInParent<DepositMachine>();
            _trigger = GetComponent<Collider>();
            _handleTrigger = AccessTools.Method(typeof(DepositMachine), "HandleTriggerEnter");
        }

        private void Update()
        {
            if (!NetworkServer.active || _machine == null || _trigger == null ||
                _handleTrigger == null || Time.time < _nextScan)
            {
                return;
            }
            _nextScan = Time.time + 0.1f;

            Bounds bounds = _trigger.bounds;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + 0.1f;
            int count = Physics.OverlapSphereNonAlloc(
                bounds.center,
                radius,
                Hits,
                ~0,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider hit = Hits[i];
                if (hit == null)
                {
                    continue;
                }
                HeldItem item = hit.GetComponentInParent<HeldItem>();
                if (!(item is IDepositable))
                {
                    continue;
                }
                bool previous = DepositMachine.AcceptWithoutBadge;
                if (!DepositBeltReach.HasBadge(_machine) &&
                    DepositBeltReach.BadgeGraceActive(_machine))
                {
                    DepositMachine.AcceptWithoutBadge = true;
                }
                try
                {
                    _handleTrigger.Invoke(_machine, new object[] { hit });
                }
                finally
                {
                    DepositMachine.AcceptWithoutBadge = previous;
                }
            }
        }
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

    [HarmonyPatch(typeof(DepositMachine), "ServerOnBadgeChanged")]
    internal static class DepositBadgeGracePatch
    {
        [HarmonyPostfix]
        private static void Postfix(DepositMachine __instance)
        {
            DepositBeltReach.OnBadgeChanged(__instance);
        }
    }

    [HarmonyPatch(typeof(DepositMachine), "HandleTriggerEnter")]
    internal static class DepositBadgeGraceTriggerPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(DepositMachine __instance, out bool __state)
        {
            __state = DepositMachine.AcceptWithoutBadge;
            if (NetworkServer.active && __instance != null &&
                DepositBeltReach.BadgeGraceActive(__instance) &&
                !DepositBeltReach.HasBadge(__instance))
            {
                // The original check reads this static flag; hold it only for this call.
                DepositMachine.AcceptWithoutBadge = true;
            }
            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(bool __state)
        {
            DepositMachine.AcceptWithoutBadge = __state;
        }
    }
}
