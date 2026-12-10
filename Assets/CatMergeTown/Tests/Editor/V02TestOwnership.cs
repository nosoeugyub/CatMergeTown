using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CatMergeTown.Tests
{
    /// <summary>0.2V 통합 점검(T-077) 영역. 기기 점검표 §3 의 6개 영역 + 그 밖(게임 시스템).</summary>
    public enum V02Area
    {
        시작시퀀스,
        폰트,
        앵커링,
        스프라이트,
        배경,
        사운드,
        게임시스템,
    }

    /// <summary>
    /// T-077: EditMode 테스트 클래스마다 "어느 0.2V 영역인지"와 "실패하면 원인 작업 ID" 를 적어 둔 표.
    /// 테스트가 실패하면 V02CheckRecorder 가 이 표로 원인 작업 ID 를 붙여 기록한다.
    /// 새 테스트 클래스를 만들면 여기에 한 줄 추가한다 (V02IntegrationCheckTests 가 빠진 클래스를 잡는다).
    /// </summary>
    public static class V02TestOwnership
    {
        public readonly struct Owner
        {
            public readonly V02Area Area;
            public readonly string TaskIds;
            public Owner(V02Area area, string taskIds) { Area = area; TaskIds = taskIds; }
        }

        public static readonly IReadOnlyDictionary<string, Owner> ByClass = new Dictionary<string, Owner>
        {
            // ── 시작 시퀀스: 로딩 → 검증 → 터치 시작
            ["StartupSequenceTests"] = new Owner(V02Area.시작시퀀스, "T-065"),
            ["LoadingSceneTests"] = new Owner(V02Area.시작시퀀스, "T-064"),
            ["TapToStartTests"] = new Owner(V02Area.시작시퀀스, "T-066·T-094"),
            ["LoadingTouchToStartTests"] = new Owner(V02Area.시작시퀀스, "T-094"),

            // ── 폰트: 한글 TMP 폰트 · 글자 넘침
            ["KoreanFontTests"] = new Owner(V02Area.폰트, "T-051"),
            ["TextOverflowTests"] = new Owner(V02Area.폰트, "T-052"),

            // ── 앵커링: 세로 기준 · 세이프에어리어 · 16:9~20:9
            ["SafeAreaTests"] = new Owner(V02Area.앵커링, "T-001·T-047"),
            ["PortraitScreenStandardTests"] = new Owner(V02Area.앵커링, "T-047"),
            ["BoardScreenAspectLayoutTests"] = new Owner(V02Area.앵커링, "T-048"),
            ["ScreenAnchoringTests"] = new Owner(V02Area.앵커링, "T-049"),

            // ── 스프라이트: 규격 · 임포트 · Image 설정 · 아이콘 연결
            ["ResourceSpecTests"] = new Owner(V02Area.스프라이트, "T-069·T-070·T-071"),
            ["SpriteImportSpecTests"] = new Owner(V02Area.스프라이트, "T-072"),
            ["ImageSettingsTests"] = new Owner(V02Area.스프라이트, "T-073"),
            ["IconServiceTests"] = new Owner(V02Area.스프라이트, "T-045"),
            ["AddressablesSetupTests"] = new Owner(V02Area.스프라이트, "T-053"),
            ["AddressableAssetStoreTests"] = new Owner(V02Area.스프라이트, "T-054"),

            // ── 배경: 보드 배경
            ["BoardBackgroundTests"] = new Owner(V02Area.배경, "T-067·T-068"),

            // ── 사운드: 연결 · 안드로이드 무음 점검 · 연출 SFX
            ["SoundConnectionTests"] = new Owner(V02Area.사운드, "T-046"),
            ["AndroidAudioImportTests"] = new Owner(V02Area.사운드, "T-074"),
            ["AndroidAudioRuntimeTests"] = new Owner(V02Area.사운드, "T-075"),
            ["AudioFxTests"] = new Owner(V02Area.사운드, "T-026·T-046"),

            // ── 그 밖: 게임 시스템·화면 (0.2V 6개 영역 밖)
            ["IsolationTests"] = new Owner(V02Area.게임시스템, "T-001"),
            ["MainSceneTests"] = new Owner(V02Area.게임시스템, "T-001"),
            ["DataTableTests"] = new Owner(V02Area.게임시스템, "T-002"),
            ["LevelDataTests"] = new Owner(V02Area.게임시스템, "T-003"),
            ["GameTimeServiceTests"] = new Owner(V02Area.게임시스템, "T-004"),
            ["BoardTests"] = new Owner(V02Area.게임시스템, "T-005"),
            ["BoardLockTests"] = new Owner(V02Area.게임시스템, "T-112"),
            ["SingleBoardTests"] = new Owner(V02Area.게임시스템, "T-121"),
            ["RandomOrderTests"] = new Owner(V02Area.게임시스템, "T-122"),
            ["MergeTests"] = new Owner(V02Area.게임시스템, "T-006"),
            ["EnergyServiceTests"] = new Owner(V02Area.게임시스템, "T-007"),
            ["GeneratorServiceTests"] = new Owner(V02Area.게임시스템, "T-008"),
            ["OrderTests"] = new Owner(V02Area.게임시스템, "T-009"),
            ["RestoreTests"] = new Owner(V02Area.게임시스템, "T-010"),
            ["InventoryTests"] = new Owner(V02Area.게임시스템, "T-011"),
            ["AugmentTests"] = new Owner(V02Area.게임시스템, "T-012"),
            ["EfficiencyAugmentTests"] = new Owner(V02Area.게임시스템, "T-013"),
            ["AugmentDrawTests"] = new Owner(V02Area.게임시스템, "T-014"),
            ["AugmentTriggerTests"] = new Owner(V02Area.게임시스템, "T-015"),
            ["SpecialRepairTimingTests"] = new Owner(V02Area.게임시스템, "T-015"),
            ["LevelExtrasTests"] = new Owner(V02Area.게임시스템, "T-003"),
            ["LevelExtrasServiceTests"] = new Owner(V02Area.게임시스템, "T-003"),
            ["BoardTouchTests"] = new Owner(V02Area.게임시스템, "T-003"),
            ["LevelExtrasViewTests"] = new Owner(V02Area.게임시스템, "T-003"),
            ["AugmentScreenTests"] = new Owner(V02Area.게임시스템, "T-016"),
            ["AdTests"] = new Owner(V02Area.게임시스템, "T-017"),
            ["VillageCompletionTests"] = new Owner(V02Area.게임시스템, "T-018"),
            ["SaveTests"] = new Owner(V02Area.게임시스템, "T-019"),
            ["AuthServiceTests"] = new Owner(V02Area.게임시스템, "T-056"),
            ["GoogleAuthProviderTests"] = new Owner(V02Area.게임시스템, "T-057"),
            ["AppleAuthProviderTests"] = new Owner(V02Area.게임시스템, "T-058"),
            ["BoardScreenHudTests"] = new Owner(V02Area.게임시스템, "T-020·T-088"),
            ["LobbyTests"] = new Owner(V02Area.게임시스템, "T-021·T-089"),
            ["VillageCompleteScreenTests"] = new Owner(V02Area.게임시스템, "T-022"),
            ["OpeningTests"] = new Owner(V02Area.게임시스템, "T-023"),
            ["UiFxTests"] = new Owner(V02Area.스프라이트, "T-087"), // 12-03 UIEffect·UIParticle 연출 (T-087 손맛 후속)
            ["OrderDialogueTests"] = new Owner(V02Area.게임시스템, "T-024"),
            ["TutorialTests"] = new Owner(V02Area.게임시스템, "T-025·T-090·T-098"),
            ["DialogueTouchAdvanceTests"] = new Owner(V02Area.게임시스템, "T-098"),
            ["PlaytestLogTests"] = new Owner(V02Area.게임시스템, "T-027"),
            ["AcceptancePlaythroughTests"] = new Owner(V02Area.게임시스템, "T-028"),
            ["OpeningScriptTests"] = new Owner(V02Area.게임시스템, "T-081"),
            ["OpeningTimelineTests"] = new Owner(V02Area.게임시스템, "T-082"),
            ["OpeningRainLightningTests"] = new Owner(V02Area.게임시스템, "T-083"),
            ["OpeningBoardHandoffTests"] = new Owner(V02Area.게임시스템, "T-084·T-085·T-086·T-094·T-099"),
            ["OpeningCharacterAnimationTests"] = new Owner(V02Area.게임시스템, "T-062"),
            ["HalfBodyPortraitTests"] = new Owner(V02Area.게임시스템, "T-093"),
            ["V02IntegrationCheckTests"] = new Owner(V02Area.게임시스템, "T-077"),
            ["GeneratorHousingTests"] = new Owner(V02Area.게임시스템, "T-018"),
            ["DailyRewardTests"] = new Owner(V02Area.게임시스템, "T-109"),
            ["ShopTests"] = new Owner(V02Area.게임시스템, "T-123"),
            ["DraftVillageV03Tests"] = new Owner(V02Area.게임시스템, "T-124"),
            ["GeneratorUpgradeTests"] = new Owner(V02Area.게임시스템, "T-125"),
            ["TreasureChestTests"] = new Owner(V02Area.게임시스템, "T-126"),
            ["DraftVillageV04Tests"] = new Owner(V02Area.게임시스템, "T-127"),
            ["DraftVillageV05Tests"] = new Owner(V02Area.게임시스템, "T-128"),
            ["DraftVillageV06Tests"] = new Owner(V02Area.게임시스템, "T-129"),
            ["DraftVillageV07Tests"] = new Owner(V02Area.게임시스템, "T-130"),
            ["CrossMergeTests"] = new Owner(V02Area.게임시스템, "T-131"),
            ["DraftVillageV08Tests"] = new Owner(V02Area.게임시스템, "T-132"),
            ["DraftVillageV09Tests"] = new Owner(V02Area.게임시스템, "T-133"),
            ["ThickFogTests"] = new Owner(V02Area.게임시스템, "T-134"),
            ["PreviewFogTests"] = new Owner(V02Area.게임시스템, "T-137"), // 12-10 남은작업 4-8 다음 마을 체인 예고
            ["FeatureTableTests"] = new Owner(V02Area.게임시스템, "T-137"), // 12-10 남은작업 3-2 기능 해금 표
            ["BoardRewardsTests"] = new Owner(V02Area.게임시스템, "T-137"), // 12-10 빈 안개 없음: 묶인 재료·코인·에너지 조각
            ["DraftVillageV10Tests"] = new Owner(V02Area.게임시스템, "T-135"),
            ["AugmentOffTests"] = new Owner(V02Area.게임시스템, "T-136"),
            ["BoardZoneTests"] = new Owner(V02Area.게임시스템, "T-137"),
            ["FogItemTests"] = new Owner(V02Area.게임시스템, "T-137"), // 12-10 안개 칸 속 아이템 (가십하버 시작보드 비교)
            ["GossipHarborOpeningTests"] = new Owner(V02Area.게임시스템, "T-137"), // 12-10 가십하버식 초반 (꽉 찬 보드·조각 조립·손님 칸 1→2→3)
            ["StartBoardVariantTests"] = new Owner(V02Area.게임시스템, "T-137"), // 12-10 시작보드 실험 (측정용)
            ["SessionPacingTests"] = new Owner(V02Area.게임시스템, "T-137"), // 12-10 접속 세션 측정 (측정용)
        };

        /// <summary>표에 없는 클래스면 원인 "미지정".</summary>
        public static Owner Of(string className) =>
            className != null && ByClass.TryGetValue(className, out var o) ? o : new Owner(V02Area.게임시스템, "미지정");

        private static readonly HashSet<string> TestAttributeNames = new HashSet<string>
        {
            "TestAttribute", "TestCaseAttribute", "TestCaseSourceAttribute", "UnityTestAttribute",
        };

        /// <summary>이 테스트 어셈블리의 테스트 클래스 이름 전부 (테스트 메서드가 1개 이상).</summary>
        public static IEnumerable<string> AllFixtureNames() =>
            typeof(V02TestOwnership).Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.Namespace == "CatMergeTown.Tests")
                .Where(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .Any(m => m.GetCustomAttributes(true).Any(a => TestAttributeNames.Contains(a.GetType().Name))))
                .Select(t => t.Name)
                .Distinct()
                .OrderBy(n => n, StringComparer.Ordinal);

        public static string AreaTitle(V02Area a) => a switch
        {
            V02Area.시작시퀀스 => "시작 시퀀스",
            V02Area.게임시스템 => "그 밖 (게임 시스템·화면)",
            _ => a.ToString(),
        };
    }
}
