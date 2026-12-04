using System;
using UnityEngine;

namespace CatMergeTown.Economy
{
    /// <summary>다이아 보관 (기기 저장 또는 메모리).</summary>
    public interface IDiamondStore
    {
        bool TryLoad(out int amount);
        void Save(int amount);
        void Clear();
    }

    public sealed class PlayerPrefsDiamondStore : IDiamondStore
    {
        public const string Key = "cmt.diamond";

        public bool TryLoad(out int amount)
        {
            amount = PlayerPrefs.GetInt(Key, 0);
            return PlayerPrefs.HasKey(Key);
        }

        public void Save(int amount)
        {
            PlayerPrefs.SetInt(Key, amount);
            PlayerPrefs.Save();
        }

        public void Clear() => PlayerPrefs.DeleteKey(Key);
    }

    public sealed class MemoryDiamondStore : IDiamondStore
    {
        private int? _amount;

        public bool TryLoad(out int amount)
        {
            amount = _amount ?? 0;
            return _amount.HasValue;
        }

        public void Save(int amount) => _amount = amount;
        public void Clear() => _amount = null;
    }

    /// <summary>
    /// 다이아 (12-04 T-109, 유료 재화 자리). 마을을 넘어 유지된다.
    /// 얻는 곳: 처음 10 · 마을 해금 10 · 미션 완료 1 (GameConfig). 쓰는 곳: 방울 아이템 바로 꺼내기.
    /// 레퍼런스(가십하버·머지 맨션): 방울은 보석으로 바로 꺼내거나 광고, 그냥 두면 시간이 지나 코인으로 바뀐다.
    /// 플레이 중에는 기기에 저장하고, 에디터 테스트(재생 중 아님)는 메모리에 둬서 개발 PC 저장을 건드리지 않는다.
    /// </summary>
    public static class Diamonds
    {
        private static IDiamondStore _store;
        private static readonly MemoryDiamondStore EditorStore = new MemoryDiamondStore();

        /// <summary>저장소. 비워 두면 재생 중 = 기기 저장, 아니면 메모리.</summary>
        public static IDiamondStore Store
        {
            get => _store ?? (Application.isPlaying ? (IDiamondStore)(_store = new PlayerPrefsDiamondStore()) : EditorStore);
            set => _store = value;
        }

        /// <summary>처음 실행할 때 주는 다이아 (GameConfig.diamondStart 를 부트스트랩이 넣는다).</summary>
        public static int StartAmount = 10;

        /// <summary>다이아 수가 바뀌면 새 값.</summary>
        public static event Action<int> Changed;

        public static int Amount
        {
            get
            {
                if (Store.TryLoad(out int a)) return Math.Max(0, a);
                a = Math.Max(0, StartAmount);
                Store.Save(a);
                return a;
            }
        }

        public static bool CanAfford(int cost) => cost <= 0 || Amount >= cost;

        public static void Add(int amount)
        {
            if (amount <= 0) return;
            int next = Amount + amount;
            Store.Save(next);
            Changed?.Invoke(next);
        }

        /// <summary>정확히 cost 만큼 쓴다. 모자라면 아무것도 하지 않고 false.</summary>
        public static bool TrySpend(int cost)
        {
            if (cost <= 0) return true;
            int a = Amount;
            if (a < cost) return false;
            Store.Save(a - cost);
            Changed?.Invoke(a - cost);
            return true;
        }

        /// <summary>테스트용: 메모리 저장소로 바꾸고 값을 맞춘다.</summary>
        public static void ResetForTests(int amount)
        {
            _store = new MemoryDiamondStore();
            _store.Save(Math.Max(0, amount));
        }
    }
}
