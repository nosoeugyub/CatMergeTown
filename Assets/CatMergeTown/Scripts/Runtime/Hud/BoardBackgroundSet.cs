using System;
using System.Collections.Generic;
using CatMergeTown.AssetLoading;
using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 마을 ID → 머지 보드 화면 배경 그림 (T-067). 마을마다 다른 배경이 나온다 (공용 1장 아님).
    /// 지금은 Art/Restore 의 마을 대표 장소 그림을 쓰고, 보드 전용 배경(N5)이 나오면 이 에셋의 칸만 바꾼다.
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

            /// <summary>미리 불러온 배경 그림 (에셋 저장소). 미리 불러오기 전이거나 없으면 null.</summary>
            public Sprite Background => AddressableAssetStore.Find<Sprite>(backgroundKey);
        }

        public List<VillageBackground> villages = new List<VillageBackground>();

        [Header("보드 가독성 덮개")]
        [Tooltip("배경 위에 덮는 반투명 색 (보드·HUD 가 잘 보이게). 기획서에 값이 없어 UI 연출 값으로 둔다")]
        public Color dimColor = new Color(0f, 0f, 0f, 0.35f);

        public VillageBackground Get(string villageId)
        {
            foreach (var v in villages)
                if (v != null && v.villageId == villageId) return v;
            return null;
        }

        /// <summary>마을 배경 그림. 없으면(미리 불러오기 전 포함) null.</summary>
        public Sprite GetBackground(string villageId) => Get(villageId)?.Background;

        /// <summary>마을 배경 주소. 없으면 null.</summary>
        public string GetBackgroundKey(string villageId) => Get(villageId)?.backgroundKey;
    }
}
