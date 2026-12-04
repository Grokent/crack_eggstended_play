using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Overtime work orders:
    ///   shell 100 → tissue 100 (unlocks OVERTIME)
    ///   $3,250 bone → 12 parasites (unlocks OVERTIME²)
    ///   $7,000 calcium → 120 crystal deposits (unlocks OVERTIME³)
    ///   $1,450 gold → breach containment (unlocks LIFETIME)
    /// Shell/tissue are custom unit counts. Bone and gold are native DepositValue orders;
    /// calcium is a native ShredValue order (calcium chunks are shredded, not bucketed).
    /// All three use the payout after ResourcePricing, so a live price event helps.
    /// Parasites use native ShredDeposits; crystals use native FindDeposits; the capstone
    /// uses BreachLayer.
    /// </summary>
    internal static class OvertimeWorkOrders
    {
        internal const string ShellKey = "WorkOrder_OvertimeShells";
        internal const string TissueKey = "WorkOrder_OvertimeTissue";
        internal const string BoneKey = "WorkOrder_Overtime2Bone";
        internal const string GrubKey = "WorkOrder_Overtime2Grubs";
        internal const string CalciumKey = "WorkOrder_Overtime3Calcium";
        internal const string CrystalKey = "WorkOrder_Overtime3Crystals";
        internal const string GoldKey = "WorkOrder_LifetimeGold";
        internal const string BreachKey = "WorkOrder_LifetimeBreach";

        private const int ShellTarget = 100;
        private const int TissueTarget = 100;
        // 85% of the egg, rounded to clean money values:
        // bone ~5,091 units x 75c -> $3,250; calcium 4,675 units x 150c -> $7,000;
        // gold 480 units x 350c -> $1,450.
        private const int BoneValueCents = 325000;
        private const int GrubTarget = 12;
        private const int CalciumValueCents = 700000;
        private const int CrystalTarget = 60;
        private const int GoldValueCents = 145000;
        private const int BreachTarget = 1;

        // One-time crew rewards, paid when each order completes.
        private const int ShellRewardCents = 50000;      // $500
        private const int TissueRewardCents = 75000;     // $750
        private const int BoneRewardCents = 400000;      // $4,000
        private const int GrubRewardCents = 600000;      // $6,000
        private const int CalciumRewardCents = 750000;   // $7,500
        private const int CrystalRewardCents = 1000000;  // $10,000
        private const int GoldRewardCents = 800000;      // $8,000
        private const int BreachRewardCents = 2500000;   // $25,000

        private static WorkOrderStep _shellStep;
        private static WorkOrderStep _tissueStep;
        private static WorkOrderStep _boneStep;
        private static WorkOrderStep _grubStep;
        private static WorkOrderStep _calciumStep;
        private static WorkOrderStep _crystalStep;
        private static WorkOrderStep _goldStep;
        private static WorkOrderStep _breachStep;
        private static bool _active;
        private static bool _installed;
        private static DailyTaskSaveData _pending;
        private static ResourceType _lastResource;
        private static int _lastUnits;

        internal static void InstallForScene()
        {
            _installed = false;
            _shellStep = null;
            _tissueStep = null;
            _boneStep = null;
            _grubStep = null;
            _calciumStep = null;
            _crystalStep = null;
            _goldStep = null;
            _breachStep = null;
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

            ShopCatalog[] catalogs = ShopOvertimeCatalog.EnsureAll();
            if (catalogs == null || catalogs.Length < 4)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[WorkOrder] overtime catalogs unavailable; orders not installed.");
                return;
            }

            WorkOrderStep[] steps = track.steps ?? Array.Empty<WorkOrderStep>();
            _shellStep = Find(steps, ShellKey);
            _tissueStep = Find(steps, TissueKey);
            _boneStep = Find(steps, BoneKey);
            _grubStep = Find(steps, GrubKey);
            _calciumStep = Find(steps, CalciumKey);
            _crystalStep = Find(steps, CrystalKey);
            _goldStep = Find(steps, GoldKey);
            _breachStep = Find(steps, BreachKey);

            if (_shellStep == null)
            {
                _shellStep = New();
            }
            if (_tissueStep == null)
            {
                _tissueStep = New();
            }
            if (_boneStep == null)
            {
                _boneStep = New();
            }
            if (_grubStep == null)
            {
                _grubStep = New();
            }
            if (_calciumStep == null)
            {
                _calciumStep = New();
            }
            if (_crystalStep == null)
            {
                _crystalStep = New();
            }
            if (_goldStep == null)
            {
                _goldStep = New();
            }
            if (_breachStep == null)
            {
                _breachStep = New();
            }

            Configure(_shellStep, ShellKey, WorkOrderVerb.DepositBuckets, ResourceType.EggShell, ShellTarget, ShellRewardCents, null);
            Configure(_tissueStep, TissueKey, WorkOrderVerb.DepositBuckets, ResourceType.EggTissue, TissueTarget, TissueRewardCents, catalogs[0]);
            Configure(_boneStep, BoneKey, WorkOrderVerb.DepositValue, ResourceType.EggBone, BoneValueCents, BoneRewardCents, null);
            Configure(_grubStep, GrubKey, WorkOrderVerb.ShredDeposits, ResourceType.EggParasite, GrubTarget, GrubRewardCents, catalogs[1]);
            Configure(_calciumStep, CalciumKey, WorkOrderVerb.ShredValue, ResourceType.EggCalcifiedNodule, CalciumValueCents, CalciumRewardCents, null);
            Configure(_crystalStep, CrystalKey, WorkOrderVerb.FindDeposits, ResourceType.EggChalaziteCrystal, CrystalTarget, CrystalRewardCents, catalogs[2]);
            Configure(_goldStep, GoldKey, WorkOrderVerb.DepositValue, ResourceType.EggGold, GoldValueCents, GoldRewardCents, null);
            Configure(_breachStep, BreachKey, WorkOrderVerb.BreachLayer, ResourceType.EggContainmentPlating, BreachTarget, BreachRewardCents, catalogs[3]);

            List<WorkOrderStep> list = new List<WorkOrderStep>(steps);
            AppendIfMissing(list, _shellStep, ShellKey);
            AppendIfMissing(list, _tissueStep, TissueKey);
            AppendIfMissing(list, _boneStep, BoneKey);
            AppendIfMissing(list, _grubStep, GrubKey);
            AppendIfMissing(list, _calciumStep, CalciumKey);
            AppendIfMissing(list, _crystalStep, CrystalKey);
            AppendIfMissing(list, _goldStep, GoldKey);
            AppendIfMissing(list, _breachStep, BreachKey);
            if (list.Count != steps.Length)
            {
                track.steps = list.ToArray();
            }

            _installed = true;
            ApplyPending(manager);
            EggstendedPlayPlugin.Log?.LogInfo(
                "[WorkOrder] overtime orders installed: shell/tissue, bone/parasites, calcium/crystals, gold/breach.");
        }

        /// <summary>
        /// Called when the replacement egg is first delivered. Make the shell order the
        /// current one, so the overtime chain is not a set of background steps at the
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
            if (!_installed || _shellStep == null || _breachStep == null)
            {
                InstallForScene();
            }

            WorkOrderTrack track = FindTrack(manager);
            if (track == null || _shellStep == null)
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

            // A later egg must not rewind the chain: the saved checkpoint restores the
            // current step and progress, and the shop unlock state is derived from the
            // step index. Only jump to the shell order the first time.
            WorkOrderStep current = manager.CurrentStep;
            if (IsOvertimeStep(current) || manager.StepIndex > shellIndex)
            {
                _active = IsOvertimeStep(current);
                EggstendedPlayPlugin.Log?.LogInfo(
                    "[WorkOrder] overtime chain already at step " + (manager.StepIndex + 1) +
                    "; keeping progress and unlocked tiers.");
                if (current != null && manager.StepTarget <= 0)
                {
                    AccessTools.Method(typeof(DailyTaskManager), "ServerAssignStepTarget")
                        ?.Invoke(manager, null);
                }
                return;
            }

            manager.Network_stepIndex = shellIndex;
            manager.Network_progress = 0;
            MethodInfo assignTarget = AccessTools.Method(typeof(DailyTaskManager), "ServerAssignStepTarget");
            assignTarget?.Invoke(manager, null);
            if (manager.StepTarget <= 0)
            {
                manager.Network_stepTarget = ShellTarget;
            }
            _active = true;
            RefreshHooks(manager, shellIndex);
            EggstendedPlayPlugin.Log?.LogInfo(
                "[WorkOrder] overtime work orders started: shells, tissue, then the Overtime²/³/Lifetime chains.");
        }

        internal static bool IsOvertimeStep(WorkOrderStep step)
        {
            return step != null &&
                   (step == _shellStep || step == _tissueStep || step == _boneStep ||
                    step == _grubStep || step == _calciumStep || step == _crystalStep ||
                    step == _goldStep || step == _breachStep);
        }

        /// <summary>Unit-counting steps (the game reports one per bucket, we count units).</summary>
        private static bool IsUnitStep(WorkOrderStep step)
        {
            return step != null && (step == _shellStep || step == _tissueStep);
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
            if (!IsUnitStep(step) || step.verb != WorkOrderVerb.DepositBuckets)
            {
                return;
            }
            if (_lastResource != step.resource || _lastUnits <= 0)
            {
                return;
            }

            int target = manager.StepTarget > 0 ? manager.StepTarget : step.SafeAmount;
            int next = Mathf.Min(target, manager.Progress + _lastUnits);
            manager.Network_progress = next;
            if (next >= target)
            {
                MethodInfo complete = AccessTools.Method(typeof(DailyTaskManager), "CompleteStep");
                complete?.Invoke(manager, new object[] { step });
            }
        }

        /// <summary>
        /// The breach order is a one-shot event; if containment was opened before this
        /// step became current, ask the terrain sync to re-report its breached layers.
        /// </summary>
        internal static void OnStepAssigned(DailyTaskManager manager)
        {
            if (!NetworkServer.active || manager == null || _breachStep == null ||
                manager.CurrentStep != _breachStep)
            {
                return;
            }
            try
            {
                EggTerrainSync sync = UnityEngine.Object.FindAnyObjectByType<EggTerrainSync>();
                MethodInfo report = AccessTools.Method(typeof(EggTerrainSync), "ServerReportMinedLayers");
                report?.Invoke(sync, null);
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Verbose("[WorkOrder] breach catch-up failed: " + ex.Message);
            }
        }

        private static WorkOrderStep New()
        {
            return new WorkOrderStep();
        }

        private static void Configure(
            WorkOrderStep step,
            string key,
            WorkOrderVerb verb,
            ResourceType resource,
            int amount,
            int rewardCents,
            ShopCatalog unlock)
        {
            step.descriptionKey = key;
            step.verb = verb;
            step.filterByResource = true;
            step.resource = resource;
            step.amount = amount;
            step.amountByCrew = new[] { amount };
            step.rewardCents = rewardCents;
            step.unlockCatalogs = unlock != null ? new[] { unlock } : Array.Empty<ShopCatalog>();
            step.unlockNameKey = unlock != null ? unlock.catalogName : null;
        }

        private static void AppendIfMissing(List<WorkOrderStep> list, WorkOrderStep step, string key)
        {
            if (Find(list, key) == null)
            {
                list.Add(step);
            }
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

        internal static void CaptureSave(DailyTaskSaveData data)
        {
            if (data == null || !(IsOurKey(data.stepKey) || IsOurKey(data.completedKey)))
            {
                return;
            }
            _pending = new DailyTaskSaveData
            {
                stepIndex = data.stepIndex,
                stepProgress = data.stepProgress,
                stepTarget = data.stepTarget,
                stepKey = data.stepKey,
                completedKey = data.completedKey
            };
        }

        internal static void AfterSaveLoaded(DailyTaskManager manager)
        {
            if (manager == null)
            {
                return;
            }
            WorkOrderStep current = manager.CurrentStep;
            EggstendedPlayPlugin.Log?.LogInfo(
                "[WorkOrder] load: live step " + (manager.StepIndex + 1) + " '" +
                (current != null ? current.descriptionKey : "none") + "' " +
                manager.Progress + "/" + manager.StepTarget +
                (_pending != null ? ", saved '" + (_pending.stepKey ?? _pending.completedKey) + "' " +
                 _pending.stepProgress + "/" + _pending.stepTarget : ""));
            if (!IsOvertimeStep(current) && _pending != null)
            {
                ApplyPending(manager);
            }
            else
            {
                _pending = null;
            }
            _active = IsOvertimeStep(manager.CurrentStep);
        }

        private static bool IsOurKey(string key)
        {
            return key == ShellKey || key == TissueKey || key == BoneKey || key == GrubKey ||
                   key == CalciumKey || key == CrystalKey || key == GoldKey || key == BreachKey;
        }

        private static void ApplyPending(DailyTaskManager manager)
        {
            if (manager == null || _pending == null)
            {
                return;
            }
            WorkOrderTrack track = FindTrack(manager);
            if (track == null)
            {
                return;
            }
            int index;
            if (IsOurKey(_pending.stepKey))
            {
                index = IndexOf(track, _pending.stepKey);
            }
            else if (IsOurKey(_pending.completedKey))
            {
                int completed = IndexOf(track, _pending.completedKey);
                index = completed >= 0 ? completed + 1 : -1;
            }
            else
            {
                _pending = null;
                return;
            }
            if (index < 0)
            {
                EggstendedPlayPlugin.Log?.LogWarning(
                    "[WorkOrder] saved step '" + (_pending.stepKey ?? _pending.completedKey) +
                    "' is not in the current track yet; will retry after installation.");
                return;
            }
            manager.Network_stepIndex = index;
            manager.Network_stepTarget = Mathf.Max(0, _pending.stepTarget);
            manager.Network_progress = Mathf.Clamp(
                _pending.stepProgress, 0, Mathf.Max(1, _pending.stepTarget));
            RefreshHooks(manager, index);
            EggstendedPlayPlugin.Log?.LogInfo(
                "[WorkOrder] restored saved step " + (index + 1) + " '" +
                (_pending.stepKey ?? _pending.completedKey) + "' " +
                manager.Progress + "/" + manager.StepTarget + ".");
            _pending = null;
            _active = IsOvertimeStep(manager.CurrentStep);
        }

        internal static bool ForceUnlockShop()
        {
            return ShopOvertimeCatalog.ForceUnlock();
        }
    }

    [HarmonyPatch(typeof(DailyTaskManager), "Awake")]
    internal static class OvertimeWorkOrderAwakePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            OvertimeWorkOrders.InstallForScene();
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

    [HarmonyPatch(typeof(DailyTaskManager), "ServerAssignStepTarget")]
    internal static class OvertimeAssignStepTargetPatch
    {
        [HarmonyPostfix]
        private static void Postfix(DailyTaskManager __instance)
        {
            OvertimeWorkOrders.OnStepAssigned(__instance);
        }
    }

    [HarmonyPatch(typeof(DailyTaskManager), "LoadSaveData")]
    internal static class OvertimeWorkOrderLoadPatch
    {
        [HarmonyPrefix]
        private static void Prefix(DailyTaskSaveData data)
        {
            OvertimeWorkOrders.CaptureSave(data);
        }

        [HarmonyPostfix]
        private static void Postfix(DailyTaskManager __instance)
        {
            OvertimeWorkOrders.AfterSaveLoaded(__instance);
        }
    }
}
