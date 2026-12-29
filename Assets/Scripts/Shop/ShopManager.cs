using System;
using System.Collections.Generic;
using System.Globalization;
using SortStreak.Ads;
using SortStreak.Polish;
using SortStreak.Security;
using UnityEngine;

namespace SortStreak.Shop
{
    /// <summary>
    /// Central Shop & Piggy Bank controller for Fruit Streak:
    /// - Loads ShopCatalog.json (with optional Firebase Remote Config override).
    /// - Handles Daily Free Gift, Daily Rewarded Ad Deals, Coin Booster Packs, Piggy Bank,
    ///   Starter Pack (1-time), Remove Ads & Remove Ads Plus (non-consumable), and 3 Coin Packs.
    /// - Uses SecureSaveGuard monotonic UTC dates & HMAC economy checkpoints on every mutation.
    /// </summary>
    public sealed class ShopManager
    {
        public const string PrefStarterBought = "SortStreak.Shop.StarterBought";
        public const string PrefPiggyCoins = "SortStreak.Shop.PiggyCoins";
        private const string PrefDailyPrefix = "SortStreak.Shop.Daily.";
        private const string AdPosShopCoins = "shop_ad_coins";
        private const string AdPosShopBooster = "shop_ad_booster";

        private static ShopManager _instance;
        public static ShopManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ShopManager();
                    _instance.Initialize();
                }
                return _instance;
            }
        }

        public ShopCatalogData Catalog { get; private set; }
        public IShopBillingProvider Billing { get; private set; }
        public bool IsBusy { get; private set; }

        public event Action OnShopStateChanged;
        public event Action<ShopPurchaseResult> OnPurchaseCompleted;

        private readonly Dictionary<string, ShopItemDef> _byId = new Dictionary<string, ShopItemDef>(StringComparer.OrdinalIgnoreCase);

#if UNITY_ANDROID && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartBilling() => _ = Instance;
#endif

        private void Initialize()
        {
            LoadCatalogFromResources();
#if UNITY_EDITOR
            Billing = new MockShopBillingProvider();
#else
            Billing = new UnityIapBillingProvider(DeliverOrder, RestoreRights);
#endif
            Billing.Initialize(Catalog, () => OnShopStateChanged?.Invoke());
        }

        private void LoadCatalogFromResources()
        {
            var ta = Resources.Load<TextAsset>("Shop/ShopCatalog");
            if (ta != null && !string.IsNullOrEmpty(ta.text))
            {
                try
                {
                    var parsed = JsonUtility.FromJson<ShopCatalogData>(ta.text);
                    if (parsed != null && parsed.items != null && parsed.items.Length > 0)
                    {
                        ApplyCatalog(parsed);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Shop] Failed to parse ShopCatalog.json: " + ex.Message);
                }
            }
            ApplyCatalog(new ShopCatalogData { items = Array.Empty<ShopItemDef>() });
        }

        public void ApplyRemoteCatalogJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            try
            {
                var parsed = JsonUtility.FromJson<ShopCatalogData>(json);
                if (parsed != null && parsed.items != null && parsed.items.Length > 0)
                {
                    ApplyCatalog(parsed);
                    OnShopStateChanged?.Invoke();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Shop] Remote catalog JSON ignored: " + ex.Message);
            }
        }

        private void ApplyCatalog(ShopCatalogData data)
        {
            Catalog = data;
            _byId.Clear();
            if (data?.items != null)
            {
                for (int i = 0; i < data.items.Length; i++)
                {
                    var item = data.items[i];
                    if (item != null && !string.IsNullOrEmpty(item.id))
                        _byId[item.id] = item;
                }
            }
        }

        public ShopItemDef GetItem(string id)
        {
            return !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out var def) ? def : null;
        }

        public int Coins => Mathf.Max(0, PlayerPrefs.GetInt(RewardEconomy.Wallet, 0));
        public int Undos => Mathf.Max(0, PlayerPrefs.GetInt(RewardEconomy.UndoStock, RewardEconomy.InitialUndos));
        public int Hints => Mathf.Max(0, PlayerPrefs.GetInt(RewardEconomy.HintStock, RewardEconomy.InitialHints));
        public int Ropes => Mathf.Max(0, PlayerPrefs.GetInt(RewardEconomy.Tickets, RewardEconomy.InitialVouchers));

        public bool IsNoAdsOwned => GodotAdPolicy.IsNoAdsPurchased;
        public bool IsStarterBought => PlayerPrefs.GetInt(PrefStarterBought, 0) != 0;

        public int PiggyPerWin => Catalog != null && Catalog.piggyPerWin > 0 ? Catalog.piggyPerWin : 100;
        public int PiggyUnlockMin => Catalog != null && Catalog.piggyUnlockMin > 0 ? Catalog.piggyUnlockMin : 1500;
        public int PiggyCapacity => Catalog != null && Catalog.piggyCapacity > 0 ? Catalog.piggyCapacity : 3000;
        public int PiggyCoins => Mathf.Clamp(PlayerPrefs.GetInt(PrefPiggyCoins, 0), 0, PiggyCapacity);
        public bool CanBreakPiggy => PiggyCoins >= PiggyUnlockMin;
        public bool IsPiggyFull => PiggyCoins >= PiggyCapacity;

        public bool HasFreeDailyAvailable => GetDailyRemaining("daily_free_coins") > 0;
        public bool HasAnyBadgeNotification => HasFreeDailyAvailable || IsPiggyFull;

        private static string TodayKey()
        {
            return SecureSaveGuard.GetMonotonicLocalDate().ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        public int GetDailyClaimedCount(string itemId)
        {
            return Mathf.Max(0, PlayerPrefs.GetInt(PrefDailyPrefix + itemId + "." + TodayKey(), 0));
        }

        public int GetDailyRemaining(string itemId)
        {
            var item = GetItem(itemId);
            if (item == null || item.dailyLimit <= 0) return 0;
            return Mathf.Max(0, item.dailyLimit - GetDailyClaimedCount(itemId));
        }

        private void IncrementDailyClaim(string itemId)
        {
            string k = PrefDailyPrefix + itemId + "." + TodayKey();
            PlayerPrefs.SetInt(k, GetDailyClaimedCount(itemId) + 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Deposits PiggyPerWin (+100) coins into the Piggy Bank after each completed level.
        /// Safe to call from Campaign win commit (capped at PiggyCapacity = 3,000).
        /// </summary>
        public int RecordLevelWinForPiggy()
        {
            int cur = PiggyCoins;
            if (cur >= PiggyCapacity) return 0;
            int added = Mathf.Min(PiggyPerWin, PiggyCapacity - cur);
            PlayerPrefs.SetInt(PrefPiggyCoins, cur + added);
            PlayerPrefs.Save();
            SecureSaveGuard.CheckpointEconomy();
            OnShopStateChanged?.Invoke();
            return added;
        }

        public string GetDisplayPrice(ShopItemDef item, bool vi)
        {
            if (item == null) return "";
            if (string.Equals(item.payment, "free", StringComparison.OrdinalIgnoreCase))
                return vi ? "MIỄN PHÍ" : "FREE";
            if (string.Equals(item.payment, "ad", StringComparison.OrdinalIgnoreCase))
                return vi ? "XEM QC" : "WATCH AD";
            if (string.Equals(item.payment, "coins", StringComparison.OrdinalIgnoreCase))
                return item.coinCost.ToString("N0", CultureInfo.InvariantCulture);
            string fb = item.GetFallbackPrice(vi);
            return Billing != null ? Billing.GetLocalizedPrice(item.id, fb) : fb;
        }

        public bool IsItemOwnedOrLocked(ShopItemDef item)
        {
            if (item == null) return true;
            if (item.grantsNoAds && IsNoAdsOwned) return true;
            if (item.oneTime && string.Equals(item.id, "com.chp.fruitstreak.starter_pack", StringComparison.OrdinalIgnoreCase) && IsStarterBought)
                return true;
            return false;
        }

        public void TryPurchaseItem(string itemId, Action<ShopPurchaseResult> onDone = null)
        {
            bool vi = GodotLocalization.IsVietnamese;
            var item = GetItem(itemId);
            if (item == null)
            {
                Finish(new ShopPurchaseResult { Success = false, ItemId = itemId, Message = vi ? "Vật phẩm không tồn tại" : "Item not found" }, onDone);
                return;
            }
            if (IsBusy)
            {
                Finish(new ShopPurchaseResult { Success = false, ItemId = itemId, Message = vi ? "Đang xử lý..." : "Processing..." }, onDone);
                return;
            }
            if (IsItemOwnedOrLocked(item))
            {
                Finish(new ShopPurchaseResult { Success = false, ItemId = itemId, Message = vi ? "Bạn đã sở hữu gói này" : "Already owned" }, onDone);
                return;
            }

            if (string.Equals(item.payment, "free", StringComparison.OrdinalIgnoreCase))
            {
                HandleFreeItem(item, vi, onDone);
                return;
            }
            if (string.Equals(item.payment, "ad", StringComparison.OrdinalIgnoreCase))
            {
                HandleAdItem(item, vi, onDone);
                return;
            }
            if (string.Equals(item.payment, "coins", StringComparison.OrdinalIgnoreCase))
            {
                HandleCoinItem(item, vi, onDone);
                return;
            }
            if (string.Equals(item.payment, "iap", StringComparison.OrdinalIgnoreCase))
            {
                HandleIapItem(item, vi, onDone);
                return;
            }
        }

        private void HandleFreeItem(ShopItemDef item, bool vi, Action<ShopPurchaseResult> onDone)
        {
            if (GetDailyRemaining(item.id) <= 0)
            {
                Finish(new ShopPurchaseResult { Success = false, ItemId = item.id, Message = vi ? "Đã nhận quà hôm nay rồi!" : "Already claimed today!" }, onDone);
                return;
            }
            IncrementDailyClaim(item.id);
            var res = GrantRewards(item, item.coins, vi ? $"Đã nhận +{item.coins} Xu!" : $"Claimed +{item.coins} Coins!");
            AudioService.Instance.PlaySfx("coin_fly");
            HapticService.Instance.Trigger(HapticEvent.CoinFly);
            Finish(res, onDone);
        }

        private void HandleAdItem(ShopItemDef item, bool vi, Action<ShopPurchaseResult> onDone)
        {
            if (GetDailyRemaining(item.id) <= 0)
            {
                Finish(new ShopPurchaseResult { Success = false, ItemId = item.id, Message = vi ? "Hết lượt nhận hôm nay!" : "Daily limit reached!" }, onDone);
                return;
            }

            IsBusy = true;
            string adPos = item.randomBooster > 0 ? AdPosShopBooster : AdPosShopCoins;
            GodotAdManager.Instance.ShowRewarded(adPos, earned =>
            {
                IsBusy = false;
                if (!earned)
                {
                    Finish(new ShopPurchaseResult { Success = false, ItemId = item.id, Message = vi ? "Chưa hoàn thành xem quảng cáo" : "Ad not completed" }, onDone);
                    return;
                }
                IncrementDailyClaim(item.id);
                var res = GrantRewards(item, item.coins, null);
                AudioService.Instance.PlaySfx(res.GrantedCoins > 0 ? "coin_fly" : "reward_reveal");
                HapticService.Instance.Trigger(HapticEvent.CoinFly);
                Finish(res, onDone);
            }, null);
        }

        private void HandleCoinItem(ShopItemDef item, bool vi, Action<ShopPurchaseResult> onDone)
        {
            int bal = Coins;
            if (bal < item.coinCost)
            {
                AudioService.Instance.PlaySfx("move_rejected");
                HapticService.Instance.Trigger(HapticEvent.MoveRejected);
                Finish(new ShopPurchaseResult
                {
                    Success = false,
                    ItemId = item.id,
                    Message = vi ? $"Không đủ xu (cần {item.coinCost:N0} Xu)" : $"Not enough coins (need {item.coinCost:N0})"
                }, onDone);
                return;
            }

            PlayerPrefs.SetInt(RewardEconomy.Wallet, bal - item.coinCost);
            var res = GrantRewards(item, item.coins, vi ? $"Đã mua {item.GetTitle(true)}!" : $"Purchased {item.GetTitle(false)}!");
            AudioService.Instance.PlaySfx("reward_reveal");
            HapticService.Instance.Trigger(HapticEvent.CupDone);
            Finish(res, onDone);
        }

        private void HandleIapItem(ShopItemDef item, bool vi, Action<ShopPurchaseResult> onDone)
        {
            if (item.isPiggyBank && !CanBreakPiggy)
            {
                AudioService.Instance.PlaySfx("move_rejected");
                Finish(new ShopPurchaseResult
                {
                    Success = false,
                    ItemId = item.id,
                    Message = vi
                        ? $"Cần tích thêm đến {PiggyUnlockMin:N0} Xu ({PiggyCoins:N0}/{PiggyUnlockMin:N0})"
                        : $"Save at least {PiggyUnlockMin:N0} coins to break ({PiggyCoins:N0}/{PiggyUnlockMin:N0})"
                }, onDone);
                return;
            }

            IsBusy = true;
            Billing.Purchase(item.id, (result, reason) =>
            {
                IsBusy = false;
#if UNITY_EDITOR
                if (reason == "mock_ok") result = DeliverOrder(item.id, Guid.NewGuid().ToString("N"));
#endif
                if (!result.HasValue)
                {
                    string message = vi ? "Không thể mua lúc này. Vui lòng thử lại." : "Purchase unavailable. Please try again.";
                    if (reason == "cancelled") message = vi ? "Giao dịch đã hủy" : "Purchase cancelled";
                    if (reason == "deferred") message = vi ? "Giao dịch đang chờ xử lý" : "Purchase pending";
                    if (reason == "processed") message = vi ? "Đã nhận gói này" : "Purchase already delivered";
                    Finish(new ShopPurchaseResult
                    {
                        Success = false,
                        ItemId = item.id,
                        Message = message
                    }, onDone);
                    return;
                }

                var res = result.Value;
                AudioService.Instance.PlaySfx(item.isPiggyBank ? "bonus_pig_shatter" : "reward_reveal");
                if (res.GrantedCoins > 0) AudioService.Instance.PlaySfx("coin_fly");
                HapticService.Instance.Trigger(HapticEvent.CupDone);
                Finish(res, onDone);
            });
        }

        // Null leaves an unknown order pending. A recorded token only needs acknowledgement.
        private ShopPurchaseResult? DeliverOrder(string id, string token)
        {
            var item = GetItem(id);
            if (item == null || item.payment != "iap" || string.IsNullOrEmpty(token)) return null;
            string key;
            using (var hash = System.Security.Cryptography.SHA256.Create())
                key = "SortStreak.Shop.Delivered." + Convert.ToBase64String(
                    hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(token)));
            if (PlayerPrefs.HasKey(key))
                return new ShopPurchaseResult { ItemId = id };

            int coins = item.isPiggyBank ? Mathf.Max(PiggyUnlockMin, PiggyCoins) : item.coins;
            if (item.isPiggyBank) PlayerPrefs.SetInt(PrefPiggyCoins, 0);
            if (item.oneTime && id == "com.chp.fruitstreak.starter_pack")
                PlayerPrefs.SetInt(PrefStarterBought, 1);
            string message = item.isPiggyBank
                ? (GodotLocalization.IsVietnamese ? $"Đập Heo thành công! +{coins:N0} Xu" : $"Piggy Bank broken! +{coins:N0} Coins")
                : null;
            return GrantRewards(item, coins, message, key);
        }

        private void RestoreRights(string[] ids)
        {
            if (IsNoAdsOwned || !Array.Exists(ids, id => GetItem(id)?.grantsNoAds == true)) return;
            GodotAdPolicy.IsNoAdsPurchased = true;
            SecureSaveGuard.CheckpointEconomy();
            GodotAdManager.Instance.HideBanner();
            OnShopStateChanged?.Invoke();
        }

        public void RestorePurchases(Action<bool, string> onDone = null)
        {
            bool vi = GodotLocalization.IsVietnamese;
            if (IsBusy || Billing == null)
            {
                onDone?.Invoke(false, vi ? "Đang xử lý..." : "Busy...");
                return;
            }
            IsBusy = true;
            Billing.RestorePurchases((ownedIds, status) =>
            {
                IsBusy = false;
                if (status == "unavailable")
                    onDone?.Invoke(false, vi ? "Không kết nối được cửa hàng" : "Store unavailable");
                else if (Array.Exists(ownedIds, id => GetItem(id)?.grantsNoAds == true))
                {
                    onDone?.Invoke(true, vi ? "Đã khôi phục gói Xóa Quảng Cáo!" : "No Ads restored!");
                }
                else
                {
                    onDone?.Invoke(false, vi ? "Không tìm thấy giao dịch cần khôi phục" : "No purchases to restore");
                }
            });
        }

        private ShopPurchaseResult GrantRewards(ShopItemDef item, int coinAmount, string customMessage, string deliveryKey = null)
        {
            bool vi = GodotLocalization.IsVietnamese;
            int gCoins = Mathf.Max(0, coinAmount);
            int gUndos = Mathf.Max(0, item.undos);
            int gHints = Mathf.Max(0, item.hints);
            int gRopes = Mathf.Max(0, item.ropes);

            if (item.randomBooster > 0)
            {
                if (UnityEngine.Random.value < 0.5f) gUndos += item.randomBooster;
                else gHints += item.randomBooster;
            }

            if (gCoins > 0) PlayerPrefs.SetInt(RewardEconomy.Wallet, Coins + gCoins);
            if (gUndos > 0) PlayerPrefs.SetInt(RewardEconomy.UndoStock, Undos + gUndos);
            if (gHints > 0) PlayerPrefs.SetInt(RewardEconomy.HintStock, Hints + gHints);
            if (gRopes > 0) PlayerPrefs.SetInt(RewardEconomy.Tickets, Ropes + gRopes);

            // Persist the receipt marker in the same save as the wallet and booster updates.
            if (deliveryKey != null) PlayerPrefs.SetInt(deliveryKey, 1);
            bool gNoAds = false;
            if (item.grantsNoAds)
            {
                gNoAds = true;
                GodotAdPolicy.IsNoAdsPurchased = true;
            }

            SecureSaveGuard.CheckpointEconomy();
            PlayerPrefs.Save();
            if (gNoAds) GodotAdManager.Instance.HideBanner();

            string msg = customMessage;
            if (string.IsNullOrEmpty(msg))
            {
                var parts = new List<string>();
                if (gNoAds) parts.Add(vi ? "Xóa QC" : "No Ads");
                if (gCoins > 0) parts.Add($"+{gCoins:N0} " + (vi ? "Xu" : "Coins"));
                if (gUndos > 0) parts.Add($"+{gUndos} Undo");
                if (gHints > 0) parts.Add($"+{gHints} Hint");
                if (gRopes > 0) parts.Add($"+{gRopes} Rope");
                msg = (vi ? "Nhận thành công: " : "Received: ") + string.Join(", ", parts);
            }

            return new ShopPurchaseResult
            {
                Success = true,
                ItemId = item.id,
                Message = msg,
                GrantedCoins = gCoins,
                GrantedUndos = gUndos,
                GrantedHints = gHints,
                GrantedRopes = gRopes,
                GrantedNoAds = gNoAds
            };
        }

        private void Finish(ShopPurchaseResult res, Action<ShopPurchaseResult> onDone)
        {
            OnShopStateChanged?.Invoke();
            if (res.Success) OnPurchaseCompleted?.Invoke(res);
            onDone?.Invoke(res);
        }

#if UNITY_EDITOR || SORTSTREAK_QA_TEST
        /// <summary>QA helper to top up Piggy Bank immediately for testing the break flow.</summary>
        public void QaFillPiggy()
        {
            PlayerPrefs.SetInt(PrefPiggyCoins, PiggyCapacity);
            PlayerPrefs.Save();
            SecureSaveGuard.CheckpointEconomy();
            OnShopStateChanged?.Invoke();
        }
#endif
    }
}
