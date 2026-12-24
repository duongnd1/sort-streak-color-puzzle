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
        void Purchase(string productId, Action<bool, string> onComplete);
        void RestorePurchases(Action<string[], string> onComplete);
    }

    /// <summary>
    /// Built-in zero-dependency mock billing provider used in Unity Editor and builds without
    /// SORTSTREAK_UNITY_IAP enabled. Simulates clean purchase/restore flows for QA & UI testing.
    /// </summary>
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

        public void Purchase(string productId, Action<bool, string> onComplete)
        {
            if (string.IsNullOrEmpty(productId) || !_products.ContainsKey(productId))
            {
                onComplete?.Invoke(false, "unknown_product");
                return;
            }
            Debug.Log($"[Shop] Simulated IAP purchase succeeded for {productId}.");
            onComplete?.Invoke(true, "mock_ok");
        }

        public void RestorePurchases(Action<string[], string> onComplete)
        {
            var owned = new List<string>();
            if (Ads.GodotAdPolicy.IsNoAdsPurchased)
                owned.Add("com.chp.watersort.remove_ads");
            onComplete?.Invoke(owned.ToArray(), owned.Count > 0 ? "restored" : "nothing_to_restore");
        }
    }

#if SORTSTREAK_UNITY_IAP
    /// <summary>
    /// Production Google Play / App Store billing adapter enabled automatically once
    /// com.unity.purchasing is installed and SORTSTREAK_UNITY_IAP scripting define is added.
    /// </summary>
    public sealed class UnityIapBillingProvider : IShopBillingProvider, UnityEngine.Purchasing.IDetailedStoreListener
    {
        public string ProviderName => "UnityIAP";
        public bool IsReady => _controller != null;
        public bool IsSimulated => false;

        private UnityEngine.Purchasing.IStoreController _controller;
        private UnityEngine.Purchasing.IExtensionProvider _extensions;
        private Action _onReady;
        private Action<bool, string> _pendingPurchase;
        private string _pendingProductId;

        public void Initialize(ShopCatalogData catalog, Action onReady)
        {
            _onReady = onReady;
            var builder = UnityEngine.Purchasing.ConfigurationBuilder.Instance(
                UnityEngine.Purchasing.StandardPurchasingModule.Instance());

            if (catalog?.items != null)
            {
                for (int i = 0; i < catalog.items.Length; i++)
                {
                    var item = catalog.items[i];
                    if (item == null || !string.Equals(item.payment, "iap", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var pType = item.nonConsumable
                        ? UnityEngine.Purchasing.ProductType.NonConsumable
                        : UnityEngine.Purchasing.ProductType.Consumable;
                    builder.AddProduct(item.id, pType);
                }
            }
            UnityEngine.Purchasing.UnityPurchasing.Initialize(this, builder);
        }

        public string GetLocalizedPrice(string productId, string fallbackPrice)
        {
            var prod = _controller?.products?.WithID(productId);
            if (prod != null && prod.availableToPurchase && !string.IsNullOrEmpty(prod.metadata?.localizedPriceString))
                return prod.metadata.localizedPriceString;
            return fallbackPrice;
        }

        public void Purchase(string productId, Action<bool, string> onComplete)
        {
            if (_controller == null)
            {
                onComplete?.Invoke(false, "store_not_ready");
                return;
            }
            _pendingProductId = productId;
            _pendingPurchase = onComplete;
            _controller.InitiatePurchase(productId);
        }

        public void RestorePurchases(Action<string[], string> onComplete)
        {
            if (_controller == null)
            {
                onComplete?.Invoke(Array.Empty<string>(), "store_not_ready");
                return;
            }
            var owned = new List<string>();
            foreach (var p in _controller.products.all)
            {
                if (p != null && p.definition.type == UnityEngine.Purchasing.ProductType.NonConsumable && p.hasReceipt)
                    owned.Add(p.definition.id);
            }
            onComplete?.Invoke(owned.ToArray(), owned.Count > 0 ? "restored" : "nothing_to_restore");
        }

        public void OnInitialized(UnityEngine.Purchasing.IStoreController controller, UnityEngine.Purchasing.IExtensionProvider extensions)
        {
            _controller = controller;
            _extensions = extensions;
            _onReady?.Invoke();
        }

        public void OnInitializeFailed(UnityEngine.Purchasing.InitializationFailureReason error)
        {
            Debug.LogWarning("[Shop] UnityIAP init failed: " + error);
        }

        public void OnInitializeFailed(UnityEngine.Purchasing.InitializationFailureReason error, string message)
        {
            Debug.LogWarning($"[Shop] UnityIAP init failed: {error} ({message})");
        }

        public UnityEngine.Purchasing.PurchaseProcessingResult ProcessPurchase(UnityEngine.Purchasing.PurchaseEventArgs args)
        {
            string pid = args?.purchasedProduct?.definition?.id ?? "";
            var cb = _pendingPurchase;
            _pendingPurchase = null;
            _pendingProductId = null;
            cb?.Invoke(true, pid);
            return UnityEngine.Purchasing.PurchaseProcessingResult.Complete;
        }

        public void OnPurchaseFailed(UnityEngine.Purchasing.Product product, UnityEngine.Purchasing.PurchaseFailureReason failureReason)
        {
            var cb = _pendingPurchase;
            _pendingPurchase = null;
            _pendingProductId = null;
            cb?.Invoke(false, failureReason.ToString());
        }

        public void OnPurchaseFailed(UnityEngine.Purchasing.Product product, UnityEngine.Purchasing.Extension.PurchaseFailureDescription failureDescription)
        {
            var cb = _pendingPurchase;
            _pendingPurchase = null;
            _pendingProductId = null;
            cb?.Invoke(false, failureDescription?.message ?? "purchase_failed");
        }
    }
#endif
}
