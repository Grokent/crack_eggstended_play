using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CrackEggstendedPlay
{
    [BepInPlugin(Guid, "Eggstended Play", Version)]
    public sealed class EggstendedPlayPlugin : BaseUnityPlugin
    {
        public const string Guid = "Grokent.CrackEggstendedPlay";
        public const string Version = "0.1.2";

        // Fixed values: these are design constants, not player options.
        internal const float EggHeight = 24f;
        internal const float CreditsSkipHoldSeconds = 1.2f;
        internal const float CreditsFallbackSeconds = 600f;
        internal const bool FastCredits = false;
        internal const bool VerboseLogging = false;
        internal const float ReleaseHeightExtra = 1f;
        internal const float StandRadiusScale = 0.92f;
        internal const float StandHeightScale = 1f;
        internal const bool BypassEnabled = true;
        internal const float BypassHeight = 0f;
        internal const float BypassRight = 0.08f;
        internal const float BypassForward = 0.03f;

        internal static EggstendedPlayPlugin Instance;
        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> RobinEggShell;
        internal static ConfigEntry<string> ShellPalette;
        internal static ConfigEntry<string> EggBaseColor;
        internal static ConfigEntry<string> EggBaseDark;
        internal static ConfigEntry<string> EggBaseLight;
        internal static ConfigEntry<string> EggSpeckleColor;
        internal static ConfigEntry<float> EggSpeckleScale2;
        internal static ConfigEntry<float> EggSpeckleStrength;
        internal static ConfigEntry<float> EggMottle;
        internal static ConfigEntry<float> EggNormalStrength;
        internal static ConfigEntry<bool> DecalsEnabled;
        internal static ConfigEntry<bool> DecalsRandom;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            // Obsolete keys from earlier prototypes. Remove them before binding so the
            // cfg doesn't keep a stale RestLift hovering the egg.
            Config.Remove(new ConfigDefinition("Egg", "RestLift"));
            Config.Remove(new ConfigDefinition("Shell", "SpeckleScale"));
            Config.Remove(new ConfigDefinition("Shell", "SpeckleColor2"));
            // Keys that were design constants, not player options.
            foreach (var stale in new[]
            {
                new ConfigDefinition("Egg", "TotalHeight"),
                new ConfigDefinition("Egg", "ReleaseHeightExtra"),
                new ConfigDefinition("Stand", "RadiusScale"),
                new ConfigDefinition("Stand", "HeightScale"),
                new ConfigDefinition("Bypass", "Enabled"),
                new ConfigDefinition("Bypass", "Right"),
                new ConfigDefinition("Bypass", "Forward"),
                new ConfigDefinition("Bypass", "Height"),
                new ConfigDefinition("Debug", "VerboseLogging"),
                new ConfigDefinition("Debug", "FastCredits"),
                new ConfigDefinition("Credits", "SkipHoldSeconds"),
                new ConfigDefinition("Credits", "FallbackSeconds")
            })
            {
                Config.Remove(stale);
            }
            Config.Save();

            RobinEggShell = Config.Bind(
                "Shell", "RobinEgg", true,
                "Recolour the overtime egg shell. Off leaves the vanilla shell. When on, the Palette key chooses the look.");
            ShellPalette = Config.Bind(
                "Shell", "Palette", "random",
                "Shell look: robin (pale blue, rust speckles), redbird (white, bright red speckles), " +
                "phoenix (white with yellow mottling and orange speckles), alien (cyan shell), " +
                "custom (uses the BaseColor/SpeckleColor/Mottle keys below), or random " +
                "(robin, redbird, phoenix or alien chosen per egg).");
            EggBaseColor = Config.Bind("Shell", "BaseColor", "#BFE9EC", "Robin egg base colour (HTML hex).");
            EggBaseDark = Config.Bind("Shell", "BaseColorDark", "#A8DDE2", "Robin egg shadow colour (HTML hex).");
            EggBaseLight = Config.Bind("Shell", "BaseColorLight", "#DDF6F7", "Robin egg highlight colour (HTML hex).");
            EggSpeckleColor = Config.Bind("Shell", "SpeckleColor", "#A24E2E", "Speckle colour (HTML hex).");
            EggSpeckleScale2 = Config.Bind("Shell", "SpeckleScale2", 60f, "Secondary speckle frequency. Higher is finer/denser.");
            EggSpeckleStrength = Config.Bind("Shell", "SpeckleStrength", 1f, "Speckle contrast multiplier.");
            EggMottle = Config.Bind(
                "Shell", "Mottle", 0.35f,
                "Strength of the dark shell mottling. Lower is cleaner blue.");
            EggNormalStrength = Config.Bind(
                "Shell", "NormalStrength", 0.2f,
                "Surface normal strength. Lower flattens the black mottled shading.");
            DecalsEnabled = Config.Bind(
                "Decal", "Enabled", true,
                "Apply a decal matching the palette (alien glyphs, phoenix embers).");
            DecalsRandom = Config.Bind(
                "Decal", "Random", true,
                "Pick a sheet at random for each new egg.");

            new Harmony(Guid).PatchAll();
            OvertimeFlow.Init();
            SelfCheck.Run();
            EggDecals.Audit();
            EggPalette.Init();
            SceneManager.sceneLoaded += OnSceneLoaded;
            Log.LogInfo("Eggstended Play loaded.");
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            OvertimeFlow.ResetForNewScene();
            EggEnlargement.ResetForScene();
            EggPalette.ResetForScene();
            EndUi.ResetBlackout();
            PuzzleBypassFlow.ResetForScene();
            StartCoroutine(PuzzleBypassFlow.SpawnWhenReady());
            StartCoroutine(SelfCheck.LogEggFacts());
        }

        private void Update()
        {
            OvertimeFlow.EnsureHandlers();
            PuzzleBypassFlow.Update();
        }

        internal static void Verbose(string message)
        {
            if (VerboseLogging)
            {
                Log?.LogInfo(message);
            }
        }
    }
}
