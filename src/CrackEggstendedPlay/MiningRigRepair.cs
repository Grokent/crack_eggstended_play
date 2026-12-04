using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Story-rig wear and repair. The condition rides HeldItem's networked durability,
    /// and a broken rig stops digging until a wrench repairs it. The component is a
    /// plain MonoBehaviour, added to the rig prefab, so Mirror never has to deal with
    /// a runtime NetworkBehaviour.
    /// </summary>
    internal sealed class MiningRigRepair : MonoBehaviour
    {
        private MiningRig _rig;
        private float _wear;
        private bool _broken;
        private bool _synced;
        private bool _waypointShown;
        private string _waypointKey;


        private static float ServiceSeconds =>
            Mathf.Max(30f, EggstendedPlayPlugin.RigRepairSeconds != null
                ? EggstendedPlayPlugin.RigRepairSeconds.Value
                : 600f);

        internal MiningRig Rig => _rig;

        internal bool NeedsRepair
        {
            get
            {
                if (_rig == null)
                {
                    return false;
                }
                int max = _rig.MaxDurability;
                if (max <= 0)
                {
                    return _broken;
                }
                if (_rig.Durability <= 0)
                {
                    return true;
                }
                // Mirror BotBreakdown: small wear is not a repair job. Without this the
                // first tick of work after a full repair made the rig repairable again
                // immediately, so the wrench kept being spent on it.
                if (_synced)
                {
                    return _wear > 0.03f * ServiceSeconds;
                }
                return _rig.Durability < max - Mathf.CeilToInt(0.03f * max);
            }
        }

        internal float Condition01 => 1f - Mathf.Clamp01(_wear / ServiceSeconds);

        private void Awake()
        {
            _rig = GetComponent<MiningRig>();
        }

        private void OnDestroy()
        {
            ClearWaypoint();
        }

        private void Update()
        {
            if (!StoryMiningRig.Active || _rig == null)
            {
                return;
            }
            if (NetworkServer.active)
            {
                TickServer();
            }
            if (NetworkClient.active)
            {
                UpdateWaypoint();
            }
        }

        internal void SyncFromDurability()
        {
            if (_rig == null)
            {
                return;
            }
            int max = _rig.MaxDurability;
            float condition = max > 0 ? Mathf.Clamp01((float)_rig.Durability / max) : 1f;
            _wear = (1f - condition) * ServiceSeconds;
            _broken = _rig.Durability <= 0;
            _synced = true;
        }

        private void TickServer()
        {
            if (SaveManager.LoadInProgress)
            {
                return;
            }
            if (!_synced)
            {
                SyncFromDurability();
            }
            if (!_rig.IsPlanted)
            {
                return;
            }
            if (_broken || _rig.IsBroken)
            {
                EnsureBroken();
                return;
            }
            if (_rig.IsDone || !IncrementalScene.WorkStarted || BreakManager.IsChill)
            {
                return;
            }

            _wear += Time.deltaTime;
            int max = _rig.MaxDurability;
            if (max > 0)
            {
                int durability = Mathf.Clamp(
                    Mathf.RoundToInt((1f - Mathf.Clamp01(_wear / ServiceSeconds)) * max),
                    1,
                    max);
                if (durability != _rig.Network_durability)
                {
                    _rig.Network_durability = durability;
                }
            }
            if (_wear >= ServiceSeconds)
            {
                BreakDown();
            }
        }

        private void BreakDown()
        {
            _wear = ServiceSeconds;
            _broken = true;
            if (_rig.MaxDurability > 0)
            {
                _rig.Network_durability = 0;
            }
            if (!_rig.IsDone)
            {
                _rig.Network_done = true;
            }
            EggstendedPlayPlugin.Log?.LogInfo(
                "[Rig] " + _rig.name + " broke down; wrench it to repair.");
        }

        private void EnsureBroken()
        {
            if (_broken)
            {
                return;
            }
            _broken = true;
            _wear = ServiceSeconds;
            if (!_rig.IsDone)
            {
                _rig.Network_done = true;
            }
        }

        internal bool ServerRepair(float condition01)
        {
            if (!NetworkServer.active || _rig == null)
            {
                return false;
            }
            if (!_synced)
            {
                SyncFromDurability();
            }
            if (!NeedsRepair)
            {
                return false;
            }

            _wear = Mathf.Max(0f, _wear - Mathf.Max(0.01f, condition01) * ServiceSeconds);

            int max = _rig.MaxDurability;
            // Keep durability at zero while a broken rig is only partly repaired. That
            // keeps IsBroken true for clients, so the sticky repair waypoint does not
            // vanish after the first of the wrench's four hits. A rig that was merely
            // worn can show its partial top-up normally.
            if (_wear > 0f)
            {
                if (!_broken && max > 0)
                {
                    _rig.Network_durability = Mathf.Clamp(
                        Mathf.RoundToInt((1f - _wear / ServiceSeconds) * max), 1, max);
                }
                return false;
            }

            _wear = 0f;
            if (max > 0)
            {
                _rig.Network_durability = max;
            }
            bool wasBroken = _broken;
            _broken = false;
            if (wasBroken)
            {
                _rig.Network_done = false;
                EggstendedPlayPlugin.Log?.LogInfo("[Rig] " + _rig.name + " repaired and working again.");
            }
            ClearWaypoint();
            return true;
        }

        private void UpdateWaypoint()
        {
            if (HudWaypoints.instance == null)
            {
                return;
            }
            bool broken = _rig.IsBroken;
            if (broken && !_waypointShown)
            {
                _waypointKey = "rig_repair_" + _rig.netId;
                HudWaypoints.Show(
                    _waypointKey,
                    _rig.transform,
                    3f,
                    new Color(1f, 0.35f, 0.2f),
                    sticky: true);
                _waypointShown = true;
            }
            else if (!broken && _waypointShown)
            {
                ClearWaypoint();
            }
        }

        private void ClearWaypoint()
        {
            if (_waypointShown && !string.IsNullOrEmpty(_waypointKey))
            {
                HudWaypoints.Clear(_waypointKey);
            }
            _waypointShown = false;
        }
    }

    /// <summary>World-info and item-info condition row for story rigs.</summary>
    internal static class MiningRigInfo
    {
        internal static void AddCondition(HeldItem item, List<ItemAttribute> list)
        {
            if (!StoryMiningRig.Active || !(item is MiningRig rig) || list == null)
            {
                return;
            }
            // Condition is the public stat for a rig; the durability/max row is an
            // implementation detail and should not be shown next to it.
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].labelKey == "Attr_Durability")
                {
                    list.RemoveAt(i);
                }
            }
            int max = rig.MaxDurability;
            float condition = max > 0 ? Mathf.Clamp01((float)rig.Durability / max) : 1f;
            list.Add(ItemAttribute.Meter(
                "Attr_Condition",
                condition,
                LocalizedFormat.Percent(Mathf.RoundToInt(condition * 100f))));

            MiningRigRepair repair = rig.GetComponent<MiningRigRepair>();
            if (repair != null && repair.NeedsRepair)
            {
                list.Add(ItemAttribute.Plain(LocalizationManager.Get("Bot_Broken_UseWrench")));
            }
        }
    }

    [HarmonyPatch(typeof(HeldItem), "GetInfoAttributes")]
    internal static class MiningRigWorldInfoPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HeldItem __instance, List<ItemAttribute> list)
        {
            MiningRigInfo.AddCondition(__instance, list);
        }
    }

    [HarmonyPatch(typeof(HeldItem), "GetItemAttributes")]
    internal static class MiningRigItemInfoPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HeldItem __instance, List<ItemAttribute> list)
        {
            MiningRigInfo.AddCondition(__instance, list);
        }
    }

    [HarmonyPatch(typeof(HeldItem), "get_ShowsDurability")]
    internal static class MiningRigHideDurabilityPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(HeldItem __instance, ref bool __result)
        {
            if (StoryMiningRig.Active && __instance is MiningRig)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(HeldItem), "get_InfoAnchor")]
    internal static class MiningRigInfoAnchorPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(HeldItem __instance, ref Transform __result)
        {
            if (StoryMiningRig.Active && __instance is MiningRig rig)
            {
                __result = StoryMiningRig.GetInfoAnchor(rig);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Wrench), "WouldAffect")]
    internal static class WrenchRigWouldAffectPatch
    {
        [HarmonyPostfix]
        private static void Postfix(RaycastHit hit, ref bool __result)
        {
            if (__result || !StoryMiningRig.Active || hit.collider == null)
            {
                return;
            }
            MiningRigRepair repair = hit.collider.GetComponentInParent<MiningRigRepair>();
            if (repair != null && repair.NeedsRepair)
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(Wrench), "OnSwingHit")]
    internal static class WrenchRigOnSwingHitPatch
    {
        private static readonly MethodInfo CmdRepairHit =
            AccessTools.Method(typeof(Wrench), "CmdRepairHit");

        [HarmonyPrefix]
        private static bool Prefix(Wrench __instance, RaycastHit hit, ref SwingOutcome __result)
        {
            if (!StoryMiningRig.Active || hit.collider == null)
            {
                return true;
            }
            MiningRigRepair repair = hit.collider.GetComponentInParent<MiningRigRepair>();
            if (repair == null || !repair.NeedsRepair)
            {
                return true;
            }
            if (CmdRepairHit != null && repair.Rig != null)
            {
                CmdRepairHit.Invoke(__instance, new object[]
                {
                    repair.Rig.netIdentity, hit.point, null
                });
            }
            __result = SwingOutcome.Effective;
            return false;
        }
    }

    [HarmonyPatch(typeof(Wrench), "UserCode_CmdRepairHit__NetworkIdentity__Vector3__NetworkConnectionToClient")]
    internal static class WrenchRigCmdRepairHitPatch
    {
        private static readonly FieldInfo ConditionPerHit =
            AccessTools.Field(typeof(Wrench), "conditionPerHit");

        private static readonly MethodInfo Feedback =
            AccessTools.Method(typeof(Wrench), "RpcRepairFeedback");

        [HarmonyPrefix]
        private static bool Prefix(
            Wrench __instance,
            NetworkIdentity target,
            Vector3 hitPoint,
            NetworkConnectionToClient sender)
        {
            if (!StoryMiningRig.Active || target == null)
            {
                return true;
            }
            MiningRigRepair repair = target.GetComponent<MiningRigRepair>();
            if (repair == null)
            {
                return true;
            }
            if (!repair.NeedsRepair)
            {
                return false;
            }

            float perHit = ConditionPerHit != null ? (float)ConditionPerHit.GetValue(__instance) : 0.25f;
            bool finished = repair.ServerRepair(perHit);
            if (finished)
            {
                ShiftSummaryManager.instance?.ServerReportWork(sender, WorkCategory.RepairBot, 1f);
                Achievements.ServerAddStat(sender, "BOTS_REPAIRED", 1);
            }
            Feedback?.Invoke(__instance, new object[]
            {
                target, finished, repair.Condition01, hitPoint
            });
            return false;
        }
    }
}
