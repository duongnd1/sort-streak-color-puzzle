using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace SortStreak.Security
{
    /// <summary>
    /// Lightweight, zero-dependency save integrity & runtime security layer:
    /// 1. Release log suppression: disables Debug.unityLogger in non-dev player builds (prevents adb logcat leakage).
    /// 2. HMAC-SHA256 integrity seal on critical economy & progression PlayerPrefs keys (Coins, Hints, Undos, Vouchers, WinStreak).
    ///    - Seamlessly migrates & seals pre-existing legitimate saves on first launch (zero data loss).
    ///    - Automatically reverts externally tampered PlayerPrefs values back to the last signed checkpoint.
    /// 3. Monotonic UTC clock guard preventing device clock rollback exploits on Daily Check-In / Season timers.
    /// </summary>
    public static class SecureSaveGuard
    {
        private const string SealPrefKey = "SortStreak.Sec.SealV1";
        private const string SnapshotPrefKey = "SortStreak.Sec.SnapV1";
        private const string MaxUtcMsPrefKey = "SortStreak.Sec.MaxUtcMs";
        private const string MaxUtcSigPrefKey = "SortStreak.Sec.MaxUtcSig";

        private const string KeyCoins = "SortStreak.RewardCoins";
        private const string KeyHints = "SortStreak.Inventory.Hint";
        private const string KeyUndos = "SortStreak.Inventory.Undo";
        private const string KeyVouchers = "SortStreak.Inventory.Ribbon";
        private const string KeyStreak = "SortStreak.WinStreak";
        private const string KeyNoAds = "SortStreak.Ads.NoAds";
        private const string KeyStarterBought = "SortStreak.Shop.StarterBought";
        private const string KeyPiggyCoins = "SortStreak.Shop.PiggyCoins";

        private static bool _initialized;
        private static byte[] _hmacKey;

        [Serializable]
        private struct EconomySnapshot
        {
            public int coins;
            public int hints;
            public int undos;
            public int vouchers;
            public int streak;
            public int noAds;
            public int starterBought;
            public int piggyCoins;
        }

        public static void InitializeOnBoot()
        {
            if (_initialized) return;
            _initialized = true;

            ApplyReleaseLogPolicy();
            EnsureKey();
            VerifyOrMigrateEconomySeal();
            UpdateMonotonicClock();
        }

        private static void ApplyReleaseLogPolicy()
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            Debug.unityLogger.logEnabled = false;
#endif
        }

        /// <summary>
        /// Call after any legitimate game mutation to coins, boosters, or win streak so the new values are cryptographically sealed.
        /// </summary>
        public static void CheckpointEconomy()
        {
            if (!_initialized) InitializeOnBoot();
            var cur = ReadCurrentEconomy();
            WriteSignedSnapshot(cur);
        }

        /// <summary>
        /// Returns a monotonic UTC timestamp in ms that never moves backwards even if the user rolls back the OS clock.
        /// </summary>
        public static long GetMonotonicUtcNowMs()
        {
            if (!_initialized) InitializeOnBoot();
            return UpdateMonotonicClock();
        }

        /// <summary>
        /// Returns a monotonic local date that never rolls backwards prior to the last observed valid UTC day.
        /// </summary>
        public static DateTime GetMonotonicLocalDate()
        {
            long monoUtcMs = GetMonotonicUtcNowMs();
            DateTime monoLocal = DateTimeOffset.FromUnixTimeMilliseconds(monoUtcMs).ToLocalTime().Date;
            return monoLocal > DateTime.Today ? monoLocal : DateTime.Today;
        }

        private static void VerifyOrMigrateEconomySeal()
        {
            var current = ReadCurrentEconomy();
            string storedSeal = PlayerPrefs.GetString(SealPrefKey, "");
            string storedSnapJson = PlayerPrefs.GetString(SnapshotPrefKey, "");

            // First launch after security upgrade: seal existing legitimate save without losing player data
            if (string.IsNullOrEmpty(storedSeal) || string.IsNullOrEmpty(storedSnapJson))
            {
                WriteSignedSnapshot(current);
                return;
            }

            string currentPayload = BuildPayload(current);
            string expectedCurrentSeal = ComputeHmac(currentPayload);
            if (CryptographicEquals(storedSeal, expectedCurrentSeal))
                return; // Save is 100% intact!

            // Seamless migration from v1 seal (FS1) to v2 seal (FS2 with Shop/NoAds/Piggy) without data loss
            if (CryptographicEquals(storedSeal, ComputeHmac(BuildPayloadV1(current))))
            {
                WriteSignedSnapshot(current);
                return;
            }

            // Current PlayerPrefs do not match the HMAC seal -> verify backup snapshot and restore if valid
            try
            {
                var backup = JsonUtility.FromJson<EconomySnapshot>(storedSnapJson);
                string backupSeal = ComputeHmac(BuildPayload(backup));
                bool v1Match = CryptographicEquals(storedSeal, ComputeHmac(BuildPayloadV1(backup)));
                if (CryptographicEquals(storedSeal, backupSeal) || v1Match)
                {
                    // Tampering detected on raw PlayerPrefs -> silently restore last verified checkpoint
                    PlayerPrefs.SetInt(KeyCoins, Mathf.Max(0, backup.coins));
                    PlayerPrefs.SetInt(KeyHints, Mathf.Max(0, backup.hints));
                    PlayerPrefs.SetInt(KeyUndos, Mathf.Max(0, backup.undos));
                    PlayerPrefs.SetInt(KeyVouchers, Mathf.Max(0, backup.vouchers));
                    PlayerPrefs.SetInt(KeyStreak, Mathf.Max(0, backup.streak));
                    if (!v1Match)
                    {
                        PlayerPrefs.SetInt(KeyNoAds, backup.noAds != 0 ? 1 : 0);
                        PlayerPrefs.SetInt(KeyStarterBought, backup.starterBought != 0 ? 1 : 0);
                        PlayerPrefs.SetInt(KeyPiggyCoins, Mathf.Clamp(backup.piggyCoins, 0, 3000));
                    }
                    else
                    {
                        WriteSignedSnapshot(ReadCurrentEconomy());
                    }
                    PlayerPrefs.Save();
                    return;
                }
            }
            catch
            {
                // Corrupt backup falls through to sane clamped re-seal
            }

            // Both seal and backup were corrupted/forged externally -> clamp to sane bounds and re-seal
            current.coins = Mathf.Clamp(current.coins, 0, 100000);
            current.hints = Mathf.Clamp(current.hints, 0, 99);
            current.undos = Mathf.Clamp(current.undos, 0, 99);
            current.vouchers = Mathf.Clamp(current.vouchers, 0, 99);
            current.streak = Mathf.Clamp(current.streak, 0, 999);
            current.noAds = current.noAds != 0 ? 1 : 0;
            current.starterBought = current.starterBought != 0 ? 1 : 0;
            current.piggyCoins = Mathf.Clamp(current.piggyCoins, 0, 3000);
            PlayerPrefs.SetInt(KeyCoins, current.coins);
            PlayerPrefs.SetInt(KeyHints, current.hints);
            PlayerPrefs.SetInt(KeyUndos, current.undos);
            PlayerPrefs.SetInt(KeyVouchers, current.vouchers);
            PlayerPrefs.SetInt(KeyStreak, current.streak);
            PlayerPrefs.SetInt(KeyNoAds, current.noAds);
            PlayerPrefs.SetInt(KeyStarterBought, current.starterBought);
            PlayerPrefs.SetInt(KeyPiggyCoins, current.piggyCoins);
            WriteSignedSnapshot(current);
        }

        private static long UpdateMonotonicClock()
        {
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string rawMax = PlayerPrefs.GetString(MaxUtcMsPrefKey, "");
            string rawSig = PlayerPrefs.GetString(MaxUtcSigPrefKey, "");

            long bestMs = nowMs;
            if (!string.IsNullOrEmpty(rawMax) && !string.IsNullOrEmpty(rawSig) &&
                long.TryParse(rawMax, out long storedMs) &&
                CryptographicEquals(rawSig, ComputeHmac("UTC:" + rawMax)))
            {
                if (storedMs > bestMs)
                    bestMs = storedMs;
            }

            if (bestMs == nowMs || string.IsNullOrEmpty(rawSig))
            {
                string nextStr = bestMs.ToString();
                PlayerPrefs.SetString(MaxUtcMsPrefKey, nextStr);
                PlayerPrefs.SetString(MaxUtcSigPrefKey, ComputeHmac("UTC:" + nextStr));
                PlayerPrefs.Save();
            }
            return bestMs;
        }

        private static EconomySnapshot ReadCurrentEconomy()
        {
            return new EconomySnapshot
            {
                coins = PlayerPrefs.GetInt(KeyCoins, 0),
                hints = PlayerPrefs.GetInt(KeyHints, 0),
                undos = PlayerPrefs.GetInt(KeyUndos, 0),
                vouchers = PlayerPrefs.GetInt(KeyVouchers, 0),
                streak = PlayerPrefs.GetInt(KeyStreak, 0),
                noAds = PlayerPrefs.GetInt(KeyNoAds, 0) != 0 ? 1 : 0,
                starterBought = PlayerPrefs.GetInt(KeyStarterBought, 0) != 0 ? 1 : 0,
                piggyCoins = Mathf.Clamp(PlayerPrefs.GetInt(KeyPiggyCoins, 0), 0, 3000)
            };
        }

        private static void WriteSignedSnapshot(EconomySnapshot snap)
        {
            string payload = BuildPayload(snap);
            string seal = ComputeHmac(payload);
            PlayerPrefs.SetString(SnapshotPrefKey, JsonUtility.ToJson(snap));
            PlayerPrefs.SetString(SealPrefKey, seal);
            PlayerPrefs.Save();
        }

        private static string BuildPayloadV1(EconomySnapshot s)
        {
            return $"FS1|{s.coins}|{s.hints}|{s.undos}|{s.vouchers}|{s.streak}";
        }

        private static string BuildPayload(EconomySnapshot s)
        {
            return $"FS2|{s.coins}|{s.hints}|{s.undos}|{s.vouchers}|{s.streak}|{s.noAds}|{s.starterBought}|{s.piggyCoins}";
        }

        private static void EnsureKey()
        {
            if (_hmacKey != null) return;
            // Runtime-assembled key bound to app bundle & device identifier
            string dev = string.IsNullOrEmpty(SystemInfo.deviceUniqueIdentifier) ? "fs-dev" : SystemInfo.deviceUniqueIdentifier;
            string p1 = "FrU1t$tr3ak";
            string p2 = Application.identifier ?? "com.chp.watersort";
            string p3 = "P1cn1c#2026!Sec";
            using (var sha = SHA256.Create())
            {
                _hmacKey = sha.ComputeHash(Encoding.UTF8.GetBytes(p1 + ":" + p2 + ":" + dev + ":" + p3));
            }
        }

        private static string ComputeHmac(string payload)
        {
            EnsureKey();
            using (var hmac = new HMACSHA256(_hmacKey))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload ?? ""));
                return Convert.ToBase64String(hash);
            }
        }

        private static bool CryptographicEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
