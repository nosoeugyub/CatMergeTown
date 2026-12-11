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
            [Tooltip("좌우로 거니는 폭 (지도 너비 비율). 0 = 자기 건물 앞에 가만히 서서 숨쉬기만 (12-02 기본)")]
            public float wander = 0f;
            [Tooltip("동작 프레임 (Art/Characters/Anim/Nxx, Tools/Art/animate_2d.py 로 원화를 움직인 것). 있으면 sprite 대신 이걸 돌려 보여 준다")]
            public List<Sprite> frames = new List<Sprite>();
        }

        [Header("섬 주민 (가십하버 홈처럼 섬 위에서 생활하는 모습)")]
        public List<Resident> residents = new List<Resident>();

        [Tooltip("섬 위 캐릭터(나비·주민) 키 = 지도 너비 × 이 값")]
        [Range(0.01f, 0.2f)] public float standeeHeight = 0.05f;

        [Tooltip("12-08 피드백 '지도 주민이 너무 작아 움직이는 게 안 보인다' → 게임적 허용으로 집 크기만큼 키운다 (standeeHeight 에 곱함, 지도 배율 계산에는 쓰지 않음)")]
        [Range(1f, 5f)] public float residentDisplayScale = 3f;

        [Tooltip("12-11 폴리싱 2-1 (가십하버 비교: 캐릭터가 건물보다 너무 크다) → 주민 키에 한 번 더 곱한다. 1 = 12-08 크기")]
        [Range(0.3f, 1.5f)] public float residentSizeFactor = 0.62f;

        [Tooltip("12-11 폴리싱 2-2 원근: 마을 그림 아래쪽(앞) 주민은 1+값/2 배, 위쪽(뒤) 주민은 1-값/2 배")]
        [Range(0f, 0.6f)] public float residentDepthScale = 0.3f;

        [Tooltip("섬 위 나비 동작 프레임 (Art/Characters/Anim/N09). 비어 있으면 guideSprite 한 장")]
        public List<Sprite> guideFrames = new List<Sprite>();
        [Tooltip("동작 프레임 재생 속도 (초당 장 수). 12장 = 1.2초 한 바퀴")]
        [Min(1f)] public float residentFps = 10f;
        [Tooltip("스탠딩 칸(가로 0.85 : 세로 1) 아래에서 발끝까지 비율. 512 정사각 원화(발끝 y=487)를 비율 유지로 넣으면 0.075 + 0.85×25/512 ≈ 0.117")]
        [Range(0f, 0.5f)] public float residentFootFrac = 0.117f;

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
            [Tooltip("사연을 말하는 주민 (residents 의 npcId, 나비 = GUIDE). 비우면 얼굴 없이")]
            public string npcId;
            [Tooltip("말풍선을 누르면 나오는 사연")]
            [TextArea(1, 3)] public string story;
            [Tooltip("고친 뒤 주민의 한마디")]
            [TextArea(1, 2)] public string thanks;
            [Tooltip("장면 그림 위 위치 (0~1, 왼쪽 아래 0,0)")]
            public Vector2 scenePosition = new Vector2(0.5f, 0.5f);
            [Tooltip("섬 지도 위 위치 (지도 비율, 왼쪽 아래 0,0). 로비 퀘스트 말풍선 자리")]
            public Vector2 mapPosition = new Vector2(-1f, -1f);
            [Tooltip("스페셜 가구·특이 건물 (난이도 매우 어려움, 비싸다). 고치면 랜덤 증강 3택1 이 뜬다 (12-03, villages.csv special:n)")]
            public bool special;
            [Tooltip("먼저 고쳐야 하는 과제 (homes.csv requires). 모두 고쳐야 말풍선이 뜬다 — A 를 고치면 B·C 가 열리는 노드 구조 (12-04)")]
            public List<string> requires = new List<string>();
            [Tooltip("해금 건물 (homes.csv role unlock, 마을에서 가장 비싼 건물). 고치면 마을 완료 → 다음 마을 해금 (12-04, 복구율 대신)")]
            public bool unlockNext;

            /// <summary>말풍선·사연 창 제목 (증강 건물 = 금색 "스페셜", 해금 건물 = 하늘색 "다음 마을").</summary>
            public string DisplayTitle => unlockNext ? "<color=#8FE3FF>다음 마을</color> " + title
                : special ? "<color=#FFD54A>스페셜</color> " + title : title;
        }

        [Serializable]
        public sealed class HomeResident
        {
            public Sprite sprite;
            [Tooltip("장면 그림 위 발 위치 (0~1)")]
            public Vector2 scenePosition;
            [Tooltip("키 = 화면 너비 × 이 값")]
            public float height = 0.22f;
            [Tooltip("좌우로 거니는 폭 (화면 너비 비율). 0 = 제자리 (12-02 기본)")]
            public float wander = 0f;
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

        /// <summary>
        /// 섬 지도 위 마을 손그림 (12-02 피드백: 마을이 캐릭터 손그림 퀄리티를 따라가게).
        /// 지도 렌더(island_crayon.py)는 이 마을 자리를 비워 두고, 여기 그림(Art/Restore 디오라마)을 복구 단계별로 얹는다.
        /// </summary>
        [Serializable]
        public sealed class VillageArt
        {
            public string villageId;
            [Tooltip("복구 단계별 그림 (0 = 폐허 … 마지막 = 복구 완료)")]
            public List<Sprite> stages = new List<Sprite>();
            [Tooltip("그림 중심 (지도 비율, 왼쪽 아래 0,0)")]
            public Vector2 mapPosition = new Vector2(0.5f, 0.5f);
            [Tooltip("그림 너비 = 지도 너비 × 이 값")]
            [Range(0.01f, 0.3f)] public float width = 0.095f;
            [Tooltip("그림 높이 / 너비 (1 = 정사각)")]
            [Min(0.1f)] public float aspect = 1f;
            [Tooltip("가십하버식 복구 오브젝트: 과제를 끝내면 그 자리 그림만 파손 → 복구로 바뀐다 (배경 = stages[0])")]
            public List<VillageObjectArt> objects = new List<VillageObjectArt>();

            /// <summary>그림 안 좌표(0~1, 왼쪽 아래 0,0) → 지도 좌표.</summary>
            public Vector2 ArtToMap(Vector2 uv) =>
                mapPosition + new Vector2((uv.x - 0.5f) * width, (uv.y - 0.5f) * width * aspect);
        }

        /// <summary>마을 그림 위에 겹치는 복구 오브젝트 하나 (village01_iso.py 가 같은 카메라로 따로 렌더한 스프라이트).</summary>
        [Serializable]
        public sealed class VillageObjectArt
        {
            [Tooltip("VillageHome.tasks 의 taskId")]
            public string taskId;
            public Sprite broken;
            public Sprite repaired;
            [Tooltip("배경 그림 안 자리 (0~1, 왼쪽 아래 0,0)")]
            public Rect rect = new Rect(0f, 0f, 1f, 1f);
        }

        [Header("섬 위 마을 손그림")]
        public List<VillageArt> villageArts = new List<VillageArt>();

        public VillageArt GetVillageArt(string villageId)
        {
            foreach (var a in villageArts)
                if (a != null && a.villageId == villageId) return a;
            return null;
        }

        /// <summary>복구 단계 그림 번호: 과제가 있으면 완료 수(0 → 폐허, 일부 → 중간, 전부 → 완료), 없으면 마을 완료 여부.</summary>
        public static int StageIndex(int stageCount, int tasksDone, int tasksTotal, bool villageCompleted)
        {
            if (stageCount <= 1) return 0;
            int last = stageCount - 1;
            if (tasksTotal <= 0) return villageCompleted ? last : 0;
            if (tasksDone <= 0) return 0;
            if (tasksDone >= tasksTotal) return last;
            return Mathf.Clamp(1 + (tasksDone - 1) * (last - 1) / Mathf.Max(1, tasksTotal - 1), 1, last - 1);
        }

        [Tooltip("한 마을에서 한 번에 보여 주는 일반 복구 말풍선 수 (끝내면 다음 과제가 뜬다). 스페셜은 이 수와 상관없이 늘 보인다")]
        [Min(1)] public int maxQuestBubbles = 3;

        [Header("복구 연출 그림 (Addressables 미리 불러오기 목록에 없어 직접 연결한다)")]
        public Sprite fxPoof;
        public Sprite fxSparkle;
        public Sprite fxStar;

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
        public static readonly Vector2 DefaultMergeButtonAnchorMin = new Vector2(0.75f, 0.03f); // 가십하버처럼 작게 (12-02 피드백: 너무 큼)
        public static readonly Vector2 DefaultMergeButtonAnchorMax = new Vector2(0.96f, 0.09f);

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
