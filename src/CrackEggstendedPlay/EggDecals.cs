using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Decals that ship with the mod, grouped by shell palette:
    ///   alien    -> four alien-writing sheets
    ///   phoenix  -> two ember sheets
    /// Everything else clears the overlay. One sheet is chosen at random per egg.
    /// </summary>
    internal static class EggDecals
    {
        private const string TextureId = "_EggTexture";
        private const string AmountId = "_EggTextureAmount";

        private sealed class Group
        {
            internal readonly string[] Names;
            internal readonly Texture2D[] Cache;
            internal int LastPick = -1;

            internal Group(string[] names)
            {
                Names = names;
                Cache = new Texture2D[names.Length];
            }
        }

        private static readonly Group Alien = new Group(new[]
        {
            "alien_script_1.png", "alien_script_2.png", "alien_script_3.png", "alien_script_4.png"
        });

        private static readonly Group Phoenix = new Group(new[]
        {
            "phoenix_1.png", "phoenix_2.png"
        });

        internal static string LastApplied { get; private set; } = "none";
        internal static Texture2D ActiveTexture { get; private set; }

        private static Group _active;

        private static string Folder =>
            Path.GetDirectoryName(typeof(EggDecals).Assembly.Location) ?? string.Empty;

        internal static void ApplyForPalette(string palette)
        {
            if (string.Equals(palette, "original", StringComparison.OrdinalIgnoreCase))
            {
                ApplyOriginal();
                return;
            }
            bool enabled = EggstendedPlayPlugin.DecalsEnabled == null || EggstendedPlayPlugin.DecalsEnabled.Value;
            if (!enabled)
            {
                Clear();
                return;
            }
            Group group = string.Equals(palette, "alien", StringComparison.OrdinalIgnoreCase) ? Alien
                : string.Equals(palette, "phoenix", StringComparison.OrdinalIgnoreCase) ? Phoenix
                : null;
            if (group == null)
            {
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Decal] palette {palette} -> none (this palette ships without a decal).");
                Clear();
                return;
            }
            _active = group;
            bool random = EggstendedPlayPlugin.DecalsRandom == null || EggstendedPlayPlugin.DecalsRandom.Value;
            int pick = random
                ? UnityEngine.Random.Range(0, group.Names.Length)
                : 0;
            if (pick == group.LastPick && group.Names.Length > 1)
            {
                pick = (pick + 1) % group.Names.Length;
            }
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Decal] palette {palette} -> set of {group.Names.Length}; picking one at random.");
            Apply(group, pick);
        }

        /// <summary>Console override: forces sheet 0..N-1 of the active palette group.</summary>
        internal static void Force(int index)
        {
            if (_active == null)
            {
                return;
            }
            Apply(_active, index);
        }

        private static void Apply(Group group, int index)
        {
            index = ((index % group.Names.Length) + group.Names.Length) % group.Names.Length;
            Texture2D texture = group.Cache[index];
            if (texture == null)
            {
                string path = Path.Combine(Folder, group.Names[index]);
                if (!File.Exists(path))
                {
                    EggstendedPlayPlugin.Log?.LogError("[Decal] missing decal file: " + path);
                    return;
                }
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                {
                    name = group.Names[index],
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear
                };
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), markNonReadable: false))
                {
                    EggstendedPlayPlugin.Log?.LogError("[Decal] could not decode " + path);
                    return;
                }
                group.Cache[index] = texture;
            }

            group.LastPick = index;
            _active = group;
            ActiveTexture = texture;
            LastApplied = group.Names[index];
            AlienDecalGlow.RefreshTexture(texture);
            Shader.SetGlobalTexture(TextureId, texture);
            Shader.SetGlobalFloat(AmountId, 1f);
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Decal] sheet {index + 1}/{group.Names.Length} '{group.Names[index]}' applied.");
        }

        /// <summary>
        /// Restore the game's own egg-skin state. EggSkin holds the current request list
        /// (usually empty; a seasonal skin on a holiday counts as the original decal).
        /// The mod writes the globals directly and never touches that list, so this is
        /// the authoritative default for the current session.
        /// </summary>
        internal static string ApplyOriginal()
        {
            _active = null;
            EggSkin skin = UnityEngine.Object.FindAnyObjectByType<EggSkin>();
            if (skin != null && skin.IsWorn && skin.Worn != null)
            {
                Shader.SetGlobalTexture(TextureId, skin.Worn);
                Shader.SetGlobalFloat(AmountId, 1f);
                LastApplied = skin.Worn.name;
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Decal] restored the game's original skin '{skin.Worn.name}'.");
                return "Decal restored to the game's original skin '" + skin.Worn.name + "'.";
            }
            Shader.SetGlobalFloat(AmountId, 0f);
            LastApplied = "none";
            EggstendedPlayPlugin.Log?.LogInfo(
                "[Decal] restored the game's original decal state: no overlay.");
            AlienDecalGlow.Clear();
            return "Decal restored to the game's original state: no decal overlay.";
        }

        internal static void Clear()
        {
            if (LastApplied != "none")
            {
                EggstendedPlayPlugin.Log?.LogInfo("[Decal] overlay cleared.");
            }
            Shader.SetGlobalFloat(AmountId, 0f);
            LastApplied = "none";
            ActiveTexture = null;
            _active = null;
        }

        /// <summary>Startup audit: every group's files must exist next to the DLL.</summary>
        internal static void Audit()
        {
            foreach (var pair in new[] { ("alien", Alien), ("phoenix", Phoenix) })
            {
                foreach (string name in pair.Item2.Names)
                {
                    string path = Path.Combine(Folder, name);
                    EggstendedPlayPlugin.Log?.LogInfo(
                        $"[Decal] audit {pair.Item1}: {name} {(File.Exists(path) ? "present" : "MISSING")}");
                }
            }
        }
    }
}
