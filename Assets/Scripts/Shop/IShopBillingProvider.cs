using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Shop
{
    public interface IShopBillingProvider
    {
        string ProviderName { get; }
        bool IsReady { get; }
        bool IsSimulated { get; }

        void Initialize(ShopCatalogData catalog, Action onReady);
        string GetLocalizedPrice(string productId, string fallbackPrice);
        void Purchase(string productId, Action<ShopPurchaseResult?, string> onComplete);
        void RestorePurchases(Action<string[], string> onComplete);
    }

#if UNITY_EDITOR
    public sealed class MockShopBillingProvider : IShopBillingProvider
    {
        public string ProviderName => "MockBilling";
        public bool IsReady { get; private set; }
        public bool IsSimulated => true;

        private readonly Dictionary<string, ShopItemDef> _products = new Dictionary<string, ShopItemDef>(StringComparer.OrdinalIgnoreCase);

        public void Initialize(ShopCatalogData catalog, Action onReady)
        {
            _products.Clear();
            if (catalog?.items != null)
            {
                for (int i = 0; i < catalog.items.Length; i++)
                {
                    var item = catalog.items[i];
                    if (item != null && string.Equals(item.payment, "iap", StringComparison.OrdinalIgnoreCase))
                        _products[item.id] = item;
                }
            }
            IsReady = true;
            Debug.Log($"[Shop] MockShopBillingProvider ready ({_products.Count} IAP SKUs).");
            onReady?.Invoke();
        }

        public string GetLocalizedPrice(string productId, string fallbackPrice)
        {
            return fallbackPrice;
        }

        public void Purchase(string productId, Action<ShopPurchaseResult?, string> onComplete)
        {
            if (string.IsNullOrEmpty(productId) || !_products.ContainsKey(productId))
            {
                onComplete?.Invoke(null, "unknown_product");
                return;
            }
            Debug.Log($"[Shop] Simulated IAP purchase succeeded for {productId}.");
            onComplete?.Invoke(null, "mock_ok");
        }

        public void RestorePurchases(Action<string[], string> onComplete)
        {
            var owned = new List<string>();
            if (Ads.GodotAdPolicy.IsNoAdsPurchased)
                owned.Add("com.chp.fruitstreak.remove_ads");
            onComplete?.Invoke(owned.ToArray(), owned.Count > 0 ? "restored" : "nothing_to_restore");
        }
    }
#endif
}
