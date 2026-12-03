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

        // The scene's own serialized materials, captured before the first recolour.
        // "original" restores these exact references, including their textures.
        private static EggShellManager _originalShell;
        private static Material _originalShellMat;
        private static Material _originalPeelMat;
        private static bool _originalCaptured;

        internal static void Init()
        {
            // Config is read lazily when the overtime shell is built.
        }

        internal static void ResetForScene()
        {
            _appliedTo = null;
            _shellMat = null;
            _peelMat = null;
            _originalShell = null;
            _originalShellMat = null;
            _originalPeelMat = null;
            _originalCaptured = false;
            DestroyMade();
        }

        /// <summary>Drop palette clones but keep the scene's cached originals.</summary>
        internal static void DropMadeMaterials()
        {
            _appliedTo = null;
            _shellMat = null;
            _peelMat = null;
            DestroyMade();
        }

        private static void DestroyMade()
        {
            for (int i = 0; i < Made.Count; i++)
            {
                if (Made[i] != null)
                {
                    Object.Destroy(Made[i]);
                }
            }
            Made.Clear();
        }

        private static void CaptureOriginal(EggShellManager shell)
        {
            if (_originalCaptured && _originalShell == shell)
            {
                return;
            }
            FieldInfo shellField = AccessTools.Field(typeof(EggShellManager), "_shellMaterial");
            FieldInfo peelField = AccessTools.Field(typeof(EggShellManager), "_peelableMaterial");
            _originalShell = shell;
            _originalShellMat = shellField?.GetValue(shell) as Material;
            _originalPeelMat = peelField?.GetValue(shell) as Material;
            _originalCaptured = true;
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Shell] original material cached: {(_originalShellMat != null ? _originalShellMat.name : "null")}, " +
                $"peelable {(_originalPeelMat != null ? _originalPeelMat.name : "null")}.");
        }

        internal static void ApplyOvertimeShell(EggShellManager shell)
        {
            if (shell == null || _appliedTo == shell)
            {
                return;
            }

            CaptureOriginal(shell);
            string requested = RequestedPaletteName();
            if (string.Equals(requested, "original", System.StringComparison.OrdinalIgnoreCase) ||
                EggstendedPlayPlugin.RobinEggShell == null || !EggstendedPlayPlugin.RobinEggShell.Value)
            {
                ApplyOriginal(shell);
                return;
            }

            FieldInfo shellField = AccessTools.Field(typeof(EggShellManager), "_shellMaterial");
            FieldInfo peelField = AccessTools.Field(typeof(EggShellManager), "_peelableMaterial");
            Material source = _originalShellMat ?? shellField?.GetValue(shell) as Material;
            if (source == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shell] no shell material to recolour.");
                return;
            }

            _resolvedLook = ResolveLook(out string chosenName);
            ActivePaletteName = chosenName;
            EggstendedPlayPlugin.Log?.LogInfo($"[Shell] palette chosen: {chosenName}.");

            Material shellMat = Recolour(source, "MAT_EggShell_Overtime");
            Material peelMat = _originalPeelMat != null
                ? Recolour(_originalPeelMat, "MAT_EggShell_Peelable_Overtime")
                : shellMat;

            shellField.SetValue(shell, shellMat);
            if (peelField != null)
            {
                peelField.SetValue(shell, peelMat);
            }
            _shellMat = shellMat;
            _peelMat = peelMat;
            _appliedTo = shell;
            RefreshRenderers(shell);
            EggDecals.ApplyForPalette(chosenName);
            AlienDecalGlow.ApplyForPalette(chosenName, shell);
            FleshTint.ApplyForPalette(chosenName);
            LogMaterialOnce(shellMat);
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Shell] palette applied: source={source.name}, hasBase={shellMat.HasProperty("_BaseColor")}, " +
                $"base={shellMat.GetColor("_BaseColor")}, speckle={shellMat.GetColor("_SurfaceColor1")}, " +
                $"scale {EggstendedPlayPlugin.EggSpeckleScale2.Value:0.#}.");
        }

        private static bool ApplyOriginal(EggShellManager shell)
        {
            if (!_originalCaptured || _originalShellMat == null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Shell] original material was not available to restore.");
                return false;
            }
            FieldInfo shellField = AccessTools.Field(typeof(EggShellManager), "_shellMaterial");
            FieldInfo peelField = AccessTools.Field(typeof(EggShellManager), "_peelableMaterial");
            shellField.SetValue(shell, _originalShellMat);
            peelField?.SetValue(shell, _originalPeelMat);
            _shellMat = _originalShellMat;
            _peelMat = _originalPeelMat;
            _appliedTo = shell;
            ActivePaletteName = "original";
            RefreshRenderers(shell);
            EggDecals.ApplyOriginal();
            AlienDecalGlow.Clear();
            EggstendedPlayPlugin.Log?.LogInfo($"[Shell] original material restored: {_originalShellMat.name}.");
            return true;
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
            if (peelMat == null)
            {
                // The game falls back to the shell material when no peelable material is set.
                peelMat = shellMat;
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

            if (touched == 0)
            {
                // After a checkpoint reload the shell can sit under a root this manager no
                // longer sees. Fall back to sweeping every renderer that still carries an
                // EggShell material.
                foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    Material current = renderer != null ? renderer.sharedMaterial : null;
                    if (current == null)
                    {
                        continue;
                    }
                    string n = current.name;
                    if (n.IndexOf("EggShell_Peelable", System.StringComparison.Ordinal) >= 0 && peelMat != null)
                    {
                        renderer.sharedMaterial = peelMat;
                        touched++;
                    }
                    else if (n.IndexOf("EggShell", System.StringComparison.Ordinal) >= 0)
                    {
                        renderer.sharedMaterial = shellMat;
                        touched++;
                    }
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

            Look look = _resolvedLook;

            SetColor(mat, "_BaseColor", look.Base);
            SetColor(mat, "_Color", look.Base);
            SetColor(mat, "_BaseColorDark", look.Dark);
            SetColor(mat, "_BaseColorLight", look.Light);
            // The seasonal egg skin is a global texture overlay (Jack-O-Lantern at
            // Halloween etc.). The alien palette reuses that exact overlay for its
            // markings; every other palette clears it so the shell is not painted over.


            // Surface layer 1 is the primary shell tint (vanilla uses orange here),
            // so it carries the base colour. Layer 2 carries the speckles.
            SetColor(mat, "_SurfaceColor1", look.Surface1);
            SetColor(mat, "_SurfaceColor2", look.Speckle);

            SetFloat(mat, "_SurfaceScale1", 8f);
            SetFloat(mat, "_SurfaceScale2", look.SpeckleScale);
            SetFloat(mat, "_SurfaceIntensity1", look.Mottle);
            SetFloat(mat, "_SurfaceIntensity2", look.Strength);
            SetFloat(mat, "_SurfaceBlend", look.Mottle);
            SetFloat(mat, "_PatternIntensity", 1.5f * look.Strength);
            SetFloat(mat, "_NoiseScale", 20f);
            SetFloat(mat, "_NormalStrength", look.Normal);
            return mat;
        }

        // --------------------------------------------------------------- presets

        /// <summary>Colours are HTML hex; they go through the linear-space conversion below.</summary>
        private struct Look
        {
            public string BaseHex;
            /// <summary>Optional second tint for the large-scale layer; defaults to BaseHex.</summary>
            public string Surface1Hex;
            public string DarkHex;
            public string LightHex;
            public string SpeckleHex;
            public float SpeckleScale;
            public float Strength;
            public float Mottle;
            public float Normal;

            public Color Base => Parse(BaseHex, Color.white);
            public Color Dark => Parse(DarkHex, Color.white);
            public Color Light => Parse(LightHex, Color.white);
            public Color Speckle => Parse(SpeckleHex, Color.white);
            public Color Surface1 => Parse(string.IsNullOrEmpty(Surface1Hex) ? BaseHex : Surface1Hex, Color.white);
        }

        internal static readonly string[] Presets = { "original", "robin", "redbird", "phoenix", "jade", "alien", "custom" };

        private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            ["robin"] = new Look
            {
                BaseHex = "#BFE9EC", DarkHex = "#A8DDE2", LightHex = "#DDF6F7",
                SpeckleHex = "#A24E2E", SpeckleScale = 60f, Strength = 1f, Mottle = 0.35f, Normal = 0.2f
            },
            // White shell with medium red speckling. The decal version could paint bigger,
            // redder marks but could not chip with the shell, so the look stays on the
            // shader's own noise layers.
            ["redbird"] = new Look
            {
                BaseHex = "#F6F2F2", DarkHex = "#EAE3E4", LightHex = "#FFFFFF",
                SpeckleHex = "#FF5A5A", SpeckleScale = 30f, Strength = 1.15f, Mottle = 0.06f,
                Normal = 0.08f
            },
            // White shell under big yellow mottling and bright orange speckles. The base
            // only shows through the layer-1 blend, so it reads as the pale undertone.
            ["phoenix"] = new Look
            {
                BaseHex = "#FFFFFF", Surface1Hex = "#FFE84A", DarkHex = "#EFEDE8", LightHex = "#FFFFFF",
                SpeckleHex = "#FF7A1A", SpeckleScale = 42f, Strength = 1.1f, Mottle = 0.45f,
                Normal = 0.12f
            },
            // Light jade green so the mineral inclusion decals read clearly against it.
            ["jade"] = new Look
            {
                BaseHex = "#A9DFB8", DarkHex = "#8AC79B", LightHex = "#CFF0D6",
                SpeckleHex = "#EAF6EA", SpeckleScale = 22f, Strength = 0.30f, Mottle = 0.10f,
                Normal = 0.15f
            },
            // Purple shell with pale marks from the shader's own noise layer. Art beyond
            // this needs the shell's own material, not a layer on top: see AGENTS.
            ["alien"] = new Look
            {
                BaseHex = "#4B2380", DarkHex = "#2D1250", LightHex = "#6B3AA6",
                SpeckleHex = "#D9B8FF", SpeckleScale = 16f, Strength = 0.45f, Mottle = 0.12f,
                Normal = 0.18f
            },
        };

        private static string _lastResolved;
        private static Look _resolvedLook;
        internal static string ActivePaletteName { get; private set; } = "robin";

        private static readonly string[] RandomPresets = { "robin", "phoenix", "alien" };

        private static string RequestedPaletteName()
        {
            return (EggstendedPlayPlugin.ShellPalette?.Value ?? "robin").Trim().ToLowerInvariant();
        }

        private static Look ResolveLook(out string chosen)
        {
            string name = RequestedPaletteName();
            if (name == "random")
            {
                name = RandomPresets[UnityEngine.Random.Range(0, RandomPresets.Length)];
            }
            if (name == "jade")
            {
                // Renamed in 0.1.1; keep old configs working.
                name = "phoenix";
            }
            chosen = name;
            if (name == "custom")
            {
                Look custom = new Look
                {
                    BaseHex = EggstendedPlayPlugin.EggBaseColor.Value,
                    DarkHex = EggstendedPlayPlugin.EggBaseDark.Value,
                    LightHex = EggstendedPlayPlugin.EggBaseLight.Value,
                    SpeckleHex = EggstendedPlayPlugin.EggSpeckleColor.Value,
                    SpeckleScale = Mathf.Max(1f, EggstendedPlayPlugin.EggSpeckleScale2.Value),
                    Strength = Mathf.Max(0f, EggstendedPlayPlugin.EggSpeckleStrength.Value),
                    Mottle = Mathf.Clamp01(EggstendedPlayPlugin.EggMottle.Value),
                    Normal = EggstendedPlayPlugin.EggNormalStrength.Value
                };
                if (_lastResolved != "custom")
                {
                    EggstendedPlayPlugin.Log?.LogInfo("[Shell] palette custom: using the per-colour config keys.");
                    _lastResolved = "custom";
                }
                return custom;
            }

            if (!Looks.TryGetValue(name, out Look look))
            {
                EggstendedPlayPlugin.Log?.LogWarning(
                    $"[Shell] unknown palette '{name}'; using robin. Known: {string.Join(", ", Presets)}.");
                name = "robin";
                look = Looks["robin"];
            }
            if (_lastResolved != name)
            {
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Shell] palette {name}: base={look.BaseHex}, speckle={look.SpeckleHex}, " +
                    $"scale={look.SpeckleScale:0.#}, strength={look.Strength:0.##}.");
                _lastResolved = name;
            }
            return look;
        }

        private static bool _logged;

        /// <summary>
        /// One-shot dump of what the shell shader actually exposes. Kept until the custom
        /// shell work is settled: it answers whether arbitrary art can ride this material
        /// or whether a decal mesh is required.
        /// </summary>
        private static void LogMaterialOnce(Material mat)
        {
            if (_logged || mat == null || mat.shader == null)
            {
                return;
            }
            _logged = true;
            Shader shader = mat.shader;
            int count = shader.GetPropertyCount();
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append($"[Shell] shader={shader.name} properties={count}");
            for (int i = 0; i < count; i++)
            {
                string name = shader.GetPropertyName(i);
                UnityEngine.Rendering.ShaderPropertyType type = shader.GetPropertyType(i);
                string extra = string.Empty;
                if (type == UnityEngine.Rendering.ShaderPropertyType.Texture)
                {
                    Texture tex = mat.GetTexture(name);
                    extra = " (" + (tex != null ? tex.name : "null") + ")";
                }
                sb.Append("\n  ").Append(name).Append(" : ").Append(type).Append(extra);
            }
            sb.Append("\n  keywords: ").Append(string.Join(",", mat.shaderKeywords));
            EggstendedPlayPlugin.Log?.LogInfo(sb.ToString());
        }

        /// <summary>Re-colour an egg already in the scene (used by the EGG SHELL console command).</summary>
        internal static bool ForceReapply(out string message)
        {
            EggShellManager shell = UnityEngine.Object.FindAnyObjectByType<EggShellManager>();
            if (shell == null)
            {
                message = "No EggShellManager in this scene (overtime egg is not built yet).";
                return false;
            }
            string requested = RequestedPaletteName();
            if (!string.Equals(requested, "original", System.StringComparison.OrdinalIgnoreCase) &&
                (EggstendedPlayPlugin.RobinEggShell == null || !EggstendedPlayPlugin.RobinEggShell.Value))
            {
                message = "Shell recolour is off ([Shell] RobinEgg = false). Use EGG SHELL ORIGINAL to restore it.";
                return false;
            }
            // Drop the previous clones first so repeated palette switches do not pile up
            // materials; the cached originals stay available for ORIGINAL.
            DropMadeMaterials();
            ApplyOvertimeShell(shell);
            message = string.Equals(requested, "original", System.StringComparison.OrdinalIgnoreCase)
                ? "Shell restored to the game's original material."
                : "Shell re-coloured with palette '" + requested + "'.";
            return true;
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
