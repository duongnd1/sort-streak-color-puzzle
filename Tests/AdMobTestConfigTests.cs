using System;
using System.Collections.Generic;
using SortStreak.Ads;

internal static class AdMobTestConfigTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
    }

    public static void Main()
    {
        var defaults = new AdMobTestConfig();
        Check(defaults.Banner && defaults.Open && defaults.Reward && !defaults.Collapse, "offline");
        Check(defaults.AllowsInterstitial(1, false, 0, 60), "first eligible level");
        Check(!defaults.AllowsInterstitial(1, true, 120, 59), "shared cooldown");
        var remote = new Dictionary<string, string>
        {
            ["ads_reward_id_admob"] = "unapproved-id",
            ["ads_aoa_show"] = "false",
            ["ads_inter_level_range"] = "0",
            ["ads_inter_start_level"] = "3",
            ["ads_inter_duration"] = "-500",
            ["ads_inter_shown_on_game_restart"] = "false",
            ["ads_inter_first_show"] = "10",
            ["ads_banner_show"] = "invalid",
            ["ads_collapse_show"] = "true"
        };
        AdMobTestConfig Read() => new AdMobTestConfig(k => remote.TryGetValue(k, out var value) ? value : null);
        var cfg = Read();
        Check(!cfg.Reward && cfg.RewardedId == null && !cfg.Open && cfg.Collapse && cfg.Banner, "invalid ID and flags");
        Check(cfg.Interval == 60 && cfg.LevelRange == 1, "invalid number");
        Check(!cfg.AllowsInterstitial(3, true, 11, 65), "restart off");
        Check(!cfg.AllowsInterstitial(2, false, 11, 65), "start level");
        Check(!cfg.AllowsInterstitial(3, false, 9, 65), "first delay");
        Check(cfg.AllowsInterstitial(3, false, 10, 65), "eligible");
        remote["ads_reward_id_admob"] = defaults.RewardedId;
        remote["ads_inter_level_range"] = "2";
        cfg = Read();
        Check(cfg.Reward && !cfg.AllowsInterstitial(4, false, 11, 65), "level step");
        Check(cfg.AllowsInterstitial(5, false, 11, 65), "next eligible level");
        remote["ads_reward_show"] = "false";
        Check(!Read().Reward, "reward disabled");
        Console.WriteLine("AdMob test config passed");
    }
}
