using System.Collections;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Grows the story egg taller without changing its width and reseeds its veins and
    /// deposits. Applied only when the overtime egg is created, so existing 21 m story
    /// saves still load and play.
    /// </summary>
    internal static class EggEnlargement
    {
        internal static float AppliedHeight;
        internal static int AppliedSeed;
        internal static float TargetRootY;
        internal static bool HasTargetRoot;
        private static float _baseRootY;
        private static float _baseHalf;
        private static bool _baseCaptured;
        private static bool _releaseHeightApplied;
        private static bool _standAdjusted;
        internal static int EggSeed;
        internal static bool EggSeedActive;

        internal static void ResetForScene()
        {
            AppliedHeight = 0f;
            AppliedSeed = 0;
            EggSeed = 0;
            EggSeedActive = false;
            _releaseHeightApplied = false;
            _standAdjusted = false;
            _baseCaptured = false;
            HasTargetRoot = false;
            TargetRootY = 0f;
        }

        internal static void SetSeed(int seed)
        {
            EggSeed = seed;
            EggSeedActive = true;
        }

        internal static IEnumerator ResizeAndRebuild(float totalHeight, bool forceRebuild)
        {
            if (!GameMode.IsStory || totalHeight <= 0f)
            {
                yield break;
            }

            if (forceRebuild && AppliedSeed == EggSeed && Mathf.Abs(AppliedHeight - totalHeight) < 0.01f)
            {
                EggstendedPlayPlugin.Log?.LogInfo($"[Egg] already rebuilt at {totalHeight:0.###} m with seed {EggSeed}; skipping duplicate message.");
                yield break;
            }

            float newHalf = totalHeight * 0.5f;
            EggMeshGenerator mesh = Object.FindAnyObjectByType<EggMeshGenerator>();
            EggTerrain terrain = Object.FindAnyObjectByType<EggTerrain>();
            EggShellManager shell = Object.FindAnyObjectByType<EggShellManager>();
            if (mesh == null || terrain == null || shell == null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Egg] missing mesh/terrain/shell; overtime egg stays at its current size.");
                yield break;
            }

            FieldInfo heightField = AccessTools.Field(typeof(EggMeshGenerator), "_height");
            if (heightField == null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Egg] EggMeshGenerator._height is missing; enlargement skipped.");
                yield break;
            }

            float oldHalf = (float)heightField.GetValue(mesh);
            bool grows = newHalf > oldHalf + 0.01f;
            if (!grows && !forceRebuild)
            {
                AppliedHeight = totalHeight;
                AppliedSeed = EggSeed;
                EggstendedPlayPlugin.Log?.LogInfo($"[Egg] already at {oldHalf * 2f:0.###} m; no rebuild needed.");
                yield break;
            }

            if (grows)
            {
                heightField.SetValue(mesh, newHalf);
                Transform root = mesh.transform.parent != null ? mesh.transform.parent : mesh.transform;
                if (!_baseCaptured)
                {
                    _baseCaptured = true;
                    _baseRootY = root.position.y;
                    _baseHalf = oldHalf;
                }
                Vector3 before = root.position;
                root.position = before + Vector3.up * (newHalf - oldHalf);
                TargetRootY = _baseRootY + (newHalf - _baseHalf);
                HasTargetRoot = true;
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Egg] growing to {totalHeight:0.###} m tall, radius {mesh.Radius:0.###} m, " +
                    $"root Y {before.y:0.###} -> {root.position.y:0.###}.");
            }

            Vector3Int grid = new Vector3Int(7, 12, 7);
            FieldInfo chunksField = AccessTools.Field(typeof(EggTerrain), "numChunks");
            if (chunksField != null)
            {
                Vector3Int chunks = (Vector3Int)chunksField.GetValue(terrain);
                int newY = grows ? Mathf.Max(chunks.y, Mathf.CeilToInt(chunks.y * newHalf / oldHalf)) : chunks.y;
                grid = new Vector3Int(chunks.x, newY, chunks.z);
            }

            EggstendedPlayPlugin.Log?.LogInfo($"[Egg] rebuilding overtime egg: grid {grid}, seed {EggSeed}.");
            // Clear the "already applied" guard so every rebuild re-rolls the palette and
            // decals instead of silently keeping the previous shell. Keep the scene's
            // cached original materials so EGG SHELL ORIGINAL survives a rebuild.
            EggPalette.DropMadeMaterials();
            EggPalette.ApplyOvertimeShell(shell);
            shell.RebuildForRecipe(shell.InitialChunkCount, 1f);
            yield return terrain.RebuildForRecipe(grid);
            EggPalette.RefreshRenderers(shell);

            EggClawIntro claw = Object.FindAnyObjectByType<EggClawIntro>();
            if (claw != null)
            {
                claw.RecaptureEggRest();
                if (!_releaseHeightApplied)
                {
                    FieldInfo releaseField = AccessTools.Field(typeof(EggClawIntro), "_releaseHeight");
                    if (releaseField != null)
                    {
                        float oldRelease = (float)releaseField.GetValue(claw);
                        float extra = EggstendedPlayPlugin.ReleaseHeightExtra;
                        releaseField.SetValue(claw, oldRelease + extra);
                        _releaseHeightApplied = true;
                        EggstendedPlayPlugin.Log?.LogInfo($"[Egg] claw release height {oldRelease:0.###} -> {oldRelease + extra:0.###} m.");
                    }
                }
            }
            EggVitals vitals = Object.FindAnyObjectByType<EggVitals>();
            if (vitals != null)
            {
                vitals.RecaptureEggCentre();
            }

            AdjustStand();

            AppliedHeight = totalHeight;
            AppliedSeed = EggSeed;
            EggstendedPlayPlugin.Log?.LogInfo($"[Egg] overtime egg ready at {totalHeight:0.###} m, seed {EggSeed}.");
        }

        private static void AdjustStand()
        {
            if (_standAdjusted)
            {
                return;
            }
            _standAdjusted = true;
            EggStand stand = Object.FindAnyObjectByType<EggStand>();
            if (stand == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Egg] no EggStand found; pedestal not rescaled.");
                return;
            }
            float radius = EggstendedPlayPlugin.StandRadiusScale;
            float height = EggstendedPlayPlugin.StandHeightScale;

            // The EggStand component sits on a visual-less trigger child called
            // "Stand". The crown the player sees is its sibling "SM_EggStand".
            Transform parent = stand.transform.parent;
            Transform visual = parent != null ? parent.Find("SM_EggStand") : null;
            if (visual == null)
            {
                MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
                foreach (MeshRenderer renderer in renderers)
                {
                    if (renderer != null && renderer.name.IndexOf("SM_EggStand", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        visual = renderer.transform;
                        break;
                    }
                }
            }
            if (visual != null)
            {
                Vector3 scale = visual.localScale;
                Vector3 target = new Vector3(scale.x * radius, scale.y * height, scale.z * radius);
                visual.localScale = target;
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Egg] pedestal visual SM_EggStand scale {scale} -> {target} (radius {radius:0.###}, height {height:0.###}).");
            }
            else
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Egg] SM_EggStand visual not found; pedestal not rescaled.");
            }

            FieldInfo radiusField = AccessTools.Field(typeof(EggStand), "radius");
            float oldRadius = 0f;
            if (radiusField != null && radiusField.GetValue(stand) is float radiusValue)
            {
                oldRadius = radiusValue;
                radiusField.SetValue(stand, oldRadius * radius);
            }
            FieldInfo heightField = AccessTools.Field(typeof(EggStand), "height");
            if (heightField != null && heightField.GetValue(stand) is float oldHeight)
            {
                heightField.SetValue(stand, oldHeight * height);
            }

            if (oldRadius > 0f)
            {
                AdjustStandUvMarkers(stand, oldRadius, radius);
            }
        }

        /// <summary>
        /// The UV messages on the pedestal are not children of the stand: they are
        /// separate world-space text quads and decal projectors placed on the original
        /// 4.7 m crown. Shrinking the crown by 0.92 leaves them floating ~0.4 m outside
        /// the new surface. Move every UV message inside the old crown's radius band
        /// toward the stand axis by the same factor, preserving its original offset from
        /// the surface. Decal projectors move with their text so the marker graphic and
        /// the revealed message stay together.
        /// </summary>
        private static void AdjustStandUvMarkers(EggStand stand, float oldRadius, float radius)
        {
            Vector3 axis = stand.transform.position;
            float minDistance = oldRadius * 0.55f;
            float maxDistance = oldRadius * 1.15f;
            int moved = 0;
            System.Text.StringBuilder names = new System.Text.StringBuilder();
            foreach (Transform transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (transform == null)
                {
                    continue;
                }
                string name = transform.name;
                bool candidate = name.StartsWith("UV_", System.StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("Decal Projector", System.StringComparison.OrdinalIgnoreCase);
                if (!candidate)
                {
                    continue;
                }

                Vector3 position = transform.position;
                if (Mathf.Abs(position.y - axis.y) > 3.5f)
                {
                    continue;
                }
                Vector3 offset = new Vector3(position.x - axis.x, 0f, position.z - axis.z);
                float distance = offset.magnitude;
                if (distance < minDistance || distance > maxDistance)
                {
                    continue;
                }

                transform.position = new Vector3(
                    axis.x + offset.x * radius,
                    position.y,
                    axis.z + offset.z * radius);
                moved++;
                if (names.Length > 0)
                {
                    names.Append(", ");
                }
                names.Append(name);
            }

            if (moved > 0)
            {
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Egg] moved {moved} pedestal UV marker(s) with the crown: {names}.");
            }
        }

        // ------------------------------------------------------------- save marker

        private static string MarkerPath()
        {
            return SaveSlots.WorldPath(SaveSlots.SelectedSlot) + ".overtime";
        }

        internal static void WriteMarker(float height, int seed)
        {
            try
            {
                string runId = RunRecord.RunId ?? "";
                File.WriteAllText(MarkerPath(), runId + "\n" + height.ToString("R") + "\n" + seed);
                EggstendedPlayPlugin.Verbose("[Egg] overtime marker written.");
            }
            catch (System.Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Egg] couldn't write the overtime marker: " + ex.Message);
            }
        }

        internal static bool ReadMarker(out float height, out int seed)
        {
            height = 0f;
            seed = 0;
            try
            {
                string path = MarkerPath();
                if (!File.Exists(path))
                {
                    return false;
                }
                string[] lines = File.ReadAllLines(path);
                if (lines.Length < 3)
                {
                    return false;
                }
                string runId = RunRecord.RunId ?? "";
                if (lines[0] != runId)
                {
                    EggstendedPlayPlugin.Verbose("[Egg] overtime marker belongs to a different run; ignored.");
                    return false;
                }
                height = float.Parse(lines[1], System.Globalization.CultureInfo.InvariantCulture);
                seed = int.Parse(lines[2], System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch (System.Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Egg] couldn't read the overtime marker: " + ex.Message);
                return false;
            }
        }

        internal static void ApplyMarkerAfterLoad()
        {
            if (EggstendedPlayPlugin.Instance != null)
            {
                EggstendedPlayPlugin.Instance.StartCoroutine(ApplyMarkerWhenReady());
            }
        }

        private static IEnumerator ApplyMarkerWhenReady()
        {
            for (int i = 0; i < 600; i++)
            {
                if (!SaveManager.LoadInProgress && SaveManager.Instance != null && Object.FindAnyObjectByType<EggTerrain>() != null)
                {
                    break;
                }
                yield return null;
            }
            yield return null;

            if (!ReadMarker(out float height, out int seed))
            {
                yield break;
            }
            EggstendedPlayPlugin.Log?.LogInfo($"[Egg] overtime marker found ({height:0.###} m, seed {seed}); rebuilding after load.");
            SetSeed(seed);
            yield return ResizeAndRebuild(height, true);
        }
    }

    [HarmonyPatch(typeof(EggClawIntro), "Play")]
    internal static class EggClawIntroPlayPatch
    {
        [HarmonyPrefix]
        private static void Prefix(EggClawIntro __instance)
        {
            if (__instance == null)
            {
                return;
            }
            EggDeliveryLock.Begin("claw play");
            if (EggEnlargement.HasTargetRoot)
            {
                Transform eggRoot = AccessTools.Field(typeof(EggClawIntro), "_eggRoot")?.GetValue(__instance) as Transform;
                if (eggRoot != null)
                {
                    Vector3 position = eggRoot.position;
                    if (Mathf.Abs(position.y - EggEnlargement.TargetRootY) > 0.01f)
                    {
                        EggstendedPlayPlugin.Log?.LogInfo(
                            $"[Egg] claw play: correcting egg root Y {position.y:0.###} -> {EggEnlargement.TargetRootY:0.###}.");
                        eggRoot.position = new Vector3(position.x, EggEnlargement.TargetRootY, position.z);
                    }
                }
            }
            // Recapture at the exact moment the egg moves; a stale client rest height
            // was dropping the 24 m egg to the vanilla 21 m centre.
            __instance.RecaptureEggRest();
            FieldInfo restField = AccessTools.Field(typeof(EggClawIntro), "_eggRestY");
            if (restField != null)
            {
                EggstendedPlayPlugin.Log?.LogInfo($"[Egg] claw play: recaptured rest Y {restField.GetValue(__instance)}.");
            }
        }
    }

    [HarmonyPatch(typeof(WorldSeed), "EggSalt")]
    internal static class WorldSeedEggSaltPatch
    {
        [HarmonyPostfix]
        private static void Postfix(string salt, ref string __result)
        {
            if (EggEnlargement.EggSeedActive && GameMode.IsStory)
            {
                __result = salt + "#overtime" + EggEnlargement.EggSeed;
            }
        }
    }

    [HarmonyPatch(typeof(BreakManager), "ResetToStartOfDay")]
    internal static class BreakManagerResetToStartOfDayPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            if (!OvertimeFlow.SuppressMarker)
            {
                EggEnlargement.ApplyMarkerAfterLoad();
            }
        }
    }
}
