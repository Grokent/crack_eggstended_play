using System;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Four decal methods, each drawing a giant digit so the result is identifiable at a
    /// glance. All of them ride the game's own shell overlay (EggSkin sets
    /// _EggTexture/_EggTextureAmount for the seasonal and incremental egg skins).
    ///
    ///   1  digit across the full 0-1 UV square (naive; the original failed attempt)
    ///   2  digit inside the reference skin's opaque bounding box
    ///   3  reference skin copied, digit overlaid inside its bounding box
    ///   4  digits 1-4 in a grid across the reference bounding box (tests scale/repeat)
    /// </summary>
    internal static class DecalTests
    {
        internal static readonly string[] Names = { "full-uv", "ref-bbox", "ref-plus-digit", "quad-grid" };

        private const string TextureId = "_EggTexture";
        private const string AmountId = "_EggTextureAmount";
        // The game's real skin sheets are 2:1 (2048x1024 for the first six eggs,
        // 4096x2048 for the later ones and the overtime egg), not square.
        private const int Width = 2048;
        private const int Height = 1024;

        private static int _index = -1;
        private static readonly Texture2D[] Cache = new Texture2D[4];

        internal static string Current => _index >= 0 && _index < Names.Length ? Names[_index] : "none";

        internal static void Cycle()
        {
            _index = (_index + 1) % Names.Length;
            Apply(_index);
        }

        internal static void Apply(int mode)
        {
            Texture2D texture = Cache[mode] ??= Build(mode);
            if (texture == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning($"[Decal] method {mode + 1} ({Names[mode]}) could not be built.");
                return;
            }
            Shader.SetGlobalTexture(TextureId, texture);
            Shader.SetGlobalFloat(AmountId, 1f);
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Decal] method {mode + 1}/4 '{Names[mode]}' applied ({texture.width}x{texture.height}).");
        }

        internal static void Clear()
        {
            Shader.SetGlobalFloat(AmountId, 0f);
        }

        private static Texture2D Build(int mode)
        {
            Texture2D reference = FindReferenceSkin();
            RectInt box = reference != null ? OpaqueBox(reference) : new RectInt(0, 0, Width, Height);
            EggstendedPlayPlugin.Log?.LogInfo(
                reference != null
                    ? $"[Decal] reference skin '{reference.name}' {reference.width}x{reference.height}, opaque box {box}."
                    : "[Decal] no reference skin found; using the full square.");

            Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGBA32, true)
            {
                name = "TEX_Decal_" + Names[mode],
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[Width * Height];
            Color32 background = new Color32(255, 255, 255, 0);

            if (mode == 2 && reference != null)
            {
                // Reference copy with a digit, so the mapping can be compared directly.
                pixels = ReferencePixels(reference);
            }
            else if (mode == 3 && reference != null)
            {
                pixels = ReferencePixels(reference);
            }
            else
            {
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = background;
                }
            }

            // Distinct colour per method so the result identifies itself on screen, and a
            // digit small enough to survive whatever scale the shell's decal UVs use.
            Color[] inks =
            {
                new Color(0.91f, 0.08f, 0.24f),   // 1 red
                new Color(0.09f, 0.78f, 0.52f),   // 2 green
                new Color(0.18f, 0.49f, 1.00f),   // 3 blue
                new Color(1.00f, 0.83f, 0.00f)    // 4 yellow
            };
            Color ink = inks[mode];
            float scale = 0.35f;

            if (mode == 3)
            {
                // Tiled 3x3 of the digit: the shell samples the texture repeatedly, so a
                // tiled sheet is the only layout that stays legible everywhere.
                int cellW = Mathf.Max(8, Mathf.RoundToInt(box.width / 3f));
                int cellH = Mathf.Max(8, Mathf.RoundToInt(box.height / 3f));
                for (int ty = 0; ty < 3; ty++)
                {
                    for (int tx = 0; tx < 3; tx++)
                    {
                        RectInt cell = new RectInt(box.x + tx * cellW, box.y + ty * cellH, cellW, cellH);
                        DrawDigit(pixels, Inset(cell, 0.18f), 4, ink);
                    }
                }
            }
            else
            {
                RectInt target = mode == 0 ? new RectInt(0, 0, Width, Height) : box;
                DrawDigit(pixels, Inset(target, (1f - scale) / 2f), mode + 1, ink);
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static RectInt Inset(RectInt rect, float margin)
        {
            int dx = Mathf.RoundToInt(rect.width * margin);
            int dy = Mathf.RoundToInt(rect.height * margin);
            return new RectInt(rect.x + dx, rect.y + dy,
                Mathf.Max(8, rect.width - dx * 2), Mathf.Max(8, rect.height - dy * 2));
        }

        private static Texture2D FindReferenceSkin()
        {
            try
            {
                EggSequence sequence = IncrementalEgg.Recipes;
                if (sequence == null || sequence.eggs == null)
                {
                    return null;
                }
                foreach (EggRecipe recipe in sequence.eggs)
                {
                    if (recipe != null && recipe.skin != null && recipe.skin.isReadable)
                    {
                        return recipe.skin;
                    }
                }
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Decal] reference skin lookup failed: " + ex.Message);
            }
            return null;
        }

        private static RectInt OpaqueBox(Texture2D tex)
        {
            int minX = tex.width, minY = tex.height, maxX = -1, maxY = -1;
            Color32[] px = tex.GetPixels32();
            for (int y = 0; y < tex.height; y++)
            {
                for (int x = 0; x < tex.width; x++)
                {
                    if (px[y * tex.width + x].a > 8)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX < 0)
            {
                return new RectInt(0, 0, tex.width, tex.height);
            }
            // Scale the reference box into our 1024 square.
            float sx = (float)Width / tex.width;
            float sy = (float)Height / tex.height;
            return new RectInt(
                Mathf.FloorToInt(minX * sx),
                Mathf.FloorToInt(minY * sy),
                Mathf.Max(8, Mathf.CeilToInt((maxX - minX + 1) * sx)),
                Mathf.Max(8, Mathf.CeilToInt((maxY - minY + 1) * sy)));
        }

        private static Color32[] ReferencePixels(Texture2D tex)
        {
            Color32[] src = tex.GetPixels32();
            Color32[] dst = new Color32[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                int sy = Mathf.Clamp(y * tex.height / Height, 0, tex.height - 1);
                for (int x = 0; x < Width; x++)
                {
                    int sx = Mathf.Clamp(x * tex.width / Width, 0, tex.width - 1);
                    dst[y * Width + x] = src[sy * tex.width + sx];
                }
            }
            return dst;
        }

        /// <summary>5x7 bitmap digits, scaled to fill the given rect.</summary>
        private static readonly string[] Glyphs =
        {
            "00100" + "01100" + "00100" + "00100" + "00100" + "00100" + "01110",
            "01110" + "10001" + "00001" + "00110" + "01000" + "10000" + "11111",
            "11111" + "00010" + "00100" + "00010" + "00001" + "10001" + "01110",
            "00010" + "00110" + "01010" + "10010" + "11111" + "00010" + "00010"
        };

        private static void DrawDigit(Color32[] pixels, RectInt rect, int digit, Color ink)
        {
            string glyph = Glyphs[Mathf.Clamp(digit, 1, 4) - 1];
            int gw = 5, gh = 7;
            int cell = Mathf.Max(1, Mathf.Min(rect.width / gw, rect.height / gh));
            int w = cell * gw, h = cell * gh;
            int ox = rect.x + (rect.width - w) / 2;
            int oy = rect.y + (rect.height - h) / 2;
            Color32 c = ink;
            for (int gy = 0; gy < gh; gy++)
            {
                for (int gx = 0; gx < gw; gx++)
                {
                    if (glyph[(gh - 1 - gy) * gw + gx] != '1')
                    {
                        continue;
                    }
                    for (int py = 0; py < cell; py++)
                    {
                        int y = oy + gy * cell + py;
                        if (y < 0 || y >= Height)
                        {
                            continue;
                        }
                        for (int px = 0; px < cell; px++)
                        {
                            int x = ox + gx * cell + px;
                            if (x >= 0 && x < Width)
                            {
                                pixels[y * Width + x] = c;
                            }
                        }
                    }
                }
            }
        }
    }
}
