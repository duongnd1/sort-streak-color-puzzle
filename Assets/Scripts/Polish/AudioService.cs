using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot audio_manager.gd:
    /// - 12-slot SFX AudioSource pool with priority stealing, max_concurrent, and cooldown_msec.
    /// - SFX IDs mapped to AudioClips via PolishMaterialRegistry.
    /// - 2-channel BGM crossfader (bgm1, bgm2, bgm3) with 0.3s fade and playlist cycling.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        public const int SfxPoolSize = 12;
        private const float SfxGain = 0.82f;
        internal const float MusicGain = 0.75f;
        public const float DefaultMusicFadeSec = 0.3f;

        private struct SfxRule
        {
            public string FileStem;
            public int Priority;
            public int MaxConcurrent;
            public int CooldownMs;

            public SfxRule(string fileStem, int priority, int maxConcurrent, int cooldownMs)
            {
                FileStem = fileStem;
                Priority = priority;
                MaxConcurrent = maxConcurrent;
                CooldownMs = cooldownMs;
            }
        }

        private static readonly Dictionary<string, SfxRule> SfxRules = new Dictionary<string, SfxRule>(StringComparer.OrdinalIgnoreCase)
        {
            { "tower_touch_reward", new SfxRule("tower_touch_reward", 100, 1, 0) },
            { "tower_top", new SfxRule("tower_top", 100, 1, 0) },
            { "tower_fail", new SfxRule("tower_fail", 100, 1, 0) },
            { "first_link_perfect_match", new SfxRule("first_link_perfect_match", 100, 1, 0) },
            { "first_link_nice_link", new SfxRule("first_link_nice_link", 100, 1, 0) },
            { "first_link_smart_move", new SfxRule("first_link_smart_move", 100, 1, 0) },
            { "first_link_full_bloom", new SfxRule("first_link_full_bloom", 100, 1, 0) },
            { "timed_endless_open", new SfxRule("special_level_banner_appear", 100, 1, 0) },
            { "timed_endless_result", new SfxRule("juice_dead", 100, 1, 0) },
            { "hard_banner_open", new SfxRule("hard_banner_open", 100, 1, 0) },
            { "hard_theme_intro", new SfxRule("hard_theme_intro", 100, 1, 0) },
            { "checkin_transform", new SfxRule("checkin_transform", 100, 1, 0) },
            { "checkin_celebration_phrase", new SfxRule("checkin_celebration_phrase", 100, 1, 0) },
            { "checkin_confetti", new SfxRule("checkin_confetti", 100, 1, 0) },
            { "checkin_settle", new SfxRule("checkin_settle", 100, 1, 0) },
            { "checkin_gift_open", new SfxRule("checkin_gift_open", 100, 1, 0) },
            { "rank_promote", new SfxRule("rank_level_up", 100, 1, 0) },
            { "rank_demote", new SfxRule("rank_level_down", 100, 1, 0) },
            { "rank_unchanged", new SfxRule("rank_level_unchange", 100, 1, 0) },
            { "rank_collect", new SfxRule("rank_collect", 100, 6, 30) },
            { "rank_over_item_1", new SfxRule("rank_over_item_level_1", 100, 1, 0) },
            { "rank_over_item_2", new SfxRule("rank_over_item_level_2", 100, 1, 0) },
            { "rank_over_item_3", new SfxRule("rank_over_item_level_3", 100, 1, 0) },
            { "rank_over_item_4", new SfxRule("rank_over_item_level_4", 100, 1, 0) },
            { "rank_over_item_5", new SfxRule("rank_over_item_level_5", 100, 1, 0) },
            { "rank_over_item_6", new SfxRule("rank_over_item_level_6", 100, 1, 0) },
            { "rank_over_item_7", new SfxRule("rank_over_item_level_7", 100, 1, 0) },
            { "rank_over_item_8", new SfxRule("rank_over_item_level_8", 100, 1, 0) },
            { "rank_over_item_9", new SfxRule("rank_over_item_level_9", 100, 1, 0) },
            { "rank_over_item_10", new SfxRule("rank_over_item_level_10", 100, 1, 0) },
            { "rank_item_expand", new SfxRule("rank_item_exp1_expand", 100, 1, 0) },
            { "rank_item_shrink", new SfxRule("rank_item_exp1_shrink", 100, 1, 0) },
            { "rank_finish_rise", new SfxRule("rankfinish_rise_down", 100, 1, 0) },
            { "iq_genius_feedback", new SfxRule("iq_genius_feedback", 100, 1, 0) },
            { "rank_rise_begin", new SfxRule("rankfinish_rise_begin", 100, 1, 0) },
            { "rank_rise_landed", new SfxRule("rank_rise_touch_target_rank", 100, 1, 0) },
            { "rank_podium_landed", new SfxRule("rank_level_up", 100, 1, 0) },
            { "rank_season_win", new SfxRule("rank_up_animation", 100, 1, 0) },
            { "rank_like_vote", new SfxRule("rank_like_vote", 10, 4, 35) },
            { "combo_nice", new SfxRule("combo_nice", 100, 1, 0) },
            { "combo_great", new SfxRule("combo_great", 100, 1, 0) },
            { "combo_excellent", new SfxRule("combo_excellent", 100, 1, 0) },
            { "combo_amazing", new SfxRule("combo_amazing", 100, 1, 0) },
            { "combo_incredible", new SfxRule("combo_incredible", 100, 1, 0) },
            { "combo_unstoppable", new SfxRule("combo_unstoppable", 100, 1, 0) },
            { "combo_legendary", new SfxRule("combo_legendary", 100, 1, 0) },
            { "smart_move", new SfxRule("smart_move", 100, 1, 0) },
            { "empty_rope_light", new SfxRule("empty_rope_light", 100, 1, 0) },
            { "empty_rope_applaud", new SfxRule("empty_rope_applaud", 100, 1, 0) },
            { "long_link_emoji_2", new SfxRule("PuzzleLinkEmoji2", 100, 1, 0) },
            { "long_link_emoji_3", new SfxRule("PuzzleLinkEmoji3", 100, 1, 0) },
            { "long_link_emoji_5", new SfxRule("PuzzleLinkEmoji5", 100, 1, 0) },
            { "long_link_horn", new SfxRule("long_link_horn", 100, 1, 0) },
            { "long_link_rainbow", new SfxRule("long_link_rainbow", 100, 1, 0) },
            { "long_link_seed", new SfxRule("long_link_seed", 100, 1, 0) },
            { "outerloop_pieces_unlock", new SfxRule("outerloop_pieces_unlock", 100, 1, 0) },
            { "outerloop_chapter_bg_unlock", new SfxRule("outerloop_chapter_bg_unlock", 100, 1, 0) },
            { "outerloop_chapter_bg_claim", new SfxRule("outerloop_chapter_bg_claim", 100, 1, 0) },
            { "button_click", new SfxRule("btn_click_2", 10, 4, 35) },
            { "move_rejected", new SfxRule("merge_reject", 40, 1, 80) },
            { "daily_first_win_stamp", new SfxRule("daily_first_win_stamp", 100, 1, 0) },
            { "level_complete", new SfxRule("game_completed", 100, 1, 0) },
            { "level_complete_simple", new SfxRule("level_complete_simple", 100, 1, 0) },
            { "level_complete_rich", new SfxRule("level_complete_rich", 100, 1, 0) },
            { "level_complete_spirited_1", new SfxRule("level_complete_spirited_1", 100, 1, 0) },
            { "level_complete_spirited_2", new SfxRule("level_complete_spirited_2", 100, 1, 0) },
            { "level_complete_spirited_3", new SfxRule("level_complete_spirited_3", 100, 1, 0) },
            { "finish_cart_appear_hard", new SfxRule("finish_cart_appear_hard", 80, 1, 0) },
            { "record_break_praise", new SfxRule("record_break_praise", 100, 1, 0) },
            { "last_pot_full_bloom", new SfxRule("last_pot_full_bloom", 100, 1, 0) },
            { "daily_first_win_praise_v2", new SfxRule("daily_first_win_praise_v2", 100, 1, 0) },
            { "daily_win_checkin_appear", new SfxRule("daily_win_checkin_appear", 80, 1, 0) },
            { "daily_win_checkin_chest_open", new SfxRule("daily_win_checkin_chest_open", 100, 1, 0) },
            { "special_challenge_chest_open", new SfxRule("special_challenge_chest_open", 100, 1, 0) },
            { "special_challenge_chest_fly", new SfxRule("special_challenge_chest_fly", 100, 1, 0) },
            { "bonus_pig_fly", new SfxRule("special_challenge_chest_fly", 100, 1, 0) },
            { "bonus_pig_shatter", new SfxRule("bonus_pig_shatter", 100, 1, 0) },
            { "bonus_hammer_swing", new SfxRule("bonus_hammer_swing", 100, 1, 0) },
            { "prop_reward_arrive", new SfxRule("prop_reward_arrive", 100, 6, 0) },
            { "bonus_coin_impact", new SfxRule("prop_reward_arrive", 100, 8, 0) },
            { "special_challenge_banner_appear", new SfxRule("special_level_banner_appear", 100, 1, 0) },
            { "bonus_level_banner_appear", new SfxRule("special_level_banner_appear", 100, 1, 0) },
            { "coin_fly", new SfxRule("coin_fly", 100, 5, 0) },
            { "finish_cart_appear", new SfxRule("finish_cart_appear", 100, 1, 0) },
            { "finish_cart_appear_iterated", new SfxRule("finish_cart_appear_iterated", 100, 1, 0) },
            { "finish_cart_exit", new SfxRule("finish_cart_exit", 100, 1, 0) },
            { "finish_reward", new SfxRule("finish_reward", 100, 1, 0) },
            { "finish_ad_reward_btn", new SfxRule("finish_ad_reward_btn_edited", 100, 1, 0) },
            { "finish_data_time", new SfxRule("finish_data_time", 100, 1, 0) },
            { "finish_data_steps", new SfxRule("finish_data_steps", 100, 1, 0) },
            { "finish_data_streak", new SfxRule("finish_data_streak", 100, 1, 0) },
            { "streak_celebration", new SfxRule("finish_data_streak", 100, 1, 0) },
            { "juice_pick", new SfxRule("juice_pick", 20, 4, 0) },
            { "pick_light_1_2", new SfxRule("pick_light_1_2", 40, 2, 0) },
            { "pick_medium_3_4", new SfxRule("pick_medium_3_4", 40, 2, 0) },
            { "pick_heavy_5_plus", new SfxRule("pick_heavy_5_plus", 40, 2, 0) },
            { "drop_light_1_2", new SfxRule("drop_light_1_2", 40, 2, 0) },
            { "drop_medium_3_4", new SfxRule("drop_medium_3_4", 40, 2, 0) },
            { "drop_heavy_5_plus", new SfxRule("drop_heavy_5_plus", 40, 2, 0) },
            { "supply_pot_refill", new SfxRule("juice_move", 20, 1, 100) },
            { "frozen_pot_thaw", new SfxRule("frozen_pot_thaw", 70, 1, 150) },
            { "mystery_material_ice_reveal", new SfxRule("mystery_material_ice_reveal", 60, 1, 80) },
            { "juice_move", new SfxRule("juice_move", 20, 4, 0) },
            { "juice_merge_set1", new SfxRule("juice_merge_set1", 20, 4, 0) },
            { "juice_merge_set2", new SfxRule("juice_merge_set2", 20, 4, 0) },
            { "juice_slam_1", new SfxRule("juice_slam_1", 20, 8, 0) },
            { "juice_slam_2", new SfxRule("juice_slam_2", 20, 8, 0) },
            { "juice_slam_3", new SfxRule("juice_slam_3", 20, 8, 0) },
            { "juice_slam_4", new SfxRule("juice_slam_4", 20, 8, 0) },
            { "juice_slam_5", new SfxRule("juice_slam_5", 20, 8, 0) },
            { "juice_whoosh", new SfxRule("juice_whoosh", 20, 2, 0) },
            { "start_petals", new SfxRule("start_petals", 100, 1, 0) },
            { "combo_set1_level1", new SfxRule("combo_set1_level1", 40, 3, 0) },
            { "combo_set1_level2", new SfxRule("combo_set1_level2", 40, 3, 0) },
            { "combo_set1_level3", new SfxRule("combo_set1_level3", 40, 3, 0) },
            { "combo_set1_level4", new SfxRule("combo_set1_level4", 40, 3, 0) },
            { "combo_set1_level5", new SfxRule("combo_set1_level5", 40, 3, 0) },
            { "combo_set1_level6", new SfxRule("combo_set1_level6", 40, 3, 0) },
            { "combo_set1_level7", new SfxRule("combo_set1_level7", 40, 3, 0) },
            { "combo_set1_level8", new SfxRule("combo_set1_level8", 40, 3, 0) },
            { "juice_burst_set1", new SfxRule("juice_burst_set1", 40, 3, 0) },
            { "juice_burst", new SfxRule("juice_burst", 40, 3, 0) },
            { "juice_quota", new SfxRule("juice_quota", 40, 3, 0) },
            { "juice_dead", new SfxRule("juice_dead", 100, 1, 0) },
            { "wood_unlock", new SfxRule("wood_unlock", 100, 1, 0) },
            { "wood_break", new SfxRule("wood_break", 100, 1, 0) },
            { "ice_shatter", new SfxRule("ice_shatter", 100, 1, 0) },
            { "mystery_material_reveal", new SfxRule("ice_shatter", 20, 2, 0) },
            { "frozen_drag_blocked", new SfxRule("frozen_drag_blocked", 40, 1, 80) },
        };

        private static AudioService _instance;
        public static AudioService Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("SortStreakAudioService");
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                    _instance = go.AddComponent<AudioService>();
                }
                return _instance;
            }
        }

        private AudioSource[] _musicSources;
        private AudioSource[] _sfxSources;
        private string[] _slotIds;
        private int[] _slotPriorities;
        private long[] _slotStartMs;
        private readonly Dictionary<string, long> _lastPlayedMs = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        private int _activeMusicIdx = -1;
        private string _currentMusicId = "";
        private string[] _playlist = Array.Empty<string>();
        private int _playlistIdx;
        private float _fadeElapsed;
        private float _fadeDuration = DefaultMusicFadeSec;
        private bool _isFading;

        public bool SfxEnabled { get; set; } = true;
        public bool MusicEnabled { get; set; } = true;
        public float SfxVolume { get; set; } = 1.0f;
        public float MusicVolume { get; set; } = 0.65f * MusicGain;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            InitializePool();
        }

        internal static AudioSource CreateSfxSource(Transform parent, string sourceName)
        {
            // Keep the high-frequency rolloff off the music channels on the parent.
            var channel = new GameObject(sourceName);
            channel.transform.SetParent(parent, false);
            var source = channel.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = SfxGain;
            var filter = channel.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 6000f;
            filter.lowpassResonanceQ = 1f;
            return source;
        }

        private void InitializePool()
        {
            if (_sfxSources != null) return;

            _musicSources = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.volume = 0f;
                _musicSources[i] = src;
            }

            _sfxSources = new AudioSource[SfxPoolSize];
            _slotIds = new string[SfxPoolSize];
            _slotPriorities = new int[SfxPoolSize];
            _slotStartMs = new long[SfxPoolSize];

            for (int i = 0; i < SfxPoolSize; i++)
            {
                _sfxSources[i] = CreateSfxSource(transform, $"SFX {i}");
                _slotIds[i] = "";
            }
        }

        private void Update()
        {
            if (_musicSources == null) return;

            // Crossfade music A/B
            if (_isFading && _activeMusicIdx >= 0)
            {
                _fadeElapsed += Time.unscaledDeltaTime;
                float t = _fadeDuration > 0.001f ? Mathf.Clamp01(_fadeElapsed / _fadeDuration) : 1f;
                int other = 1 - _activeMusicIdx;
                float targetVol = MusicEnabled ? MusicVolume : 0f;
                _musicSources[_activeMusicIdx].volume = Mathf.Lerp(0f, targetVol, t);
                _musicSources[other].volume = Mathf.Lerp(targetVol, 0f, t);
                if (t >= 1f)
                {
                    _isFading = false;
                    if (_musicSources[other].isPlaying)
                        _musicSources[other].Stop();
                }
            }
            else if (_activeMusicIdx >= 0)
            {
                _musicSources[_activeMusicIdx].volume = MusicEnabled ? MusicVolume : 0f;
            }

            // Advance playlist if current track finished
            if (_activeMusicIdx >= 0 && _playlist.Length > 0 && !_musicSources[_activeMusicIdx].isPlaying && MusicEnabled)
            {
                _playlistIdx = (_playlistIdx + 1) % _playlist.Length;
                PlayMusic(_playlist[_playlistIdx], DefaultMusicFadeSec);
            }
        }

        public static IEnumerable<string> AllSfxIds => SfxRules.Keys;

        public void SetSfxEnabled(bool enabled)
        {
            SfxEnabled = enabled;
            if (!enabled && _sfxSources != null)
            {
                for (int i = 0; i < _sfxSources.Length; i++)
                    _sfxSources[i].Stop();
            }
        }

        public void SetMusicEnabled(bool enabled)
        {
            MusicEnabled = enabled;
            if (_musicSources == null) return;
            if (!enabled)
            {
                foreach (var src in _musicSources) src.volume = 0f;
            }
            else if (_activeMusicIdx >= 0)
            {
                _musicSources[_activeMusicIdx].volume = MusicVolume;
                if (!_musicSources[_activeMusicIdx].isPlaying && !string.IsNullOrEmpty(_currentMusicId))
                    PlayMusic(_currentMusicId, 0.25f);
            }
        }

        public void PlayMusicPlaylist(params string[] trackIds)
        {
            InitializePool();
            if (trackIds == null || trackIds.Length == 0) return;
            _playlist = trackIds;
            _playlistIdx = 0;
            PlayMusic(_playlist[0], DefaultMusicFadeSec);
        }

        public void PlayMusic(string musicId, float fadeSec = DefaultMusicFadeSec)
        {
            InitializePool();
            if (string.IsNullOrEmpty(musicId)) return;
            var reg = PolishMaterialRegistry.Instance;
            if (reg == null) return;
            var clip = reg.GetAudio(musicId);
            if (clip == null) return;

            if (_activeMusicIdx >= 0 && _currentMusicId == musicId && _musicSources[_activeMusicIdx].isPlaying)
                return;

            int nextIdx = _activeMusicIdx < 0 ? 0 : (1 - _activeMusicIdx);
            var nextSrc = _musicSources[nextIdx];
            nextSrc.clip = clip;
            nextSrc.loop = _playlist.Length <= 1;
            nextSrc.volume = fadeSec <= 0.001f ? (MusicEnabled ? MusicVolume : 0f) : 0f;
            nextSrc.Play();

            _activeMusicIdx = nextIdx;
            _currentMusicId = musicId;
            _fadeElapsed = 0f;
            _fadeDuration = Mathf.Max(0f, fadeSec);
            _isFading = _fadeDuration > 0.001f;
        }

        public void StopMusic()
        {
            if (_musicSources == null) return;
            foreach (var s in _musicSources) s.Stop();
            _activeMusicIdx = -1;
            _currentMusicId = "";
            _isFading = false;
        }

        public bool PlaySfx(string sfxId, float volumeScale = 1f, float pitch = 1f)
        {
            InitializePool();
            if (!SfxEnabled || string.IsNullOrEmpty(sfxId)) return false;

            SfxRule rule;
            if (!SfxRules.TryGetValue(sfxId, out rule))
                rule = new SfxRule(sfxId, 20, 4, 0);

            long nowMs = (long)(Time.realtimeSinceStartupAsDouble * 1000.0);
            if (rule.CooldownMs > 0 && _lastPlayedMs.TryGetValue(sfxId, out long lastMs))
            {
                if (nowMs - lastMs < rule.CooldownMs)
                    return false;
            }

            var reg = PolishMaterialRegistry.Instance;
            if (reg == null) return false;
            var clip = reg.GetAudio(rule.FileStem);
            if (clip == null) return false;

            // Share one voice slot and limit overlapping ticks on long rank jumps.
            bool praise = IsPraiseVoice(sfxId);
            bool overtake = sfxId.StartsWith("rank_over_item_", StringComparison.Ordinal);
            int sameCount = 0;
            int oldestSameSlot = -1;
            long oldestSameTime = long.MaxValue;
            int freeSlot = -1;
            int lowestPrioSlot = -1;
            int lowestPrio = int.MaxValue;
            long lowestPrioTime = long.MaxValue;

            for (int i = 0; i < SfxPoolSize; i++)
            {
                var src = _sfxSources[i];
                if (!src.isPlaying)
                {
                    _slotIds[i] = "";
                    if (freeSlot < 0) freeSlot = i;
                    continue;
                }

                if (string.Equals(_slotIds[i], sfxId, StringComparison.OrdinalIgnoreCase) ||
                    (praise && IsPraiseVoice(_slotIds[i])) ||
                    (overtake && _slotIds[i].StartsWith("rank_over_item_", StringComparison.Ordinal)))
                {
                    sameCount++;
                    if (_slotStartMs[i] < oldestSameTime)
                    {
                        oldestSameTime = _slotStartMs[i];
                        oldestSameSlot = i;
                    }
                }

                if (_slotPriorities[i] < lowestPrio || (_slotPriorities[i] == lowestPrio && _slotStartMs[i] < lowestPrioTime))
                {
                    lowestPrio = _slotPriorities[i];
                    lowestPrioTime = _slotStartMs[i];
                    lowestPrioSlot = i;
                }
            }

            int chosenSlot;
            if (sameCount >= (overtake ? 3 : rule.MaxConcurrent))
            {
                chosenSlot = oldestSameSlot;
            }
            else if (freeSlot >= 0)
            {
                chosenSlot = freeSlot;
            }
            else if (lowestPrioSlot >= 0 && lowestPrio <= rule.Priority)
            {
                chosenSlot = lowestPrioSlot;
            }
            else
            {
                return false;
            }

            if (chosenSlot < 0) return false;

            var chosen = _sfxSources[chosenSlot];
            chosen.Stop();
            chosen.clip = clip;
            chosen.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            chosen.volume = Mathf.Clamp01(SfxVolume * volumeScale) * SfxGain;
            chosen.Play();

            _slotIds[chosenSlot] = sfxId;
            _slotPriorities[chosenSlot] = rule.Priority;
            _slotStartMs[chosenSlot] = nowMs;
            _lastPlayedMs[sfxId] = nowMs;
            return true;
        }

        private static bool IsPraiseVoice(string id) =>
            !string.IsNullOrEmpty(id) && (
                (id.StartsWith("combo_", StringComparison.OrdinalIgnoreCase) &&
                 !id.StartsWith("combo_set1_", StringComparison.OrdinalIgnoreCase)) ||
                id.StartsWith("first_link_", StringComparison.Ordinal) || id == "smart_move" ||
                id == "last_pot_full_bloom" || id == "record_break_praise" || id == "daily_first_win_praise_v2");

        internal static string FruitSound(int count, bool pick)
        {
            if (count >= 5) return pick ? "pick_heavy_5_plus" : "drop_heavy_5_plus";
            if (count >= 3) return pick ? "pick_medium_3_4" : "drop_medium_3_4";
            return pick ? "pick_light_1_2" : "drop_light_1_2";
        }

        internal static string WinSound(int difficulty) => difficulty >= 2 ? "level_complete_spirited_3" :
            difficulty == 1 ? "level_complete_spirited_2" : "level_complete_spirited_1";

        internal void StopSfx(string id)
        {
            if (_sfxSources == null) return;
            for (int i = 0; i < _sfxSources.Length; i++)
                if (_slotIds[i] == id) _sfxSources[i].Stop();
        }

        public void PlayComboSfx(int comboLevel, bool playVoice = true)
        {
            int clamped = Mathf.Clamp(comboLevel, 1, 8);
            PlaySfx("combo_set1_level" + clamped, clamped >= 2 ? 0.45f : 1f);
            if (!playVoice) return;
            switch (clamped)
            {
                case 2: PlaySfx("combo_nice"); break;
                case 3: PlaySfx("combo_great"); break;
                case 4: PlaySfx("combo_excellent"); break;
                case 5: PlaySfx("combo_amazing"); break;
                case 6: PlaySfx("combo_incredible"); break;
                case 7: PlaySfx("combo_unstoppable"); break;
                case 8: PlaySfx("combo_legendary"); break;
            }
        }
    }
}
