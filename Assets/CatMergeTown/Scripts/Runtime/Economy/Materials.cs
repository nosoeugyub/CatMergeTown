using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Economy
{
    /// <summary>재료 보관함 저장소 (기기 저장 또는 메모리).</summary>
    public interface IMaterialStore
    {
        Dictionary<string, int> Load();
        void Save(Dictionary<string, int> counts);
        void Clear();
    }

    public sealed class PlayerPrefsMaterialStore : IMaterialStore
    {
        public const string Key = "cmt.materials";

        [Serializable]
        private sealed class Entry
        {
            public string id;
            public int count;
        }

        [Serializable]
        private sealed class Wrapper
        {
            public List<Entry> items = new List<Entry>();
        }

        public Dictionary<string, int> Load()
        {
            var result = new Dictionary<string, int>(StringComparer.Ordinal);
            if (!PlayerPrefs.HasKey(Key)) return result;
            try
            {
                var w = JsonUtility.FromJson<Wrapper>(PlayerPrefs.GetString(Key));
                if (w?.items != null)
                    foreach (var e in w.items)
                        if (!string.IsNullOrEmpty(e.id) && e.count > 0) result[e.id] = e.count;
            }
            catch (ArgumentException)
            {
            }
            return result;
        }

        public void Save(Dictionary<string, int> counts)
        {
            var w = new Wrapper();
            foreach (var kv in counts) w.items.Add(new Entry { id = kv.Key, count = kv.Value });
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(w));
            PlayerPrefs.Save();
        }

        public void Clear() => PlayerPrefs.DeleteKey(Key);
    }

    public sealed class MemoryMaterialStore : IMaterialStore
    {
        private Dictionary<string, int> _data = new Dictionary<string, int>(StringComparer.Ordinal);

        public Dictionary<string, int> Load() => new Dictionary<string, int>(_data, StringComparer.Ordinal);
        public void Save(Dictionary<string, int> counts) => _data = new Dictionary<string, int>(counts, StringComparer.Ordinal);
        public void Clear() => _data.Clear();
    }

    /// <summary>
    /// 재료 보관함 (4차, 12-08). 보드·인벤토리와 따로, 칸 제한 없이 종류별 개수만 센다 (예: 생산기 조각 ×23).
    /// 재료가 게임판을 차지하면 안 된다는 피드백을 따른다. 마을을 넘어 유지된다.
    /// 플레이 중에는 기기에 저장하고, 에디터 테스트(재생 중 아님)는 메모리에 둔다 (Diamonds 와 같은 규칙).
    /// </summary>
    public static class Materials
    {
        private static IMaterialStore _store;
        private static readonly MemoryMaterialStore EditorStore = new MemoryMaterialStore();

        public static IMaterialStore Store
        {
            get => _store ?? (Application.isPlaying ? (IMaterialStore)(_store = new PlayerPrefsMaterialStore()) : EditorStore);
            set => _store = value;
        }

        /// <summary>재료 수가 바뀌었다 (재료 ID, 새 개수).</summary>
        public static event Action<string, int> Changed;

        public static int Count(string id) => Count(Store, id);

        /// <summary>지정한 저장소의 개수 (자동 플레이 봇은 게임 저장과 따로 센다).</summary>
        public static int Count(IMaterialStore store, string id)
        {
            if (store == null || string.IsNullOrEmpty(id)) return 0;
            return store.Load().TryGetValue(id, out int n) ? Math.Max(0, n) : 0;
        }

        /// <summary>종류별 개수 사본.</summary>
        public static Dictionary<string, int> All() => Store.Load();

        public static void Add(string id, int amount)
        {
            int next = Add(Store, id, amount);
            if (next >= 0) Changed?.Invoke(id, next);
        }

        /// <summary>지정한 저장소에 더한다. 새 개수, 더하지 않았으면 -1 (Changed 는 보내지 않는다).</summary>
        public static int Add(IMaterialStore store, string id, int amount)
        {
            if (store == null || string.IsNullOrEmpty(id) || amount <= 0) return -1;
            var all = store.Load();
            all.TryGetValue(id, out int n);
            all[id] = n + amount;
            store.Save(all);
            return n + amount;
        }

        /// <summary>정확히 amount 만큼 쓴다. 모자라면 아무것도 하지 않고 false.</summary>
        public static bool TrySpend(string id, int amount)
        {
            if (amount <= 0) return true;
            if (!TrySpend(Store, id, amount)) return false;
            Changed?.Invoke(id, Count(id));
            return true;
        }

        /// <summary>지정한 저장소에서 쓴다 (Changed 는 보내지 않는다).</summary>
        public static bool TrySpend(IMaterialStore store, string id, int amount)
        {
            if (amount <= 0) return true;
            if (store == null || string.IsNullOrEmpty(id)) return false;
            var all = store.Load();
            if (!all.TryGetValue(id, out int n) || n < amount) return false;
            if (n == amount) all.Remove(id);
            else all[id] = n - amount;
            store.Save(all);
            return true;
        }

        /// <summary>테스트용: 메모리 저장소로 바꾸고 비운다.</summary>
        public static void ResetForTests()
        {
            _store = new MemoryMaterialStore();
        }
    }
}
