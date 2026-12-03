using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Always-on additive glow layer built on duplicate copies of the shell render meshes.
    /// The duplicate uses the shell's exact UVs, so the glow follows the alien or phoenix decal.
    /// </summary>
    internal static class AlienDecalGlow
    {
        private const string BundleBase = "alienglow";
        private const string ShaderName = "AlienGlow";
        private const int ShellRenderingLayer = 2;
        private const float MeshOffsetScale = 1.002f;

        private static readonly List<GameObject> Layers = new List<GameObject>();
        private static Material _material;
        private static Shader _shader;
        private static AssetBundle _bundle;
        private static bool _loadAttempted;
        private static Texture2D _texture;
        private static bool _active;

        internal static void ApplyForPalette(string palette, EggShellManager shell)
        {
            bool alien = string.Equals(palette, "alien", StringComparison.OrdinalIgnoreCase);
            bool phoenix = string.Equals(palette, "phoenix", StringComparison.OrdinalIgnoreCase);
            if (!alien && !phoenix)
            {
                Clear();
                return;
            }

            Texture2D texture = EggDecals.ActiveTexture;
            if (texture == null)
            {
                Clear();
                return;
            }
            if (!EnsureMaterial(texture))
            {
                Clear();
                return;
            }

            // Phoenix gets a red ember glow; alien uses a light purple glow.
            if (phoenix)
            {
                _material.SetColor("_GlowColor", new Color(1f, 0.08f, 0.04f, 1f));
            }
            else
            {
                _material.SetColor("_GlowColor", new Color(0.72f, 0.55f, 1f, 1f));
            }
            _active = true;
            Rebuild(shell);
        }

        internal static void RefreshTexture(Texture2D texture)
        {
            _texture = texture;
            if (_material != null)
            {
                _material.SetTexture("_EggTexture", texture);
                _material.SetFloat("_EggTextureAmount", texture != null ? 1f : 0f);
            }
        }

        internal static void OnBucketsEnabled(EggShellManager shell)
        {
            if (!_active || _material == null || shell == null)
            {
                return;
            }
            AddBucketLayers(shell);
        }

        internal static void Clear()
        {
            _active = false;
            for (int i = 0; i < Layers.Count; i++)
            {
                if (Layers[i] != null)
                {
                    UnityEngine.Object.Destroy(Layers[i]);
                }
            }
            Layers.Clear();
        }

        internal static void ResetForScene()
        {
            Clear();
            if (_material != null)
            {
                UnityEngine.Object.Destroy(_material);
                _material = null;
            }
            _texture = null;
        }

        private static bool EnsureMaterial(Texture2D texture)
        {
            if (_material == null)
            {
                Shader shader = LoadShader();
                if (shader == null)
                {
                    EggstendedPlayPlugin.Log?.LogWarning(
                        "[Glow] decal glow shader unavailable; glow layer skipped.");
                    return false;
                }
                _material = new Material(shader)
                {
                    name = "MAT_AlienShellGlow",
                    renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent
                };
                _material.SetColor("_GlowColor", Color.white);
                _material.SetFloat("_GlowStrength", 4f);
                _material.SetTexture("_EggTexture", texture);
                _material.SetFloat("_EggTextureAmount", 1f);
                EggstendedPlayPlugin.Log?.LogInfo("[Glow] decal glow material created.");
            }
            _texture = texture;
            _material.SetTexture("_EggTexture", texture);
            _material.SetFloat("_EggTextureAmount", 1f);
            return true;
        }

        private static Shader LoadShader()
        {
            if (_loadAttempted)
            {
                return _shader;
            }
            _loadAttempted = true;

            string folder = Path.GetDirectoryName(typeof(AlienDecalGlow).Assembly.Location) ?? string.Empty;
            string suffix = BundleSuffix();
            if (suffix == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Glow] no glow bundle for this platform.");
                return null;
            }
            string path = Path.Combine(folder, BundleBase + "_" + suffix);
            if (!File.Exists(path))
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Glow] alien glow bundle missing: " + path);
                return null;
            }
            try
            {
                _bundle = AssetBundle.LoadFromFile(path);
                if (_bundle == null)
                {
                    EggstendedPlayPlugin.Log?.LogWarning("[Glow] could not load alien glow bundle: " + path);
                    return null;
                }
                _shader = _bundle.LoadAsset<Shader>(ShaderName);
                if (_shader == null)
                {
                    Shader[] all = _bundle.LoadAllAssets<Shader>();
                    if (all != null && all.Length > 0)
                    {
                        _shader = all[0];
                    }
                }
                if (_shader == null)
                {
                    EggstendedPlayPlugin.Log?.LogError("[Glow] alien glow bundle has no shader.");
                    return null;
                }
                EggstendedPlayPlugin.Log?.LogInfo("[Glow] alien glow shader loaded from " + path + ".");
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogError("[Glow] alien glow shader load failed: " + ex.Message);
                _shader = null;
            }
            return _shader;
        }

        private static string BundleSuffix()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.LinuxPlayer:
                case RuntimePlatform.LinuxEditor:
                    return "linux";
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return "windows";
                default:
                    return null;
            }
        }

        private static void Rebuild(EggShellManager shell)
        {
            Clear();
            _active = true;

            GameObject renderGO = AccessTools.Field(typeof(EggShellManager), "_renderGO")
                ?.GetValue(shell) as GameObject;
            if (renderGO != null && !shell.IsBucketMode)
            {
                AddLayer("AlienShellGlowCombined", renderGO.transform);
            }

            AddBucketLayers(shell);
            if (Layers.Count > 0)
            {
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Glow] decal glow layer attached to {Layers.Count} shell mesh(es).");
            }
        }

        private static void AddBucketLayers(EggShellManager shell)
        {
            for (int i = 0; i < 14; i++)
            {
                MeshRenderer bucket = shell.GetBucketRenderer(i);
                if (bucket == null || FindLayer(bucket.transform) != null)
                {
                    continue;
                }
                AddLayer("AlienShellGlowBucket_" + i, bucket.transform);
            }
        }

        private static GameObject FindLayer(Transform parent)
        {
            for (int i = 0; i < Layers.Count; i++)
            {
                GameObject layer = Layers[i];
                if (layer != null && layer.transform.parent == parent)
                {
                    return layer;
                }
            }
            return null;
        }

        private static void AddLayer(string name, Transform source)
        {
            MeshFilter filter = source.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                return;
            }

            GameObject go = new GameObject(name);
            go.transform.SetParent(source, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * MeshOffsetScale;

            MeshFilter glowFilter = go.AddComponent<MeshFilter>();
            glowFilter.sharedMesh = filter.sharedMesh;

            MeshRenderer glowRenderer = go.AddComponent<MeshRenderer>();
            glowRenderer.sharedMaterial = _material;
            glowRenderer.renderingLayerMask = ShellRenderingLayer;
            glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glowRenderer.receiveShadows = false;
            glowRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            glowRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            Layers.Add(go);
        }
    }

    [HarmonyPatch(typeof(EggShellManager), "EnableBucketRendering")]
    internal static class EggShellManagerBucketGlowPatch
    {
        [HarmonyPostfix]
        private static void Postfix(EggShellManager __instance)
        {
            AlienDecalGlow.OnBucketsEnabled(__instance);
        }
    }
}
