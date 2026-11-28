using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Restore
{
    /// <summary>
    /// 마을별 대표 장소 복구 그림 (M6, 레벨 §4). stageLayers[i] = restore_stages 의 i 번째 단계 (0 = 복구 전, 1 = 중간, 2 = 복구 후).
    /// background 는 단계와 상관없이 깔리는 배경 1장 (아트가 단계별 통짜 그림이면 비워 둔다).
    /// 에셋: Assets/CatMergeTown/Data/RestoreArtSet.asset (메뉴 CatMergeTown/Setup/Add Restore Area To Main Scene 이 만든다).
    /// </summary>
    [CreateAssetMenu(fileName = "RestoreArtSet", menuName = "CatMergeTown/Restore Art Set")]
    public class RestoreArtSet : ScriptableObject
    {
        [Serializable]
        public class VillageArt
        {
            public string villageId;
            public Sprite background;
            public List<Sprite> stageLayers = new List<Sprite>();
        }

        public List<VillageArt> villages = new List<VillageArt>();

        public VillageArt Get(string villageId)
        {
            foreach (var v in villages)
                if (v != null && v.villageId == villageId) return v;
            return null;
        }

        /// <summary>단계 그림. 없으면 그 아래 단계 중 가장 가까운 그림 (없으면 null).</summary>
        public Sprite GetStageLayer(string villageId, int stage)
        {
            var v = Get(villageId);
            if (v == null || v.stageLayers.Count == 0) return null;
            for (int i = Mathf.Min(stage, v.stageLayers.Count - 1); i >= 0; i--)
                if (v.stageLayers[i] != null) return v.stageLayers[i];
            return null;
        }
    }
}
