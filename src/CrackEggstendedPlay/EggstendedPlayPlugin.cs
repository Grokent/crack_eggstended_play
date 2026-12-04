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
        public const string Version = "0.3.3";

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
        internal static ConfigEntry<bool> ShopEnabled;
        internal static ConfigEntry<bool> BeltPickupEnabled;
        internal static ConfigEntry<float> BeltReachExtra;
        internal static ConfigEntry<float> BadgeGraceSeconds;
        internal static ConfigEntry<float> RigRepairSeconds;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            // Obsolete keys from earlier prototypes. Remove them before binding so the
            // cfg doesn't keep a stale RestLift hovering the egg.
            RemoveStale(Config, new ConfigDefinition("Egg", "RestLift"));
            RemoveStale(Config, new ConfigDefinition("Shell", "SpeckleScale"));
            RemoveStale(Config, new ConfigDefinition("Shell", "SpeckleColor2"));
            RemoveStale(Config, new ConfigDefinition("Shell", "MarkingStrength"));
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
                new ConfigDefinition("Bypass", "Side"),
                new ConfigDefinition("Bypass", "Spacing"),
                new ConfigDefinition("Coat", "ForceStockShader"),
                new ConfigDefinition("Debug", "VerboseLogging"),
                new ConfigDefinition("Debug", "FastCredits"),
                new ConfigDefinition("Debug", "EnableKeys"),
                new ConfigDefinition("Credits", "SkipHoldSeconds"),
                new ConfigDefinition("Credits", "FallbackSeconds"),
                new ConfigDefinition("BabySeal", "Height"),
                new ConfigDefinition("BabySeal", "StrikesToBreak"),
                new ConfigDefinition("BabySeal", "RollsMin"),
                new ConfigDefinition("BabySeal", "RollsMax"),
                new ConfigDefinition("BabySeal", "PillsPerRoll"),
                new ConfigDefinition("BabySeal", "PillWeight"),
                new ConfigDefinition("BabySeal", "SpawnKey"),
                new ConfigDefinition("BabySeal", "SpawnKeyEnabled"),
                new ConfigDefinition("Rig", "KeepMining"),
                new ConfigDefinition("Rig", "GrowRadiusBy"),
                new ConfigDefinition("Rig", "MaxRadius"),
                new ConfigDefinition("Pinata", "Height"),
                new ConfigDefinition("Pinata", "StrikesToBreak"),
                new ConfigDefinition("Pinata", "RollsMin"),
                new ConfigDefinition("Pinata", "RollsMax"),
                new ConfigDefinition("Pinata", "PillsPerRoll"),
                new ConfigDefinition("Pinata", "PillWeight"),
                new ConfigDefinition("Pinata", "SpawnKey"),
                new ConfigDefinition("Pinata", "SpawnKeyEnabled")
            })
            {
                RemoveStale(Config, stale);
            }
            Config.Save();

            RobinEggShell = Config.Bind(
                "Shell", "RobinEgg", true,
                "Recolour the overtime egg shell. Off restores the game's original shell. When on, the Palette key chooses the look.");
            ShellPalette = Config.Bind(
                "Shell", "Palette", "random",
                "Shell look: original (the game's own MAT_EggShell and texture), " +
                "robin (pale blue, rust speckles), redbird (white, bright red speckles), " +
                "phoenix (white with yellow mottling and orange speckles), alien (dark purple shell), " +
                "custom (uses the BaseColor/SpeckleColor/Mottle keys below), or random " +
                "(robin, phoenix or alien chosen per egg).");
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
            ShopEnabled = Config.Bind(
                "Shop", "Enabled", true,
                "Add the Overtime store catalogs and their full work-order chain to the " +
                "story shop. Off leaves the vanilla six catalogs untouched.");
            BeltPickupEnabled = Config.Bind(
                "Deposit", "ExtendedPickup", true,
                "Widen the deposit machine's bucket pickup trigger and scan around the belt " +
                "entrance. Off restores the vanilla pickup.");
            BeltReachExtra = Config.Bind(
                "Deposit", "BeltReachExtra", 1f,
                "Metres added to each horizontal side of the deposit machine's bucket pickup " +
                "trigger. 0 keeps vanilla.");
            BadgeGraceSeconds = Config.Bind(
                "Deposit", "BadgeGraceSeconds", 30f,
                "Seconds the belt pickup stays active after the player's badge is removed. " +
                "0 disables the grace period.");
            RigRepairSeconds = Config.Bind(
                "Rig", "RepairSeconds", 600f,
                "Seconds of continuous story-rig work before it breaks down and needs a wrench repair.");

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
            StoryMiningRig.ResetForScene();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            OvertimeFlow.ResetForNewScene();
            EggEnlargement.ResetForScene();
            EggEnlargement.PrepareSavedOvertimeBeforeBuild();
            EggDeliveryLock.ResetForScene();
            AlienDecalGlow.ResetForScene();
            EggPalette.ResetForScene();
            EndUi.ResetBlackout();
            PuzzleBypassFlow.ResetForScene();
            StoryMiningRig.InitForScene(scene);
            OvertimeWorkOrders.InstallForScene();
            StartCoroutine(PuzzleBypassFlow.SpawnWhenReady());
            StartCoroutine(SelfCheck.LogEggFacts());
        }

        private void Update()
        {
            OvertimeFlow.EnsureHandlers();
            PuzzleBypassFlow.Update();
            StoryMiningRig.Update();
        }

        internal static void Verbose(string message)
        {
            if (VerboseLogging)
            {
                Log?.LogInfo(message);
            }
        }

        /// <summary>
        /// Remove a setting that may no longer be bound. BepInEx keeps keys from the file
        /// that have no matching Bind() in a private OrphanedEntries dictionary, and
        /// Config.Remove only touches the bound Entries dictionary; without this the
        /// stale keys survive Save() and get rewritten every launch.
        /// </summary>
        private static void RemoveStale(ConfigFile config, ConfigDefinition definition)
        {
            config.Remove(definition);
            try
            {
                System.Reflection.PropertyInfo orphaned = typeof(ConfigFile).GetProperty(
                    "OrphanedEntries",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                (orphaned?.GetValue(config) as System.Collections.IDictionary)?.Remove(definition);
            }
            catch (System.Exception ex)
            {
                Log?.LogWarning("[Config] couldn't prune the stale key " + definition + ": " + ex.Message);
            }
        }
    }
}
