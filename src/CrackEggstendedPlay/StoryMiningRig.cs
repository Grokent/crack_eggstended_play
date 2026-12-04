using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Makes the incremental mining rig usable in story mode. Story has no tank
    /// network, so a story rig builds no bin and no hose. It drops the normal story
    /// flesh chunks at the bite point and peels shell chunks loose so they fall.
    /// The rig also follows the receding layer down towards the core instead of
    /// finishing after one shallow pass, and carries a wrench-serviceable breakdown.
    /// Every patch is gated on <see cref="GameMode.IsStory"/>; incremental is untouched.
    /// </summary>
    internal static class StoryMiningRig
    {
        internal static bool Active => GameMode.IsStory;

        /// <summary>Durability points used by the story rig's repair condition.</summary>
        internal const int RepairMaxDurability = 1000;

        /// <summary>
        /// How far below the outer shell the story rig may follow the terrain. The
        /// incremental recipe's FleshDepth is meaningless for the story egg, so the rig
        /// gets the egg's own size instead.
        /// </summary>
        internal static float StoryDigDepth { get; private set; }

        /// <summary>Layer of the egg terrain, used by the rig-descent probe.</summary>
        internal static int TerrainLayer { get; private set; } = -1;

        private static EggTerrainSync _terrainSync;
        private static EggTerrain _terrain;
        private static EggShellManager _shell;
        private static EggShellSync _shellSync;

        private static MethodInfo _spawnFlesh;
        private static MethodInfo _serverProcessPeel;
        private static FieldInfo _peelableChunks;
        private static FieldInfo _biteAt;
        private static FieldInfo _spotSurface;
        private static FieldInfo _spotNormal;
        private static FieldInfo _heldMaxDurability;
        private static FieldInfo _heldWorldInfoKey;
        private static readonly FieldInfo _workRadiusField = AccessTools.Field(typeof(MiningRig), "_workRadius");
        private static readonly FieldInfo _digRateField = AccessTools.Field(typeof(MiningRig), "_digRate");
        private static FieldInfo _detachAtField;
        private static FieldInfo _spentSpotsField;
        private static FieldInfo _floorBittenField;
        private static MethodInfo _serverLeaveTank;
        private static MethodInfo _serverPopOff;
        private static MethodInfo _serverRegrow;
        private static readonly RaycastHit[] DescentHits = new RaycastHit[16];
        private static bool _firstDescentLogged;

        private static readonly List<PendingPeel> PendingPeels = new List<PendingPeel>();
        private static bool _setupFailedLogged;
        private static bool _peelFailedLogged;
        private static bool _fleshFailedLogged;
        private static bool _firstDropLogged;
        private static bool _firstPeelLogged;

        private struct PendingPeel
        {
            public int ChunkId;
            public float ExpiresAt;
        }

        internal static void InitForScene(Scene scene)
        {
            ResetForScene();
            if (!Active)
            {
                return;
            }
            if (!SceneHasEgg(scene))
            {
                return;
            }

            if (FindOne<EggMeshGenerator>(scene) == null ||
                FindOne<EggTerrain>(scene) == null ||
                FindOne<EggShellManager>(scene) == null ||
                FindOne<EggShellSync>(scene) == null ||
                FindOne<EggTerrainSync>(scene) == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Rig] story egg components incomplete; story rigs disabled.");
                return;
            }

            try
            {
                // The game only calls this from IncrementalScene. Story rigs need the
                // same static egg references and prefab registration.
                MiningRig.Setup(scene);
                _terrainSync = FindOne<EggTerrainSync>(scene);
                _shell = FindOne<EggShellManager>(scene);
                _shellSync = FindOne<EggShellSync>(scene);
                if (_shellSync == null && _shell != null)
                {
                    _shellSync = _shell.GetComponent<EggShellSync>();
                }
                if (_shell != null)
                {
                    _shell.ChunkLoose -= OnChunkLoose;
                    _shell.ChunkLoose += OnChunkLoose;
                }

                _spawnFlesh = AccessTools.Method(
                    typeof(EggTerrainSync), "ServerSpawnFleshPickup",
                    new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(byte) });
                _serverProcessPeel = AccessTools.Method(
                    typeof(EggShellSync), "ServerProcessPeel",
                    new[] { typeof(int), typeof(NetworkIdentity), typeof(NetworkConnectionToClient), typeof(bool), typeof(Vector3) });
                _peelableChunks = AccessTools.Field(typeof(EggShellManager), "_peelableChunks");
                _biteAt = AccessTools.Field(typeof(MiningRig), "_biteAt");
                _spotSurface = AccessTools.Field(typeof(MiningRig), "_spotSurface");
                _spotNormal = AccessTools.Field(typeof(MiningRig), "_spotNormal");
                _heldMaxDurability = AccessTools.Field(typeof(HeldItem), "maxDurability");
                _heldWorldInfoKey = AccessTools.Field(typeof(HeldItem), "worldInfoKey");
                _detachAtField = AccessTools.Field(typeof(MiningRig), "_detachAt");
                _spentSpotsField = AccessTools.Field(typeof(MiningRig), "_spentSpots");
                _floorBittenField = AccessTools.Field(typeof(MiningRig), "_floorBitten");
                _serverLeaveTank = AccessTools.Method(typeof(MiningRig), "ServerLeaveTank");
                _serverPopOff = AccessTools.Method(typeof(MiningRig), "ServerPopOff");
                _serverRegrow = AccessTools.Method(typeof(MiningRig), "ServerRegrow");

                EggMeshGenerator mesh = FindOne<EggMeshGenerator>(scene);
                StoryDigDepth = mesh != null
                    ? Mathf.Max(8f, Mathf.Max(mesh.Height, mesh.Radius) + 4f)
                    : 24f;
                _terrain = FindOne<EggTerrain>(scene);
                TerrainLayer = _terrain != null ? _terrain.gameObject.layer : -1;

                EnsureRepairPrefabs();

                EggstendedPlayPlugin.Log?.LogInfo(
                    "[Rig] story rigs ready: terrain=" + (_terrainSync != null) +
                    " shell=" + (_shell != null) +
                    " fleshSpawn=" + (_spawnFlesh != null) +
                    " peel=" + (_serverProcessPeel != null) +
                    " legReach=" + StoryDigDepth.ToString("0.#") +
                    " repairSeconds=" + EggstendedPlayPlugin.RigRepairSeconds.Value + ".");
            }
            catch (Exception ex)
            {
                if (!_setupFailedLogged)
                {
                    _setupFailedLogged = true;
                    EggstendedPlayPlugin.Log?.LogWarning("[Rig] story setup failed: " + ex);
                }
            }
        }

        /// <summary>
        /// Story rigs get a plain repair component and a real durability pool. The
        /// component is a plain MonoBehaviour, so adding it to the prefab asset is
        /// safe for Mirror; the durability itself rides HeldItem's existing SyncVar.
        /// </summary>
        private static void EnsureRepairPrefabs()
        {
            MiningRig[] prefabs = Resources.LoadAll<MiningRig>("Incremental/Rigs");
            for (int i = 0; i < prefabs.Length; i++)
            {
                MiningRig prefab = prefabs[i];
                if (prefab == null)
                {
                    continue;
                }
                EnsureStoryPrefab(prefab);
                float radius = _workRadiusField != null ? (float)_workRadiusField.GetValue(prefab) : 0f;
                float rate = _digRateField != null ? (float)_digRateField.GetValue(prefab) : 0f;
                EggstendedPlayPlugin.Log?.LogInfo(
                    "[Rig] story prefab " + prefab.name +
                    ": workRadius=" + radius.ToString("0.##") +
                    " digRate=" + rate.ToString("0.###") + ".");
            }
        }

        /// <summary>
        /// Gives one rig prefab the story-mode durability, world-info key and repair
        /// component. Called for every rig found in Resources/Incremental/Rigs and again
        /// for each rig sold in the shop, so Mk II and Mk III cannot miss the setup.
        /// </summary>
        internal static void EnsureStoryPrefab(MiningRig prefab)
        {
            if (prefab == null)
            {
                return;
            }
            if (_heldMaxDurability == null)
            {
                _heldMaxDurability = AccessTools.Field(typeof(HeldItem), "maxDurability");
            }
            if (_heldWorldInfoKey == null)
            {
                _heldWorldInfoKey = AccessTools.Field(typeof(HeldItem), "worldInfoKey");
            }
            if (_heldMaxDurability != null &&
                (int)_heldMaxDurability.GetValue(prefab) < RepairMaxDurability)
            {
                _heldMaxDurability.SetValue(prefab, RepairMaxDurability);
            }
            // HeldItem.ShowInfo is false without a world info key, which is why the
            // world-info panel never appeared over the rig.
            if (_heldWorldInfoKey != null)
            {
                _heldWorldInfoKey.SetValue(prefab, "Info_MiningRig");
            }
            if (prefab.GetComponent<MiningRigRepair>() == null)
            {
                prefab.gameObject.AddComponent<MiningRigRepair>();
            }
        }

        internal static void ResetForScene()
        {
            if (_shell != null)
            {
                _shell.ChunkLoose -= OnChunkLoose;
            }
            _shell = null;
            _shellSync = null;
            _terrain = null;
            _terrainSync = null;
            StoryDigDepth = 0f;
            TerrainLayer = -1;
            PendingPeels.Clear();
        }

        internal static void Update()
        {
            if (!Active)
            {
                PendingPeels.Clear();
                return;
            }
            if (!NetworkServer.active || _shell == null || _shellSync == null ||
                _serverProcessPeel == null || PendingPeels.Count == 0)
            {
                return;
            }
            if (SaveManager.LoadInProgress || _shell.IsReplaying)
            {
                return;
            }

            float now = Time.time;
            for (int i = PendingPeels.Count - 1; i >= 0; i--)
            {
                PendingPeel pending = PendingPeels[i];
                if (now > pending.ExpiresAt)
                {
                    PendingPeels.RemoveAt(i);
                    continue;
                }
                if (!_shell.HasPeelableChunk(pending.ChunkId))
                {
                    // ReleaseChunk fires before FlushPendingRelease, so retry next frame.
                    continue;
                }
                if (!NearWorkingRig(pending.ChunkId))
                {
                    PendingPeels.RemoveAt(i);
                    continue;
                }

                PendingPeels.RemoveAt(i);
                try
                {
                    if (!_firstPeelLogged)
                    {
                        _firstPeelLogged = true;
                        EggstendedPlayPlugin.Log?.LogInfo("[Rig] peeling shell chunk " + pending.ChunkId + ".");
                    }
                    _serverProcessPeel.Invoke(_shellSync, new object[]
                    {
                        pending.ChunkId, null, null, false, default(Vector3)
                    });
                }
                catch (Exception ex)
                {
                    if (!_peelFailedLogged)
                    {
                        _peelFailedLogged = true;
                        EggstendedPlayPlugin.Log?.LogWarning("[Rig] shell peel failed: " + ex);
                    }
                }
            }
        }

        /// <summary>
        /// Story-mode replacement for the tank credit: spawn the same falling flesh
        /// pickups a story tool makes at the bite point.
        /// </summary>
        internal static void SpawnFleshForDig(MiningRig rig, float volume, int layer)
        {
            if (!Active || !NetworkServer.active || rig == null || volume <= 0f)
            {
                return;
            }
            if (_terrainSync == null || _spawnFlesh == null)
            {
                return;
            }

            Vector3 at = _biteAt != null
                ? (Vector3)_biteAt.GetValue(rig)
                : (_spotSurface != null ? (Vector3)_spotSurface.GetValue(rig) : rig.transform.position);
            Vector3 normal = _spotNormal != null ? (Vector3)_spotNormal.GetValue(rig) : rig.transform.up;

            if (!_firstDropLogged)
            {
                _firstDropLogged = true;
                EggstendedPlayPlugin.Log?.LogInfo(
                    "[Rig] first story flesh drop at " + at.ToString("F1") + " volume " + volume.ToString("0.###") + ".");
            }

            try
            {
                _terrainSync.ServerByType(volume, layer, (part, partLayer) =>
                {
                    if (part <= 0f)
                    {
                        return;
                    }
                    _spawnFlesh.Invoke(_terrainSync, new object[] { at, normal, part, (byte)partLayer });
                });
            }
            catch (Exception ex)
            {
                if (!_fleshFailedLogged)
                {
                    _fleshFailedLogged = true;
                    EggstendedPlayPlugin.Log?.LogWarning("[Rig] story flesh drop failed: " + ex);
                }
            }
        }

        /// <summary>Depth used by the leg raycast; the base value is a property call.</summary>
        internal static float LegDepth()
        {
            return Active && StoryDigDepth > 0f ? StoryDigDepth : IncrementalEgg.FleshDepth;
        }

        /// <summary>
        /// The movable layer depth. The rig clears this far below the current body
        /// before ServerFinish; each descent adds to it, so the drill follows the
        /// chassis instead of jumping to the bottom of the hole.
        /// </summary>
        internal static float DigDepth(MiningRig rig)
        {
            if (!Active || rig == null)
            {
                return IncrementalEgg.FleshDepth;
            }

            float depth = 0.5f;
            if (MiningRig.OnOuterSurface(rig.PlantedAt, out Vector3 surface, out Vector3 normal))
            {
                float descent = Vector3.Dot(surface - rig.PlantedAt, normal) + 0.15f;
                depth += Mathf.Max(0f, descent);
            }
            return depth;
        }

        internal static IEnumerable<CodeInstruction> ReplaceFleshDepth(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo digDepth = AccessTools.Method(typeof(StoryMiningRig), nameof(DigDepth));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call &&
                    instruction.operand is MethodInfo method &&
                    method.DeclaringType == typeof(IncrementalEgg) &&
                    method.Name == "get_FleshDepth")
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, digDepth);
                }
                else
                {
                    yield return instruction;
                }
            }
        }

        /// <summary>
        /// A point above the rig for the world-info card. The rig root sits on the egg
        /// surface, so without this the card would sit inside the chassis.
        /// </summary>
        internal static Transform GetInfoAnchor(MiningRig rig)
        {
            if (rig == null)
            {
                return null;
            }
            Transform existing = rig.transform.Find("ModInfoAnchor");
            if (existing != null)
            {
                return existing;
            }

            GameObject anchorObject = new GameObject("ModInfoAnchor");
            Transform anchor = anchorObject.transform;
            anchor.SetParent(rig.transform, false);
            float top = 1.5f;
            Renderer[] renderers = rig.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }
                Vector3 local = rig.transform.InverseTransformPoint(renderer.bounds.max);
                top = Mathf.Max(top, local.y);
            }
            anchor.localPosition = new Vector3(0f, top + 0.35f, 0f);
            return anchor;
        }

        /// <summary>Re-derive the repair wear after a save load.</summary>
        internal static void OnLoaded(MiningRig rig)
        {
            if (!Active || rig == null)
            {
                return;
            }
            MiningRigRepair repair = rig.GetComponent<MiningRigRepair>();
            repair?.SyncFromDurability();
        }

        /// <summary>
        /// Called only from ServerFinish, which is the incremental "area clear" signal:
        /// the grid has been swept and no bite removed anything. If the next layer is
        /// mineable, lower the chassis one step and restart the grid instead of
        /// finishing. Containment or no next layer lets the normal finish/detach run.
        /// </summary>
        internal static bool TryDescendAndRestart(MiningRig rig)
        {
            if (!Active || rig == null || rig.IsDone || rig.IsBroken)
            {
                return false;
            }
            if (_terrain == null || TerrainLayer < 0 || _serverRegrow == null)
            {
                return false;
            }

            Vector3 normal = rig.transform.up;
            Vector3 at = rig.PlantedAt;
            Vector3 origin = at + normal * 1.5f;
            int count = Physics.RaycastNonAlloc(
                origin,
                -normal,
                DescentHits,
                30f,
                1 << TerrainLayer,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            float nearest = float.MaxValue;
            RaycastHit floor = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = DescentHits[i];
                if (candidate.collider == null ||
                    candidate.collider.GetComponentInParent<EggTerrain>() == null ||
                    candidate.distance >= nearest)
                {
                    continue;
                }
                nearest = candidate.distance;
                floor = candidate;
                found = true;
            }
            if (!found)
            {
                return false;
            }

            int typeId = _terrain.GetTerrainTypeAt(floor.point + normal * 0.05f);
            TerrainType type = _terrain.TypeRegistry != null ? _terrain.TypeRegistry.GetType(typeId) : null;
            if (type == null || type.resourceType == ResourceType.EggContainmentPlating)
            {
                return false;
            }

            Vector3 desired = floor.point + normal * 0.15f;
            float gap = Vector3.Dot(at - desired, normal);
            if (gap <= 0.05f)
            {
                return false;
            }

            float step = Mathf.Min(0.35f, gap);
            rig.Network_plantPos = at - normal * step;

            if (_spentSpotsField?.GetValue(rig) is HashSet<int> spent)
            {
                spent.Clear();
            }
            if (_floorBittenField?.GetValue(rig) is HashSet<int> floorBitten)
            {
                floorBitten.Clear();
            }
            _serverRegrow.Invoke(rig, null);

            if (!_firstDescentLogged)
            {
                _firstDescentLogged = true;
                EggstendedPlayPlugin.Log?.LogInfo(
                    "[Rig] area clear; descending " + step.ToString("0.##") + " m toward the next layer.");
            }
            return true;
        }

        /// <summary>
        /// Incremental rigs only auto-detach when the RigAutoDetach upgrade is owned.
        /// Story rigs should always pop off once they have nothing left to mine, using
        /// the same delayed ServerPopOff(thrown: true) path.
        /// </summary>
        internal static void StoryAutoDetach(MiningRig rig)
        {
            if (rig == null || _detachAtField == null)
            {
                return;
            }

            float detachAt = (float)_detachAtField.GetValue(rig);
            if (detachAt < 0f)
            {
                _detachAtField.SetValue(rig, Time.time + 1.5f);
                return;
            }
            if (Time.time < detachAt)
            {
                return;
            }

            _serverLeaveTank?.Invoke(rig, null);
            rig.Network_fellOff = true;
            _serverPopOff?.Invoke(rig, new object[] { true });
        }

        /// <summary>
        /// The ending reset removes the egg, scaffolds and tools. Any rig still planted on
        /// the old egg would be sealed inside the replacement egg, so pop every planted rig
        /// off the surface before the checkpoint is saved. Works for broken and finished
        /// rigs too, which the normal auto-detach path deliberately leaves planted.
        /// </summary>
        internal static int ServerDetachAllRigs()
        {
            if (!NetworkServer.active)
            {
                return 0;
            }

            MethodInfo popOff = _serverPopOff ?? AccessTools.Method(typeof(MiningRig), "ServerPopOff");
            MethodInfo leaveTank = _serverLeaveTank ?? AccessTools.Method(typeof(MiningRig), "ServerLeaveTank");
            MiningRig[] rigs = UnityEngine.Object.FindObjectsByType<MiningRig>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            int detached = 0;
            for (int i = 0; i < rigs.Length; i++)
            {
                MiningRig rig = rigs[i];
                if (rig == null || !rig.IsPlanted)
                {
                    continue;
                }
                try
                {
                    // Undo the planted-phase trigger so the rig collides with the egg on
                    // the way down instead of falling through it.
                    Collider collider = rig.GetComponent<Collider>();
                    if (collider != null)
                    {
                        collider.isTrigger = false;
                    }
                    leaveTank?.Invoke(rig, null);
                    rig.Network_fellOff = true;
                    popOff?.Invoke(rig, new object[] { true });
                    detached++;
                }
                catch (Exception ex)
                {
                    EggstendedPlayPlugin.Log?.LogWarning(
                        "[Rig] couldn't detach " + rig.name + " for the reset: " + ex.Message);
                }
            }

            if (detached > 0)
            {
                EggstendedPlayPlugin.Log?.LogInfo(
                    "[Rig] detached " + detached + " planted rig(s) before the overtime reset.");
            }
            return detached;
        }

        private static void OnChunkLoose(int chunkId)
        {
            if (!Active || !NetworkServer.active || SaveManager.LoadInProgress)
            {
                return;
            }
            if (_shell != null && _shell.IsReplaying)
            {
                return;
            }
            if (PendingPeels.Count >= 64 || !AnyRigWorking())
            {
                return;
            }
            PendingPeels.Add(new PendingPeel
            {
                ChunkId = chunkId,
                ExpiresAt = Time.time + 2f
            });
        }

        /// <summary>
        /// Only auto-peel chunks in the working circle of a planted rig, so a rig in
        /// one corner cannot peel the whole egg.
        /// </summary>
        private static bool NearWorkingRig(int chunkId)
        {
            if (_peelableChunks == null)
            {
                return true;
            }
            Dictionary<int, EggShellChunk> chunks =
                _peelableChunks.GetValue(_shell) as Dictionary<int, EggShellChunk>;
            if (chunks == null || !chunks.TryGetValue(chunkId, out EggShellChunk chunk) || chunk == null)
            {
                return false;
            }
            Vector3 center = chunk.WorldCenter;
            IReadOnlyList<MiningRig> rigs = MiningRig.All;
            for (int i = 0; i < rigs.Count; i++)
            {
                MiningRig rig = rigs[i];
                if (rig == null || !rig.IsPlanted || rig.IsDone)
                {
                    continue;
                }
                float reach = rig.PlantedRadius + 2.5f;
                if ((rig.PlantedAt - center).sqrMagnitude <= reach * reach)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool AnyRigWorking()
        {
            IReadOnlyList<MiningRig> rigs = MiningRig.All;
            for (int i = 0; i < rigs.Count; i++)
            {
                MiningRig rig = rigs[i];
                if (rig != null && rig.IsPlanted && !rig.IsDone)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool SceneHasEgg(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<EggTerrain>(true) != null)
                {
                    return true;
                }
            }
            return false;
        }

        private static T FindOne<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerDig")]
    internal static class StoryMiningRigServerDigDepthPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return StoryMiningRig.ReplaceFleshDepth(instructions);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerSweepForLeftovers")]
    internal static class StoryMiningRigSweepDepthPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return StoryMiningRig.ReplaceFleshDepth(instructions);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerFinish")]
    internal static class StoryMiningRigFinishDepthPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return StoryMiningRig.ReplaceFleshDepth(instructions);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "UpdateLegs")]
    internal static class StoryMiningRigLegDepthPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo legDepth = AccessTools.Method(typeof(StoryMiningRig), nameof(StoryMiningRig.LegDepth));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call &&
                    instruction.operand is MethodInfo method &&
                    method.DeclaringType == typeof(IncrementalEgg) &&
                    method.Name == "get_FleshDepth")
                {
                    yield return new CodeInstruction(OpCodes.Call, legDepth);
                }
                else
                {
                    yield return instruction;
                }
            }
        }
    }

    [HarmonyPatch(typeof(EggTerrainSync), "ServerRigDig")]
    internal static class StoryMiningRigContainmentPatch
    {
        private static TerrainType[] _lastBreakable;
        private static TerrainType[] _filteredBreakable;

        [HarmonyPrefix]
        private static void Prefix(ref TerrainType[] breakable)
        {
            if (!StoryMiningRig.Active || breakable == null)
            {
                return;
            }
            if (_filteredBreakable != null && ReferenceEquals(breakable, _lastBreakable))
            {
                breakable = _filteredBreakable;
                return;
            }

            List<TerrainType> allowed = new List<TerrainType>(breakable.Length);
            for (int i = 0; i < breakable.Length; i++)
            {
                TerrainType type = breakable[i];
                if (type != null && type.resourceType != ResourceType.EggContainmentPlating)
                {
                    allowed.Add(type);
                }
            }
            _lastBreakable = breakable;
            _filteredBreakable = allowed.ToArray();
            breakable = _filteredBreakable;
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerFinish")]
    internal static class StoryMiningRigFinishDescentPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(MiningRig __instance)
        {
            if (!StoryMiningRig.Active)
            {
                return true;
            }
            if (__instance == null || __instance.IsBroken)
            {
                return true;
            }
            return !StoryMiningRig.TryDescendAndRestart(__instance);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerAutoDetach")]
    internal static class StoryMiningRigAutoDetachPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(MiningRig __instance)
        {
            if (!StoryMiningRig.Active)
            {
                return true;
            }
            if (__instance != null && !__instance.IsBroken)
            {
                StoryMiningRig.StoryAutoDetach(__instance);
            }
            // A broken rig must stay planted for the wrench, and a finished one uses
            // StoryAutoDetach above instead of the incremental upgrade gate.
            return false;
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerBinSpot")]
    internal static class StoryMiningRigBinSpotPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Vector3 rigSpot, ref MiningRig share, ref Vector3 __result)
        {
            if (!StoryMiningRig.Active)
            {
                return true;
            }
            // Story has no EggChuck or ScissorLift to place a tank against.
            share = null;
            __result = rigSpot;
            return false;
        }
    }

    [HarmonyPatch(typeof(MiningRig), "BuildBin")]
    internal static class StoryMiningRigBuildBinPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !StoryMiningRig.Active;
        }
    }

    [HarmonyPatch(typeof(MiningRig), "RebuildHose")]
    internal static class StoryMiningRigRebuildHosePatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !StoryMiningRig.Active;
        }
    }

    [HarmonyPatch(typeof(MiningRig), "AddToBin")]
    internal static class StoryMiningRigAddToBinPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !StoryMiningRig.Active;
        }
    }

    [HarmonyPatch(typeof(MiningRig), "OnDug")]
    internal static class StoryMiningRigOnDugPatch
    {
        [HarmonyPostfix]
        private static void Postfix(MiningRig __instance, float volume, int layer)
        {
            StoryMiningRig.SpawnFleshForDig(__instance, volume, layer);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerDig")]
    internal static class StoryMiningRigDigBrokenPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(MiningRig __instance)
        {
            return !(StoryMiningRig.Active && __instance.IsBroken);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ServerTakeShell")]
    internal static class StoryMiningRigShellBrokenPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(MiningRig __instance)
        {
            return !(StoryMiningRig.Active && __instance.IsBroken);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "ApplyItemSaveData")]
    internal static class StoryMiningRigLoadedPatch
    {
        [HarmonyPostfix]
        private static void Postfix(MiningRig __instance)
        {
            StoryMiningRig.OnLoaded(__instance);
        }
    }

    [HarmonyPatch(typeof(MiningRig), "Update")]
    internal static class StoryMiningRigPlantedTransformPatch
    {
        [HarmonyPostfix]
        private static void Postfix(MiningRig __instance)
        {
            if (!StoryMiningRig.Active || __instance == null)
            {
                return;
            }

            // While planted the rig is a trigger so egg chunks and small pickups fall
            // through it instead of being trapped under the chassis. QueryTriggerInteraction.Collide
            // is used by the interact, world-info and wrench raycasts, so the rig stays
            // targetable while it is a trigger.
            bool planted = __instance.IsPlanted;
            Collider collider = __instance.GetComponent<Collider>();
            if (collider != null && collider.isTrigger != planted)
            {
                collider.isTrigger = planted;
            }
            if (!planted)
            {
                return;
            }

            // _plantPos is lowered by the descent tick; clients need to follow the
            // SyncVar because MiningRig has no hook on it.
            Vector3 at = __instance.PlantedAt;
            __instance.transform.position = at;
            Rigidbody body = __instance.GetComponent<Rigidbody>();
            if (body != null && body.isKinematic)
            {
                body.position = at;
            }
        }
    }

    [HarmonyPatch(typeof(IncrementalTank), "ServerRigLump")]
    internal static class StoryMiningRigLumpPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !StoryMiningRig.Active;
        }
    }
}
