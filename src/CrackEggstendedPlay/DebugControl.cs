using System;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Control surface: the lab console only (DOUBLESHIFT). The mod binds no keys.
    /// </summary>
    internal static class DebugControl
    {
        private static bool _unlocked;

        internal static bool Unlocked => _unlocked;

        internal static void Init()
        {
        }

        // ------------------------------------------------------------- console

        private static readonly MethodInfo LiteralMethod =
            AccessTools.Method(typeof(ConsoleApp), "Literal", new[] { typeof(string) });

        internal static bool TryRun(ConsoleApp app, string command)
        {
            if (app == null || string.IsNullOrWhiteSpace(command))
            {
                return true;
            }
            string line = command.Trim();
            string upper = line.ToUpperInvariant();

            if (upper == "DOUBLESHIFT")
            {
                _unlocked = true;
                Print(app, "FACS> " + line);
                Print(app, "-- EGG MAINTENANCE --");
                Print(app, "DOUBLESHIFT accepted. Type EGG HELP.");
                Print(app, "");
                return false;
            }
            if (!upper.StartsWith("EGG", StringComparison.Ordinal) || !_unlocked)
            {
                return true;
            }

            string[] parts = upper.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string verb = parts.Length > 1 ? parts[1] : "HELP";
            Print(app, "FACS> " + line);

            switch (verb)
            {
                case "HELP":
                    Print(app, "EGG STATUS          shell, decal and agitation state");
                    Print(app, "EGG SHELL [NAME]    original, robin, redbird, phoenix, jade, alien, custom, random");
                    Print(app, "EGG DECAL [1-4]     force an alien/phoenix decal sheet");
                    Print(app, "EGG DECAL ORIGINAL  restore the game's default decal (usually none)");
                    Print(app, "EGG AGITATE [PCT]   raise egg agitation (default 20)");
                    Print(app, "EGG TOSS            replace the egg now (no ending, no credits)");
                    break;
                case "STATUS":
                    Print(app, "palette:    " + (EggstendedPlayPlugin.ShellPalette?.Value ?? "robin"));
                    Print(app, "active:     " + EggPalette.ActivePaletteName);
                    Print(app, "decal:      " + EggDecals.LastApplied);
                    Print(app, "agitation:  " + (AgitationManager.instance != null
                        ? (AgitationManager.instance.Agitation01 * 100f).ToString("0") + "%"
                        : "not in scene"));
                    break;
                case "SHELL":
                    if (!ServerCheck(app))
                    {
                        break;
                    }
                    if (parts.Length < 3)
                    {
                        Print(app, "palettes: " + string.Join(", ", EggPalette.Presets));
                        break;
                    }
                    string wanted = parts[2].ToLowerInvariant();
                    if (Array.IndexOf(EggPalette.Presets, wanted) < 0 && wanted != "random")
                    {
                        Print(app, "unknown palette. palettes: " + string.Join(", ", EggPalette.Presets));
                        break;
                    }
                    EggstendedPlayPlugin.ShellPalette.Value = wanted;
                    Print(app, EggPalette.ForceReapply(out string shellMessage) ? shellMessage : shellMessage);
                    break;
                case "DECAL":
                    if (!ServerCheck(app))
                    {
                        break;
                    }
                    if (parts.Length > 2 && parts[2] == "ORIGINAL")
                    {
                        Print(app, EggDecals.ApplyOriginal());
                    }
                    else if (parts.Length > 2 && int.TryParse(parts[2], out int index))
                    {
                        EggDecals.Force(index - 1);
                        Print(app, "decal forced: " + EggDecals.LastApplied);
                    }
                    else
                    {
                        Print(app, "usage: EGG DECAL 1-4 | EGG DECAL ORIGINAL");
                    }
                    break;
                case "TOSS":
                    if (!ServerCheck(app))
                    {
                        break;
                    }
                    Print(app, OvertimeFlow.ServerTossEgg(out string tossMessage) ? tossMessage : tossMessage);
                    break;
                case "UNLOCK":
                    if (!ServerCheck(app))
                    {
                        break;
                    }
                    if (parts.Length > 2 && parts[2] == "SHOP")
                    {
                        Print(app, OvertimeWorkOrders.ForceUnlockShop()
                            ? "OVERTIME catalog unlocked."
                            : "OVERTIME catalog is disabled in the config.");
                    }
                    else
                    {
                        Print(app, "usage: EGG UNLOCK SHOP");
                    }
                    break;
                case "AGITATE":
                    if (!ServerCheck(app))
                    {
                        break;
                    }
                    float percent = 20f;
                    if (parts.Length > 2 && float.TryParse(parts[2], out float parsed))
                    {
                        percent = Mathf.Clamp(parsed, 1f, 100f);
                    }
                    AgitationManager manager = AgitationManager.instance;
                    if (manager == null)
                    {
                        Print(app, "No AgitationManager in this scene.");
                        break;
                    }
                    float next = Mathf.Min(manager.MaxAgitation, manager.Agitation + manager.MaxAgitation * (percent / 100f));
                    manager.SetAgitation(next);
                    Print(app, "Agitation -> " + (next / manager.MaxAgitation * 100f).ToString("0") + "%.");
                    break;
                default:
                    Print(app, "Unknown EGG command: " + verb);
                    break;
            }

            Print(app, "");
            return false;
        }

        private static bool ServerCheck(ConsoleApp app)
        {
            if (!NetworkServer.active)
            {
                Print(app, "Not the host.");
                return false;
            }
            return true;
        }

        private static void Print(ConsoleApp app, string text)
        {
            try
            {
                LiteralMethod?.Invoke(app, new object[] { text });
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Egg] console print failed: " + ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(ConsoleApp), "ServerRun", new[] { typeof(string) })]
    internal static class ConsoleAppServerRunPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(ConsoleApp __instance, string command)
        {
            return DebugControl.TryRun(__instance, command);
        }
    }
}
