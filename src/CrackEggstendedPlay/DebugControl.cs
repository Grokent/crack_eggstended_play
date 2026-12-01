using System;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Test tooling, all of it off by default.
    ///
    /// Two entry points:
    ///  * optional letter keys (B / N), enabled with [Debug] EnableKeys in the config;
    ///  * the lab computer's own console app: type DOUBLESHIFT to unlock a hidden EGG
    ///    command set. This uses the game's ConsoleApp (the FACS&gt; terminal), so no UI is
    ///    built here — only the command parsing and the output.
    ///
    /// The console path needs no config: it is inert until someone types the code.
    /// </summary>
    internal static class DebugControl
    {
        private static bool _unlocked;

        internal static bool Unlocked => _unlocked;

        internal static void Init()
        {
            // Nothing to build; commands are dispatched from the Harmony prefix.
        }

        // ------------------------------------------------------------- keys

        internal static void Update()
        {
            if (EggstendedPlayPlugin.EnableKeys == null || !EggstendedPlayPlugin.EnableKeys.Value)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.bKey.wasPressedThisFrame)
            {
                TriggerEnding(GameEnding.Cooked);
            }
            else if (keyboard.nKey.wasPressedThisFrame)
            {
                TriggerEnding(GameEnding.Escaped);
            }
        }

        private static void TriggerEnding(GameEnding ending)
        {
            if (!NetworkServer.active)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Debug] endings are server-side; press " +
                    (ending == GameEnding.Cooked ? "B" : "N") + " on the host.");
                return;
            }
            GameEndController controller = GameEndController.Instance;
            if (controller == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Debug] no GameEndController in this scene.");
                return;
            }
            EggstendedPlayPlugin.Log?.LogInfo($"[Debug] forcing ending {ending}.");
            controller.ServerEndGame(ending);
        }

        // ------------------------------------------------------------- console

        private static readonly MethodInfo LiteralMethod =
            AccessTools.Method(typeof(ConsoleApp), "Literal", new[] { typeof(string) });

        /// <summary>
        /// Harmony prefix for ConsoleApp.ServerRun. Returns false to swallow a command we
        /// handled ourselves, true to let the game run its normal dispatcher.
        /// </summary>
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
                Print(app, "-- EGG SHELL MAINTENANCE --");
                Print(app, "DOUBLESHIFT accepted.");
                Print(app, "Type EGG HELP for commands.");
                Print(app, "");
                return false;
            }

            if (!upper.StartsWith("EGG", StringComparison.Ordinal))
            {
                return true;
            }
            if (!_unlocked)
            {
                return true; // falls through to the game's "unknown command"
            }

            string[] parts = upper.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string verb = parts.Length > 1 ? parts[1] : "HELP";

            Print(app, "FACS> " + line);

            switch (verb)
            {
                case "HELP":
                    Print(app, "EGG STATUS              overtime + egg state");
                    Print(app, "EGG AGITATE [PERCENT]   raise egg agitation (default 20)");
                    Print(app, "EGG COOKED              force the cooked ending");
                    Print(app, "EGG ESCAPED             force the escaped ending");
                    Print(app, "(credits are skipped by holding SPACE; the reset follows them)");
                    break;

                case "STATUS":
                    PrintStatus(app);
                    break;

                case "AGITATE":
                    float percent = 20f;
                    if (parts.Length > 2 && float.TryParse(parts[2], out float parsed))
                    {
                        percent = Mathf.Clamp(parsed, 1f, 100f);
                    }
                    Agitate(app, percent);
                    break;

                case "COOKED":
                    if (ServerCheck(app))
                    {
                        TriggerEnding(GameEnding.Cooked);
                        Print(app, "Cooked ending forced.");
                    }
                    break;

                case "ESCAPED":
                    if (ServerCheck(app))
                    {
                        TriggerEnding(GameEnding.Escaped);
                        Print(app, "Escaped ending forced.");
                    }
                    break;

                case "SKIP":
                    Print(app, "The credits skip is hold-SPACE (see the on-screen prompt).");
                    break;

                default:
                    Print(app, "Unknown EGG command: " + verb);
                    break;
            }

            Print(app, "");
            return false;
        }

        private static void PrintStatus(ConsoleApp app)
        {
            Print(app, "overtime pending: " + (OvertimeFlow.Pending ? "yes" : "no"));
            Print(app, "ending running:   " + (GameEndController.IsGameOver ? GameEndController.Ending.ToString() : "no"));
            Print(app, "egg height:       " + EggstendedPlayPlugin.EggTotalHeight.Value.ToString("0.0") + " m");
            Print(app, "robin shell:      " + (EggstendedPlayPlugin.RobinEggShell.Value ? "on" : "off"));
            AgitationManager agitation = AgitationManager.instance;
            Print(app, "agitation:        " + (agitation != null
                ? (agitation.Agitation01 * 100f).ToString("0") + "%"
                : "not in scene"));
        }

        private static void Agitate(ConsoleApp app, float percent)
        {
            if (!ServerCheck(app))
            {
                return;
            }
            AgitationManager manager = AgitationManager.instance;
            if (manager == null)
            {
                Print(app, "No AgitationManager in this scene.");
                return;
            }
            float before = manager.Agitation01 * 100f;
            float next = Mathf.Min(manager.MaxAgitation, manager.Agitation + manager.MaxAgitation * (percent / 100f));
            manager.SetAgitation(next);
            Print(app, "Agitation " + before.ToString("0") + "% -> " +
                (next / manager.MaxAgitation * 100f).ToString("0") + "%.");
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
                EggstendedPlayPlugin.Log?.LogWarning("[Debug] console print failed: " + ex.Message);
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
