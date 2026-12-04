using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Adds four Overtime shop catalogs to the story shop and makes the catalog sidebar
    /// scrollable:
    ///   OVERTIME   Thumper Mk I, Chomper Mk I, Mining Rig Mk I
    ///   OVERTIME²  Thumper Mk II, Chomper Mk II, Mining Rig Mk II
    ///   OVERTIME³  Wrecker Mk I, Melter Mk I, Mining Rig Mk III
    ///   LIFETIME   Wrecker Mk II, Melter Mk II, Dynamite Launcher, Dynamite Mk III (2/day)
    /// Items reuse the incremental prefabs and icons. Tools use the incremental price;
    /// mining rigs cost double. Every item is limited to one purchase per day. The whole
    /// set is gated behind the shell/tissue work orders.
    /// </summary>
    internal static class ShopOvertimeCatalog
    {
        internal const string OvertimeKey = "Shop_Catalog_Overtime";
        internal const string Overtime2Key = "Shop_Catalog_Overtime2";
        internal const string Overtime3Key = "Shop_Catalog_Overtime3";
        internal const string LifetimeKey = "Shop_Catalog_Lifetime";

        private static ShopCatalog[] _catalogs;
        private static Dictionary<string, Sprite> _sprites;
        private static bool _logged;

        internal static ShopCatalog[] All => _catalogs;

        internal static ShopCatalog Catalog =>
            _catalogs != null && _catalogs.Length > 0 ? _catalogs[0] : null;

        /// <summary>
        /// `[Shop] Enabled`. Off keeps the catalogs and their work orders out of the game
        /// entirely, leaving the vanilla six catalogs unchanged.
        /// </summary>
        internal static bool Enabled =>
            EggstendedPlayPlugin.ShopEnabled == null || EggstendedPlayPlugin.ShopEnabled.Value;

        internal static ShopCatalog[] EnsureAll()
        {
            if (!Enabled)
            {
                return null;
            }
            if (_catalogs != null)
            {
                return _catalogs;
            }

            ToolTierList tiers = Resources.Load<ToolTierList>("Incremental/ToolTiers");
            if (tiers == null || tiers.tiers == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shop] Incremental/ToolTiers not found; Overtime catalogs skipped.");
                return null;
            }

            List<ShopCatalog> catalogs = new List<ShopCatalog>(4);
            catalogs.Add(Build("Overtime", OvertimeKey,
                TierItem(tiers, "thumper2", "Item_Thumper_Tier2_Name", "Icon_Thumper_Tier2"),
                TierItem(tiers, "grab1", "Item_Grab_Tier1_Name", "Icon_Grab_Tier1"),
                RigItem(tiers, "rig", "Item_MiningRig_Name", "Icon_MiningRig_Tier1")));
            catalogs.Add(Build("Overtime2", Overtime2Key,
                TierItem(tiers, "thumper3", "Item_Thumper_Tier3_Name", "Icon_Thumper_Tier3"),
                TierItem(tiers, "grab2", "Item_Grab_Tier2_Name", "Icon_Grab_Tier2"),
                RigItem(tiers, "rig2", "Item_MiningRig2_Name", "Icon_MiningRig_Tier2")));
            catalogs.Add(Build("Overtime3", Overtime3Key,
                TierItem(tiers, "wrecker1", "Item_Wrecker_Tier1_Name", "Icon_Wrecker_Tier1"),
                TierItem(tiers, "melter1", "Item_Melter_Tier1_Name", "Icon_Melter_Tier1"),
                RigItem(tiers, "rig3", "Item_MiningRig3_Name", "Icon_MiningRig_Tier3")));
            catalogs.Add(Build("Lifetime", LifetimeKey,
                TierItem(tiers, "wrecker2", "Item_Wrecker_Tier2_Name", "Icon_Wrecker_Tier2"),
                TierItem(tiers, "melter2", "Item_Melter_Tier2_Name", "Icon_Melter_Tier2"),
                TierItem(tiers, "dynamitelauncher", "Item_DynamiteLauncher_Name", "Icon_DynamiteLauncher_Tier1"),
                BulkItem(tiers, "dynamite3", "Item_Dynamite_Tier3_Name", "Icon_Dynamite_Tier3", 2)));
            catalogs.RemoveAll(catalog => catalog == null);
            if (catalogs.Count == 0)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shop] no Overtime tiers found; catalogs skipped.");
                return null;
            }

            _catalogs = catalogs.ToArray();
            if (!_logged)
            {
                _logged = true;
                for (int i = 0; i < _catalogs.Length; i++)
                {
                    ShopItemData[] items = _catalogs[i].items ?? Array.Empty<ShopItemData>();
                    List<string> names = new List<string>(items.Length);
                    for (int j = 0; j < items.Length; j++)
                    {
                        names.Add($"{items[j].itemName} ${items[j].price / 100f:0.00} " +
                                  $"icon={(items[j].icon != null ? items[j].icon.name : "MISSING")}");
                    }
                    EggstendedPlayPlugin.Log?.LogInfo(
                        "[Shop] " + _catalogs[i].catalogName + " created: " + string.Join(", ", names) + ".");
                }
            }
            return _catalogs;
        }

        private static ShopCatalog Build(string name, string key, params ShopItemData[] items)
        {
            List<ShopItemData> present = new List<ShopItemData>(items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null)
                {
                    present.Add(items[i]);
                }
            }
            if (present.Count == 0)
            {
                return null;
            }

            ShopCatalog catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            catalog.name = "ShopCatalog_" + name;
            catalog.catalogName = key;
            // The overtime work orders unlock every tier after the tissue deposit.
            catalog.unlockedFromStart = false;
            catalog.minDailySales = 1;
            catalog.maxDailySales = 1;
            catalog.items = present.ToArray();
            return catalog;
        }

        private static ShopItemData TierItem(
            ToolTierList tiers,
            string tierKey,
            string nameKey,
            string iconName)
        {
            ToolTierList.Tier tier = FindTier(tiers, tierKey);
            if (tier == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shop] " + tierKey + " missing from ToolTiers.");
                return null;
            }
            EnsurePrefabRegistered(tier);
            if (tier.prefab is MiningRig rig)
            {
                StoryMiningRig.EnsureStoryPrefab(rig);
            }
            return MakeItem(tier, nameKey, iconName);
        }

        /// <summary>
        /// Mining rigs cost double their incremental price; the story rig is a
        /// convenience purchase and should feel like an investment.
        /// </summary>
        private static ShopItemData RigItem(
            ToolTierList tiers,
            string tierKey,
            string nameKey,
            string iconName)
        {
            ShopItemData item = TierItem(tiers, tierKey, nameKey, iconName);
            if (item != null)
            {
                item.price *= 2;
            }
            return item;
        }

        /// <summary>Stackable consumable with its own per-day stock.</summary>
        private static ShopItemData BulkItem(
            ToolTierList tiers,
            string tierKey,
            string nameKey,
            string iconName,
            int perDay)
        {
            ShopItemData item = TierItem(tiers, tierKey, nameKey, iconName);
            if (item != null)
            {
                item.maxPurchases = Mathf.Max(1, perDay);
            }
            return item;
        }

        private static ToolTierList.Tier FindTier(ToolTierList tiers, string key)
        {
            for (int i = 0; i < tiers.tiers.Length; i++)
            {
                ToolTierList.Tier tier = tiers.tiers[i];
                if (tier != null && string.Equals(tier.key, key, StringComparison.Ordinal))
                {
                    return tier;
                }
            }
            return null;
        }

        private static ShopItemData MakeItem(ToolTierList.Tier tier, string nameKey, string iconName)
        {
            ShopItemData item = ScriptableObject.CreateInstance<ShopItemData>();
            item.name = "ShopItem_Overtime_" + tier.key;
            item.itemName = nameKey;
            item.tagline = string.Empty;
            item.footnote = string.Empty;
            item.icon = Icon(tier, iconName);
            // Incremental price, one purchase per day.
            item.price = tier.priceCents;
            item.shippingCents = 0;
            item.spawnPrefab = tier.prefab != null ? tier.prefab.gameObject : null;
            item.features = Array.Empty<string>();
            item.maxPurchases = 1;
            item.resetDaily = true;
            return item;
        }

        internal static bool ForceUnlock()
        {
            if (!Enabled)
            {
                EggstendedPlayPlugin.Log?.LogInfo("[Shop] Overtime catalogs are disabled in the config.");
                return false;
            }
            ShopCatalog[] catalogs = EnsureAll();
            if (catalogs == null || catalogs.Length == 0)
            {
                return false;
            }
            for (int i = 0; i < catalogs.Length; i++)
            {
                catalogs[i].unlockedFromStart = true;
            }
            MethodInfo refresh = AccessTools.Method(typeof(ShopApp), "UpdateCatalogUnlockStates");
            ShopApp[] shops = UnityEngine.Object.FindObjectsByType<ShopApp>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < shops.Length; i++)
            {
                if (shops[i] == null)
                {
                    continue;
                }
                try
                {
                    refresh?.Invoke(shops[i], null);
                }
                catch (Exception ex)
                {
                    EggstendedPlayPlugin.Log?.LogWarning("[Shop] unlock refresh failed: " + ex.Message);
                }
            }
            return true;
        }

        private static Sprite Icon(ToolTierList.Tier tier, string iconName)
        {
            Sprite icon = PrefabIcon(tier);
            if (icon != null)
            {
                return icon;
            }
            Sprite fallback = FindSprite(iconName);
            return fallback != null ? fallback : tier.icon;
        }

        private static Sprite PrefabIcon(ToolTierList.Tier tier)
        {
            if (tier == null || tier.prefab == null)
            {
                return null;
            }
            return AccessTools.FieldRefAccess<HeldItem, Sprite>("icon")(tier.prefab);
        }

        /// <summary>
        /// The prefabs normally carry the authored Icon_* sprite. If a prefab's icon is
        /// missing (modded/upgraded builds), fall back to the same sprite by name.
        /// </summary>
        private static Sprite FindSprite(string iconName)
        {
            if (string.IsNullOrEmpty(iconName))
            {
                return null;
            }
            if (_sprites == null)
            {
                _sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
                Sprite[] all = Resources.FindObjectsOfTypeAll<Sprite>();
                for (int i = 0; i < all.Length; i++)
                {
                    Sprite sprite = all[i];
                    if (sprite != null && !_sprites.ContainsKey(sprite.name))
                    {
                        _sprites[sprite.name] = sprite;
                    }
                }
            }
            return _sprites.TryGetValue(iconName, out Sprite found) ? found : null;
        }

        private static void EnsurePrefabRegistered(ToolTierList.Tier tier)
        {
            if (tier.prefab == null)
            {
                return;
            }
            NetworkIdentity identity = tier.prefab.GetComponent<NetworkIdentity>();
            if (identity == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shop] " + tier.key + " has no NetworkIdentity.");
                return;
            }
            if (!NetworkClient.prefabs.ContainsKey(identity.assetId))
            {
                NetworkClient.RegisterPrefab(tier.prefab.gameObject);
            }
        }

        private static bool HasCatalog(ShopCatalog[] catalogs, string catalogName)
        {
            if (catalogs == null)
            {
                return false;
            }
            for (int i = 0; i < catalogs.Length; i++)
            {
                if (catalogs[i] != null && catalogs[i].catalogName == catalogName)
                {
                    return true;
                }
            }
            return false;
        }

        internal static void AddCatalogToShopApp(ShopApp app)
        {
            FieldInfo field = AccessTools.Field(typeof(ShopApp), "catalogs");
            ShopCatalog[] catalogs = field?.GetValue(app) as ShopCatalog[];
            if (catalogs == null)
            {
                catalogs = Array.Empty<ShopCatalog>();
            }
            ShopCatalog[] ours = EnsureAll();
            if (ours == null)
            {
                return;
            }
            List<ShopCatalog> list = new List<ShopCatalog>(catalogs);
            bool changed = false;
            for (int i = 0; i < ours.Length; i++)
            {
                if (ours[i] != null && !HasCatalog(catalogs, ours[i].catalogName))
                {
                    list.Add(ours[i]);
                    changed = true;
                }
            }
            if (changed)
            {
                field.SetValue(app, list.ToArray());
            }
        }

        internal static void AddCatalogToState(ShopStateManager state)
        {
            FieldInfo field = AccessTools.Field(typeof(ShopStateManager), "_catalogs");
            ShopCatalog[] catalogs = field?.GetValue(state) as ShopCatalog[];
            if (catalogs == null)
            {
                catalogs = Array.Empty<ShopCatalog>();
            }
            ShopCatalog[] ours = EnsureAll();
            if (ours == null)
            {
                return;
            }
            List<ShopCatalog> list = new List<ShopCatalog>(catalogs);
            bool changed = false;
            for (int i = 0; i < ours.Length; i++)
            {
                if (ours[i] != null && !HasCatalog(catalogs, ours[i].catalogName))
                {
                    list.Add(ours[i]);
                    changed = true;
                }
            }
            if (changed)
            {
                field.SetValue(state, list.ToArray());
            }
        }

        internal static void MakeScrollable(ShopApp app)
        {
            try
            {
                FieldInfo field = AccessTools.Field(typeof(ShopApp), "catalogListContainer");
                RectTransform list = field?.GetValue(app) as RectTransform;
                if (list == null || list.parent == null || list.parent.GetComponent<ScrollRect>() != null)
                {
                    return;
                }

                RectTransform parent = list.parent as RectTransform;
                if (parent == null)
                {
                    return;
                }

                GameObject viewportObject = new GameObject("CatalogScrollViewport", typeof(RectTransform), typeof(RectMask2D));
                RectTransform viewport = viewportObject.GetComponent<RectTransform>();
                viewport.SetParent(parent, false);
                viewport.anchorMin = list.anchorMin;
                viewport.anchorMax = list.anchorMax;
                viewport.pivot = list.pivot;
                viewport.anchoredPosition = list.anchoredPosition;
                viewport.sizeDelta = list.sizeDelta;

                list.SetParent(viewport, false);
                list.anchorMin = new Vector2(0f, 1f);
                list.anchorMax = new Vector2(1f, 1f);
                list.pivot = new Vector2(0.5f, 1f);
                list.anchoredPosition = Vector2.zero;

                if (list.GetComponent<VerticalLayoutGroup>() == null)
                {
                    VerticalLayoutGroup layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
                    layout.childControlHeight = true;
                    layout.childControlWidth = true;
                    layout.childForceExpandHeight = false;
                    layout.childForceExpandWidth = true;
                }
                if (list.GetComponent<ContentSizeFitter>() == null)
                {
                    ContentSizeFitter fitter = list.gameObject.AddComponent<ContentSizeFitter>();
                    fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                ScrollRect scroll = viewportObject.AddComponent<ScrollRect>();
                scroll.viewport = viewport;
                scroll.content = list;
                scroll.horizontal = false;
                scroll.vertical = true;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 30f;
                scroll.inertia = true;
                scroll.decelerationRate = 0.135f;

                EggstendedPlayPlugin.Log?.LogInfo("[Shop] catalog sidebar is scrollable.");
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shop] catalog scroll setup failed: " + ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(ShopApp), "Awake")]
    internal static class ShopAppAwakeOvertimePatch
    {
        [HarmonyPrefix]
        private static void Prefix(ShopApp __instance)
        {
            ShopOvertimeCatalog.AddCatalogToShopApp(__instance);
        }
    }

    [HarmonyPatch(typeof(ShopStateManager), "Awake")]
    internal static class ShopStateManagerAwakeOvertimePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ShopStateManager __instance)
        {
            ShopOvertimeCatalog.AddCatalogToState(__instance);
        }
    }

    [HarmonyPatch(typeof(ShopApp), "BuildCatalogSidebar")]
    internal static class ShopAppBuildSidebarPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ShopApp __instance)
        {
            ShopOvertimeCatalog.MakeScrollable(__instance);
        }
    }
}
