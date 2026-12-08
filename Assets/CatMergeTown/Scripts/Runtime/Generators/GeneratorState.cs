using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Generators
{
    /// <summary>
    /// 생산기 1개의 상태 (메커닉 §4 저장 값: 생산기별 남은 생산량·쿨타임 종료 시각).
    /// - remaining: 남은 생산량. 0 이면 쿨타임 중이다.
    /// - cooldownEndGameSeconds: 쿨타임 종료 게임 시각 (GameTime.Now, Unix 초). 쿨타임이 아니면 0.
    /// - unlocked: 사용 가능 여부. 주문 완료로 해금되는 생산기(orders.csv unlock_gen)는 처음에 false.
    /// </summary>
    [Serializable]
    public struct GeneratorState
    {
        public string genId;
        public int remaining;
        public double cooldownEndGameSeconds;
        public bool unlocked;

        /// <summary>머지 업그레이드 레벨 (4차). 레벨이 없던 옛 저장본은 0 → 1 로 본다.</summary>
        public int level;

        public bool IsCoolingDown => cooldownEndGameSeconds > 0d;

        public int Level => GeneratorLevels.Clamp(level);
    }

    /// <summary>마을별 생산기 상태 저장소 (마을 데이터 — 마을을 떠나면 Clear).</summary>
    public interface IGeneratorStateStore
    {
        bool TryLoad(string villageId, out List<GeneratorState> states);
        void Save(string villageId, List<GeneratorState> states);
        void Clear(string villageId);
    }

    /// <summary>기기 저장 (첫 테스트는 기기 저장만 쓴다). 마을 ID 별 키에 JSON 으로 저장한다.</summary>
    public sealed class PlayerPrefsGeneratorStateStore : IGeneratorStateStore
    {
        private const string KeyPrefix = "CatMergeTown.Generators.";

        [Serializable]
        private sealed class Wrapper
        {
            public List<GeneratorState> states = new List<GeneratorState>();
        }

        private static string Key(string villageId) => KeyPrefix + villageId;

        public bool TryLoad(string villageId, out List<GeneratorState> states)
        {
            states = null;
            string key = Key(villageId);
            if (!PlayerPrefs.HasKey(key)) return false;
            try
            {
                var w = JsonUtility.FromJson<Wrapper>(PlayerPrefs.GetString(key));
                if (w == null || w.states == null) return false;
                states = w.states;
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public void Save(string villageId, List<GeneratorState> states)
        {
            PlayerPrefs.SetString(Key(villageId), JsonUtility.ToJson(new Wrapper { states = new List<GeneratorState>(states) }));
            PlayerPrefs.Save();
        }

        public void Clear(string villageId)
        {
            PlayerPrefs.DeleteKey(Key(villageId));
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트·임시용).</summary>
    public sealed class MemoryGeneratorStateStore : IGeneratorStateStore
    {
        private readonly Dictionary<string, List<GeneratorState>> _data = new Dictionary<string, List<GeneratorState>>();

        public bool TryLoad(string villageId, out List<GeneratorState> states)
        {
            states = null;
            if (!_data.TryGetValue(villageId, out var saved)) return false;
            states = new List<GeneratorState>(saved);
            return true;
        }

        public void Save(string villageId, List<GeneratorState> states) =>
            _data[villageId] = new List<GeneratorState>(states);

        public void Clear(string villageId) => _data.Remove(villageId);
    }
}
