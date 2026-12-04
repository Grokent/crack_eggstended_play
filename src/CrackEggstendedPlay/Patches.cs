using System;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    [HarmonyPatch(typeof(GameEndController), "ServerEndGame")]
    internal static class GameEndControllerServerEndGamePatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameEnding ending)
        {
            OvertimeFlow.OnServerEndGame(ending);
        }
    }

    [HarmonyPatch(typeof(BreakManager), "StartWork")]
    internal static class BreakManagerStartWorkPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            OvertimeFlow.OnStartWork();
        }
    }

    [HarmonyPatch(typeof(GameEndUI), "Play")]
    internal static class GameEndUIPlayPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameEndUI __instance)
        {
            if (__instance == null)
            {
                return;
            }
            EndUi.CaptureRoll(__instance);
            EndUi.EnsureSkipPrompt(__instance);
            if (EggstendedPlayPlugin.FastCredits)
            {
                SelfCheck.ApplyFastCredits(__instance);
            }
            CreditsWatcher watcher = __instance.GetComponent<CreditsWatcher>();
            if (watcher == null)
            {
                watcher = __instance.gameObject.AddComponent<CreditsWatcher>();
            }
            watcher.Init(__instance);
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] credits watcher attached to GameEndUI.");
        }
    }

    [HarmonyPatch(typeof(GameManager), "BackToMenu")]
    internal static class GameManagerBackToMenuPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            if (NetworkServer.active && GameEndController.IsGameOver)
            {
                OvertimeFlow.ServerExitToMenuPressed();
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(MyNetworkManager), "OnServerReady")]
    internal static class MyNetworkManagerOnServerReadyPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NetworkConnectionToClient conn)
        {
            OvertimeFlow.SendEggCatchUp(conn);
        }
    }

    [HarmonyPatch(typeof(MyNetworkManager), "ReturnToMenu", new Type[] { typeof(string) })]
    internal static class MyNetworkManagerReturnToMenuPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            if (NetworkServer.active && GameEndController.IsGameOver)
            {
                OvertimeFlow.ServerExitToMenuPressed();
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(LocalizationManager), "GetText", new Type[] { typeof(string), typeof(System.Random), typeof(string) })]
    internal static class LocalizationOvertimePatch
    {
        [HarmonyPostfix]
        private static void Postfix(string key, ref string __result)
        {
            if (key == "PA_OvertimeApproved")
            {
                __result = "OVERTIME APPLICATION APPROVED";
            }
            else if (key == "Shop_Catalog_Overtime")
            {
                __result = "OVERTIME";
            }
            else if (key == "Shop_Catalog_Overtime2")
            {
                __result = "OVERTIME²";
            }
            else if (key == "Shop_Catalog_Overtime3")
            {
                __result = "OVERTIME³";
            }
            else if (key == "Shop_Catalog_Lifetime")
            {
                __result = "LIFETIME";
            }
            else if (key == "Info_MiningRig")
            {
                __result = "Wrench-serviceable mining rig";
            }
            else if (key == "WorkOrder_OvertimeShells")
            {
                __result = "Deposit 100 egg shells";
            }
            else if (key == "WorkOrder_OvertimeTissue")
            {
                __result = "Deposit 100 tissue";
            }
            else if (key == "WorkOrder_Overtime2Bone")
            {
                __result = "Deposit $3,250 of bone";
            }
            else if (key == "WorkOrder_Overtime2Grubs")
            {
                __result = "Shred 12 parasites";
            }
            else if (key == "WorkOrder_Overtime3Calcium")
            {
                __result = "Shred $7,000 of calcium";
            }
            else if (key == "WorkOrder_Overtime3Crystals")
            {
                __result = "Find 60 crystal deposits";
            }
            else if (key == "WorkOrder_LifetimeGold")
            {
                __result = "Deposit $1,450 of gold";
            }
            else if (key == "WorkOrder_LifetimeBreach")
            {
                __result = "Breach the containment plating";
            }
            else if (key == "Menu_LeaveGame" && GameEndController.IsGameOver)
            {
                __result = "RETURN TO WORK";
            }
            else if (key == "Prompt_PuzzleBypass")
            {
                CreatureWarningDirector director = CreatureWarningDirector.instance;
                if (director != null && director.WarningActive)
                {
                    int cents = PuzzleBypassFlow.PriceCentsForStep(director.SolvesThisCycle);
                    __result = $"BYPASS CONTAINMENT — ${cents / 100}";
                }
                else
                {
                    __result = "BYPASS CONTAINMENT";
                }
            }
            else if (key == "Reason_PuzzleBypass")
            {
                __result = "Containment bypass";
            }
            else if (key == "Tip_PuzzleBypass_Ok")
            {
                __result = "Containment bypassed.";
            }
            else if (key == "Tip_PuzzleBypass_NoWarning")
            {
                __result = "No active containment to bypass.";
            }
            else if (key == "Tip_PuzzleBypass_Funds")
            {
                __result = "Not enough money for the bypass.";
            }
            else if (key == "Tip_PuzzleBypass_Far")
            {
                __result = "Get closer to the card reader.";
            }
        }
    }

    // The toolbox hint is first-run onboarding: it points at a refill shelf that has no
    // trigger after the overtime reset. One suppression flag kills every instance,
    // including ones created by a later scene load.
    [HarmonyPatch(typeof(ToolboxHintWaypoint), "Update")]
    internal static class ToolboxHintWaypointUpdatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !EndingProps.ToolboxHintSuppressed;
        }
    }
}
