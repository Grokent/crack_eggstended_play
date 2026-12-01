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
        public const string Version = "0.1.1";

        internal static EggstendedPlayPlugin Instance;
        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> VerboseLogging;
        internal static ConfigEntry<float> CreditsSkipHoldSeconds;
        internal static ConfigEntry<float> CreditsFallbackSeconds;
        internal static ConfigEntry<bool> FastCredits;
        internal static ConfigEntry<float> EggTotalHeight;
        internal static ConfigEntry<bool> RobinEggShell;
        internal static ConfigEntry<string> ShellPalette;
        internal static ConfigEntry<string> EggBaseColor;
        internal static ConfigEntry<string> EggBaseDark;
        internal static ConfigEntry<string> EggBaseLight;
        internal static ConfigEntry<string> EggSpeckleColor;
        internal static ConfigEntry<float> EggSpeckleScale2;
        internal static ConfigEntry<float> EggSpeckleStrength;
        internal static ConfigEntry<float> EggReleaseHeightExtra;
        internal static ConfigEntry<float> EggMottle;
        internal static ConfigEntry<float> EggNormalStrength;
        internal static ConfigEntry<bool> DecalsEnabled;
        internal static ConfigEntry<bool> DecalsRandom;
        internal static ConfigEntry<float> EggStandRadiusScale;
        internal static ConfigEntry<float> EggStandHeightScale;
        internal static ConfigEntry<bool> BypassReaderEnabled;
        internal static ConfigEntry<float> BypassReaderHeight;
        internal static ConfigEntry<float> BypassReaderRight;
        internal static ConfigEntry<float> BypassReaderForward;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            // Obsolete keys from earlier prototypes. Remove them before binding so the
            // cfg doesn't keep a stale RestLift hovering the egg.
            Config.Remove(new ConfigDefinition("Egg", "RestLift"));
            Config.Remove(new ConfigDefinition("Shell", "SpeckleScale"));
            Config.Remove(new ConfigDefinition("Shell", "SpeckleColor2"));
            Config.Save();

            VerboseLogging = Config.Bind(
                "Debug", "VerboseLogging", false,
                "Log overtime state transitions and save/reset steps.");
            CreditsSkipHoldSeconds = Config.Bind(
                "Credits", "SkipHoldSeconds", 1.2f,
                "How long Space (or gamepad South) must be held to skip the ending credits.");
            CreditsFallbackSeconds = Config.Bind(
                "Credits", "FallbackSeconds", 600f,
                "If the host's credits never signal completion, start the overtime reset after this many seconds. 0 disables the fallback.");
            FastCredits = Config.Bind(
                "Debug", "FastCredits", false,
                "Shorten the ending's start delay, roll speed and menu delays for testing. Turn off for a real playthrough.");
            EggTotalHeight = Config.Bind(
                "Egg", "TotalHeight", 24f,
                "Overtime egg height in metres. The vanilla story egg is 21 m. Width is never changed.");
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
            EggReleaseHeightExtra = Config.Bind(
                "Egg", "ReleaseHeightExtra", 1f,
                "Extra metres the claw releases the overtime egg above its vanilla drop height.");
            EggStandRadiusScale = Config.Bind(
                "Stand", "RadiusScale", 0.92f,
                "Scales the pedestal prongs inward so they meet the taller egg's narrower lower shell.");
            EggStandHeightScale = Config.Bind(
                "Stand", "HeightScale", 1f,
                "Scales the pedestal vertically.");
            BypassReaderEnabled = Config.Bind(
                "Bypass", "Enabled", true,
                "Spawn the puzzle-bypass card reader on the sedation computer's desk.");
            BypassReaderHeight = Config.Bind(
                "Bypass", "Height", 0f,
                "Vertical offset from the desk badge reader.");
            BypassReaderRight = Config.Bind(
                "Bypass", "Right", 0.08f,
                "Local right offset (towards the monitor) after the reference placement.");
            BypassReaderForward = Config.Bind(
                "Bypass", "Forward", 0.03f,
                "Local forward offset (towards the desk front) after the reference placement.");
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
            Log.LogInfo(
                $"[Config] EggHeight={EggTotalHeight.Value:0.###}, StandRadius={EggStandRadiusScale.Value:0.###}, " +
                $"Base={EggBaseColor.Value}, Mottle={EggMottle.Value:0.###}, Normal={EggNormalStrength.Value:0.###}, " +
                $"SpeckleScale2={EggSpeckleScale2.Value:0.###}, SpeckleStrength={EggSpeckleStrength.Value:0.###}, " +
                $"ReleaseExtra={EggReleaseHeightExtra.Value:0.###}");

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
            if (VerboseLogging != null && VerboseLogging.Value)
            {
                Log?.LogInfo(message);
            }
        }
    }
}
