using System;
using System.Collections.Generic;
using CatMergeTown.AssetLoading;
using UnityEngine;

namespace CatMergeTown.Restore
{
    /// <summary>
    /// 마을별 대표 장소 복구 그림 (M6, 레벨 §4). stageLayerKeys[i] = restore_stages 의 i 번째 단계 (0 = 복구 전, 1 = 중간, 2 = 복구 후).
    /// backgroundKey 는 단계와 상관없이 깔리는 배경 1장 (아트가 단계별 통짜 그림이면 비워 둔다).
    /// T-054: 그림을 직접 참조하지 않고 Addressables 주소(= Art/Restore 파일 이름에서 확장자를 뺀 것)만 든다.
    /// 그림은 에셋 저장소(<see cref="AddressableAssetStore"/>)가 미리 불러온 것을 쓴다.
    /// 에셋: Assets/CatMergeTown/Data/RestoreArtSet.asset (메뉴 CatMergeTown/Setup/Add Restore Area To Main Scene 이 만든다).
    /// </summary>
    [CreateAssetMenu(fileName = "RestoreArtSet", menuName = "CatMergeTown/Restore Art Set")]
    public class RestoreArtSet : ScriptableObject
    {
        [Serializable]
        public class VillageArt
        {
            public string villageId;
            public string backgroundKey;
            public List<string> stageLayerKeys = new List<string>();

            [Tooltip("켜면 보드 위에 대표 장소 그림(원판 섬)을 그리지 않는다. 보드 배경에 대표 장소가 이미 들어 있는 마을 (A27)")]
            public bool hideOnBoard;

            /// <summary>미리 불러온 배경 그림. 없으면 null.</summary>
            public Sprite Background => AddressableAssetStore.Find<Sprite>(backgroundKey);
        }

        public List<VillageArt> villages = new List<VillageArt>();

        public VillageArt Get(string villageId)
        {
            foreach (var v in villages)
                if (v != null && v.villageId == villageId) return v;
            return null;
        }

        /// <summary>보드 위에 대표 장소 그림을 그리지 않는 마을인가 (A27).</summary>
        public bool IsHiddenOnBoard(string villageId) => Get(villageId)?.hideOnBoard ?? false;

        /// <summary>단계 그림 주소. 비었으면 그 아래 단계 중 가장 가까운 주소 (없으면 null).</summary>
        public string GetStageLayerKey(string villageId, int stage)
        {
            var v = Get(villageId);
            if (v == null || v.stageLayerKeys == null || v.stageLayerKeys.Count == 0) return null;
            for (int i = Mathf.Min(stage, v.stageLayerKeys.Count - 1); i >= 0; i--)
                if (!string.IsNullOrEmpty(v.stageLayerKeys[i])) return v.stageLayerKeys[i];
            return null;
        }

        /// <summary>단계 그림. 없으면 그 아래 단계 중 가장 가까운 그림 (없거나 미리 불러오기 전이면 null).</summary>
        public Sprite GetStageLayer(string villageId, int stage)
        {
            var v = Get(villageId);
            if (v == null || v.stageLayerKeys == null || v.stageLayerKeys.Count == 0) return null;
            for (int i = Mathf.Min(stage, v.stageLayerKeys.Count - 1); i >= 0; i--)
            {
                var sprite = AddressableAssetStore.Find<Sprite>(v.stageLayerKeys[i]);
                if (sprite != null) return sprite;
            }
            return null;
        }

        /// <summary>마을 배경 1장. 없으면 null.</summary>
        public Sprite GetBackground(string villageId) => Get(villageId)?.Background;
    }
}
