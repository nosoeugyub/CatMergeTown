using System;
using System.Collections.Generic;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Villages
{
    /// <summary>
    /// 마을 진행 저장 값 (메커닉 §4: 현재 마을 ID, 해금된 마을). 마을 데이터와 달리 마을을 옮겨도 남는다.
    /// - unlockedIds: 해금된 마을 (게임 시작 = 첫 마을, 마을 완료 = 다음 마을).
    /// - completedIds: 완료한 마을 (재방문 불가, 보상 중복 지급 방지).
    /// - pendingCleanupVillageId: 완료 기록은 저장했지만 마을 데이터를 아직 지우지 않은 마을
    ///   (M6 처리 순서 1 → 4 사이). 연출 중 앱이 꺼지면 다음 실행에서 이 값을 보고 데이터를 지우고 로비로 간다.
    /// </summary>
    [Serializable]
    public sealed class VillageProgressState
    {
        public string currentVillageId = "";
        public List<string> unlockedIds = new List<string>();
        public List<string> completedIds = new List<string>();
        public string pendingCleanupVillageId = "";

        /// <summary>마을 완료 보상 2배 광고(M8)로 추가 보상을 이미 받은 마을 (마을 1개당 1회, T-022).</summary>
        public List<string> doubleRewardClaimedIds = new List<string>();

        public VillageProgressState Clone() => new VillageProgressState
        {
            currentVillageId = currentVillageId ?? "",
            unlockedIds = new List<string>(unlockedIds ?? new List<string>()),
            completedIds = new List<string>(completedIds ?? new List<string>()),
            pendingCleanupVillageId = pendingCleanupVillageId ?? "",
            doubleRewardClaimedIds = new List<string>(doubleRewardClaimedIds ?? new List<string>()),
        };
    }

    public interface IVillageProgressStore
    {
        bool TryLoad(out VillageProgressState state);
        void Save(VillageProgressState state);
        void Clear();
    }

    /// <summary>기기 저장 (첫 테스트는 기기 저장만). JSON 1개 키에 한 번에 쓴다.</summary>
    public sealed class PlayerPrefsVillageProgressStore : IVillageProgressStore
    {
        public const string Key = "CatMergeTown.VillageProgress";

        public bool TryLoad(out VillageProgressState state)
        {
            state = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try
            {
                state = JsonUtility.FromJson<VillageProgressState>(PlayerPrefs.GetString(Key));
                return state != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public void Save(VillageProgressState state)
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

    /// <summary>메모리 저장소 (테스트·에디터용).</summary>
    public sealed class MemoryVillageProgressStore : IVillageProgressStore
    {
        private VillageProgressState _saved;

        /// <summary>Save 호출 횟수 (테스트: "한 번에 저장" 확인용).</summary>
        public int SaveCount { get; private set; }

        public bool TryLoad(out VillageProgressState state)
        {
            state = _saved?.Clone();
            return state != null;
        }

        public void Save(VillageProgressState state)
        {
            if (state == null) return;
            _saved = state.Clone();
            SaveCount++;
        }

        public void Clear() => _saved = null;
    }

    /// <summary>
    /// 마을 해금·완료 기록 (컨셉 §4 "완료한 마을: 다시 방문할 수 없다", 콘텐츠 "해금 조건: 게임 시작(마을 1), 마을 1 완료(마을 2)").
    /// 마을 순서 = villages.csv 행 순서. 마지막 마을을 완료하면 다음 마을이 없다 (= "다음 마을은 준비 중").
    /// </summary>
    public sealed class VillageProgressService
    {
        private readonly GameDatabase _db;
        private readonly IVillageProgressStore _store;
        private VillageProgressState _state;

        public event Action Changed;

        public VillageProgressService(GameDatabase db, IVillageProgressStore store)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            if (_store.TryLoad(out var saved) && saved != null)
            {
                _state = saved.Clone();
            }
            else
            {
                _state = new VillageProgressState();
                string first = FirstVillageId;
                if (!string.IsNullOrEmpty(first))
                {
                    _state.unlockedIds.Add(first);
                    _state.currentVillageId = first;
                }
                Persist();
            }
        }

        public string FirstVillageId => _db.Villages.Count > 0 ? _db.Villages[0].VillageId : null;

        /// <summary>지금 들어가 있는(또는 다음에 들어갈) 마을. 모든 마을을 완료했으면 빈 문자열.</summary>
        public string CurrentVillageId => _state.currentVillageId ?? "";

        public IReadOnlyList<string> UnlockedVillageIds => _state.unlockedIds;
        public IReadOnlyList<string> CompletedVillageIds => _state.completedIds;

        /// <summary>완료 기록 후 아직 지우지 않은 마을 데이터 (없으면 빈 문자열).</summary>
        public string PendingCleanupVillageId => _state.pendingCleanupVillageId ?? "";

        public bool HasPendingCleanup => !string.IsNullOrEmpty(_state.pendingCleanupVillageId);

        public bool IsUnlocked(string villageId) => villageId != null && _state.unlockedIds.Contains(villageId);
        public bool IsCompleted(string villageId) => villageId != null && _state.completedIds.Contains(villageId);

        /// <summary>들어갈 수 있는 마을 = 해금됐고 아직 완료하지 않은 마을.</summary>
        public bool CanEnter(string villageId) => IsUnlocked(villageId) && !IsCompleted(villageId);

        /// <summary>villages.csv 에서 다음 행의 마을 (없으면 null).</summary>
        public string GetNextVillageId(string villageId)
        {
            for (int i = 0; i < _db.Villages.Count - 1; i++)
                if (_db.Villages[i].VillageId == villageId) return _db.Villages[i + 1].VillageId;
            return null;
        }

        /// <summary>마을 입장. 해금되지 않았거나 완료한 마을이면 false.</summary>
        public bool TryEnter(string villageId)
        {
            if (!CanEnter(villageId)) return false;
            if (_state.currentVillageId == villageId) return true;
            _state.currentVillageId = villageId;
            Persist();
            return true;
        }

        /// <summary>
        /// 완료 기록 + 다음 마을 해금 + 데이터 삭제 대기 표시를 한 번에 저장한다 (M6 처리 순서 1).
        /// 이미 완료한 마을이면 아무것도 하지 않고 false.
        /// </summary>
        public bool RecordCompletion(string villageId, out string nextVillageId)
        {
            nextVillageId = null;
            if (string.IsNullOrEmpty(villageId) || IsCompleted(villageId)) return false;
            _state.completedIds.Add(villageId);
            if (!_state.unlockedIds.Contains(villageId)) _state.unlockedIds.Add(villageId);
            nextVillageId = GetNextVillageId(villageId);
            if (nextVillageId != null && !_state.unlockedIds.Contains(nextVillageId)) _state.unlockedIds.Add(nextVillageId);
            _state.currentVillageId = nextVillageId ?? "";
            _state.pendingCleanupVillageId = villageId;
            Persist();
            return true;
        }

        /// <summary>이 마을의 보상 2배 추가 지급을 이미 받았다 (마을 1개당 1회).</summary>
        public bool IsDoubleRewardClaimed(string villageId) =>
            villageId != null && _state.doubleRewardClaimedIds.Contains(villageId);

        /// <summary>보상 2배 추가 지급을 기록하고 저장한다. 완료하지 않은 마을이거나 이미 받은 마을이면 false.</summary>
        public bool MarkDoubleRewardClaimed(string villageId)
        {
            if (!IsCompleted(villageId) || IsDoubleRewardClaimed(villageId)) return false;
            _state.doubleRewardClaimedIds.Add(villageId);
            Persist();
            return true;
        }

        /// <summary>마을 데이터 삭제를 마쳤다 (M6 처리 순서 4).</summary>
        public void MarkCleanupDone(string villageId)
        {
            if (!HasPendingCleanup || _state.pendingCleanupVillageId != villageId) return;
            _state.pendingCleanupVillageId = "";
            Persist();
        }

        public VillageProgressState GetState() => _state.Clone();

        private void Persist()
        {
            _store.Save(_state);
            Changed?.Invoke();
        }
    }
}
