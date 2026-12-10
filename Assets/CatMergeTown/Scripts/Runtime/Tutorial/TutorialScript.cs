using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Tutorial
{
    /// <summary>
    /// 마을 1 튜토리얼과 입장 안내 문구·대상 (T-025, 레벨 §5 튜토리얼 / 안내).
    /// 1 주문 1 안내 → 2 밀 바구니 탭(에너지 1 사용 안내) → 3 밀 머지 → 4 납품 버튼 강조 → 5 복구율 연출 → 6 첫 증강 화면 문구.
    /// 레벨 §5 에 문구가 정해진 줄: 1단계("밀가루를 만들어 주세요"), 5단계(첫 증강 화면), 마을 2 입장 안내.
    /// 나머지 단계 안내 문구는 §5 의 설명을 짧게 옮긴 임시 문구다 (기획 확정 시 에셋에서 바꾼다).
    /// 에셋: Data/TutorialScript.asset — 메뉴 CatMergeTown/Setup/Add Tutorial To Main Scene 이 만든다.
    /// 에셋이 없으면 DefaultInstance 의 기본값을 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "CatMergeTown/Tutorial Script", fileName = "TutorialScript")]
    public sealed class TutorialScript : ScriptableObject
    {
        [Serializable]
        public sealed class VillageHint
        {
            public string villageId;

            [TextArea(2, 3)] public string text;
        }

        [Header("대상 (레벨 §2 챕터 1·§5)")]
        [Tooltip("튜토리얼을 진행하는 마을 (마을 1)")]
        public string villageId = "V01";

        [Tooltip("튜토리얼 주문 번호 (마을 1 주문 1: 밀가루 ×1)")]
        public int orderNo = 1;

        [Tooltip("손가락이 가리킬 생산기 (밀 바구니)")]
        public string generatorId = "wheat_basket";

        [Header("단계 문구 (레벨 §5)")]
        [Tooltip("1단계 말하는 사람. 비우면 주문 주민 이름 (대사 표)")]
        public string orderIntroSpeaker = "";

        [Tooltip("1단계: 주문 1이 뜬다 (레벨 §5 문구)")]
        [TextArea(1, 3)] public string orderIntroText = "밀가루를 만들어 주세요";

        [Tooltip("2단계: 밀 바구니 탭 (에너지 1 사용 안내) — 임시 문구. {0} = 탭 1번에 쓰는 에너지")]
        [TextArea(1, 3)] public string tapGeneratorText = "밀 바구니를 눌러 밀을 만들어요.\n한 번 누를 때 에너지 {0}을 써요.";

        [Tooltip("2단계 앞 (12-10 가십하버식): 밀 바구니 조각 2개를 겹쳐 조립 — 임시 문구")]
        [TextArea(1, 3)] public string assembleText = "조각 2개를 겹쳐서 밀 바구니를 만들어요.";

        [Tooltip("3단계: 밀 2개를 겹친다 — 임시 문구")]
        [TextArea(1, 3)] public string mergeText = "밀 2개를 겹쳐서 밀가루를 만들어요.";

        [Tooltip("4단계: 납품 버튼 강조 — 임시 문구")]
        [TextArea(1, 3)] public string deliverText = "손님 아래 ✓ 버튼을 눌러 전해 줘요.";

        [Tooltip("4단계 뒤 복구 연출 — 임시 문구. {0} = 복구율(%)")]
        [TextArea(1, 3)] public string restoreText = "골드 +{0}! 골드를 모아 [홈]에서 마을을 고쳐요.";

        [Tooltip("5단계: 첫 증강 화면 안내 (레벨 §5 문구)")]
        [TextArea(1, 3)] public string augmentIntroText = "행운 카드 하나를 골라 보세요! 고른 카드는 계속 가지고 다녀요.";

        [Tooltip("5단계: 리롤 버튼 설명 1줄 — 임시 문구. {0} = 마을당 리롤 횟수 (GameConfig.rerollPerVillage)")]
        [TextArea(1, 2)] public string rerollHelpText = "리롤: 후보 카드를 모두 다시 뽑아요 (마을마다 {0}회).";

        [Serializable]
        public sealed class IslandLine
        {
            [Tooltip("말하는 사람 이름 (이름표)")]
            public string speaker;

            [TextArea(1, 3)] public string text;
        }

        [Header("섬 홈 튜토리얼 (T-097, first_flow_island_home.md §1) — 임시 문구")]
        [Tooltip("섬 홈에 처음 들어와 첫 마을 집터를 비출 때 대사 (터치로 넘김, 2~4줄)")]
        public List<IslandLine> islandLines = new List<IslandLine>();

        [Tooltip("[머지] 안내 대사 말하는 사람")]
        public string islandMergeSpeaker = "나비";

        [Tooltip("[머지] 안내 대사 1줄 (화면이 어두워지고 손가락이 [머지] 를 가리킬 때)")]
        [TextArea(1, 2)] public string islandMergeText = "오른쪽 아래 [머지]를 눌러 복구할 재료를 만들러 가자!";

        public static List<IslandLine> DefaultIslandLines() => new List<IslandLine>
        {
            new IslandLine { speaker = "나비", text = "여기가 우리가 지낼 섬이야. 저기 무너진 집터 보이지?" },
            new IslandLine { speaker = "모카", text = "태풍에 다 무너졌구나. 내가 다시 고쳐 볼게!" },
        };

        public int IslandLineCount => islandLines != null ? islandLines.Count : 0;

        public IslandLine GetIslandLine(int index) =>
            islandLines != null && index >= 0 && index < islandLines.Count ? islandLines[index] : null;

        public IslandLine IslandMergeLine => new IslandLine { speaker = islandMergeSpeaker, text = islandMergeText };

        [Header("입장 증강 안내 (레벨 §5: 마을 2 입장 시 1줄)")]
        public List<VillageHint> entryHints = new List<VillageHint>();

        [Header("연출")]
        [Tooltip("안내 문구 글자가 나오는 속도 (초당 글자 수). 0 이면 바로 전부 보인다. " +
                 "T-098: 안내 상자를 누르는 단계(주문 소개·복구율)는 시간으로 넘어가지 않고 터치로만 넘어간다")]
        [Min(0f)] public float charsPerSecond = 30f;

        [Tooltip("선택: 손가락 그림. 비우면 ▼ 표시")]
        public Sprite fingerSprite;

        [Tooltip("선택: 안내 상자 그림 (T-039 ui_panel)")]
        public Sprite boxSprite;

        public Color highlightColor = new Color(1f, 0.85f, 0.2f, 1f);

        [Header("안내 상자 배치 (T-090 위치 · T-049 안전 영역 비율 — UI 배치 값)")]
        [Tooltip("안내 상자 가로 범위 (안전 영역 너비 비율, x = 왼쪽, y = 오른쪽)")]
        public Vector2 boxX = new Vector2(0.06f, 0.94f);

        [Tooltip("안내 상자 높이 (안전 영역 높이 비율)")]
        [Range(0.05f, 0.3f)] public float boxHeight = 0.1f;

        [Tooltip("보드 단계(생산기·머지·납품) 안내 상자 아래쪽 위치: 보드 맨 아래(하단 바 바로 위) (T-090)")]
        [Range(0f, 1f)] public float boxBottomY = 0.10f;

        [Tooltip("주문 소개 단계, 또는 강조 칸이 보드 맨 아래에 있을 때 안내 상자 아래쪽 위치: 주문 카드 바로 아래 (T-090)")]
        [Range(0f, 1f)] public float boxUnderOrdersY = 0.44f;

        [Tooltip("복구율 단계 안내 상자 아래쪽 위치: 위쪽 대표 장소 아래 (T-090)")]
        [Range(0f, 1f)] public float boxRestoreY = 0.58f;

        [Tooltip("강조 칸 아래쪽이 (보드 맨 아래 상자 위 + 이 여유) 보다 낮으면 상자를 주문 카드 아래로 옮긴다 (T-090)")]
        [Range(0f, 0.1f)] public float boxBottomClearance = 0.01f;

        public static List<VillageHint> DefaultEntryHints() => new List<VillageHint>
        {
            new VillageHint { villageId = "V02", text = "행운 카드는 3칸까지 장착해요. 칸이 차면 바꿔 끼울 수 있어요." },
        };

        private void OnEnable()
        {
            if (entryHints == null || entryHints.Count == 0) entryHints = DefaultEntryHints();
            if (islandLines == null || islandLines.Count == 0) islandLines = DefaultIslandLines();
        }

        public void Reset()
        {
            entryHints = DefaultEntryHints();
            islandLines = DefaultIslandLines();
        }

        /// <summary>입장 증강 화면 안내 1줄 (없으면 null).</summary>
        public string GetEntryHint(string village)
        {
            if (entryHints == null || string.IsNullOrEmpty(village)) return null;
            foreach (var h in entryHints)
                if (h != null && h.villageId == village && !string.IsNullOrEmpty(h.text))
                    return h.text;
            return null;
        }

        /// <summary>첫 증강 화면 안내 (12-08 피드백: 리롤 설명은 뺐다 — 첫 화면에서는 리롤 버튼도 숨긴다).</summary>
        public string FormatAugmentIntro(int rerollPerVillage) => augmentIntroText;

        public string FormatTapGenerator(int energyPerTap) => SafeFormat(tapGeneratorText, energyPerTap);

        public string FormatRestore(int gold) => SafeFormat(restoreText, gold);

        private static string SafeFormat(string format, int value)
        {
            if (string.IsNullOrEmpty(format)) return "";
            try
            {
                return string.Format(format, value);
            }
            catch (FormatException)
            {
                return format;
            }
        }

        private static TutorialScript _default;

        /// <summary>에셋이 연결되지 않았을 때 쓰는 기본값 (메모리 인스턴스).</summary>
        public static TutorialScript DefaultInstance
        {
            get
            {
                if (_default == null)
                {
                    _default = CreateInstance<TutorialScript>();
                    _default.hideFlags = HideFlags.HideAndDontSave;
                }
                return _default;
            }
        }
    }
}
