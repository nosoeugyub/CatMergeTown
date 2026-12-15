using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CatMergeTown.Economy
{
    /// <summary>출석 보상 하루치 (12-08 로드맵 3차: 7일 출석).</summary>
    public readonly struct DailyRewardDay
    {
        public readonly int Gold;
        public readonly int Energy;
        public readonly int Diamonds;

        public DailyRewardDay(int gold, int energy, int diamonds)
        {
            Gold = gold;
            Energy = energy;
            Diamonds = diamonds;
        }

        /// <summary>"[코인]30" 처럼 아이콘+숫자 (UI 규칙 1). 둘 이상이면 줄을 나눈다.</summary>
        public string Label
        {
            get
            {
                var parts = new List<string>();
                if (Gold > 0) parts.Add(CatMergeTown.Hud.CurrencyIcons.CoinAmount(Gold));
                if (Energy > 0) parts.Add(CatMergeTown.Hud.CurrencyIcons.EnergyAmount(Energy));
                if (Diamonds > 0) parts.Add(CatMergeTown.Hud.CurrencyIcons.DiamondAmount(Diamonds)); // 12-11 A33 아이콘+숫자
                return string.Join("\n", parts);
            }
        }
    }

    /// <summary>출석 저장 값.</summary>
    [Serializable]
    public sealed class DailyRewardState
    {
        /// <summary>마지막으로 받은 날 (기기 현지 날짜 yyyy-MM-dd, 없으면 빈 문자열).</summary>
        public string lastClaimDate = "";

        /// <summary>다음에 받을 날 (0~6). 7일째를 받으면 0 으로 돌아간다.</summary>
        public int nextDay;

        /// <summary>지금까지 받은 횟수 (분석용).</summary>
        public int totalClaims;

        public DailyRewardState Clone() => new DailyRewardState
        {
            lastClaimDate = lastClaimDate ?? "",
            nextDay = nextDay,
            totalClaims = totalClaims,
        };
    }

    public interface IDailyRewardStore
    {
        bool TryLoad(out DailyRewardState state);
        void Save(DailyRewardState state);
        void Clear();
    }

    public sealed class PlayerPrefsDailyRewardStore : IDailyRewardStore
    {
        public const string Key = "CatMergeTown.DailyReward";

        public bool TryLoad(out DailyRewardState state)
        {
            state = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try
            {
                state = JsonUtility.FromJson<DailyRewardState>(PlayerPrefs.GetString(Key));
                return state != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public void Save(DailyRewardState state)
        {
            if (state == null) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    public sealed class MemoryDailyRewardStore : IDailyRewardStore
    {
        private DailyRewardState _saved;

        public bool TryLoad(out DailyRewardState state)
        {
            state = _saved?.Clone();
            return state != null;
        }

        public void Save(DailyRewardState state)
        {
            if (state != null) _saved = state.Clone();
        }

        public void Clear() => _saved = null;
    }

    /// <summary>
    /// 7일 출석 보상 (12-08 로드맵 3차). 하루(기기 현지 날짜)에 한 번 받는다.
    /// 하루를 건너뛰어도 처음으로 돌아가지 않고 다음 날 칸을 받는다 (부담 없는 출석). 7일째 뒤에는 1일째부터 다시.
    /// 7일째는 나중에 보물상자(4차)로 바꾼다. 지금은 다이아·에너지를 많이 준다.
    /// </summary>
    public sealed class DailyRewardService
    {
        /// <summary>1~7일 보상 (제안). 7일째 = 보물상자 자리.</summary>
        public static readonly DailyRewardDay[] DefaultDays =
        {
            new DailyRewardDay(30, 0, 0),
            new DailyRewardDay(0, 10, 0),
            new DailyRewardDay(0, 0, 3),
            new DailyRewardDay(50, 0, 0),
            new DailyRewardDay(0, 15, 0),
            new DailyRewardDay(0, 0, 5),
            new DailyRewardDay(0, 20, 10),
        };

        private readonly Func<DateTime> _now;
        private readonly IDailyRewardStore _store;
        private readonly DailyRewardState _state;

        public IReadOnlyList<DailyRewardDay> Days { get; }

        public event Action<int, DailyRewardDay> Claimed;

        public DailyRewardService(Func<DateTime> now, IDailyRewardStore store, IReadOnlyList<DailyRewardDay> days = null)
        {
            _now = now ?? (() => DateTime.Now);
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Days = days != null && days.Count > 0 ? days : DefaultDays;
            _state = _store.TryLoad(out var s) && s != null ? s : new DailyRewardState();
            if (_state.nextDay < 0 || _state.nextDay >= Days.Count) _state.nextDay = 0;
        }

        public static string DateKey(DateTime t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>오늘 받을 수 있다 (오늘 아직 안 받음).</summary>
        public bool CanClaimToday => _state.lastClaimDate != DateKey(_now());

        /// <summary>다음에 받을 칸 (0~6). 오늘 이미 받았으면 내일 받을 칸.</summary>
        public int NextDayIndex => _state.nextDay;

        public int TotalClaims => _state.totalClaims;

        /// <summary>
        /// 오늘 보상을 받는다. 지급은 grant 가 한다 (골드·에너지·다이아 지갑 연결은 부르는 쪽).
        /// 오늘 이미 받았으면 false.
        /// </summary>
        public bool TryClaim(Action<DailyRewardDay> grant, out int dayIndex)
        {
            dayIndex = _state.nextDay;
            if (!CanClaimToday) return false;
            var day = Days[dayIndex];
            grant?.Invoke(day);
            _state.lastClaimDate = DateKey(_now());
            _state.nextDay = (dayIndex + 1) % Days.Count;
            _state.totalClaims++;
            _store.Save(_state);
            Telemetry.GameEvents.Log("daily_reward", ("day", dayIndex + 1));
            Claimed?.Invoke(dayIndex, day);
            return true;
        }

        public DailyRewardState GetState() => _state.Clone();
    }
}
