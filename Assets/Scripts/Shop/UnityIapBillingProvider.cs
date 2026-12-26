#if !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

namespace SortStreak.Shop
{
    internal sealed class UnityIapBillingProvider : IShopBillingProvider
    {
        public string ProviderName => "Google Play";
        public bool IsReady { get; private set; }
        public bool IsSimulated => false;

        private readonly Func<string, string, ShopPurchaseResult?> _deliver;
        private readonly Action<string[]> _restore;
        private readonly List<ProductDefinition> _definitions = new List<ProductDefinition>();
        private StoreController _store;
        private Action _changed;
        private bool _connecting;
        private bool _fetchingOrders;
        private string _activeId;
        private Action<ShopPurchaseResult?, string> _purchaseDone;
        private Action<string[], string> _restoreDone;

        public UnityIapBillingProvider(Func<string, string, ShopPurchaseResult?> deliver, Action<string[]> restore)
        {
            _deliver = deliver;
            _restore = restore;
        }

        public void Initialize(ShopCatalogData catalog, Action onReady)
        {
            _changed = onReady;
            if (Application.platform != RuntimePlatform.Android) return;
            foreach (var item in catalog.items)
            {
                if (item == null || item.payment != "iap") continue;
                _definitions.Add(new ProductDefinition(item.id, item.nonConsumable
                    ? ProductType.NonConsumable : ProductType.Consumable));
            }
            Application.focusChanged += OnFocusChanged;
            Connect();
        }

        private void OnFocusChanged(bool focused)
        {
            if (!focused || _connecting || _purchaseDone != null) return;
            if (IsReady) FetchOrders();
            else Connect();
        }

        private async void Connect()
        {
            if (_connecting || Application.platform != RuntimePlatform.Android) return;
            _connecting = true;
            try
            {
                if (_store == null)
                {
                    _store = UnityIAPServices.StoreController(GooglePlay.Name);
                    _store.OnStoreDisconnected += _ => Unavailable();
                    _store.OnProductsFetchFailed += _ => Unavailable();
                    _store.OnProductsFetched += products =>
                    {
                        _connecting = false;
                        IsReady = products.Count > 0;
                        FetchOrders();
                        _changed?.Invoke();
                    };
                    _store.OnPurchasesFetched += OrdersFetched;
                    _store.OnPurchasesFetchFailed += _ => EndRestore(Array.Empty<string>(), "unavailable");
                    _store.OnPurchasePending += ProcessOrder;
                    _store.OnPurchaseDeferred += order => EndPurchase(Id(order), null, "deferred");
                    _store.OnPurchaseFailed += order =>
                    {
                        EndPurchase(Id(order), null, order.FailureReason == PurchaseFailureReason.UserCancelled
                            ? "cancelled" : "failed");
                        if (order.FailureReason == PurchaseFailureReason.DuplicateTransaction) FetchOrders();
                    };
                    _store.OnPurchaseConfirmed += order =>
                    {
                        if (order is FailedOrder) Debug.LogWarning("[Shop] Order confirmation will be retried on sync.");
                    };
                    _store.ProcessPendingOrdersOnPurchasesFetched(true);
                }
                await _store.Connect();
                if (_connecting) _store.FetchProductsWithNoRetries(_definitions);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Shop] Store connection failed: " + ex.GetType().Name);
                Unavailable();
            }
        }

        private void Unavailable()
        {
            _connecting = IsReady = false;
            EndPurchase(_activeId, null, "unavailable");
            EndRestore(Array.Empty<string>(), "unavailable");
            _changed?.Invoke();
        }

        public string GetLocalizedPrice(string productId, string fallbackPrice)
        {
            var product = IsReady ? _store.GetProductById(productId) : null;
            return product != null && product.availableToPurchase && !string.IsNullOrEmpty(product.metadata?.localizedPriceString)
                ? product.metadata.localizedPriceString : (_connecting ? "..." : "—");
        }

        public void Purchase(string productId, Action<ShopPurchaseResult?, string> onComplete)
        {
            var product = IsReady ? _store.GetProductById(productId) : null;
            if (product == null || !product.availableToPurchase || string.IsNullOrEmpty(product.metadata?.localizedPriceString))
            {
                onComplete(null, "unavailable");
                Connect();
                return;
            }

            _activeId = productId;
            _purchaseDone = onComplete;
            try { _store.PurchaseProduct(product); }
            catch (Exception) { EndPurchase(productId, null, "failed"); }
        }

        private static string Id(Order order)
        {
            var items = order?.CartOrdered?.Items();
            return items != null && items.Count == 1 ? items[0].Product?.definition?.id : null;
        }

        private void ProcessOrder(PendingOrder order)
        {
            var id = Id(order);
            var token = order.Info?.Google?.PurchaseToken;
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(token) || order.CartOrdered.Items()[0].Quantity != 1)
            {
                EndPurchase(id, null, "failed");
                return;
            }

            ShopPurchaseResult? result;
            try { result = _deliver(id, token); }
            catch (Exception ex)
            {
                Debug.LogWarning("[Shop] Delivery pending: " + ex.GetType().Name);
                EndPurchase(id, null, "deferred");
                return;
            }
            if (!result.HasValue)
            {
                EndPurchase(id, null, "deferred");
                return;
            }
            // A replay after a crash only needs confirmation. Never close a different checkout.
            try { _store.ConfirmPurchase(order); }
            catch (Exception) { Debug.LogWarning("[Shop] Confirmation pending until next sync."); }
            if (result.Value.Success && id != _activeId) _changed?.Invoke();
            else if (result.Value.Success) EndPurchase(id, result, null);
            else if (id == _activeId) EndPurchase(id, null, "processed");
        }

        private void EndPurchase(string id, ShopPurchaseResult? result, string status)
        {
            if (_purchaseDone == null || (id != null && id != _activeId)) return;
            var callback = _purchaseDone;
            _purchaseDone = null;
            _activeId = null;
            callback(result, status);
        }

        public void RestorePurchases(Action<string[], string> onComplete)
        {
            _restoreDone = onComplete;
            if (IsReady) FetchOrders();
            else if (Application.platform == RuntimePlatform.Android) Connect();
            else EndRestore(Array.Empty<string>(), "unavailable");
        }

        private void FetchOrders()
        {
            if (_fetchingOrders) return;
            _fetchingOrders = true;
            try { _store.FetchPurchases(); }
            catch (Exception) { EndRestore(Array.Empty<string>(), "unavailable"); }
        }

        private void OrdersFetched(Orders orders)
        {
            var owned = new List<string>();
            foreach (var order in orders.ConfirmedOrders)
            {
                var id = Id(order);
                if (id != null && _definitions.Exists(p => p.id == id && p.type == ProductType.NonConsumable))
                    owned.Add(id);
            }
            var ids = owned.ToArray();
            if (ids.Length > 0) _restore(ids);
            EndRestore(ids, "ok");
        }

        private void EndRestore(string[] ids, string status)
        {
            _fetchingOrders = false;
            var callback = _restoreDone;
            _restoreDone = null;
            callback?.Invoke(ids, status);
        }
    }
}
#endif
