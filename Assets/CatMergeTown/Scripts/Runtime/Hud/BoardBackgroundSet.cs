using System;
using System.Collections.Generic;
using CatMergeTown.AssetLoading;
using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 머지 보드 화면 배경 그림. 보드는 게임 전체에 1개라 마을이 바뀌어도 같은 배경이다 (12-12 마을별 배경 삭제, 첫 칸만 쓴다).
    /// 에셋: Assets/CatMergeTown/Data/BoardBackgroundSet.asset (메뉴 CatMergeTown/Setup/Add Board Background To Main Scene 이 만든다).
    /// </summary>
    [CreateAssetMenu(fileName = "BoardBackgroundSet", menuName = "CatMergeTown/Board Background Set")]
    public class BoardBackgroundSet : ScriptableObject
    {
        [Serializable]
        public class VillageBackground
        {
            [Tooltip("villages.csv village_id")]
            public string villageId;

            [Tooltip("보드 화면 맨 뒤에 깔리는 배경 그림의 Addressables 주소 (예: bg_board_village01). 그림을 직접 참조하지 않는다 (T-054)")]
            public string backgroundKey;

            [Tooltip("이 섬 홈 과제(homes.csv task_id)를 고치면 restoredKey 배경으로 바뀐다. 비우면 늘 backgroundKey (A27)")]
            public string restoredTaskId;

            [Tooltip("과제를 고친 뒤 배경의 Addressables 주소 (예: bg_board_village01_restored)")]
            public string restoredKey;

            /// <summary>미리 불러온 배경 그림 (에셋 저장소). 미리 불러오기 전이거나 없으면 null.</summary>
            public Sprite Background => AddressableAssetStore.Find<Sprite>(backgroundKey);
        }

        public List<VillageBackground> villages = new List<VillageBackground>();

        [Header("보드 가독성 덮개")]
        [Tooltip("배경 위에 덮는 반투명 색 (보드·HUD 가 잘 보이게). 기획서에 값이 없어 UI 연출 값으로 둔다")]
        public Color dimColor = new Color(0f, 0f, 0f, 0.35f);

        /// <summary>어느 마을이든 같은 배경 칸. 없으면 null.</summary>
        public VillageBackground Get(string villageId)
        {
            return villages.Count > 0 ? villages[0] : null;
        }

        /// <summary>배경 그림의 마을 (이 마을 집을 고치면 배경도 고친 모습). 없으면 null.</summary>
        public string BaseVillageId => villages.Count > 0 ? villages[0]?.villageId : null;

        /// <summary>마을 배경 그림. 없으면(미리 불러오기 전 포함) null.</summary>
        public Sprite GetBackground(string villageId) => Get(villageId)?.Background;

        /// <summary>고친 과제에 맞는 마을 배경. 고친 뒤 그림이 없으면 기본 배경 (A27).</summary>
        public Sprite GetBackground(string villageId, ICollection<string> done)
        {
            var v = Get(villageId);
            if (v == null) return null;
            if (done != null && !string.IsNullOrEmpty(v.restoredTaskId) && done.Contains(v.restoredTaskId))
            {
                var restored = AddressableAssetStore.Find<Sprite>(v.restoredKey);
                if (restored != null) return restored;
            }
            return v.Background;
        }

        /// <summary>마을 배경 주소. 없으면 null.</summary>
        public string GetBackgroundKey(string villageId) => Get(villageId)?.backgroundKey;
    }
}
