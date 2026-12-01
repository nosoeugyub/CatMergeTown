using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 타이틀·로비 화면 그림과 지도 배치 (T-021). 게임 수치가 아니라 화면 배치 값이다.
    /// 로비 카메라 시간·스킵 여부는 GameConfig(lobbyCameraSec·lobbyCameraSkippable) 에서 읽는다.
    /// 에셋: Data/LobbyLayout.asset — 메뉴 CatMergeTown/Setup/Add Title And Lobby To Main Scene 이 만들고 그림을 연결한다.
    /// </summary>
    [CreateAssetMenu(menuName = "CatMergeTown/Lobby Layout", fileName = "LobbyLayout")]
    public sealed class LobbyLayout : ScriptableObject
    {
        [Serializable]
        public sealed class VillagePin
        {
            [Tooltip("villages.csv village_id")]
            public string villageId;

            [Tooltip("지도 그림 안 핀 끝 위치 (0~1, 왼쪽 아래 = 0,0)")]
            public Vector2 mapPosition;
        }

        [Header("로비 지도 (T-037)")]
        public Sprite mapSprite;
        public Sprite pinOpen;
        public Sprite pinCompleted;
        public Sprite pinLocked;

        [Tooltip("지도 확대 배율: 지도 그림 너비 = 화면 너비 × 이 값")]
        [Min(1f)] public float mapZoom = 2f;

        [Tooltip("핀 크기 (캔버스 기준 px)")]
        public Vector2 pinSize = new Vector2(160f, 160f);

        [Tooltip("지도 뒤 배경색 (지도 그림 밖)")]
        public Color backgroundColor = new Color(0.98f, 0.94f, 0.82f);

        public List<VillagePin> pins = new List<VillagePin>();

        [Header("로비 안내 동료 (콘텐츠 §2-2 N09 나비)")]
        public Sprite guideSprite;
        public string guideName = "나비";

        [Tooltip("나비가 섬 위에 서 있는 자리 (지도 비율, 발 위치). x < 0 이면 예전처럼 화면 왼쪽 아래 고정")]
        public Vector2 guideMapPosition = new Vector2(-1f, -1f);

        [Serializable]
        public sealed class Resident
        {
            [Tooltip("npcs.csv npc_id (N01 …)")]
            public string npcId;
            [Tooltip("주민 그림 (Art/Characters, 씬·데이터가 직접 참조하는 캐릭터 그룹)")]
            public Sprite sprite;
            [Tooltip("이 주민이 사는 마을. 그 마을이 잠겨 있으면 보이지 않는다")]
            public string villageId;
            [Tooltip("섬 위 발 위치 (지도 비율, 왼쪽 아래 0,0)")]
            public Vector2 mapPosition;
            [Tooltip("좌우로 거니는 폭 (지도 너비 비율). 0 이면 제자리에서 숨쉬기만")]
            public float wander = 0.006f;
        }

        [Header("섬 주민 (가십하버 홈처럼 섬 위에서 생활하는 모습)")]
        public List<Resident> residents = new List<Resident>();

        [Tooltip("섬 위 캐릭터(나비·주민) 키 = 지도 너비 × 이 값")]
        [Range(0.01f, 0.2f)] public float standeeHeight = 0.05f;

        [Header("문구")]
        [Tooltip("모든 마을을 완료했을 때 (볼륨 §3 최종 콘텐츠)")]
        public string comingSoonText = "다음 마을 준비 중";

        [Header("타이틀")]
        public Sprite titleBackground;
        public string titleText = "CatMergeTown";
        [Tooltip("타이틀 화면 안내 문구 (T-066: [시작] 버튼 대신 화면 아무 곳 터치)")]
        public string tapToStartText = "화면을 터치하여 시작";
        public Sprite buttonSprite;

        public VillagePin GetPin(string villageId)
        {
            foreach (var p in pins)
                if (p != null && p.villageId == villageId) return p;
            return null;
        }

        public bool TryGetPosition(string villageId, out Vector2 position)
        {
            var pin = GetPin(villageId);
            position = pin != null ? pin.mapPosition : new Vector2(0.5f, 0.5f);
            return pin != null;
        }
    }
}
