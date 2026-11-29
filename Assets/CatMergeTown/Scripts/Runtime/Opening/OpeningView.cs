using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Data;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 화면 (T-023, 콘텐츠 §2-3·§2-5, 컨셉 §4 최초 진입 "시작 화면 → 주인공과 첫 마을 상황 소개").
    /// - 첫 실행(OpeningRules.ShouldAutoPlay)이면 타이틀의 [시작] 다음에 재생한다. 재생을 시작할 때 저장본에 "봤음" 을 기록한다.
    /// - 그 사이 GameSaveBootstrap 이 마을 1 보드를 이미 열어 두므로, 오프닝이 끝나거나 스킵하면 화면을 닫는 즉시 마을 1 이 보인다.
    /// - 장면마다 컷 그림이 있으면 그림을, 없으면 텍스트(배경색 + 글 + 선택 스탠딩)를 보여 준다 (볼륨 §5 컷 라인 1).
    /// - 화면 탭 = 다음 장면, [스킵] = 즉시 끝.
    /// 화면은 플레이 시 코드가 만든다. 별도 Canvas(sortingOrder)로 보드·로비·완료 화면보다 위, 타이틀보다 아래에 그린다.
    /// </summary>
    [DisallowMultipleComponent]
    public class OpeningView : MonoBehaviour
    {
        [SerializeField] private GameSaveBootstrap boot;
        [SerializeField] private TitleScreenView title;
        [SerializeField] private OpeningScript script;

        [Tooltip("선택: GameSaveBootstrap 에 데이터가 없을 때 쓰는 설정 (오프닝 길이·스킵)")]
        [SerializeField] private GameConfig config;

        [Tooltip("보드(0)·로비(50)·마을 완료(60)·가짜 광고(90) 위, 타이틀(100) 아래")]
        [SerializeField] private int sortingOrder = 95;

        private RectTransform _root, _portraitRt, _textBox;
        private Image _background, _cut, _portrait;
        private TMP_Text _speaker, _body;
        private Button _skipButton;

        public GameSaveBootstrap Boot { get => boot; set => boot = value; }
        public TitleScreenView Title { get => title; set => title = value; }
        public OpeningScript Script { get => script; set => script = value; }
        public GameConfig Config { get => config; set => config = value; }

        public OpeningPlayer Player { get; private set; }
        public bool IsPlaying => Player != null && !Player.IsFinished;
        public bool IsShown => _root != null && _root.gameObject.activeSelf;

        /// <summary>지금 장면을 컷 그림으로 보여 주고 있다 (false = 텍스트 오프닝).</summary>
        public bool IsShowingCut => _cut != null && _cut.gameObject.activeSelf;

        public string CurrentText => _body != null ? _body.text : null;

        /// <summary>오프닝이 끝났다 (인자 = 스킵했는가). 이때 화면은 이미 닫혀 마을 1 이 보인다.</summary>
        public event Action<bool> Finished;

        private void Start()
        {
            if (boot == null) boot = FindObjectOfType<GameSaveBootstrap>();
            if (title == null) title = FindObjectOfType<TitleScreenView>();
            if (boot == null || !boot.IsBooted) return;
            TryAutoPlay();
        }

        /// <summary>첫 실행이면 오프닝을 예약(타이틀이 떠 있으면 [시작] 뒤)하거나 바로 재생한다. 재생하지 않으면 false.</summary>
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
            Player = new OpeningPlayer(pages, duration, skippable);
            Player.PageChanged += _ => ShowPage();
            Player.LineChanged += _ => ShowPage();
            Player.Finished += OnPlayerFinished;
            _skipButton.gameObject.SetActive(skippable);
            _root.gameObject.SetActive(true);
            ShowPage();
            if (Player.IsFinished) OnPlayerFinished();
        }

        /// <summary>[스킵]: 즉시 닫고 마을 1 로 간다.</summary>
        public bool Skip() => Player != null && Player.Skip();

        /// <summary>화면 탭: 다음 장면.</summary>
        public void Advance() => Player?.Advance();

        /// <summary>시간 진행 (Update 가 실제 시간으로 부른다 — 테스트는 직접 부른다).</summary>
        public void Tick(float deltaTime) => Player?.Tick(deltaTime);

        private void Update()
        {
            if (IsPlaying) Tick(Time.unscaledDeltaTime);
        }

        private void OnPlayerFinished()
        {
            if (_root != null) _root.gameObject.SetActive(false);
            Finished?.Invoke(Player != null && Player.WasSkipped);
        }

        private void ShowPage()
        {
            var page = Player?.CurrentPage;
            if (page == null || _root == null) return;

            bool hasCut = page.HasCut;
            _cut.gameObject.SetActive(hasCut);
            if (hasCut) _cut.sprite = page.cut;

            // 한 컷 안의 대사 줄 (T-081). lines 가 비면 speaker·text·portrait 한 줄.
            var line = Player.CurrentLine;
            var portrait = line != null && line.portrait != null ? line.portrait : page.portrait;
            bool hasPortrait = !hasCut && portrait != null;
            _portraitRt.gameObject.SetActive(hasPortrait);
            if (hasPortrait) _portrait.sprite = portrait;

            string speaker = line != null ? line.speaker ?? "" : "";
            string text = line != null ? line.text ?? "" : "";
            _speaker.text = speaker;
            _speaker.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
            _body.text = text;
            // 문구가 없는 컷(⑤ 보드 배경)은 대사 상자를 숨긴다.
            _textBox.gameObject.SetActive(!string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(speaker));
        }

        public void BuildUi()
        {
            if (_root != null) return;
            _root = AdUi.Stretch("OpeningRoot", transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();

            // 배경 (텍스트 오프닝 색). 화면 아무 곳 탭 = 다음 장면.
            _background = AdUi.Image(_root, null, script != null ? script.textBackground : new Color(0.20f, 0.27f, 0.36f));
            var tap = _root.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.targetGraphic = _background;
            tap.onClick.AddListener(Advance);

            // 컷 그림 (있을 때만)
            var cutRt = AdUi.Stretch("Cut", _root);
            _cut = AdUi.Image(cutRt, null, Color.white);
            _cut.color = Color.white;
            _cut.preserveAspect = true;
            _cut.raycastTarget = false;
            cutRt.gameObject.SetActive(false);

            // 텍스트 오프닝 스탠딩 (컷 그림이 없을 때만)
            _portraitRt = AdUi.Rect("Portrait", _root, new Vector2(0.15f, 0.30f), new Vector2(0.85f, 0.80f));
            _portrait = AdUi.Image(_portraitRt, null, Color.white);
            _portrait.color = Color.white;
            _portrait.preserveAspect = true;
            _portrait.raycastTarget = false;
            _portraitRt.gameObject.SetActive(false);

            // 대사 상자
            var box = _textBox = AdUi.Rect("TextBox", _root, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.26f));
            var boxImg = AdUi.Image(box, script != null ? script.textBoxSprite : null, new Color(1f, 0.97f, 0.90f, 0.95f));
            boxImg.raycastTarget = false;
            _speaker = AdUi.Text(AdUi.Rect("Speaker", box, new Vector2(0.05f, 0.72f), new Vector2(0.95f, 0.95f)),
                "", 48, new Color(0.55f, 0.35f, 0.2f), TextAnchor.MiddleLeft);
            _body = AdUi.Text(AdUi.Rect("Body", box, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.72f)),
                "", 54, new Color(0.25f, 0.2f, 0.18f), TextAnchor.MiddleLeft);

            // 스킵 버튼 (오른쪽 위)
            _skipButton = AdUi.Button("SkipButton", _root, new Vector2(0.74f, 0.92f), new Vector2(0.96f, 0.97f),
                script != null ? script.buttonSprite : null, new Color(1f, 1f, 1f, 0.85f),
                script != null ? script.skipLabel : "스킵", 44, () => Skip(), out _);

            _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (title != null) title.Started -= OnTitleStarted;
        }
    }
}
