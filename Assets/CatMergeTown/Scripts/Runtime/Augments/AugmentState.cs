using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Augments
{
    /// <summary>
    /// 마을 1개의 증강 상태 (메커닉 §4 저장 값: 증강 목록, 남은 리롤).
    /// 마을 데이터라서 마을을 떠나면 지운다 (M6 마을 완료 처리 4번, 컨셉 §3 "선택한 증강, 남은 리롤 = 삭제").
    /// - selectedIds: 고른 증강 aug_id (고른 순서).
    /// - rerollsLeft: 남은 리롤 (시작 = GameConfig.rerollPerVillage).
    /// - pendingCandidateIds: 대기 중 증강 화면 후보 ID (표시 순서). 비어 있으면 증강 화면이 없다 (메커닉 §저장).
    /// </summary>
    [Serializable]
    public sealed class VillageAugmentState
    {
        public string villageId;
        public List<string> selectedIds = new List<string>();
        public int rerollsLeft;
        public List<string> pendingCandidateIds = new List<string>();

        /// <summary>충족해 선택 요청을 만든 등장 기준 (villages.csv augment_thresholds 인덱스, 충족 순서). T-015.</summary>
        public List<int> triggeredThresholds = new List<int>();

        /// <summary>triggeredThresholds 중 앞에서부터 선택을 마친 요청 수. 나머지가 대기 중인 증강 선택 요청 큐다.</summary>
        public int resolvedRequests;

        /// <summary>
        /// 장착한 증강 (12-06, 게임 전체 보유 칸 = villageId AugmentService.CollectionKey 에서만 쓴다).
        /// 보유 칸에서는 selectedIds = 가진 증강 전부(영구), equippedIds = 그중 장착한 것(최대 장착 칸 수).
        /// </summary>
        public List<string> equippedIds = new List<string>();

        public VillageAugmentState Clone() => new VillageAugmentState
        {
            villageId = villageId,
            selectedIds = new List<string>(selectedIds ?? new List<string>()),
            rerollsLeft = rerollsLeft,
            pendingCandidateIds = new List<string>(pendingCandidateIds ?? new List<string>()),
            triggeredThresholds = new List<int>(triggeredThresholds ?? new List<int>()),
            resolvedRequests = resolvedRequests,
            equippedIds = new List<string>(equippedIds ?? new List<string>()),
        };
    }

    /// <summary>마을별 증강 상태 저장소.</summary>
    public interface IAugmentStateStore
    {
        bool TryLoad(string villageId, out VillageAugmentState state);
        void Save(VillageAugmentState state);
        void Clear(string villageId);
    }

    /// <summary>기기 저장 (첫 테스트는 기기 저장만). 마을 ID 별 키에 JSON 으로 저장한다.</summary>
    public sealed class PlayerPrefsAugmentStateStore : IAugmentStateStore
    {
        private const string KeyPrefix = "CatMergeTown.Augments.";

        private static string Key(string villageId) => KeyPrefix + villageId;

        public bool TryLoad(string villageId, out VillageAugmentState state)
        {
            state = null;
            string key = Key(villageId);
            if (!PlayerPrefs.HasKey(key)) return false;
            try
            {
                state = JsonUtility.FromJson<VillageAugmentState>(PlayerPrefs.GetString(key));
                return state != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public void Save(VillageAugmentState state)
        {
            if (state == null) return;
            PlayerPrefs.SetString(Key(state.villageId), JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }

        public void Clear(string villageId)
        {
            PlayerPrefs.DeleteKey(Key(villageId));
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트·임시용).</summary>
    public sealed class MemoryAugmentStateStore : IAugmentStateStore
    {
        private readonly Dictionary<string, VillageAugmentState> _data = new Dictionary<string, VillageAugmentState>();

        public bool TryLoad(string villageId, out VillageAugmentState state)
        {
            state = null;
            if (villageId == null || !_data.TryGetValue(villageId, out var saved)) return false;
            state = saved.Clone();
            return true;
        }

        public void Save(VillageAugmentState state)
        {
            if (state?.villageId == null) return;
            _data[state.villageId] = state.Clone();
        }

        public void Clear(string villageId)
        {
            if (villageId != null) _data.Remove(villageId);
        }
    }
}
