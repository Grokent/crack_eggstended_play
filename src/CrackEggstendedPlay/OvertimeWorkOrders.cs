using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Two overtime work orders: deposit 100 egg shells, then deposit 100 tissue.
    /// Completing the tissue order unlocks the OVERTIME shop catalog. Progress is
    /// measured in deposited resource units, not bucket count.
    /// </summary>
    internal static class OvertimeWorkOrders
    {
        internal const string ShellKey = "WorkOrder_OvertimeShells";
        internal const string TissueKey = "WorkOrder_OvertimeTissue";
        private const int Target = 100;

        private static WorkOrderStep _shellStep;
        private static WorkOrderStep _tissueStep;
        private static bool _active;
        private static bool _installed;
        private static ResourceType _lastResource;
        private static int _lastUnits;

        internal static void InstallForScene()
        {
            _installed = false;
            _shellStep = null;
            _tissueStep = null;
            _active = false;

            if (!ShopOvertimeCatalog.Enabled)
            {
                return;
            }

            DailyTaskManager manager = DailyTaskManager.instance;
            if (manager == null)
            {
                return;
            }

            WorkOrderTrack track = FindTrack(manager);
            if (track == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[WorkOrder] no Tasks track found; overtime orders not installed.");
                return;
            }

            WorkOrderStep[] steps = track.steps ?? Array.Empty<WorkOrderStep>();
            _shellStep = Find(steps, ShellKey);
            _tissueStep = Find(steps, TissueKey);
            bool changed = false;
            if (_shellStep == null)
            {
                _shellStep = Make(ShellKey, ResourceType.EggShell, null);
                changed = true;
            }
            if (_tissueStep == null)
            {
                _tissueStep = Make(TissueKey, ResourceType.EggTissue, null);
                changed = true;
            }

            ShopCatalog catalog = ShopOvertimeCatalog.Catalog ?? ShopOvertimeCatalog.Ensure(null);
            if (catalog != null && (_tissueStep.unlockCatalogs == null || _tissueStep.unlockCatalogs.Length != 1 ||
                                    _tissueStep.unlockCatalogs[0] != catalog))
            {
                _tissueStep.unlockCatalogs = new[] { catalog };
                changed = true;
            }

            if (changed)
            {
                List<WorkOrderStep> list = new List<WorkOrderStep>(steps);
                if (Find(list, ShellKey) == null)
                {
                    list.Add(_shellStep);
                }
                if (Find(list, TissueKey) == null)
                {
                    list.Add(_tissueStep);
                }
                track.steps = list.ToArray();
            }

            _installed = true;
            EggstendedPlayPlugin.Log?.LogInfo(
                "[WorkOrder] overtime shell/tissue orders installed at the end of the track.");
        }

        /// <summary>
        /// Called when the replacement egg is first delivered. Make the shell order the
        /// current one, then the tissue order, so they are not background steps at the
        /// end of the old story track.
        /// </summary>
        internal static void Begin()
        {
            if (!NetworkServer.active || !ShopOvertimeCatalog.Enabled)
            {
                return;
            }
            DailyTaskManager manager = DailyTaskManager.instance;
            if (manager == null)
            {
                return;
            }
            if (!_installed || _shellStep == null || _tissueStep == null)
            {
                InstallForScene();
            }

            WorkOrderTrack track = FindTrack(manager);
            if (track == null || _shellStep == null || _tissueStep == null)
            {
                return;
            }

            // The steps were appended to the end of the track by InstallForScene on
            // every peer. Jump the current index to them instead of reordering the
            // track locally, which clients would not see.
            int shellIndex = IndexOf(track, ShellKey);
            if (shellIndex < 0)
            {
                return;
            }

            manager.Network_stepIndex = shellIndex;
            manager.Network_progress = 0;
            MethodInfo assignTarget = AccessTools.Method(typeof(DailyTaskManager), "ServerAssignStepTarget");
            assignTarget?.Invoke(manager, null);
            if (manager.StepTarget <= 0)
            {
                manager.Network_stepTarget = Target;
            }
            _active = true;
            RefreshHooks(manager, shellIndex);
            EggstendedPlayPlugin.Log?.LogInfo(
                "[WorkOrder] overtime work orders started: 100 egg shells, then 100 tissue.");
        }

        internal static bool IsOvertimeStep(WorkOrderStep step)
        {
            return step != null && (_shellStep == step || _tissueStep == step);
        }

        internal static void RecordBucket(ResourceType resource, int units)
        {
            _lastResource = resource;
            _lastUnits = Mathf.Max(0, units);
        }

        internal static void OnDeposit()
        {
            if (!NetworkServer.active || !_active)
            {
                return;
            }
            DailyTaskManager manager = DailyTaskManager.instance;
            if (manager == null)
            {
                return;
            }
            WorkOrderStep step = manager.CurrentStep;
            if (!IsOvertimeStep(step))
            {
                return;
            }

            ResourceType wanted = step == _shellStep ? ResourceType.EggShell : ResourceType.EggTissue;
            if (_lastResource != wanted || _lastUnits <= 0)
            {
                return;
            }

            int target = manager.StepTarget > 0 ? manager.StepTarget : Target;
            int next = Mathf.Min(target, manager.Progress + _lastUnits);
            manager.Network_progress = next;
            if (next >= target)
            {
                MethodInfo complete = AccessTools.Method(typeof(DailyTaskManager), "CompleteStep");
                complete?.Invoke(manager, new object[] { step });
            }
        }

        private static WorkOrderStep Make(string key, ResourceType resource, ShopCatalog unlock)
        {
            WorkOrderStep step = new WorkOrderStep
            {
                descriptionKey = key,
                verb = WorkOrderVerb.DepositBuckets,
                filterByResource = true,
                resource = resource,
                amount = Target,
                amountByCrew = new[] { Target },
                rewardCents = 0,
                unlockNameKey = unlock != null ? "WorkOrder_OvertimeTissue" : null
            };
            if (unlock != null)
            {
                step.unlockCatalogs = new[] { unlock };
            }
            return step;
        }

        private static int IndexOf(WorkOrderTrack track, string key)
        {
            if (track == null || track.steps == null)
            {
                return -1;
            }
            for (int i = 0; i < track.steps.Length; i++)
            {
                WorkOrderStep step = track.steps[i];
                if (step != null && step.descriptionKey == key)
                {
                    return i;
                }
            }
            return -1;
        }

        private static WorkOrderStep Find(IEnumerable<WorkOrderStep> steps, string key)
        {
            if (steps == null)
            {
                return null;
            }
            foreach (WorkOrderStep step in steps)
            {
                if (step != null && step.descriptionKey == key)
                {
                    return step;
                }
            }
            return null;
        }

        private static WorkOrderTrack FindTrack(DailyTaskManager manager)
        {
            FieldInfo field = AccessTools.Field(typeof(DailyTaskManager), "_track");
            WorkOrderTrack track = field?.GetValue(manager) as WorkOrderTrack;
            if (track == null)
            {
                WorkOrderTrack[] all = Resources.LoadAll<WorkOrderTrack>("Tasks");
                if (all != null && all.Length > 0)
                {
                    track = all[0];
                    field?.SetValue(manager, track);
                }
            }
            return track;
        }

        private static void RefreshHooks(DailyTaskManager manager, int stepIndex)
        {
            try
            {
                AccessTools.Method(typeof(DailyTaskManager), "OnStepChanged")
                    ?.Invoke(manager, new object[] { stepIndex, stepIndex });
                AccessTools.Method(typeof(DailyTaskManager), "OnProgressChanged")
                    ?.Invoke(manager, new object[] { 0, 0 });
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Verbose("[WorkOrder] refresh failed: " + ex.Message);
            }
        }

        internal static void AfterSaveLoaded(DailyTaskManager manager)
        {
            if (manager == null)
            {
                return;
            }
            _active = IsOvertimeStep(manager.CurrentStep);
        }

        internal static bool ForceUnlockShop()
        {
            return ShopOvertimeCatalog.ForceUnlock();
        }
    }

    [HarmonyPatch(typeof(DepositMachine), "CalculatePayout")]
    internal static class OvertimeDepositPayoutPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HeldItem item)
        {
            if (item is Bucket bucket && bucket.ResourceData != null)
            {
                OvertimeWorkOrders.RecordBucket(bucket.ResourceData.resourceType, bucket.CurrentUnits);
            }
        }
    }

    [HarmonyPatch(typeof(DepositMachine), "AwardDeposit")]
    internal static class OvertimeDepositAwardPatch
    {
        [HarmonyPostfix]
        private static void Postfix(int payout, ResourceType resource, bool resourceKnown)
        {
            if (payout > 0 && resourceKnown)
            {
                OvertimeWorkOrders.OnDeposit();
            }
        }
    }

    [HarmonyPatch(typeof(DailyTaskManager), "ServerReportResource")]
    internal static class OvertimeDepositBucketsSuppressPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(WorkOrderVerb verb, DailyTaskManager __instance)
        {
            return verb != WorkOrderVerb.DepositBuckets ||
                   __instance == null ||
                   !OvertimeWorkOrders.IsOvertimeStep(__instance.CurrentStep);
        }
    }

    [HarmonyPatch(typeof(DailyTaskManager), "LoadSaveData")]
    internal static class OvertimeWorkOrderLoadPatch
    {
        [HarmonyPostfix]
        private static void Postfix(DailyTaskManager __instance)
        {
            OvertimeWorkOrders.AfterSaveLoaded(__instance);
        }
    }
}
