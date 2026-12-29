#if UNITY_ANDROID || UNITY_IOS
using System;
using System.Collections.Generic;
using Unity.Notifications;
using UnityEngine;

namespace SortStreak.Notifications
{
    /// <summary>
    /// Schedules two English Fruit Tree reminders per day. The selected hours are
    /// learned from the previous day's play activity and use the device's local time.
    /// </summary>
    public sealed class FruitTreeNotificationScheduler : MonoBehaviour
    {
        private const string ChannelId = "fruit_tree_daily";
        private const string CursorKey = "SortStreak.Notifications.Cursor";
        private const string PermissionKey = "SortStreak.Notifications.PermissionAsked";
        private const string TrackedMinuteKey = "SortStreak.Notifications.TrackedMinute";
        private const string ScheduledDayKey = "SortStreak.Notifications.ScheduledDay";
        private const string HourPrefix = "SortStreak.Notifications.PlayHour.";
        private static FruitTreeNotificationScheduler _instance;

        private static readonly string[] Messages =
        {
            "Your fruit tree misses you! \U0001F34E\U0001F333", "A fresh puzzle is waiting! \U0001F34A\U00002728", "Grow your streak today! \U0001F331\U0001F525",
            "Your next fruit is ready! \U0001F353\U0001F3AE", "Take a quick garden break! \U0001F33C\U0001F9FA", "Can you clear another level? \U0001F9E9\U0001F4AA",
            "The orchard is calling! \U0001F34F\U0001F4E3", "A little play, a lot of fruit! \U0001F347\U0001F60A", "Keep your garden blooming! \U0001F338\U0001F33F",
            "Your fruit friends are waiting! \U0001F352\U0001F44B", "One level can brighten your day! \U0001F34B\U00002600", "Time to sort some colorful fruit! \U0001F349\U0001F3A8",
            "Your tree has room to grow! \U0001F96D\U0001F680", "Make today's move count! \U0001F3C6\U0001F331", "A sweet challenge is ready! \U0001F4A1\U0001F9E9",
            "Come harvest a happy moment! \U0001F381\U0001F333", "Your garden adventure continues! \U0001F3AF\U0001F351", "Ready for a juicy win? \U0001F30A\U0001F3C6",
            "The next basket is yours! \U0001F973\U0001F3C6", "Keep the colors flowing! \U0001F3C8\U0001F36F", "Your daily fruit quest awaits! \U0001F34E\U0001F333",
            "A calm puzzle break starts here! \U0001F34A\U00002728", "Make your orchard sparkle! \U0001F331\U0001F525", "Your streak can grow again! \U0001F353\U0001F3AE",
            "The fruit tree has a surprise! \U0001F33C\U0001F9FA", "Small moves, big harvests! \U0001F9E9\U0001F4AA", "Come play under the sunny sky! \U0001F34F\U0001F4E3",
            "Your colorful garden is ready! \U0001F347\U0001F60A", "Try one more clever move! \U0001F338\U0001F33F", "Fresh fruit, fresh challenge! \U0001F352\U0001F44B",
            "Your next victory is growing! \U0001F34B\U00002600", "Bring life to the orchard! \U0001F349\U0001F3A8", "A juicy puzzle is waiting! \U0001F96D\U0001F680",
            "Let's make your tree bloom! \U0001F3C6\U0001F331", "Your basket wants more fruit! \U0001F4A1\U0001F9E9", "Play a little, smile a lot! \U0001F381\U0001F333",
            "The orchard lights are on! \U0001F3AF\U0001F351", "Ready to pick up your streak? \U0001F30A\U0001F3C6", "Your garden needs a hero! \U0001F973\U0001F3C6",
            "A bright level is calling! \U0001F3C8\U0001F36F", "Turn moves into magic! \U0001F34E\U0001F333", "Your fruit collection can grow! \U0001F34A\U00002728",
            "The tree is waiting patiently! \U0001F331\U0001F525", "Enjoy a sweet sorting moment! \U0001F353\U0001F3AE", "Your next combo is nearby! \U0001F33C\U0001F9FA",
            "Let's fill another basket! \U0001F9E9\U0001F4AA", "A tiny break can feel amazing! \U0001F34F\U0001F4E3", "Your orchard adventure is live! \U0001F347\U0001F60A",
            "Time for a colorful victory! \U0001F338\U0001F33F", "The fruit friends say hello! \U0001F352\U0001F44B", "Grow something wonderful today! \U0001F34B\U00002600",
            "Your puzzle path continues! \U0001F349\U0001F3A8", "A fresh harvest is one tap away! \U0001F96D\U0001F680", "Keep your garden glowing! \U0001F3C6\U0001F331",
            "The next level has your name! \U0001F4A1\U0001F9E9", "Let's make the tree taller! \U0001F381\U0001F333", "Your daily dose of fun is ready! \U0001F3AF\U0001F351",
            "Fruit, focus, and a little joy! \U0001F30A\U0001F3C6", "The orchard has fresh colors! \U0001F973\U0001F3C6", "Ready for another perfect clear? \U0001F3C8\U0001F36F",
            "Your streak deserves a celebration! \U0001F34E\U0001F333", "Come gather some happy fruit! \U0001F34A\U00002728", "A new garden moment awaits! \U0001F331\U0001F525",
            "Your tree grows with every win! \U0001F353\U0001F3AE", "Let's sort, match, and smile! \U0001F33C\U0001F9FA", "A sweet level is waiting for you! \U0001F9E9\U0001F4AA",
            "Bring your best move today! \U0001F34F\U0001F4E3", "The basket is almost full! \U0001F347\U0001F60A", "Your fruit garden is shining! \U0001F338\U0001F33F",
            "One more level for the orchard! \U0001F352\U0001F44B", "Your next harvest can be huge! \U0001F34B\U00002600", "Take a moment to play and relax! \U0001F349\U0001F3A8",
            "The colors are ready to dance! \U0001F96D\U0001F680", "Your tree wants another win! \U0001F3C6\U0001F331", "Pick a level and make it yours! \U0001F4A1\U0001F9E9",
            "A cheerful puzzle is here! \U0001F381\U0001F333", "Your garden story continues! \U0001F3AF\U0001F351", "Time to grow your fruit power! \U0001F30A\U0001F3C6",
            "The orchard is brighter with you! \U0001F973\U0001F3C6", "Keep collecting sweet wins! \U0001F3C8\U0001F36F", "Your next fruit friend is close! \U0001F34E\U0001F333",
            "Let's make a beautiful harvest! \U0001F34A\U00002728", "A quick challenge, a big smile! \U0001F331\U0001F525", "Your colorful break starts now! \U0001F353\U0001F3AE",
            "The fruit tree is cheering! \U0001F33C\U0001F9FA", "Your garden has fresh energy! \U0001F9E9\U0001F4AA", "Ready to clear with style? \U0001F34F\U0001F4E3",
            "Every move helps your tree grow! \U0001F347\U0001F60A", "A lovely level is waiting! \U0001F338\U0001F33F", "Come visit your happy orchard! \U0001F352\U0001F44B",
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("FruitTreeNotificationScheduler");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<FruitTreeNotificationScheduler>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            NotificationCenter.Initialize(new NotificationCenterArgs
            {
                AndroidChannelId = ChannelId,
                AndroidChannelName = "Fruit Tree reminders",
                AndroidChannelDescription = "Daily reminders from Fruit Tree",
                PresentationOptions = NotificationPresentation.Alert | NotificationPresentation.Sound | NotificationPresentation.Badge
            });
            if (PlayerPrefs.GetInt(PermissionKey, 0) == 0)
            {
                NotificationCenter.RequestPermission();
                PlayerPrefs.SetInt(PermissionKey, 1);
                PlayerPrefs.Save();
            }
            ScheduleNextTwo();
            TrackActiveHour();
        }

        private void Update()
        {
            if (Application.isFocused) TrackActiveHour();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) { TrackActiveHour(); ScheduleNextTwo(); }
        }

        private static string Day(DateTime date) => date.ToString("yyyyMMdd");
        private static string HourKey(DateTime date, int hour) => HourPrefix + Day(date) + "." + hour;

        private void TrackActiveHour()
        {
            DateTime now = DateTime.Now;
            string key = now.ToString("yyyyMMdd.HHmm");
            if (PlayerPrefs.GetString(TrackedMinuteKey, "") == key) return;
            PlayerPrefs.SetString(TrackedMinuteKey, key);
            string countKey = HourKey(now, now.Hour);
            PlayerPrefs.SetInt(countKey, PlayerPrefs.GetInt(countKey, 0) + 1);
            PlayerPrefs.Save();
        }

        private void ScheduleNextTwo()
        {
            DateTime now = DateTime.Now;
            string today = Day(now);
            if (PlayerPrefs.GetString(ScheduledDayKey, "") == today) return;
            NotificationCenter.CancelAllScheduledNotifications();
            DateTime previous = now.Date.AddDays(-1);
            List<int> hours = PickHours(previous);
            var times = new List<DateTime>(2);
            foreach (int hour in hours)
            {
                DateTime time = now.Date.AddHours(hour);
                if (time <= now) time = time.AddDays(1);
                times.Add(time);
            }
            times.Sort();
            int cursor = Mathf.Abs(PlayerPrefs.GetInt(CursorKey, 0)) % Messages.Length;
            for (int i = 0; i < times.Count; i++)
            {
                var notification = new Notification
                {
                    Title = "Fruit Tree Ä‘Å¸Å’Â³",
                    Text = Messages[cursor],
                    ShowInForeground = false
                };
                NotificationCenter.ScheduleNotification(notification,
                    new NotificationDateTimeSchedule(times[i]));
                cursor = (cursor + 1) % Messages.Length;
            }
            PlayerPrefs.SetInt(CursorKey, cursor);
            PlayerPrefs.SetString(ScheduledDayKey, today);
            PlayerPrefs.Save();
        }

        private static List<int> PickHours(DateTime previous)
        {
            var ranked = new List<KeyValuePair<int, int>>();
            for (int hour = 0; hour < 24; hour++)
                ranked.Add(new KeyValuePair<int, int>(hour, PlayerPrefs.GetInt(HourKey(previous, hour), 0)));
            ranked.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : a.Key.CompareTo(b.Key));
            if (ranked[0].Value == 0) return new List<int> { 9, 20 };
            int first = ranked[0].Key;
            if (ranked[1].Value == 0) return new List<int> { first, (first + 2) % 24 };
            return new List<int> { first, ranked[1].Key };
        }
    }
}
#endif
