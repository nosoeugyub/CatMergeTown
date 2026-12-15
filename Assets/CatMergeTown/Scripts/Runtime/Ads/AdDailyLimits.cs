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
        public int shopGift;

        // 12-14: 오늘 산 에너지 충전 횟수 (값이 하루 안에서 살수록 두 배, 날짜가 바뀌면 처음 값)
        public int goldEnergy;
        public int diamondEnergy;
        public int energyChest;

        // 12-15: 상점 하루 선물 (공짜 칸·광고 칸, 하루 1번씩)
        public int freeGift;
        public int adGift;

        public AdDailyState Clone() => (AdDailyState)MemberwiseClone();

        public int Get(DailyPurchase p) =>
            p == DailyPurchase.GoldEnergy ? goldEnergy : p == DailyPurchase.DiamondEnergy ? diamondEnergy
            : p == DailyPurchase.FreeGift ? freeGift : p == DailyPurchase.AdGift ? adGift : energyChest;

        public void Add(DailyPurchase p)
        {
            switch (p)
            {
                case DailyPurchase.GoldEnergy: goldEnergy++; break;
                case DailyPurchase.DiamondEnergy: diamondEnergy++; break;
                case DailyPurchase.FreeGift: freeGift++; break;
                case DailyPurchase.AdGift: adGift++; break;
                default: energyChest++; break;
            }
        }

        public int Get(AdType type)
        {
            switch (type)
            {
                case AdType.EnergyRefill: return energyRefill;
                case AdType.CooldownReset: return cooldownReset;
                case AdType.DoubleReward: return doubleReward;
                case AdType.BubbleUnlock: return bubbleUnlock;
                case AdType.ShopGift: return shopGift;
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
                case AdType.ShopGift: shopGift = value; break;
            }
        }
    }

    /// <summary>하루 횟수를 세는 에너지 구매 (12-14, 가십하버 보석 충전 구조).</summary>
    public enum DailyPurchase
    {
        /// <summary>에너지 0 팝업 [골드로 충전] — 살수록 두 배.</summary>
        GoldEnergy,

        /// <summary>팝업 [다이아로 충전] 과 상점의 작은 에너지 — 같은 횟수를 나눠 쓰고 살수록 두 배.</summary>
        DiamondEnergy,

        /// <summary>상점의 큰 에너지 상자 — 하루 1번.</summary>
        EnergyChest,

        /// <summary>상점 하루 선물 공짜 칸 — 하루 1번 (12-15).</summary>
        FreeGift,

        /// <summary>상점 하루 선물 광고 칸 — 하루 1번 (12-15).</summary>
        AdGift,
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

        /// <summary>오늘 이 구매를 한 횟수.</summary>
        public int GetBought(DailyPurchase p)
        {
            Roll();
            return _state.Get(p);
        }

        /// <summary>구매 1번을 기록한다.</summary>
        public void RecordBought(DailyPurchase p)
        {
            Roll();
            _state.Add(p);
            _store.Save(_state);
            Changed?.Invoke();
        }

        /// <summary>하루 안에서 살수록 두 배: 처음 값 × 2^산 횟수 (너무 커지지 않게 2^12 까지).</summary>
        public static int DoubledPrice(int basePrice, int bought) => basePrice << Math.Min(Math.Max(0, bought), 12);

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
