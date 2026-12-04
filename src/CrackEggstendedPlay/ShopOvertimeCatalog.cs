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
    /// Adds the Overtime catalog to the story shop and makes the catalog sidebar
    /// scrollable. Wrecker I and Chomper I reuse the incremental prefabs, icons and
    /// prices; they are the first tier of each tool line. Story mode also gets the
    /// first mining rig for $0 and unlimited purchases so it can be tested.
    /// </summary>
    internal static class ShopOvertimeCatalog
    {
        private const string CatalogKey = "Shop_Catalog_Overtime";
        private const string CatalogName = "Overtime";
        private static ShopCatalog _catalog;
        private static bool _logged;

        internal static ShopCatalog Catalog => _catalog;

        /// <summary>
        /// `[Shop] Enabled`. Off keeps the catalog and its work orders out of the game
        /// entirely, leaving the vanilla six catalogs unchanged.
        /// </summary>
        internal static bool Enabled =>
            EggstendedPlayPlugin.ShopEnabled == null || EggstendedPlayPlugin.ShopEnabled.Value;

        internal static ShopCatalog Ensure(string[] catalogNames)
        {
            if (!Enabled)
            {
                return null;
            }
            if (_catalog != null)
            {
                return _catalog;
            }

            ToolTierList tiers = Resources.Load<ToolTierList>("Incremental/ToolTiers");
            if (tiers == null || tiers.tiers == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Shop] Incremental/ToolTiers not found; Overtime catalog skipped.");
                return null;
            }

            ToolTierList.Tier wrecker = FindTier(tiers, "wrecker1");
            ToolTierList.Tier chomper = FindTier(tiers, "grab1");
            if (wrecker == null || chomper == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning(
                    "[Shop] wrecker1/grab1 missing from ToolTiers; Overtime catalog skipped.");
                return null;
            }

            EnsurePrefabRegistered(wrecker);
            EnsurePrefabRegistered(chomper);

            List<ShopItemData> items = new List<ShopItemData>();
            ToolTierList.Tier rig = GameMode.IsStory ? FindTier(tiers, "rig") : null;
            if (rig != null)
            {
                EnsurePrefabRegistered(rig);
                // Story rig: double the incremental base rig price ($250 -> $500), one per day.
                items.Add(MakeItem(rig, "Item_MiningRig_Name", 50000, 1, true));
            }
            items.Add(MakeItem(wrecker, "Item_Wrecker_Tier1_Name", null, 1, true));
            items.Add(MakeItem(chomper, "Item_Grab_Tier1_Name", null, 1, true));

            _catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            _catalog.name = "ShopCatalog_Overtime";
            _catalog.catalogName = CatalogKey;
            // The overtime work orders unlock this catalog after the tissue deposit.
            _catalog.unlockedFromStart = false;
            _catalog.minDailySales = 1;
            _catalog.maxDailySales = 1;
            _catalog.items = items.ToArray();
            if (!_logged)
            {
                _logged = true;
                EggstendedPlayPlugin.Log?.LogInfo(
                    "[Shop] Overtime catalog created: " +
                    (rig != null ? "rig $500.00 (1/day), " : "") +
                    $"wrecker1 ${wrecker.priceCents / 100f:0.00}, " +
                    $"grab1 ${chomper.priceCents / 100f:0.00}.");
            }
            return _catalog;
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

        private static ShopItemData MakeItem(
            ToolTierList.Tier tier,
            string nameKey,
            int? priceCents = null,
            int maxPurchases = 1,
            bool resetDaily = false)
        {
            ShopItemData item = ScriptableObject.CreateInstance<ShopItemData>();
            item.name = "ShopItem_Overtime_" + tier.key;
            item.itemName = nameKey;
            item.tagline = string.Empty;
            item.footnote = string.Empty;
            // ToolTierList icons for the OVERTIME tiers are blank placeholders. The
            // prefabs carry the real 3/4-rendered Icon_* sprites, exactly like the UV
            // Light mod uses the flashlight prefab's own icon.
            item.icon = PrefabIcon(tier) ?? tier.icon;
            item.price = priceCents ?? tier.priceCents;
            item.shippingCents = 0;
            item.spawnPrefab = tier.prefab != null ? tier.prefab.gameObject : null;
            item.features = Array.Empty<string>();
            item.maxPurchases = maxPurchases;
            item.resetDaily = resetDaily;
            return item;
        }

        internal static bool ForceUnlock()
        {
            if (!Enabled)
            {
                EggstendedPlayPlugin.Log?.LogInfo("[Shop] OVERTIME catalog is disabled in the config.");
                return false;
            }
            ShopCatalog catalog = _catalog ?? Ensure(null);
            if (catalog == null)
            {
                return false;
            }
            catalog.unlockedFromStart = true;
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

        private static Sprite PrefabIcon(ToolTierList.Tier tier)
        {
            if (tier == null || tier.prefab == null)
            {
                return null;
            }
            return AccessTools.FieldRefAccess<HeldItem, Sprite>("icon")(tier.prefab);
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
            if (HasCatalog(catalogs, CatalogKey))
            {
                return;
            }
            ShopCatalog catalog = Ensure(null);
            if (catalog == null)
            {
                return;
            }
            Array.Resize(ref catalogs, catalogs.Length + 1);
            catalogs[catalogs.Length - 1] = catalog;
            field.SetValue(app, catalogs);
        }

        internal static void AddCatalogToState(ShopStateManager state)
        {
            FieldInfo field = AccessTools.Field(typeof(ShopStateManager), "_catalogs");
            ShopCatalog[] catalogs = field?.GetValue(state) as ShopCatalog[];
            if (catalogs == null)
            {
                catalogs = Array.Empty<ShopCatalog>();
            }
            if (HasCatalog(catalogs, CatalogKey))
            {
                return;
            }
            ShopCatalog catalog = Ensure(null);
            if (catalog == null)
            {
                return;
            }
            Array.Resize(ref catalogs, catalogs.Length + 1);
            catalogs[catalogs.Length - 1] = catalog;
            field.SetValue(state, catalogs);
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
