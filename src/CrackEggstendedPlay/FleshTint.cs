using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Final tissue and blight colours per shell palette. Values are given as sRGB hex; the
    /// egg shader takes one packed FleshLook value per material (hue + saturation +
    /// brightness), so the hue is taken from the hex and saturation/brightness from its
    /// HSV. Tissue and blight use different hue corrections (measured in game).
    /// </summary>
    internal static class FleshTint
    {
        private const float TissueOffset = 0f;
        private const float BlightOffset = -85f;

        private static readonly Dictionary<string, (string tissue, string blight)> Palette =
            new Dictionary<string, (string, string)>
            {
                ["robin"] = ("#ecec8c", "#c692fe"),
                ["phoenix"] = ("#00BECD", "#0F00CD"),
                ["alien"] = ("#CD32CD", "#3CEAEA")
            };

        private static readonly int HueShiftId = Shader.PropertyToID("_HueShift");
        private static HashSet<Material> _blightMaterials;

        internal static void ApplyForPalette(string palette)
        {
            if (palette == null || !Palette.TryGetValue(palette, out var pair))
            {
                return;
            }
            Apply(pair.tissue, pair.blight, palette);
        }

        private static void Apply(string tissueHex, string blightHex, string palette)
        {
            float tissue = Encode(tissueHex, TissueOffset);
            float blight = Encode(blightHex, BlightOffset);
            Dictionary<Material, float> hues = new Dictionary<Material, float>();
            HashSet<Material> blightMats = ResolveBlightMaterials();
            int tissueCount = 0, blightCount = 0;

            foreach (EggTerrain terrain in Object.FindObjectsByType<EggTerrain>(FindObjectsSortMode.None))
            {
                foreach (Renderer renderer in terrain.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material == null || !material.HasProperty(HueShiftId) || hues.ContainsKey(material))
                        {
                            continue;
                        }
                        bool isBlight = blightMats.Contains(material);
                        hues[material] = isBlight ? blight : tissue;
                        if (isBlight) blightCount++; else tissueCount++;
                    }
                }
                terrain.TypeRegistry?.ApplyRecipeHue(hues);
            }

            foreach (KeyValuePair<Material, float> pair2 in hues)
            {
                pair2.Key.SetFloat(HueShiftId, pair2.Value);
            }

            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Flesh] palette {palette}: tissue {tissueHex} (encoded {tissue:0}), " +
                $"blight {blightHex} (encoded {blight:0}); {tissueCount} tissue, {blightCount} blight materials.");
        }

        /// <summary>Hue from hex, saturation/brightness from its HSV, packed like FleshLook.</summary>
        private static float Encode(string hex, float offset)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out Color color))
            {
                return 0f;
            }
            Color.RGBToHSV(color, out float h, out float s, out float v);
            float hue = h * 360f + offset;
            float sat = Mathf.Clamp(0.75f + s * 0.5f, 0.5f, 1.5f);
            float bright = Mathf.Clamp(0.85f + v * 0.35f, 0.6f, 1.4f);
            return Wrap(hue) + 360f * WrapStep(sat) + 360f * 41f * WrapStep(bright);
        }

        private static float Wrap(float hue) => (Mathf.RoundToInt(hue) % 360 + 360) % 360;

        private static int WrapStep(float multiplier) =>
            (Mathf.Clamp(Mathf.RoundToInt((multiplier - 1f) / 0.05f), -20, 20) + 41) % 41;

        private static HashSet<Material> ResolveBlightMaterials()
        {
            if (_blightMaterials != null)
            {
                return _blightMaterials;
            }
            _blightMaterials = new HashSet<Material>();
            foreach (TerrainType type in Resources.LoadAll<TerrainType>("Terrain Types"))
            {
                if (type != null && type.resourceType == ResourceType.EggBlight && type.material != null)
                {
                    _blightMaterials.Add(type.material);
                }
            }
            return _blightMaterials;
        }
    }
}
