using System;
using System.Globalization;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Ads
{
    /// <summary>광고 일일 횟수 저장 값 (메커닉 §4 저장 값 "광고 일일 횟수와 날짜").</summary>
    [Serializable]
    public class AdDailyState
    {
        /// <summary>횟수를 센 날짜 (기기 현지 날짜, yyyy-MM-dd).</summary>
        public string date = "";

        public int energyRefill;
        public int cooldownReset;
        public int doubleReward;
        public int bubbleUnlock;

        public int Get(AdType type)
        {
            switch (type)
            {
                case AdType.EnergyRefill: return energyRefill;
                case AdType.CooldownReset: return cooldownReset;
                case AdType.DoubleReward: return doubleReward;
                case AdType.BubbleUnlock: return bubbleUnlock;
                default: return 0;
            }
        }

        public void Set(AdType type, int value)
        {
            switch (type)
            {
                case AdType.EnergyRefill: energyRefill = value; break;
                case AdType.CooldownReset: cooldownReset = value; break;
                case AdType.DoubleReward: doubleReward = value; break;
                case AdType.BubbleUnlock: bubbleUnlock = value; break;
            }
        }
    }

    public interface IAdDailyStore
    {
        bool TryLoad(out AdDailyState state);
        void Save(AdDailyState state);
        void Clear();
    }

    /// <summary>기기 저장 (첫 테스트는 기기 저장만).</summary>
    public sealed class PlayerPrefsAdDailyStore : IAdDailyStore
    {
        public const string Key = "CatMergeTown.Ads.Daily";

        public bool TryLoad(out AdDailyState state)
        {
            state = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try
            {
                state = JsonUtility.FromJson<AdDailyState>(PlayerPrefs.GetString(Key));
            }
            catch (ArgumentException)
            {
                state = null;
            }
            return state != null;
        }

        public void Save(AdDailyState state)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트용).</summary>
    public sealed class MemoryAdDailyStore : IAdDailyStore
    {
        private string _json;

        public bool TryLoad(out AdDailyState state)
        {
            state = _json != null ? JsonUtility.FromJson<AdDailyState>(_json) : null;
            return state != null;
        }

        public void Save(AdDailyState state) => _json = JsonUtility.ToJson(state);
        public void Clear() => _json = null;
    }

    /// <summary>
    /// 광고 종류별 하루 횟수 (M8 "종류별 하루 5회", §3 ad_daily_limit).
    /// - 하루 기준은 기기 현지 날짜다 (시간 배율과 무관). 날짜가 바뀌면 모든 종류가 0 으로 돌아간다.
    /// - 횟수는 끝까지 보고 보상을 준 경우에만 Record 로 올린다 (AdRewardService).
    /// 상한은 GameConfig.adDailyLimit 에서 매번 읽는다.
    /// </summary>
    public sealed class AdDailyLimits
    {
        private readonly GameConfig _config;
        private readonly Func<DateTime> _today;
        private readonly IAdDailyStore _store;
        private AdDailyState _state;

        /// <summary>어떤 종류의 횟수가 바뀌었다 (기록·날짜 넘어감).</summary>
        public event Action Changed;

        /// <param name="today">현재 현지 시각. 보통 () => DateTime.Now</param>
        public AdDailyLimits(GameConfig config, Func<DateTime> today, IAdDailyStore store)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            _today = today ?? throw new ArgumentNullException(nameof(today));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            if (!_store.TryLoad(out _state) || _state == null) _state = new AdDailyState();
            Roll();
        }

        public static AdDailyLimits CreateDefault(GameConfig config) =>
            new AdDailyLimits(config, () => DateTime.Now, new PlayerPrefsAdDailyStore());

        public int Limit => Math.Max(0, _config.adDailyLimit);

        /// <summary>현재 횟수를 센 날짜 (yyyy-MM-dd).</summary>
        public string Date
        {
            get
            {
                Roll();
                return _state.date;
            }
        }

        public int GetCount(AdType type)
        {
            Roll();
            return _state.Get(type);
        }

        public int GetRemaining(AdType type) => Math.Max(0, Limit - GetCount(type));

        public bool CanWatch(AdType type) => GetRemaining(type) > 0;

        /// <summary>끝까지 본 광고 1회를 기록한다.</summary>
        public void Record(AdType type)
        {
            Roll();
            _state.Set(type, _state.Get(type) + 1);
            _store.Save(_state);
            Changed?.Invoke();
        }

        private void Roll()
        {
            string d = _today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (_state.date == d) return;
            _state = new AdDailyState { date = d };
            _store.Save(_state);
            Changed?.Invoke();
        }
    }
}
