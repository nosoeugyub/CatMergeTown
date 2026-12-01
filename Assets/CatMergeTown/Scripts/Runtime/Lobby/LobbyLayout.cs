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

        // ───────── 마을 홈 (가십하버 홈처럼: 마을 장면 + 복구 퀘스트 + [머지] 버튼) ─────────

        [Serializable]
        public sealed class HomeTask
        {
            [Tooltip("저장 키 (마을 안에서 유일)")]
            public string taskId;
            [Tooltip("말풍선·확인 창에 보이는 이름")]
            public string title;
            [Tooltip("복구 비용 (골드)")]
            [Min(1)] public int cost = 10;
            [Tooltip("장면 그림 위 위치 (0~1, 왼쪽 아래 0,0)")]
            public Vector2 scenePosition = new Vector2(0.5f, 0.5f);
            [Tooltip("섬 지도 위 위치 (지도 비율, 왼쪽 아래 0,0). 로비 퀘스트 말풍선 자리")]
            public Vector2 mapPosition = new Vector2(-1f, -1f);
        }

        [Serializable]
        public sealed class HomeResident
        {
            public Sprite sprite;
            [Tooltip("장면 그림 위 발 위치 (0~1)")]
            public Vector2 scenePosition;
            [Tooltip("키 = 화면 너비 × 이 값")]
            public float height = 0.22f;
            [Tooltip("좌우로 거니는 폭 (화면 너비 비율)")]
            public float wander = 0.03f;
        }

        [Serializable]
        public sealed class VillageHome
        {
            public string villageId;
            [Tooltip("복구 단계별 장면 그림 (0 = 폐허). 완료한 과제 수에 따라 바뀐다. 한 장만 있으면 그대로 두고 복구한 자리에 표시만 한다")]
            public List<Sprite> stages = new List<Sprite>();
            public List<HomeTask> tasks = new List<HomeTask>();
            public List<HomeResident> residents = new List<HomeResident>();
        }

        [Tooltip("핀을 누르면 그 마을 보드로 들어간다. false = 핀은 이름표만 (로비의 [머지] 버튼으로 들어간다)")]
        public bool pinsEnterVillage = true;

        [Header("마을 홈 (로비 섬 위 복구 퀘스트)")]
        public List<VillageHome> homes = new List<VillageHome>();
        [Tooltip("마을 홈 말풍선·이름판 틀 (ui_panel)")]
        public Sprite panelSprite;
        [Tooltip("마을 홈 [섬 지도] 버튼 틀 (ui_btn_secondary). [머지] 는 buttonSprite")]
        public Sprite secondaryButtonSprite;
        [Tooltip("T-096 섬 홈 [머지] 버튼 자리 (로비 화면 = SafeArea 안 기준 앵커 0~1). 오른쪽 아래")]
        public Vector2 mergeButtonAnchorMin = DefaultMergeButtonAnchorMin;
        public Vector2 mergeButtonAnchorMax = DefaultMergeButtonAnchorMax;
        /// <summary>LobbyLayout 에셋이 없을 때도 쓰는 [머지] 버튼 기본 자리 (SafeArea 안 오른쪽 아래).</summary>
        public static readonly Vector2 DefaultMergeButtonAnchorMin = new Vector2(0.64f, 0.025f);
        public static readonly Vector2 DefaultMergeButtonAnchorMax = new Vector2(0.97f, 0.12f);

        public VillageHome GetHome(string villageId)
        {
            foreach (var h in homes)
                if (h != null && h.villageId == villageId) return h;
            return null;
        }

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
