using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Swaps the overtime egg's shell material for a robin's-egg palette: pale blue
    /// base, dark/light blue shading, reddish-brown speckle tinting.
    /// </summary>
    internal static class EggPalette
    {
        private static readonly List<Material> Made = new List<Material>();
        private static EggShellManager _appliedTo;
        private static Material _shellMat;
        private static Material _peelMat;

        internal static void Init()
        {
            // Config is read lazily when the overtime shell is built.
        }

        internal static void ResetForScene()
        {
            _appliedTo = null;
            _shellMat = null;
            _peelMat = null;
            for (int i = 0; i < Made.Count; i++)
            {
                if (Made[i] != null)
                {
                    Object.Destroy(Made[i]);
                }
            }
            Made.Clear();
        }

        internal static void ApplyOvertimeShell(EggShellManager shell)
        {
            if (shell == null || _appliedTo == shell)
            {
                return;
            }
            if (EggstendedPlayPlugin.RobinEggShell == null || !EggstendedPlayPlugin.RobinEggShell.Value)
            {
                return;
            }

            FieldInfo shellField = AccessTools.Field(typeof(EggShellManager), "_shellMaterial");
            FieldInfo peelField = AccessTools.Field(typeof(EggShellManager), "_peelableMaterial");
            Material source = shellField?.GetValue(shell) as Material;
            if (source == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shell] no shell material to recolour.");
                return;
            }

            Material shellMat = Recolour(source, "MAT_EggShell_Overtime");
            Material peelSource = peelField?.GetValue(shell) as Material;
            Material peelMat = peelSource != null ? Recolour(peelSource, "MAT_EggShell_Peelable_Overtime") : shellMat;

            shellField.SetValue(shell, shellMat);
            if (peelField != null)
            {
                peelField.SetValue(shell, peelMat);
            }
            _shellMat = shellMat;
            _peelMat = peelMat;
            _appliedTo = shell;
            RefreshRenderers(shell);
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Shell] robin palette: source={source.name}, hasBase={shellMat.HasProperty("_BaseColor")}, " +
                $"base={shellMat.GetColor("_BaseColor")}, speckle={shellMat.GetColor("_SurfaceColor1")}, " +
                $"scale {EggstendedPlayPlugin.EggSpeckleScale2.Value:0.#}.");
        }

        internal static void RefreshRenderers(EggShellManager shell)
        {
            if (shell == null)
            {
                return;
            }
            Material shellMat = _shellMat ?? AccessTools.Field(typeof(EggShellManager), "_shellMaterial")?.GetValue(shell) as Material;
            Material peelMat = _peelMat ?? AccessTools.Field(typeof(EggShellManager), "_peelableMaterial")?.GetValue(shell) as Material;
            if (shellMat == null)
            {
                return;
            }

            Transform root = shell.transform.parent != null ? shell.transform.parent : shell.transform;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            int touched = 0;
            string sample = null;
            foreach (MeshRenderer renderer in renderers)
            {
                if (renderer == null)
                {
                    continue;
                }
                Material current = renderer.sharedMaterial;
                if (current == null)
                {
                    continue;
                }
                if (current.name.IndexOf("EggShell_Peelable", System.StringComparison.Ordinal) >= 0)
                {
                    if (peelMat != null && current != peelMat)
                    {
                        renderer.sharedMaterial = peelMat;
                        touched++;
                        sample ??= renderer.name + "->" + peelMat.name;
                    }
                }
                else if (current.name.IndexOf("EggShell", System.StringComparison.Ordinal) >= 0)
                {
                    if (current != shellMat)
                    {
                        renderer.sharedMaterial = shellMat;
                        touched++;
                        sample ??= renderer.name + "->" + shellMat.name;
                    }
                }
            }
            for (int i = 0; i < 14; i++)
            {
                MeshRenderer bucket = shell.GetBucketRenderer(i);
                if (bucket != null && bucket.sharedMaterial != shellMat)
                {
                    bucket.sharedMaterial = shellMat;
                    touched++;
                }
            }
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Shell] refreshed {touched} renderer(s) under {root.name}" +
                (sample != null ? $"; first {sample}" : "") + ".");
        }

        private static Material Recolour(Material source, string name)
        {
            Material mat = new Material(source)
            {
                name = name
            };
            Made.Add(mat);

            Color baseCol = Parse(EggstendedPlayPlugin.EggBaseColor.Value, new Color(0.56f, 0.83f, 0.85f));
            Color dark = Parse(EggstendedPlayPlugin.EggBaseDark.Value, new Color(0.37f, 0.65f, 0.68f));
            Color light = Parse(EggstendedPlayPlugin.EggBaseLight.Value, new Color(0.73f, 0.90f, 0.91f));
            Color speckle = Parse(EggstendedPlayPlugin.EggSpeckleColor.Value, new Color(0.64f, 0.31f, 0.18f));
            float strength = Mathf.Max(0f, EggstendedPlayPlugin.EggSpeckleStrength.Value);

            SetColor(mat, "_BaseColor", baseCol);
            SetColor(mat, "_Color", baseCol);
            SetColor(mat, "_BaseColorDark", dark);
            SetColor(mat, "_BaseColorLight", light);
            // The seasonal egg skin is a global texture overlay (Jack-O-Lantern at
            // Halloween etc.); clear it so the robin palette is not painted over.
            Shader.SetGlobalFloat("_EggTextureAmount", 0f);

            // Surface layer 1 is the primary shell tint (vanilla uses orange here),
            // so it must be the blue. Layer 2 carries the fine rust speckles.
            SetColor(mat, "_SurfaceColor1", baseCol);
            SetColor(mat, "_SurfaceColor2", speckle);

            float mottle = Mathf.Clamp01(EggstendedPlayPlugin.EggMottle.Value);
            SetFloat(mat, "_SurfaceScale1", 8f);
            SetFloat(mat, "_SurfaceScale2", EggstendedPlayPlugin.EggSpeckleScale2.Value);
            SetFloat(mat, "_SurfaceIntensity1", mottle);
            SetFloat(mat, "_SurfaceIntensity2", 1f * strength);
            SetFloat(mat, "_SurfaceBlend", mottle);
            SetFloat(mat, "_PatternIntensity", 1.5f * strength);
            SetFloat(mat, "_NoiseScale", 20f);
            SetFloat(mat, "_NormalStrength", EggstendedPlayPlugin.EggNormalStrength.Value);
            return mat;
        }

        private static Color Parse(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return QualitySettings.activeColorSpace == ColorSpace.Linear ? parsed.linear : parsed;
            }
            return fallback;
        }

        private static void SetColor(Material mat, string property, Color color)
        {
            if (mat.HasProperty(property))
            {
                mat.SetColor(property, color);
            }
        }

        private static void SetFloat(Material mat, string property, float value)
        {
            if (mat.HasProperty(property))
            {
                mat.SetFloat(property, value);
            }
        }
    }
}
