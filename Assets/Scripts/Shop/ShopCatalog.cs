using System;

namespace SortStreak.Shop
{
    [Serializable]
    public sealed class ShopCatalogData
    {
        public int schemaVersion = 1;
        public int piggyPerWin = 100;
        public int piggyUnlockMin = 1500;
        public int piggyCapacity = 3000;
        public ShopItemDef[] items;
    }

    [Serializable]
    public sealed class ShopItemDef
    {
        public string id;
        public string section; // "daily", "featured", "boosters", "coins"
        public string payment; // "free", "ad", "coins", "iap"
        public bool oneTime;
        public bool nonConsumable;
        public bool grantsNoAds;
        public bool isPiggyBank;
        public int coinCost;
        public int dailyLimit;
        public string priceUsd;
        public string priceVnd;
        public string titleEn;
        public string titleVi;
        public string descEn;
        public string descVi;
        public string badgeEn;
        public string badgeVi;
        public string icon;
        public int coins;
        public int undos;
        public int hints;
        public int ropes;
        public int randomBooster;

        public string GetTitle(bool vi) => vi && !string.IsNullOrEmpty(titleVi) ? titleVi : (titleEn ?? id);
        public string GetDesc(bool vi) => vi && !string.IsNullOrEmpty(descVi) ? descVi : (descEn ?? "");
        public string GetBadge(bool vi) => vi && !string.IsNullOrEmpty(badgeVi) ? badgeVi : (badgeEn ?? "");
        public string GetFallbackPrice(bool vi) => vi && !string.IsNullOrEmpty(priceVnd) ? priceVnd : (priceUsd ?? "$0.99");
    }

    public struct ShopPurchaseResult
    {
        public bool Success;
        public string ItemId;
        public string Message;
        public int GrantedCoins;
        public int GrantedUndos;
        public int GrantedHints;
        public int GrantedRopes;
        public bool GrantedNoAds;
    }
}
