using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Startup diagnostics. Catches missing Harmony/reflection targets before a test
    /// run, and logs the egg's real dimensions when the lab scene loads.
    /// </summary>
    internal static class SelfCheck
    {
        internal static void Run()
        {
            List<string> missing = new List<string>();

            Field(typeof(GameEndUI), "content", missing);
            Field(typeof(GameEndUI), "group", missing);
            Field(typeof(GameEndUI), "menu", missing);
            Field(typeof(GameEndUI), "roll", missing);
            Field(typeof(GameEndUI), "statsParent", missing);
            Field(typeof(GameEndUI), "timelapsePanel", missing);
            Field(typeof(GameEndUI), "timelapse", missing);
            Field(typeof(GameEndUI), "_rollGroup", missing);
            Field(typeof(GameEndUI), "_playing", missing);
            Field(typeof(GameEndUI), "_timelapseStarted", missing);
            Field(typeof(GameEndUI), "_timelapseDone", missing);
            Field(typeof(GameEndUI), "_rankState", missing);
            Field(typeof(GameEndUI), "_rank", missing);
            Field(typeof(GameEndUI), "_newBest", missing);
            Field(typeof(GameEndUI), "_names", missing);
            Field(typeof(GameEndUI), "_values", missing);
            foreach (string fast in new[] { "cookedStartDelay", "escapedStartDelay", "rollSpeed", "fadeDuration", "holdBeforeRoll", "delayBeforeMenu" })
            {
                Field(typeof(GameEndUI), fast, missing);
            }

            Method(typeof(GameEndUI), "Play", missing);
            Method(typeof(GameEndController), "ServerEndGame", missing);
            Field(typeof(GameEndController), "_endingUnderway", missing);
            Field(typeof(GameEndController), "_registered", missing);
            Field(typeof(GameEndController), "_eaten", missing);
            Field(typeof(GameEndController), "_debugNames", missing);

            Method(typeof(BreakManager), "StartWork", missing);
            Method(typeof(BreakManager), "RpcPlayClawIntro", missing);
            Method(typeof(BreakManager), "ResetToStartOfDay", missing);
            Method(typeof(ShopApp), "BuildCatalogSidebar", missing);
            Method(typeof(ShopApp), "UpdateCatalogUnlockStates", missing);
            Field(typeof(ShopApp), "catalogs", missing);
            Field(typeof(ShopApp), "catalogListContainer", missing);
            Field(typeof(ShopStateManager), "_catalogs", missing);
            Field(typeof(DailyTaskManager), "_track", missing);
            Property(typeof(DailyTaskManager), "CurrentStep", missing);
            Property(typeof(DailyTaskManager), "Progress", missing);
            Property(typeof(DailyTaskManager), "StepTarget", missing);
            Property(typeof(DailyTaskManager), "StepIndex", missing);
            Method(typeof(DailyTaskManager), "ServerReportResource", missing, typeof(WorkOrderVerb), typeof(ResourceType), typeof(int));
            Method(typeof(DailyTaskManager), "LoadSaveData", missing, typeof(DailyTaskSaveData));
            Method(typeof(DailyTaskManager), "CompleteStep", missing, typeof(WorkOrderStep));
            Method(typeof(DailyTaskManager), "ServerAssignStepTarget", missing);
            Method(typeof(DailyTaskManager), "Awake", missing);
            Method(typeof(DepositMachine), "CalculatePayout", missing, typeof(HeldItem));
            Method(typeof(DepositMachine), "AwardDeposit", missing, typeof(int), typeof(ulong), typeof(string), typeof(ResourceType), typeof(bool), typeof(float));
            Method(typeof(DepositMachine), "OnEnable", missing);
            Method(typeof(DepositMachine), "ServerOnBadgeChanged", missing, typeof(bool));
            Method(typeof(DepositMachine), "HandleTriggerEnter", missing, typeof(Collider));
            Field(typeof(DepositMachine), "detectionTrigger", missing);
            Field(typeof(DepositMachine), "badgeReader", missing);
            Property(typeof(Bucket), "CurrentUnits", missing);
            Property(typeof(Bucket), "ResourceData", missing);

            Method(typeof(MiningRig), "Setup", missing, typeof(Scene));
            Method(typeof(MiningRig), "ServerBinSpot", missing, typeof(Vector3), typeof(MiningRig).MakeByRefType());
            Method(typeof(MiningRig), "BuildBin", missing);
            Method(typeof(MiningRig), "RebuildHose", missing);
            Method(typeof(MiningRig), "AddToBin", missing, typeof(int), typeof(int), typeof(float));
            Method(typeof(MiningRig), "OnDug", missing, typeof(float), typeof(int), typeof(int));
            Method(typeof(MiningRig), "ServerDig", missing);
            Method(typeof(MiningRig), "ServerTakeShell", missing);
            Method(typeof(MiningRig), "FleshUnder", missing, typeof(Vector3), typeof(Vector3), typeof(float), typeof(Vector3).MakeByRefType());
            Method(typeof(MiningRig), "UpdateLegs", missing);
            Method(typeof(MiningRig), "Update", missing);
            Property(typeof(MiningRig), "PlantedAt", missing);
            Method(typeof(MiningRig), "ServerFinish", missing);
            Method(typeof(MiningRig), "ServerSweepForLeftovers", missing);
            Method(typeof(MiningRig), "ServerRegrow", missing);
            Method(typeof(MiningRig), "ServerAutoDetach", missing);
            Method(typeof(MiningRig), "ServerLeaveTank", missing);
            Method(typeof(MiningRig), "ServerPopOff", missing, typeof(bool));
            Field(typeof(MiningRig), "_detachAt", missing);
            Field(typeof(MiningRig), "_spentSpots", missing);
            Field(typeof(MiningRig), "_floorBitten", missing);
            Method(typeof(EggTerrain), "GetTerrainTypeAt", missing, typeof(Vector3));
            Property(typeof(EggTerrain), "TypeRegistry", missing);
            Method(typeof(TerrainTypeRegistry), "GetType", missing, typeof(int));
            Field(typeof(TerrainType), "resourceType", missing);
            Method(typeof(EggTerrainSync), "ServerRigDig", missing, typeof(Vector3), typeof(float), typeof(float), typeof(TerrainType[]), typeof(System.Action<float, int>));
            Method(typeof(MiningRig), "ApplyItemSaveData", missing, typeof(Dictionary<string, string>));
            Field(typeof(MiningRig), "_biteAt", missing);
            Field(typeof(MiningRig), "_spotSurface", missing);
            Field(typeof(MiningRig), "_spotNormal", missing);
            Field(typeof(HeldItem), "maxDurability", missing);
            Field(typeof(HeldItem), "worldInfoKey", missing);
            Method(typeof(HeldItem), "GetInfoAttributes", missing, typeof(List<ItemAttribute>));
            Method(typeof(HeldItem), "GetItemAttributes", missing, typeof(List<ItemAttribute>));
            Method(typeof(HeldItem), "get_ShowsDurability", missing);
            Method(typeof(HeldItem), "get_InfoAnchor", missing);
            Method(typeof(Wrench), "WouldAffect", missing, typeof(RaycastHit));
            Method(typeof(Wrench), "OnSwingHit", missing, typeof(RaycastHit));
            Method(typeof(Wrench), "CmdRepairHit", missing, typeof(NetworkIdentity), typeof(Vector3), typeof(NetworkConnectionToClient));
            Method(typeof(Wrench), "UserCode_CmdRepairHit__NetworkIdentity__Vector3__NetworkConnectionToClient", missing, typeof(NetworkIdentity), typeof(Vector3), typeof(NetworkConnectionToClient));
            Method(typeof(Wrench), "RpcRepairFeedback", missing, typeof(NetworkIdentity), typeof(bool), typeof(float), typeof(Vector3));
            Field(typeof(Wrench), "conditionPerHit", missing);
            Method(typeof(IncrementalTank), "ServerRigLump", missing, typeof(MiningRig), typeof(Vector3), typeof(int), typeof(float));
            Method(typeof(EggTerrainSync), "ServerSpawnFleshPickup", missing, typeof(Vector3), typeof(Vector3), typeof(float), typeof(byte));
            Method(typeof(EggTerrainSync), "ServerReportMinedLayers", missing);
            Method(typeof(EggShellSync), "ServerProcessPeel", missing, typeof(int), typeof(NetworkIdentity), typeof(NetworkConnectionToClient), typeof(bool), typeof(Vector3));
            Method(typeof(WorldSeed), "EggSalt", missing);
            Property(typeof(RunRecord), "RunId", missing);
            Field(typeof(BreakManager), "_endGameStarted", missing);
            Property(typeof(BreakManager), "Network_eggTouchdownTime", missing);
            Property(typeof(BreakManager), "Clock", missing);
            Method(typeof(DayClock), "Unfreeze", missing);
            Method(typeof(DayClock), "Resume", missing);

            Method(typeof(LocalizationManager), "GetText", missing, typeof(string), typeof(System.Random), typeof(string));
            Method(typeof(GameManager), "BackToMenu", missing);
            Method(typeof(MyNetworkManager), "ReturnToMenu", missing, typeof(string));
            Method(typeof(MyNetworkManager), "OnServerReady", missing);
            Method(typeof(SaveManager), "Save", missing);
            Method(typeof(SaveManager), "LoadCheckpoint", missing);
            Property(typeof(SaveManager), "IsLoading", missing);
            Property(typeof(SaveManager), "SaveBlockedReason", missing);
            Method(typeof(SaveFile), "Read", missing);
            Method(typeof(SaveFile), "Write", missing);
            Method(typeof(SaveSlots), "WorldPath", missing);
            Method(typeof(SaveSlots), "BaselinePath", missing);
            Property(typeof(CinematicSequence), "AnyPlaying", missing);
            Method(typeof(CinematicSequence), "Stop", missing);
            Method(typeof(CartCargoBed), "ServerReleaseSlot", missing);
            Method(typeof(Player), "ServerWakeUp", missing);
            Method(typeof(Player), "ServerRecoverTo", missing);
            Method(typeof(Player), "ServerSleepInBed", missing);
            Method(typeof(Player), "RecoverFromLocalRagdoll", missing);
            Field(typeof(Player), "_asleepStanding", missing);
            Property(typeof(Player), "IsAsleep", missing);
            Property(typeof(Player), "IsRagdolled", missing);
            Method(typeof(Bed), "GetForPlayer", missing, typeof(int));
            Property(typeof(Bed), "SleepPoint", missing);
            Method(typeof(MusicDirector), "EnterSleep", missing);
            Method(typeof(HudWaypoints), "Clear", missing, typeof(string));
            Method(typeof(Tips), "MarkSeenQuietly", missing, typeof(string));
            Field(typeof(ToolboxHintWaypoint), "_hinted", missing);
            Field(typeof(CreatureWarningDirector), "calmingStation", missing);
            Field(typeof(ComputerStation), "badgeReader", missing);
            Property(typeof(CreatureWarningDirector), "WarningActive", missing);
            Property(typeof(CreatureWarningDirector), "SolvesThisCycle", missing);
            Method(typeof(CreatureWarningDirector), "ServerDebugSolve", missing);
            Method(typeof(FinanceManager), "Debit", missing);
            Method(typeof(FinanceManager), "Credit", missing);
            Method(typeof(Tips), "ShowNotice", missing, typeof(string));
            foreach (string f in new[] { "gate", "shatteredGate", "explosion", "glowLight", "impactFlash", "_taken" })
            {
                Field(typeof(ExitDoor), f, missing);
            }
            Property(typeof(ExitDoor), "Network_open", missing);
            foreach (string f in new[] { "_sequence", "_cookingForReal", "_piecesRevealed", "_power", "_steamPower", "_firePower", "_spawnedChicken", "_liveChicken", "_cookedChicken", "_steamSystems", "_particlesToStop" })
            {
                Field(typeof(CoopOven), f, missing);
            }
            foreach (string f in new[] { "_movingBox", "_restPos", "_shown", "_boxedChicken", "_lidAnimator", "_roll" })
            {
                Field(typeof(ChickenBox), f, missing);
            }
            Property(typeof(ChickenBox), "Network_state", missing);
            Property(typeof(ChickenBox), "Network_boxedPos", missing);
            Property(typeof(ChickenBox), "Network_boxedRot", missing);
            Property(typeof(ChickenBox), "Network_boxedScale", missing);
            Property(typeof(TerrainSpike), "IsEmbedded", missing);
            Method(typeof(TerrainSpike), "ServerComeLoose", missing);
            Field(typeof(EggMeshGenerator), "_height", missing);
            Field(typeof(EggTerrain), "numChunks", missing);
            Method(typeof(EggTerrain), "ApplyRecipeGrid", missing, typeof(Vector3Int));
            Method(typeof(EggTerrain), "RebuildForRecipe", missing, typeof(Vector3Int));
            Method(typeof(EggShellManager), "RebuildForRecipe", missing, typeof(int), typeof(float));
            Property(typeof(EggShellManager), "InitialChunkCount", missing);
            Method(typeof(EggClawIntro), "RecaptureEggRest", missing);
            Method(typeof(EggClawIntro), "Finish", missing);
            Method(typeof(EggClawIntro), "PlayHatDelivery", missing);
            Method(typeof(EventDirector), "Update", missing);
            Field(typeof(EggClawIntro), "_cargo", missing);
            Field(typeof(EggClawIntro), "_eggRoot", missing);
            Method(typeof(EggVitals), "RecaptureEggCentre", missing);
            Field(typeof(EggShellManager), "_shellMaterial", missing);
            Field(typeof(EggShellManager), "_peelableMaterial", missing);
            Property(typeof(EggSkin), "IsWorn", missing);
            Property(typeof(EggSkin), "Worn", missing);
            Method(typeof(LabGateway), "Open", missing);
            Property(typeof(LabGateway), "HasOpened", missing);

            if (missing.Count == 0)
            {
                EggstendedPlayPlugin.Log?.LogInfo("[SelfCheck] PASS: all Harmony/reflection targets present.");
            }
            else
            {
                EggstendedPlayPlugin.Log?.LogError("[SelfCheck] FAIL: missing " + string.Join(", ", missing));
            }
        }

        internal static void ApplyFastCredits(GameEndUI ui)
        {
            if (ui == null)
            {
                return;
            }
            Set(ui, "cookedStartDelay", 0.5f);
            Set(ui, "escapedStartDelay", 0.5f);
            Set(ui, "rollSpeed", 4000f);
            Set(ui, "fadeDuration", 0.15f);
            Set(ui, "holdBeforeRoll", 0f);
            Set(ui, "delayBeforeMenu", 0.5f);

            TimelapseCreditsPlayer timelapse = FieldValue(ui, "timelapse") as TimelapseCreditsPlayer;
            if (timelapse != null)
            {
                FieldInfo fps = AccessTools.Field(typeof(TimelapseCreditsPlayer), "_framesPerSecond");
                if (fps != null)
                {
                    fps.SetValue(timelapse, 60f);
                }
            }
            EggstendedPlayPlugin.Log?.LogInfo("[SelfCheck] fast credits applied (debug).");
        }

        internal static IEnumerator LogEggFacts()
        {
            for (int frame = 0; frame < 300; frame++)
            {
                EggMeshGenerator mesh = UnityEngine.Object.FindAnyObjectByType<EggMeshGenerator>();
                EggTerrain terrain = UnityEngine.Object.FindAnyObjectByType<EggTerrain>();
                if (mesh != null)
                {
                    float halfHeight = GetFloat(mesh, "_height");
                    float radius = GetFloat(mesh, "_radius");
                    float sharpness = GetFloat(mesh, "_sharpness");
                    float shell = GetFloat(mesh, "_shellThickness");
                    string chunks = "?";
                    string points = "?";
                    string thickness = "?";
                    if (terrain != null)
                    {
                        FieldInfo chunksField = AccessTools.Field(typeof(EggTerrain), "numChunks");
                        FieldInfo pointsField = AccessTools.Field(typeof(EggTerrain), "numPointsPerAxis");
                        FieldInfo thicknessField = AccessTools.Field(typeof(EggTerrain), "terrainThickness");
                        chunks = chunksField != null ? chunksField.GetValue(terrain).ToString() : "?";
                        points = pointsField != null ? pointsField.GetValue(terrain).ToString() : "?";
                        thickness = thicknessField != null ? thicknessField.GetValue(terrain).ToString() : "?";
                    }
                    EggstendedPlayPlugin.Log?.LogInfo(
                        $"[SelfCheck] egg: halfHeight={halfHeight:0.###} totalHeight={halfHeight * 2f:0.###} " +
                        $"radius={radius:0.###} sharpness={sharpness:0.###} shell={shell:0.###} " +
                        $"chunks={chunks} points={points} terrainThickness={thickness}");
                    yield break;
                }
                yield return null;
            }
            EggstendedPlayPlugin.Verbose("[SelfCheck] no EggMeshGenerator found in this scene.");
        }

        private static float GetFloat(object target, string field)
        {
            FieldInfo info = AccessTools.Field(target.GetType(), field);
            if (info == null)
            {
                return -1f;
            }
            object value = info.GetValue(target);
            return value is float f ? f : -1f;
        }

        private static object FieldValue(object target, string field)
        {
            FieldInfo info = AccessTools.Field(target.GetType(), field);
            return info?.GetValue(target);
        }

        private static void Set(object target, string field, object value)
        {
            FieldInfo info = AccessTools.Field(target.GetType(), field);
            if (info == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[SelfCheck] fast credits: field '" + field + "' missing.");
                return;
            }
            info.SetValue(target, value);
        }

        private static void Field(Type type, string name, List<string> missing)
        {
            if (AccessTools.Field(type, name) == null)
            {
                missing.Add(type.Name + "." + name);
            }
        }

        private static void Method(Type type, string name, List<string> missing, params Type[] args)
        {
            MethodInfo method = args.Length == 0 ? AccessTools.Method(type, name) : AccessTools.Method(type, name, args);
            if (method == null)
            {
                missing.Add(type.Name + "." + name + "()");
            }
        }

        private static void Property(Type type, string name, List<string> missing)
        {
            if (AccessTools.Property(type, name) == null)
            {
                missing.Add(type.Name + "." + name);
            }
        }
    }
}
