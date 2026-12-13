using System;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Economy
{
    /// <summary>스타터 번들 저장 값 (12-11 남은 작업 5-8).</summary>
    [Serializable]
    public sealed class StarterBundleState
    {
        /// <summary>처음 열린 때 (UTC 유닉스 초). 0 = 아직 안 열림.</summary>
        public long startedAtUnix;
        public bool bought;
    }

    public interface IStarterBundleStore
    {
        bool TryLoad(out StarterBundleState state);
        void Save(StarterBundleState state);
    }

    public sealed class MemoryStarterBundleStore : IStarterBundleStore
    {
        private StarterBundleState _state;

        public bool TryLoad(out StarterBundleState state)
        {
            state = _state;
            return state != null;
        }

        public void Save(StarterBundleState state) => _state = state;
    }

    public sealed class PlayerPrefsStarterBundleStore : IStarterBundleStore
    {
        public const string Key = "CatMergeTown.StarterBundle";

        public bool TryLoad(out StarterBundleState state)
        {
            state = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try { state = JsonUtility.FromJson<StarterBundleState>(PlayerPrefs.GetString(Key)); }
            catch (ArgumentException) { state = null; }
            return state != null;
        }

        public void Save(StarterBundleState state)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(state ?? new StarterBundleState()));
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// 스타터 번들 (12-11 남은 작업 5-8). 기능 해금 표 starter_bundle 마을(V05)에 처음 들어가면 48시간 동안 상점 맨 위에 뜬다.
    /// 한 번만 살 수 있다. 가십하버의 "레벨 3에 열리는 48시간 번들" 구조만 참고 (값·구성은 우리 상점 기준:
    /// 다이아 주머니 5,900원 = 110개보다 싸게 4,900원에 다이아 100 + 에너지 120, 12-14 가십하버 묶음의 하루치 비율).
    /// 시간은 실제 시각(UTC)이라 게임을 꺼 두어도 흐른다.
    /// </summary>
    public sealed class StarterBundle
    {
        public const double DurationHours = 48d;

        public static readonly ShopProduct Product = new ShopProduct
        {
            Id = "starter", Name = "스타터 번들", PriceType = ShopPrice.Money, Price = 4900, GiveDiamonds = 100, GiveEnergy = 120,
        };

        private readonly IStarterBundleStore _store;
        private readonly Func<DateTime> _utcNow;
        private StarterBundleState _state;

        public StarterBundle(IStarterBundleStore store = null, Func<DateTime> utcNow = null)
        {
            _store = store ?? new MemoryStarterBundleStore();
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            if (!_store.TryLoad(out _state) || _state == null) _state = new StarterBundleState();
        }

        public bool Started => _state.startedAtUnix > 0;
        public bool Bought => _state.bought;

        private DateTime StartedAt => DateTimeOffset.FromUnixTimeSeconds(_state.startedAtUnix).UtcDateTime;

        /// <summary>남은 시간 (안 열렸거나 끝났으면 0).</summary>
        public TimeSpan Remaining
        {
            get
            {
                if (!Started) return TimeSpan.Zero;
                var left = StartedAt.AddHours(DurationHours) - _utcNow();
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }

        /// <summary>지금 살 수 있는가 (열렸고, 48시간 안이고, 아직 안 삼).</summary>
        public bool IsActive => Started && !Bought && Remaining > TimeSpan.Zero;

        /// <summary>마을에 들어갈 때 부른다. 해금 마을에 처음 닿으면 48시간을 시작한다. 시작했으면 true.</summary>
        public bool Reach(GameDatabase db, string villageId)
        {
            if (Started || db?.Features == null || string.IsNullOrEmpty(villageId)) return false;
            if (db.Features.Get(FeatureTable.StarterBundle) == null || !db.Features.IsUnlocked(FeatureTable.StarterBundle, villageId)) return false;
            _state.startedAtUnix = new DateTimeOffset(_utcNow()).ToUnixTimeSeconds();
            _store.Save(_state);
            return true;
        }

        public void MarkBought()
        {
            _state.bought = true;
            _store.Save(_state);
        }

        /// <summary>상점 줄 이름 (예: "스타터 번들 · 47:59 남음").</summary>
        public string RowLabel()
        {
            var t = Remaining;
            return $"{Product.Name} · {(int)t.TotalHours}:{t.Minutes:00} 남음";
        }
    }
}
