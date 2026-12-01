using System;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Drops tools that are stowed on Tool Rack scaffolding before the overtime reset
    /// removes that scaffolding.
    /// </summary>
    internal static class RackTools
    {
        internal static int ServerDropAllRackTools()
        {
            if (!NetworkServer.active)
            {
                return 0;
            }

            // Preferred: the Tool Rack mod exposes a helper that knows its own beds.
            Type rackPlugin = AccessTools.TypeByName("CrackToolRack.ToolRackPlugin");
            if (rackPlugin != null)
            {
                MethodInfo drop = AccessTools.Method(rackPlugin, "ServerDropRackTools");
                if (drop != null)
                {
                    try
                    {
                        object result = drop.Invoke(null, null);
                        int count = result is int value ? value : 0;
                        EggstendedPlayPlugin.Log?.LogInfo("[Overtime] Tool Rack dropped " + count + " slot(s).");
                        return count;
                    }
                    catch (Exception ex)
                    {
                        EggstendedPlayPlugin.Log?.LogWarning("[Overtime] Tool Rack helper failed, using fallback: " + ex.Message);
                    }
                }
            }

            int beds = 0;
            int slots = 0;
            CartCargoBed[] all = UnityEngine.Object.FindObjectsByType<CartCargoBed>(FindObjectsSortMode.None);
            foreach (CartCargoBed bed in all)
            {
                if (bed == null || !LooksLikeRack(bed.transform))
                {
                    continue;
                }
                beds++;
                for (int i = 0; i < bed.SlotCount; i++)
                {
                    bed.ServerReleaseSlot(i, true);
                    slots++;
                }
            }

            if (beds > 0)
            {
                EggstendedPlayPlugin.Log?.LogInfo($"[Overtime] released {slots} tool slot(s) across {beds} rack bed(s).");
            }
            else
            {
                EggstendedPlayPlugin.Verbose("[Overtime] no Tool Rack beds found to release.");
            }
            return slots;
        }

        private static bool LooksLikeRack(Transform transform)
        {
            for (Transform t = transform; t != null; t = t.parent)
            {
                if (t.name.IndexOf("ToolRack", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
