using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 화면 (T-023, 콘텐츠 §2-3·§2-5, 컨셉 §4 최초 진입 "시작 화면 → 주인공과 첫 마을 상황 소개").
    /// - 첫 실행(OpeningRules.ShouldAutoPlay)이면 타이틀 화면 터치(T-066: 시작 버튼 없음) 다음에 재생한다. 재생을 시작할 때 저장본에 "봤음" 을 기록한다.
    /// - T-095 시작 흐름(RunStartFlow, StartFlowRules): 터치 시작 → 첫 실행이면 인트로 → 로비, 이미 봤으면 인트로 없이 로비.
    ///   오프닝이 끝나거나 SKIP 하면 로비(LobbyScreenView.ShowOnStart)를 연다. 마을 1 보드는 GameSaveBootstrap 이 뒤에 열어 두고,
    ///   로비에서 마을 1 핀을 누르면 그 보드로 들어간다. 로비가 연결돼 있지 않으면 예전처럼 마을 1 보드가 보인다.
    /// - 장면마다 컷 그림이 있으면 그림을, 없으면 텍스트(배경색 + 글 + 선택 스탠딩)를 보여 준다 (볼륨 §5 컷 라인 1).
    /// - T-082: 컷마다 duration 만큼 자동 재생하고, 줌(zoomFrom→zoomTo)·흔들림(shake)·전환(Fade = 검은 화면에서 페이드인,
    ///   Dissolve = 앞 컷과 겹쳐 바뀜)·대사 줄 넘김·줄마다 표정을 OpeningTimeline 값대로 매 프레임 그린다.
    /// - T-083: rain 컷에서만 비 파티클(OpeningRainEffect)을 켜고, 번개 시각(lightningTimes)에 흰 화면을 짧게 번쩍인다.
    ///   번개마다 천둥 효과음 자리(OpeningScript.thunderClip, 비면 소리 없이 넘어감). 둘 다 대사 상자 아래에 그린다.
    /// - 화면 탭으로 넘기기는 OpeningScript.Playback.tapAdvances 가 켜져 있을 때만 (결정 전 기본: 자동 재생만). [스킵] = 즉시 끝.
    /// - T-085: [스킵] 버튼은 0초부터(openingSkippable 일 때) 세이프에어리어(SafeAreaFitter) 안 오른쪽 위(앵커 1,1)에 ui_btn_secondary(Sliced)로 그린다.
    ///   누르면 남은 컷을 건너뛰고 끝까지 봤을 때와 같은 종료 경로(OnPlayerFinished → 로비, T-095)를 탄다.
    /// - T-084: useBoardBackground 컷(⑤)은 오프닝이 이어지는 보드 마을의 배경(BoardBackgroundSet, 보드 화면과 같은 에셋)을
    ///   보드 화면과 같은 방식(AspectRatioFitter Envelope + 덮개 색)으로 그린다. revealBoard 시각부터 오프닝 화면이 투명해져
    ///   같은 배경 위에 보드 화면(첫 생산기)이 드러나고, sparkle 시각에 첫 생산기(가장 먼저 놓인 생산기 조각) 자리에서
    ///   fx_sparkle 을 재생한 뒤 닫힌다.
    ///   T-095: 로비가 연결돼 있으면 드러나는 아래 화면이 로비 지도다 (드러나기 시작할 때 로비를 연다 = 로비 전환 연출).
    ///   이때 첫 생산기 반짝임은 하지 않고(대본 판 6 에서 컷 ⑤ sparkle 끔), 닫히면 로비가 보인다 (ExitScreen = Lobby).
    /// - T-062: 컷의 cast(캐릭터·위치·등장·퇴장·시작 표정)를 컷 층마다 OpeningCastView 로 그린다. 지금 대사 줄의 speakerId 캐릭터만
    ///   '말할 때'(통통), 나머지는 대기(숨쉬기). 줄의 expression 이 말하는 캐릭터 표정을 바꾼다. 그림은 OpeningScript.characters.
    ///   모든 움직임은 타임라인 시간으로 매 프레임 계산하고(트윈 없음), 끝·스킵하면 캐릭터를 끄고 기본 자세로 되돌린다.
    /// - T-093: 캐릭터(cast)와 스탠딩 한 장 모두 주문 카드 손님·대사 창과 같은 반신 규칙(HalfBodyPortrait)으로 그린다.
    ///   잘림선 = 대사 상자 위 끝(CharacterMotionSettings.areaMin.y), 자르기 영역(RectMask2D) 밖의 허리 아래·발끝은 보이지 않는다.
    /// 화면은 플레이 시 코드가 만든다. 별도 Canvas(sortingOrder)로 보드·로비·완료 화면보다 위, 타이틀보다 아래에 그린다.
    /// </summary>
    [DisallowMultipleComponent]
    public class OpeningView : MonoBehaviour
    {
        public const string RootName = "OpeningRoot";

        /// <summary>대사 상자 위 끝 (화면 비율). 캐릭터 반신 잘림선(CharacterMotionSettings.areaMin.y)과 같아야 한다.</summary>
        public const float BoxTop = 0.17f;

        /// <summary>인트로 대사 상자의 이름표 탭 (12-08).</summary>
        public const string SpeakerPlateName = "NamePlate";
        public const string BackdropName = "Backdrop";

        [SerializeField] private GameSaveBootstrap boot;
        [SerializeField] private TitleScreenView title;
        [SerializeField] private OpeningScript script;

        [Tooltip("선택: GameSaveBootstrap 에 데이터가 없을 때 쓰는 설정 (오프닝 길이·스킵)")]
        [SerializeField] private GameConfig config;

        [Tooltip("선택: 오프닝이 끝난 뒤 화면(ExitScreen)을 정할 때 보는 로비. 비우면 씬에서 찾는다")]
        [SerializeField] private LobbyScreenView lobby;

        [Tooltip("선택: 오프닝이 끝난 뒤 화면(ExitScreen)을 정할 때 보는 튜토리얼 안내. 비우면 씬에서 찾는다")]
        [SerializeField] private TutorialGuideView tutorial;

        [Tooltip("보드(0)·로비(50)·마을 완료(60)·가짜 광고(90) 위, 타이틀(100) 아래")]
        [SerializeField] private int sortingOrder = 95;

        /// <summary>컷 한 장을 그리는 층 (배경색·컷 그림·보드 덮개·스탠딩). 전환 중에는 앞 컷 층과 지금 컷 층을 겹친다.</summary>
        private sealed class Layer
        {
            public RectTransform Root, PortraitRt, PortraitBody; // PortraitRt = 반신 자르기 영역, PortraitBody = 그림 (T-093)
            public CanvasGroup Group;
            public Image Backdrop, Cut, Dim, Portrait;
            public AspectRatioFitter CutFitter;
            public OpeningCastView Cast; // T-062 캐릭터 스탠딩 애니메이션
        }

        private RectTransform _root, _stage, _textBox, _sparkleRt;
        private CanvasGroup _stageGroup;
        private Image _sparkle;
        private RectTransform _sparkleTarget;
        private bool _wasSparkling;
        private BoardBackgroundSet _sceneBackgrounds;
        private bool _sceneBackgroundsSearched;
        private Image _background;
        private Layer _prevLayer, _curLayer;
        private Image _cut;
        private TMP_Text _speaker, _body;
        private Button _skipButton;
        private SafeAreaFitter _skipSafeArea;
        private OpeningScript _fallbackScript;
        private Button _tapButton;
        private Image _flash;
        private OpeningRainEffect _rain;
        private AudioSource _thunderSource;

        /// <summary>비 표시가 켜져 있다 (T-083).</summary>
        public bool IsRainVisible => _rain != null && _rain.IsVisible;

        /// <summary>비 파티클 (T-083, 테스트·디버그용). BuildUi 전에는 null.</summary>
        public OpeningRainEffect Rain => _rain;

        /// <summary>번개 흰 화면 지금 알파 (T-083).</summary>
        public float FlashAlpha => _flash != null && _flash.enabled ? _flash.color.a : 0f;

        /// <summary>스킵 버튼 (T-085, 테스트·디버그용). BuildUi 전에는 null.</summary>
        public Button SkipButton => _skipButton;

        /// <summary>스킵 버튼을 담은 세이프에어리어 (T-085). BuildUi 전에는 null.</summary>
        public SafeAreaFitter SkipSafeArea => _skipSafeArea;

        /// <summary>스킵 버튼이 화면에 보인다 (오프닝 화면이 떠 있고 openingSkippable 이 켜져 있다).</summary>
        public bool IsSkipButtonVisible => IsShown && _skipButton != null && _skipButton.gameObject.activeInHierarchy;

        /// <summary>천둥 효과음이 지금 나고 있다 (스킵하면 멈춘다).</summary>
        public bool IsThunderPlaying => _thunderSource != null && _thunderSource.isPlaying;

        /// <summary>천둥 효과음을 실제로 낸 횟수 (클립이 없거나 소리를 껐으면 세지 않는다).</summary>
        public int ThunderPlayCount { get; private set; }

        /// <summary>번개가 번쩍였다 (천둥 클립 유무와 상관없이, 인자 = 컷 번호).</summary>
        public event Action<int> LightningStruck;

        public GameSaveBootstrap Boot { get => boot; set => boot = value; }
        public TitleScreenView Title { get => title; set => title = value; }
        public OpeningScript Script { get => script; set => script = value; }
        public GameConfig Config { get => config; set => config = value; }
        public LobbyScreenView Lobby { get => lobby; set => lobby = value; }
        public TutorialGuideView Tutorial { get => tutorial; set => tutorial = value; }

        /// <summary>
        /// 오프닝이 끝난 뒤 보이는 화면 (T-084). 끝나기 전·재생하지 않았으면 None.
        /// 첫 실행에서는 Lobby (T-095). 로비가 연결돼 있지 않으면 VillageBoardTutorial (마을 1 머지 보드 + 튜토리얼 1단계).
        /// </summary>
        public OpeningExitScreen ExitScreen { get; private set; }

        /// <summary>오프닝이 이어지는 보드 (GameSaveBootstrap 의 BoardView). 없으면 null.</summary>
        public BoardView TargetBoard => boot != null ? boot.Board : null;

        /// <summary>지금 컷 층에 그린 그림 (컷 그림 또는 보드 배경). 없으면 null.</summary>
        public Sprite CurrentCutSprite => IsShowingCut ? _cut.sprite : null;

        /// <summary>지금 컷 그림 RectTransform (T-049 레이아웃 확인용, BuildUi 전에는 null).</summary>
        public RectTransform CurrentCutRect => _cut != null ? (RectTransform)_cut.transform : null;

        /// <summary>대사 상자·스킵 버튼 (T-049 레이아웃 확인용, BuildUi 전에는 null).</summary>
        public RectTransform TextBoxRect => _textBox;
        public RectTransform SkipButtonRect => _skipButton != null ? (RectTransform)_skipButton.transform : null;

        /// <summary>지금 컷을 보드 화면과 같은 방식(꽉 채움 + 덮개)으로 그리고 있다.</summary>
        public bool IsShowingBoardBackground => _curLayer != null && _curLayer.Dim.enabled;

        /// <summary>지금 컷 층의 보드 덮개 색 (보드 배경 컷이 아니면 투명).</summary>
        public Color CurrentDimColor => IsShowingBoardBackground ? _curLayer.Dim.color : Color.clear;

        /// <summary>오프닝 화면 전체 알파 (1 = 덮음, 0 = 아래 보드 화면이 다 보임).</summary>
        public float CoverAlpha => _stageGroup != null ? _stageGroup.alpha : 1f;

        /// <summary>첫 생산기 반짝임이 보이는 중이다.</summary>
        public bool IsSparkleVisible => _sparkleRt != null && _sparkleRt.gameObject.activeSelf;

        /// <summary>반짝임이 붙은 생산기 조각 (없으면 null).</summary>
        public RectTransform SparkleTarget => _sparkleTarget;

        /// <summary>반짝임 그림 RectTransform (테스트·디버그용, BuildUi 전에는 null).</summary>
        public RectTransform SparkleRect => _sparkleRt;

        /// <summary>반짝임을 재생한 횟수 (생산기 자리를 찾아 실제로 띄웠을 때만 센다).</summary>
        public int SparklePlayCount { get; private set; }

        public OpeningPlayer Player { get; private set; }
        public bool IsPlaying => Player != null && !Player.IsFinished;
        public bool IsShown => _root != null && _root.gameObject.activeSelf;

        /// <summary>지금 장면을 컷 그림으로 보여 주고 있다 (false = 텍스트 오프닝).</summary>
        public bool IsShowingCut => _cut != null && _cut.gameObject.activeSelf;

        public string CurrentText => _body != null ? _body.text : null;

        /// <summary>
        /// 지금 보여 주는 스탠딩(표정). 없으면 null.
        /// T-062: 컷에 캐릭터(cast)가 있으면 지금 말하는 캐릭터의 그림 (아무도 말하지 않으면 null).
        /// </summary>
        public Sprite CurrentPortrait
        {
            get
            {
                if (_curLayer == null) return null;
                var page = Player?.CurrentPage;
                if (page != null && page.HasCast)
                {
                    var id = Player.CurrentLine?.speakerId;
                    return string.IsNullOrEmpty(id) ? null : _curLayer.Cast.SpriteOf(id);
                }
                return _curLayer.PortraitRt.gameObject.activeSelf ? _curLayer.Portrait.sprite : null;
            }
        }

        // ───────── 캐릭터 애니메이션 (T-062) ─────────

        /// <summary>캐릭터 id·표정 → 그림 (대본 에셋의 characters). 없으면 null → 캐릭터를 그리지 않는다.</summary>
        public CharacterSpriteSet Characters => script != null ? script.characters : null;

        /// <summary>캐릭터 애니메이션 값 (대본 에셋이 없으면 기본값).</summary>
        public CharacterMotionSettings CharacterMotion =>
            script != null && script.characterMotion != null ? script.characterMotion : OpeningCast.DefaultSettings;

        /// <summary>지금 컷에서 보이는 캐릭터 모습 (BuildUi 전에는 빈 목록).</summary>
        public IReadOnlyList<CharacterPose> CurrentCast =>
            _curLayer != null ? _curLayer.Cast.Poses : (IReadOnlyList<CharacterPose>)Array.Empty<CharacterPose>();

        /// <summary>지금 컷의 캐릭터 동작 (안 보이면 null).</summary>
        public CharacterAction? CharacterActionOf(string characterId) =>
            _curLayer != null && _curLayer.Cast.TryGetPose(characterId, out var p) ? p.Action : (CharacterAction?)null;

        /// <summary>지금 컷에서 그 캐릭터에 그린 그림 (안 보이면 null).</summary>
        public Sprite CharacterSpriteOf(string characterId) => _curLayer != null ? _curLayer.Cast.SpriteOf(characterId) : null;

        /// <summary>지금 컷에서 그 캐릭터 칸 = 반신 자르기 영역 (T-093, 안 보이면 null).</summary>
        public RectTransform CharacterRectOf(string characterId) => _curLayer != null ? _curLayer.Cast.RectOf(characterId) : null;

        /// <summary>지금 컷에서 그 캐릭터 그림 (자르기 영역 안, 안 보이면 null).</summary>
        public RectTransform CharacterBodyRectOf(string characterId) => _curLayer != null ? _curLayer.Cast.BodyOf(characterId) : null;

        /// <summary>cast 없는 컷의 스탠딩 한 장: 반신 자르기 영역·그림 (T-093, 안 보이면 null).</summary>
        public RectTransform CurrentPortraitClipRect =>
            _curLayer != null && _curLayer.PortraitRt.gameObject.activeSelf ? _curLayer.PortraitRt : null;
        public RectTransform CurrentPortraitBodyRect => CurrentPortraitClipRect != null ? _curLayer.PortraitBody : null;

        /// <summary>앞·지금 컷 층에서 화면에 켜진 캐릭터 수.</summary>
        public int VisibleCharacterCount =>
            (_curLayer != null ? _curLayer.Cast.VisibleCount : 0) + (_prevLayer != null ? _prevLayer.Cast.VisibleCount : 0);

        /// <summary>앞·지금 컷 층에서 기본 자세가 아닌(움직이는 중·켜짐·트윈) 캐릭터 칸 수. 오프닝이 끝나면 0 (남는 애니메이션 없음).</summary>
        public int AnimatingCharacterSlotCount =>
            (_curLayer != null ? _curLayer.Cast.DirtySlotCount : 0) + (_prevLayer != null ? _prevLayer.Cast.DirtySlotCount : 0);

        /// <summary>앞 컷 층(디졸브 중)에서 보이는 캐릭터 모습.</summary>
        public IReadOnlyList<CharacterPose> PrevCast =>
            _prevLayer != null ? _prevLayer.Cast.Poses : (IReadOnlyList<CharacterPose>)Array.Empty<CharacterPose>();

        /// <summary>지금 컷 층의 확대 배율·알파, 흔들림 오프셋 (테스트·디버그용).</summary>
        public float CurrentScale => _curLayer != null ? _curLayer.Root.localScale.x : 1f;

        /// <summary>지금 컷 그림이 비율을 지키며 화면을 꽉 채우는지 (AspectRatioFitter EnvelopeParent, T-086 — 세로 화면에 빈 띠 없음).</summary>
        public bool IsCutEnvelope => IsShowingCut && _curLayer.CutFitter.enabled
            && _curLayer.CutFitter.aspectMode == AspectRatioFitter.AspectMode.EnvelopeParent;

        /// <summary>지금 컷 그림 맞춤 비율 (가로/세로). 컷이 없으면 0.</summary>
        public float CurrentCutAspect => IsShowingCut ? _curLayer.CutFitter.aspectRatio : 0f;
        public float CurrentCutAlpha => _curLayer != null ? _curLayer.Group.alpha : 0f;
        public float PrevCutAlpha => _prevLayer != null && _prevLayer.Root.gameObject.activeSelf ? _prevLayer.Group.alpha : 0f;
        public Vector2 CurrentShake => _stage != null ? _stage.anchoredPosition : Vector2.zero;

        /// <summary>재생 설정 (대본 에셋이 없으면 기본값).</summary>
        public OpeningScript.Playback Settings =>
            script != null && script.playback != null ? script.playback : DefaultSettings;

        private static readonly OpeningScript.Playback DefaultSettings = new OpeningScript.Playback();

        /// <summary>화면 탭으로 넘기기가 켜져 있다.</summary>
        public bool TapAdvances => Settings.tapAdvances;

        /// <summary>오프닝이 끝났다 (인자 = 스킵했는가). 이때 화면은 이미 닫혀 로비(없으면 마을 1)가 보인다.</summary>
        public event Action<bool> Finished;

        private void Start()
        {
            if (boot == null) boot = FindObjectOfType<GameSaveBootstrap>();
            if (title == null) title = FindObjectOfType<TitleScreenView>();
            if (lobby == null) lobby = FindObjectOfType<LobbyScreenView>();
            if (tutorial == null) tutorial = FindObjectOfType<TutorialGuideView>();
            if (boot == null || !boot.IsBooted) return;
            RunStartFlow();
        }

        /// <summary>
        /// 앱 시작 흐름 (T-095): 터치 시작 → 첫 실행이면 인트로(끝·SKIP 뒤 로비), 아니면 인트로 없이 로비.
        /// 타이틀이 떠 있으면 화면 터치 뒤에 진행한다. 로비 화면이 없으면 보드 그대로 (예전 흐름).
        /// </summary>
        public StartFlowScreen RunStartFlow()
        {
            if (boot == null || !boot.IsBooted) return StartFlowScreen.None;
            var next = StartFlowRules.AfterTouch(boot.Save.Data, boot.Plan, lobby != null);
            switch (next)
            {
                case StartFlowScreen.Opening:
                    TryAutoPlay();
                    break;
                case StartFlowScreen.Lobby:
                    if (title != null && title.IsShown) title.Started += OnTitleStartedToLobby;
                    else OpenLobby();
                    break;
            }
            return next;
        }

        private void OnTitleStartedToLobby()
        {
            if (title != null) title.Started -= OnTitleStartedToLobby;
            OpenLobby();
        }

        /// <summary>오프닝이 끝나면 로비로 간다 (로비 화면이 연결돼 있을 때).</summary>
        private bool ExitsToLobby => lobby != null;

        /// <summary>로비를 연다 (이미 열려 있으면 그대로). 보드는 뒤에 열려 있고, 마을 핀을 누르면 들어간다.</summary>
        private void OpenLobby()
        {
            if (lobby != null && !lobby.IsShown) lobby.ShowOnStart();
        }

        /// <summary>첫 실행이면 오프닝을 예약(타이틀이 떠 있으면 화면 터치 뒤)하거나 바로 재생한다. 재생하지 않으면 false.</summary>
        public bool TryAutoPlay()
        {
            if (boot == null || !boot.IsBooted) return false;
            if (!OpeningRules.ShouldAutoPlay(boot.Save.Data, boot.Plan)) return false;

            // 첫 실행 기록: 재생을 시작하는 시점에 바로 저장한다 → 두 번째 실행부터 자동 재생하지 않는다.
            boot.Save.MarkOpeningSeen();
            boot.Save.FlushIfDirty();

            if (title != null && title.IsShown) title.Started += OnTitleStarted;
            else Play();
            return true;
        }

        private void OnTitleStarted()
        {
            if (title != null) title.Started -= OnTitleStarted;
            Play();
        }

        private GameConfig ResolveConfig()
        {
            if (boot != null && boot.Database != null && boot.Database.Config != null) return boot.Database.Config;
            return config;
        }

        /// <summary>오프닝을 처음부터 재생한다 (디버그 다시 보기에도 쓴다).</summary>
        public void Play()
        {
            var cfg = ResolveConfig();
            if (cfg == null) cfg = config = ScriptableObject.CreateInstance<GameConfig>(); // 에셋이 없으면 GameConfig 기본값
            float duration = cfg.openingMaxSec;
            bool skippable = cfg.openingSkippable;

            IReadOnlyList<OpeningScript.Page> pages = script != null && script.pages != null && script.pages.Count > 0
                ? script.pages
                : OpeningScript.DefaultPages();

            BuildUi();
            ClearCast(); // 다시 보기: 앞 재생의 캐릭터 자세를 남기지 않는다 (T-062)
            ExitScreen = OpeningExitScreen.None;
            _sparkleTarget = null;
            _wasSparkling = false;
            Player = new OpeningPlayer(pages, duration, skippable, Settings);
            Player.Finished += OnPlayerFinished;
            Player.Lightning += OnLightning;
            _skipButton.gameObject.SetActive(skippable);
            _tapButton.interactable = TapAdvances;
            _root.gameObject.SetActive(true);
            ApplyFrame();
            if (Player.IsFinished) OnPlayerFinished();
        }

        /// <summary>[스킵]: 즉시 닫고 로비로 간다 (끝까지 봤을 때와 같은 경로).</summary>
        public bool Skip() => Player != null && Player.Skip();

        /// <summary>다음 대사 줄·장면으로 바로 넘긴다 (화면 탭은 tapAdvances 가 켜져 있을 때만 이것을 부른다).</summary>
        public void Advance()
        {
            if (Player == null) return;
            Player.Advance();
            if (!Player.IsFinished) ApplyFrame();
        }

        private void OnTap()
        {
            if (TapAdvances) Advance();
        }

        /// <summary>시간 진행 (Update 가 실제 시간으로 부른다 — 테스트는 직접 부른다).</summary>
        public void Tick(float deltaTime)
        {
            if (Player == null) return;
            Player.Tick(deltaTime);
            if (!Player.IsFinished)
            {
                ApplyFrame();
                if (_rain != null) _rain.Tick(deltaTime);
            }
        }

        /// <summary>번개: 천둥 효과음 자리. 클립이 없거나 소리를 껐으면 소리 없이 넘어간다 (번쩍임은 타임라인 값으로 그린다).</summary>
        private void OnLightning(int cut)
        {
            LightningStruck?.Invoke(cut);
            var clip = script != null ? script.thunderClip : null;
            if (clip == null) return;
            if (CatMergeTown.Audio.SoundSettings.Current.Muted) return;
            if (!Application.isPlaying) return;
            if (_thunderSource == null)
            {
                _thunderSource = gameObject.AddComponent<AudioSource>();
                _thunderSource.playOnAwake = false;
            }
            _thunderSource.PlayOneShot(clip, script.thunderVolume);
            ThunderPlayCount++;
        }

        private void Update()
        {
            if (IsPlaying) Tick(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// 끝까지 봤거나 스킵했을 때 같은 종료 경로 (T-084 N7 · T-085 스킵).
        /// 진행 중인 연출을 멈춘다: 줌·흔들림·전환·보드 드러남은 Player 시간으로만 그리므로 Player 가 끝나면 더 그리지 않고,
        /// 무대를 기본 상태로 되돌린 뒤 비 파티클·번개·반짝임을 끄고 천둥 효과음을 멈춘다. 그다음 화면을 닫고 다음 화면을 정한다.
        /// </summary>
        private void OnPlayerFinished()
        {
            if (_stage != null) _stage.anchoredPosition = Vector2.zero;
            if (_thunderSource != null) _thunderSource.Stop();
            if (_rain != null) _rain.SetVisible(false);
            if (_flash != null) _flash.enabled = false;
            if (_sparkleRt != null) _sparkleRt.gameObject.SetActive(false);
            ClearCast(); // T-062: 캐릭터를 끄고 기본 자세로 → 남는 애니메이션 없음
            if (_root != null) _root.gameObject.SetActive(false);
            // T-095: 끝까지 봤든 SKIP 했든 다음 화면 = 로비 (StartFlowRules.AfterOpening)
            bool skipped = Player != null && Player.WasSkipped;
            Telemetry.GameEvents.Log("opening_done", ("skipped", skipped));
            if (StartFlowRules.AfterOpening(skipped, ExitsToLobby) == StartFlowScreen.Lobby) OpenLobby();
            ExitScreen = ResolveExitScreen();
            Finished?.Invoke(Player != null && Player.WasSkipped);
        }

        /// <summary>지금 화면 상태(로비 표시·보드 마을·튜토리얼 단계)로 오프닝 다음 화면을 정한다 (T-084).</summary>
        public OpeningExitScreen ResolveExitScreen()
        {
            var board = TargetBoard;
            string tutorialVillage = tutorial != null ? tutorial.Script.villageId : TutorialScript.DefaultInstance.villageId;
            TutorialStep step;
            if (tutorial != null && tutorial.Flow != null) step = tutorial.Flow.IsActive ? tutorial.Flow.Step : TutorialStep.Done;
            else step = boot != null && boot.IsBooted ? (TutorialStep)boot.Save.Data.tutorialStep : TutorialStep.NotStarted;
            return OpeningRules.ExitScreen(lobby != null && lobby.IsShown, board != null ? board.VillageId : null,
                board != null && board.Model != null, tutorialVillage, step);
        }

        // ───────── 보드 배경 컷·첫 생산기 반짝임 (T-084) ─────────

        /// <summary>보드 배경 컷이 쓸 배경 세트: 대본 에셋 → 씬의 BoardBackgroundView 순서.</summary>
        private BoardBackgroundSet ResolveBackgrounds()
        {
            if (script != null && script.boardBackgrounds != null) return script.boardBackgrounds;
            if (!_sceneBackgroundsSearched)
            {
                _sceneBackgroundsSearched = true;
                var bgView = FindObjectOfType<BoardBackgroundView>();
                _sceneBackgrounds = bgView != null ? bgView.Backgrounds : null;
            }
            return _sceneBackgrounds;
        }

        /// <summary>
        /// 장면 page 에 그릴 그림. useBoardBackground 이면 오프닝이 이어지는 보드 마을(보드가 없으면 튜토리얼 마을)의
        /// 보드 배경(보드 화면과 같은 에셋), 못 찾으면 page.cut.
        /// </summary>
        public Sprite CutSpriteFor(OpeningScript.Page page)
        {
            if (page == null) return null;
            if (!page.useBoardBackground) return page.cut;
            var set = ResolveBackgrounds();
            var sprite = set != null ? set.GetBackground(BoardBackgroundVillageId) : null;
            return sprite != null ? sprite : page.cut;
        }

        /// <summary>보드 배경 컷이 그릴 마을: 보드에 연결된 마을, 없으면 튜토리얼 마을(마을 1).</summary>
        public string BoardBackgroundVillageId
        {
            get
            {
                var board = TargetBoard;
                if (board != null && !string.IsNullOrEmpty(board.VillageId)) return board.VillageId;
                return tutorial != null ? tutorial.Script.villageId : TutorialScript.DefaultInstance.villageId;
            }
        }

        /// <summary>첫 생산기: 보드에서 가장 먼저 놓인(조각 번호가 가장 작은) 생산기 조각. 없으면 null.</summary>
        public RectTransform FindFirstGenerator()
        {
            var board = TargetBoard;
            if (board == null || board.PieceViews == null) return null;
            RectTransform best = null;
            int bestId = int.MaxValue;
            foreach (var kv in board.PieceViews)
            {
                var v = kv.Value;
                if (v == null || v.Piece == null || !v.Piece.IsGenerator || v.Piece.IsFragment) continue;
                if (kv.Key < bestId)
                {
                    bestId = kv.Key;
                    best = (RectTransform)v.transform;
                }
            }
            return best;
        }

        private void ApplySparkle(float progress)
        {
            bool on = progress >= 0f && script != null && script.sparkleSprite != null;
            if (on && !_wasSparkling)
            {
                _sparkleTarget = FindFirstGenerator();
                if (_sparkleTarget != null) SparklePlayCount++;
            }
            _wasSparkling = progress >= 0f;
            on &= _sparkleTarget != null;
            _sparkleRt.gameObject.SetActive(on);
            if (!on) return;

            var s = Settings;
            CmtImage.ApplyIcon(_sparkle, script.sparkleSprite);
            // 생산기 조각 가운데를 오프닝 화면 좌표로 옮긴다 (같은 캔버스 안).
            Vector3 world = _sparkleTarget.TransformPoint(_sparkleTarget.rect.center);
            _sparkleRt.localPosition = _root.InverseTransformPoint(world);
            float size = Mathf.Max(1f, Mathf.Min(_sparkleTarget.rect.width, _sparkleTarget.rect.height) * s.sparkleSizeScale);
            _sparkleRt.sizeDelta = new Vector2(size, size);
            float t = Mathf.Clamp01(progress);
            float ease = 1f - (1f - t) * (1f - t);
            float scale = Mathf.Lerp(s.sparkleStartScale, s.sparkleEndScale, ease);
            _sparkleRt.localScale = new Vector3(scale, scale, 1f);
            _sparkleRt.localEulerAngles = new Vector3(0f, 0f, -s.sparkleSpinDeg * t);
            _sparkle.color = new Color(1f, 1f, 1f, 1f - t);
        }

        /// <summary>지금 시간의 타임라인 값(컷·줄·줌·흔들림·전환 알파)대로 화면을 맞춘다.</summary>
        private void ApplyFrame()
        {
            if (Player == null || _root == null) return;
            var page = Player.CurrentPage;
            if (page == null) return;
            var frame = Player.Frame;

            // 지금 컷 층: 줌·전환 알파. 줄 번호는 Player(탭으로 넘긴 줄 포함)를 따른다.
            var line = Player.CurrentLine;
            ShowPageOn(_curLayer, page, line);
            // 캐릭터 (T-062): 말하는 캐릭터만 통통, 나머지는 숨쉬기. 줄 번호는 Player(탭으로 넘긴 줄 포함)를 따른다.
            float lineElapsed = Player.Elapsed - Player.Timeline.LineStart(Player.PageIndex, Player.LineIndex);
            _curLayer.Cast.Apply(page, Player.LineIndex, Player.PageElapsed, Player.PageDuration, lineElapsed,
                Characters, CharacterMotion);
            // 흔들림 컷은 흔들려도 가장자리(검은 바탕)가 보이지 않게 그만큼 더 키운다 (T-086).
            var stageSize = _stage.rect.size;
            _curLayer.Root.localScale = Vector3.one * (frame.Scale * OpeningTimeline.ShakeCoverScale(page, stageSize));
            _curLayer.Group.alpha = frame.CutAlpha;

            // 앞 컷 층: Dissolve 시작 구간에서만 끝 모습(zoomTo·마지막 줄)으로 겹쳐 그린다.
            var prevPage = frame.PrevCutIndex >= 0 && frame.PrevCutIndex < Player.PageCount ? Player.Pages[frame.PrevCutIndex] : null;
            bool showPrev = prevPage != null && frame.PrevCutAlpha > 0f;
            _prevLayer.Root.gameObject.SetActive(showPrev);
            if (showPrev)
            {
                ShowPageOn(_prevLayer, prevPage, prevPage.GetLine(prevPage.LineCount - 1));
                _prevLayer.Root.localScale = Vector3.one * (prevPage.ZoomToOrOne * OpeningTimeline.ShakeCoverScale(prevPage, stageSize));
                _prevLayer.Group.alpha = frame.PrevCutAlpha;
                // 앞 컷 캐릭터는 컷 끝 모습(마지막 줄, 퇴장했으면 안 보임)으로 멈춰 있다.
                float prevLen = Player.PageDurationAt(frame.PrevCutIndex);
                _prevLayer.Cast.Apply(prevPage, prevPage.LineCount - 1, prevLen, prevLen, prevLen, Characters, CharacterMotion);
            }
            else
            {
                _prevLayer.Cast.Clear();
            }

            // 흔들림: 두 층을 담은 무대를 통째로 옮긴다.
            _stage.anchoredPosition = frame.ShakeOffset;

            // 비·번개 (T-083): 비는 지금 컷(Player, 탭으로 넘긴 컷 포함)이 rain 일 때만, 번개는 타임라인 알파대로.
            _rain.SetVisible(Player.IsRaining);
            var fc = _flash.color;
            fc.a = frame.FlashAlpha;
            _flash.color = fc;
            _flash.enabled = frame.FlashAlpha > 0f;

            // 아래 화면 드러남 (T-084 → T-095): 컷 층·검은 바탕을 함께 투명하게 한다.
            // 로비가 연결돼 있으면 드러나기 시작할 때 오프닝 아래(정렬 50 < 95)에 로비를 열어 → 마을 풍경이 로비 지도로 바뀌는 전환.
            if (frame.CoverAlpha < 1f && ExitsToLobby) OpenLobby();
            _stageGroup.alpha = frame.CoverAlpha;
            _background.color = new Color(0f, 0f, 0f, frame.CoverAlpha);

            // 첫 생산기 반짝임 (T-084): 로비로 가는 흐름(T-095)에서는 보드가 보이지 않으므로 하지 않는다.
            ApplySparkle(ExitsToLobby ? -1f : frame.SparkleProgress);

            ShowText(line);
        }

        /// <summary>층 하나에 컷 그림(없으면 배경색) + 스탠딩을 맞춘다. 보드 배경 컷은 보드 화면과 같은 방식으로 그린다.</summary>
        private void ShowPageOn(Layer layer, OpeningScript.Page page, OpeningScript.Line line)
        {
            var sprite = CutSpriteFor(page);
            bool hasCut = sprite != null;
            layer.Cut.gameObject.SetActive(hasCut);
            if (hasCut) CmtImage.ApplyIcon(layer.Cut, sprite);
            layer.Backdrop.enabled = !hasCut;

            // 컷 그림은 모두 비율을 지키며 화면을 꽉 채운다(Envelope, 규격표 §5) → 1080x1920 컷이 20:9 화면에서도 위아래 띠 없이 양옆만 잘린다 (T-086).
            // 보드 배경 컷은 BoardBackgroundView 와 같은 덮개 색도 얹는다 → 보드 첫 프레임과 이음매 없음.
            bool boardStyle = hasCut && page.useBoardBackground;
            var cutRt = (RectTransform)layer.Cut.transform;
            if (hasCut)
            {
                if (sprite.rect.height > 0f) layer.CutFitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                layer.CutFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                layer.CutFitter.enabled = true;
            }
            else if (layer.CutFitter.enabled)
            {
                layer.CutFitter.enabled = false;
                BoardBackgroundView.Stretch(cutRt);
            }
            var set = boardStyle ? ResolveBackgrounds() : null;
            layer.Dim.enabled = boardStyle;
            if (boardStyle) layer.Dim.color = set != null ? set.dimColor : Color.clear;

            // 스탠딩: 컷 그림이 없으면 줄(없으면 장면) 스탠딩. 컷 그림이 있으면 대사 줄(lines)에 표정이 따로 있을 때만 겹친다 (T-082 표정 바꾸기).
            // T-062: 캐릭터(cast)가 있는 컷은 OpeningCastView 가 그리므로 예전 스탠딩 한 장은 쓰지 않는다.
            Sprite portrait = null;
            if (page.HasCast) portrait = null;
            else if (!hasCut) portrait = line != null && line.portrait != null ? line.portrait : page.portrait;
            else if (page.HasLines && line != null) portrait = line.portrait;
            bool hasPortrait = portrait != null;
            layer.PortraitRt.gameObject.SetActive(hasPortrait);
            if (hasPortrait) CmtImage.ApplyIcon(layer.Portrait, portrait);
        }

        private void ShowText(OpeningScript.Line line)
        {
            string speaker = line != null ? line.speaker ?? "" : "";
            string text = line != null ? line.text ?? "" : "";
            _speaker.text = speaker;
            _speaker.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(speaker)); // 이름표 탭째 (해설 줄은 이름표 없음)
            _body.text = text;
            // 문구가 없는 컷(⑤ 보드 배경)은 대사 상자를 숨긴다.
            _textBox.gameObject.SetActive(!string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(speaker));
        }

        public void BuildUi()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(RootName, transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();

            // 맨 뒤 검은 화면 (Fade 는 여기서 페이드인). 탭 = 다음 줄·장면 (tapAdvances 가 켜져 있을 때만).
            // 검은 화면·컷 무대·번개·비는 노치·홈 바 아래까지 화면 전체를 덮는다 (T-049 FullBleedRect). 대사 상자·스킵 버튼은 안전 영역 안.
            var backdrop = AdUi.Stretch(BackdropName, _root);
            FullBleedRect.Attach(backdrop);
            _background = CmtImage.CreateSolidImage(backdrop, Color.black); // 단색 덮개 (예외 목록: OpeningRoot/Backdrop)
            _tapButton = _root.gameObject.AddComponent<Button>();
            _tapButton.transition = Selectable.Transition.None;
            _tapButton.targetGraphic = _background;
            _tapButton.onClick.AddListener(OnTap);

            // 무대 (흔들림 오프셋) 안에 앞 컷 층·지금 컷 층 (지금 컷이 위)
            _stage = AdUi.Stretch("Stage", _root);
            FullBleedRect.Attach(_stage); // anchoredPosition(흔들림)은 그대로 둔다
            _stageGroup = _stage.gameObject.AddComponent<CanvasGroup>();
            _stageGroup.blocksRaycasts = false;
            _stageGroup.interactable = false;
            var backColor = script != null ? script.textBackground : new Color(0.20f, 0.27f, 0.36f);
            float cutLineY = CharacterMotion.areaMin.y; // 반신 잘림선 = 캐릭터 영역 아래 끝 (대사 상자 위 끝)
            _prevLayer = BuildLayer("PrevCut", _stage, backColor, cutLineY);
            _curLayer = BuildLayer("CurrentCut", _stage, backColor, cutLineY);
            _cut = _curLayer.Cut;
            _prevLayer.Root.gameObject.SetActive(false);

            // 번개 흰 화면·비 (T-083): 컷 그림 위, 대사 상자·스킵 버튼 아래 → 자막 글자를 가리지 않는다. 흔들림과는 따로 화면 전체를 덮는다.
            var flashRt = AdUi.Stretch("LightningFlash", _root);
            FullBleedRect.Attach(flashRt);
            _flash = CmtImage.CreateSolidImage(flashRt, Color.white); // 단색 덮개 (예외 목록: LightningFlash)
            _flash.color = new Color(1f, 1f, 1f, 0f);
            _flash.raycastTarget = false;
            _flash.enabled = false;
            _rain = new OpeningRainEffect(_root, Settings);
            FullBleedRect.Attach(_rain.Root);

            // 첫 생산기 반짝임 (T-084): 컷 층 위 (보드가 드러난 뒤에도 보이게 무대 밖), 대사 상자 아래.
            _sparkleRt = AdUi.Rect("FirstGeneratorSparkle", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _sparkleRt.pivot = new Vector2(0.5f, 0.5f);
            _sparkle = CmtImage.CreateIconImage(_sparkleRt); // ApplySparkle 에서 채운다 (Simple + Preserve Aspect)
            _sparkle.raycastTarget = false;
            _sparkleRt.gameObject.SetActive(false);

            // 대사 상자
            // 대사 상자: 화면 높이 13% (마을 대사 창과 비슷한 비율). 22% 일 때 상자만 크고 글자는 작아 보였다 (플레이테스트).
            var box = _textBox = AdUi.Rect("TextBox", _root, new Vector2(0.04f, 0.04f), new Vector2(0.96f, BoxTop));
            var boxImg = AdUi.Image(box, script != null ? script.textBoxSprite : null, new Color(1f, 0.97f, 0.90f, 0.95f));
            boxImg.raycastTarget = false;
            // 12-08 피드백 "대사 창 일관화": 이름은 상자 안이 아니라 왼쪽 위 탭 (주문 대사·튜토리얼과 같은 DialogueBoxSpec)
            var plate = AdUi.Rect(SpeakerPlateName, box, DialogueBoxSpec.NamePlateMin, DialogueBoxSpec.NamePlateMax);
            CmtImage.CreateSolidImage(plate, DialogueStyle.NamePlateColor).raycastTarget = false; // 이름표 띠 (단색)
            _speaker = AdUi.Text(AdUi.Stretch("Speaker", plate), "", 34, Color.white);
            DialogueStyle.Name(_speaker);
            _speaker.raycastTarget = false;
            _body = AdUi.Text(AdUi.Rect("Body", box, new Vector2(DialogueBoxSpec.TextLeft, DialogueBoxSpec.TextBottom), new Vector2(DialogueBoxSpec.TextRight, DialogueBoxSpec.TextTop)),
                "", 54, new Color(0.25f, 0.2f, 0.18f), TextAnchor.MiddleLeft);
            CmtText.Fit(_body, TextSlots.OpeningBody);
            DialogueStyle.Body(_body); // 12-05 대화창 폴리싱 (인트로도 같은 글자 모양)

            // 스킵 버튼 (T-085): 맨 위 층의 세이프에어리어(SafeAreaFitter) 안 오른쪽 위 (1,1) 앵커 → 노치에 가리지 않는다.
            // 틀은 ui_btn_secondary (9-slice Border → Sliced, CmtImage.ApplySliced). 크기·여백은 대본 에셋 값.
            var skipArea = AdUi.Stretch("SkipSafeArea", _root);
            _skipSafeArea = skipArea.gameObject.AddComponent<SafeAreaFitter>();
            var ui = script != null ? script : FallbackScript();
            _skipButton = AdUi.Button("SkipButton", skipArea, Vector2.one, Vector2.one,
                ui.buttonSprite, new Color(1f, 1f, 1f, 0.85f), ui.skipLabel, ui.skipFontSize, () => Skip(), out _);
            var skipRt = (RectTransform)_skipButton.transform;
            skipRt.pivot = Vector2.one;
            skipRt.sizeDelta = ui.skipButtonSize;
            skipRt.anchoredPosition = -ui.skipButtonMargin;

            _root.gameObject.SetActive(false);
        }

        private static Layer BuildLayer(string name, RectTransform parent, Color backColor, float cutLineY)
        {
            var layer = new Layer { Root = AdUi.Stretch(name, parent) };
            layer.Root.pivot = new Vector2(0.5f, 0.5f);
            layer.Group = layer.Root.gameObject.AddComponent<CanvasGroup>();
            layer.Group.blocksRaycasts = false;
            layer.Group.interactable = false;

            // 텍스트 오프닝 배경색 (컷 그림이 없을 때)
            layer.Backdrop = CmtImage.CreateSolidImage(layer.Root, backColor); // 단색 덮개 (예외 목록: PrevCut·CurrentCut)
            layer.Backdrop.raycastTarget = false;

            // 컷 그림 (있을 때만, ShowPageOn 에서 채운다)
            var cutRt = AdUi.Stretch("Cut", layer.Root);
            layer.Cut = CmtImage.CreateIconImage(cutRt);
            layer.Cut.raycastTarget = false;
            layer.CutFitter = cutRt.gameObject.AddComponent<AspectRatioFitter>();
            layer.CutFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            layer.CutFitter.enabled = false;
            cutRt.gameObject.SetActive(false);

            // 보드 배경 컷의 덮개 (BoardBackgroundView.Dim 과 같은 색, T-084)
            var dimRt = AdUi.Stretch("Dim", layer.Root);
            layer.Dim = CmtImage.CreateSolidImage(dimRt, Color.clear); // 단색 덮개 (예외 목록: PrevCut/Dim·CurrentCut/Dim)
            layer.Dim.raycastTarget = false;
            layer.Dim.enabled = false;

            // 스탠딩 (표정): 주문 카드 손님·대사 창과 같은 반신 (T-093, HalfBodyPortrait). 화면 가운데, 잘림선 = 대사 상자 위 끝.
            layer.PortraitRt = AdUi.Rect("Portrait", layer.Root, new Vector2(0.5f, cutLineY), new Vector2(0.5f, cutLineY));
            HalfBodyPortrait.PlaceClipAt(layer.PortraitRt, new Vector2(0.5f, cutLineY));
            HalfBodyPortrait.AddClip(layer.PortraitRt);
            layer.PortraitBody = AdUi.Rect("Body", layer.PortraitRt, Vector2.zero, Vector2.zero);
            HalfBodyPortrait.PlaceInClip(layer.PortraitBody);
            layer.Portrait = CmtImage.CreateIconImage(layer.PortraitBody); // ShowPageOn 에서 채운다
            layer.Portrait.raycastTarget = false;
            layer.PortraitRt.gameObject.SetActive(false);

            // 캐릭터 스탠딩 애니메이션 (T-062): 스탠딩 위, 컷 층 안 (줌·흔들림·전환 알파를 함께 받는다)
            layer.Cast = new OpeningCastView(layer.Root);
            return layer;
        }

        private void ClearCast()
        {
            _curLayer?.Cast.Clear();
            _prevLayer?.Cast.Clear();
        }

        /// <summary>대본 에셋이 없을 때 UI 기본값(스킵 글자·크기·여백)을 읽는 임시 대본.</summary>
        private OpeningScript FallbackScript()
        {
            if (_fallbackScript == null)
            {
                _fallbackScript = ScriptableObject.CreateInstance<OpeningScript>();
                _fallbackScript.hideFlags = HideFlags.HideAndDontSave;
            }
            return _fallbackScript;
        }

        private void OnDestroy()
        {
            if (title != null)
            {
                title.Started -= OnTitleStarted;
                title.Started -= OnTitleStartedToLobby;
            }
            if (_fallbackScript != null)
            {
                if (Application.isPlaying) Destroy(_fallbackScript);
                else DestroyImmediate(_fallbackScript);
            }
        }
    }
}
