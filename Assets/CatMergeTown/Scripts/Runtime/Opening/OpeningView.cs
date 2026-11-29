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
    /// - T-082: 컷마다 duration 만큼 자동 재생하고, 줌(zoomFrom→zoomTo)·흔들림(shake)·전환(Fade = 검은 화면에서 페이드인,
    ///   Dissolve = 앞 컷과 겹쳐 바뀜)·대사 줄 넘김·줄마다 표정을 OpeningTimeline 값대로 매 프레임 그린다.
    /// - T-083: rain 컷에서만 비 파티클(OpeningRainEffect)을 켜고, 번개 시각(lightningTimes)에 흰 화면을 짧게 번쩍인다.
    ///   번개마다 천둥 효과음 자리(OpeningScript.thunderClip, 비면 소리 없이 넘어감). 둘 다 대사 상자 아래에 그린다.
    /// - 화면 탭으로 넘기기는 OpeningScript.Playback.tapAdvances 가 켜져 있을 때만 (결정 전 기본: 자동 재생만). [스킵] = 즉시 끝.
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

        /// <summary>컷 한 장을 그리는 층 (배경색·컷 그림·스탠딩). 전환 중에는 앞 컷 층과 지금 컷 층을 겹친다.</summary>
        private sealed class Layer
        {
            public RectTransform Root, PortraitRt;
            public CanvasGroup Group;
            public Image Backdrop, Cut, Portrait;
        }

        private RectTransform _root, _stage, _textBox;
        private Image _background;
        private Layer _prevLayer, _curLayer;
        private Image _cut;
        private TMP_Text _speaker, _body;
        private Button _skipButton;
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

        /// <summary>천둥 효과음을 실제로 낸 횟수 (클립이 없거나 소리를 껐으면 세지 않는다).</summary>
        public int ThunderPlayCount { get; private set; }

        /// <summary>번개가 번쩍였다 (천둥 클립 유무와 상관없이, 인자 = 컷 번호).</summary>
        public event Action<int> LightningStruck;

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

        /// <summary>지금 보여 주는 스탠딩(표정). 없으면 null.</summary>
        public Sprite CurrentPortrait =>
            _curLayer != null && _curLayer.PortraitRt.gameObject.activeSelf ? _curLayer.Portrait.sprite : null;

        /// <summary>지금 컷 층의 확대 배율·알파, 흔들림 오프셋 (테스트·디버그용).</summary>
        public float CurrentScale => _curLayer != null ? _curLayer.Root.localScale.x : 1f;
        public float CurrentCutAlpha => _curLayer != null ? _curLayer.Group.alpha : 0f;
        public float PrevCutAlpha => _prevLayer != null && _prevLayer.Root.gameObject.activeSelf ? _prevLayer.Group.alpha : 0f;
        public Vector2 CurrentShake => _stage != null ? _stage.anchoredPosition : Vector2.zero;

        /// <summary>재생 설정 (대본 에셋이 없으면 기본값).</summary>
        public OpeningScript.Playback Settings =>
            script != null && script.playback != null ? script.playback : DefaultSettings;

        private static readonly OpeningScript.Playback DefaultSettings = new OpeningScript.Playback();

        /// <summary>화면 탭으로 넘기기가 켜져 있다.</summary>
        public bool TapAdvances => Settings.tapAdvances;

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
            Player = new OpeningPlayer(pages, duration, skippable, Settings);
            Player.Finished += OnPlayerFinished;
            Player.Lightning += OnLightning;
            _skipButton.gameObject.SetActive(skippable);
            _tapButton.interactable = TapAdvances;
            _root.gameObject.SetActive(true);
            ApplyFrame();
            if (Player.IsFinished) OnPlayerFinished();
        }

        /// <summary>[스킵]: 즉시 닫고 마을 1 로 간다.</summary>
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

        private void OnPlayerFinished()
        {
            if (_rain != null) _rain.SetVisible(false);
            if (_flash != null) _flash.enabled = false;
            if (_root != null) _root.gameObject.SetActive(false);
            Finished?.Invoke(Player != null && Player.WasSkipped);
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
            _curLayer.Root.localScale = Vector3.one * frame.Scale;
            _curLayer.Group.alpha = frame.CutAlpha;

            // 앞 컷 층: Dissolve 시작 구간에서만 끝 모습(zoomTo·마지막 줄)으로 겹쳐 그린다.
            var prevPage = frame.PrevCutIndex >= 0 && frame.PrevCutIndex < Player.PageCount ? Player.Pages[frame.PrevCutIndex] : null;
            bool showPrev = prevPage != null && frame.PrevCutAlpha > 0f;
            _prevLayer.Root.gameObject.SetActive(showPrev);
            if (showPrev)
            {
                ShowPageOn(_prevLayer, prevPage, prevPage.GetLine(prevPage.LineCount - 1));
                _prevLayer.Root.localScale = Vector3.one * prevPage.ZoomToOrOne;
                _prevLayer.Group.alpha = frame.PrevCutAlpha;
            }

            // 흔들림: 두 층을 담은 무대를 통째로 옮긴다.
            _stage.anchoredPosition = frame.ShakeOffset;

            // 비·번개 (T-083): 비는 지금 컷(Player, 탭으로 넘긴 컷 포함)이 rain 일 때만, 번개는 타임라인 알파대로.
            _rain.SetVisible(Player.IsRaining);
            var fc = _flash.color;
            fc.a = frame.FlashAlpha;
            _flash.color = fc;
            _flash.enabled = frame.FlashAlpha > 0f;

            ShowText(line);
        }

        /// <summary>층 하나에 컷 그림(없으면 배경색) + 스탠딩을 맞춘다.</summary>
        private static void ShowPageOn(Layer layer, OpeningScript.Page page, OpeningScript.Line line)
        {
            bool hasCut = page.HasCut;
            layer.Cut.gameObject.SetActive(hasCut);
            if (hasCut) layer.Cut.sprite = page.cut;
            layer.Backdrop.enabled = !hasCut;

            // 스탠딩: 컷 그림이 없으면 줄(없으면 장면) 스탠딩. 컷 그림이 있으면 대사 줄(lines)에 표정이 따로 있을 때만 겹친다 (T-082 표정 바꾸기).
            Sprite portrait = null;
            if (!hasCut) portrait = line != null && line.portrait != null ? line.portrait : page.portrait;
            else if (page.HasLines && line != null) portrait = line.portrait;
            bool hasPortrait = portrait != null;
            layer.PortraitRt.gameObject.SetActive(hasPortrait);
            if (hasPortrait) layer.Portrait.sprite = portrait;
        }

        private void ShowText(OpeningScript.Line line)
        {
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

            // 맨 뒤 검은 화면 (Fade 는 여기서 페이드인). 탭 = 다음 줄·장면 (tapAdvances 가 켜져 있을 때만).
            _background = AdUi.Image(_root, null, Color.black);
            _tapButton = _root.gameObject.AddComponent<Button>();
            _tapButton.transition = Selectable.Transition.None;
            _tapButton.targetGraphic = _background;
            _tapButton.onClick.AddListener(OnTap);

            // 무대 (흔들림 오프셋) 안에 앞 컷 층·지금 컷 층 (지금 컷이 위)
            _stage = AdUi.Stretch("Stage", _root);
            var backColor = script != null ? script.textBackground : new Color(0.20f, 0.27f, 0.36f);
            _prevLayer = BuildLayer("PrevCut", _stage, backColor);
            _curLayer = BuildLayer("CurrentCut", _stage, backColor);
            _cut = _curLayer.Cut;
            _prevLayer.Root.gameObject.SetActive(false);

            // 번개 흰 화면·비 (T-083): 컷 그림 위, 대사 상자·스킵 버튼 아래 → 자막 글자를 가리지 않는다. 흔들림과는 따로 화면 전체를 덮는다.
            _flash = AdUi.Image(AdUi.Stretch("LightningFlash", _root), null, Color.white);
            _flash.color = new Color(1f, 1f, 1f, 0f);
            _flash.raycastTarget = false;
            _flash.enabled = false;
            _rain = new OpeningRainEffect(_root, Settings);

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

        private static Layer BuildLayer(string name, RectTransform parent, Color backColor)
        {
            var layer = new Layer { Root = AdUi.Stretch(name, parent) };
            layer.Root.pivot = new Vector2(0.5f, 0.5f);
            layer.Group = layer.Root.gameObject.AddComponent<CanvasGroup>();
            layer.Group.blocksRaycasts = false;
            layer.Group.interactable = false;

            // 텍스트 오프닝 배경색 (컷 그림이 없을 때)
            layer.Backdrop = AdUi.Image(layer.Root, null, backColor);
            layer.Backdrop.raycastTarget = false;

            // 컷 그림 (있을 때만)
            var cutRt = AdUi.Stretch("Cut", layer.Root);
            layer.Cut = AdUi.Image(cutRt, null, Color.white);
            layer.Cut.color = Color.white;
            layer.Cut.preserveAspect = true;
            layer.Cut.raycastTarget = false;
            cutRt.gameObject.SetActive(false);

            // 스탠딩 (표정)
            layer.PortraitRt = AdUi.Rect("Portrait", layer.Root, new Vector2(0.15f, 0.30f), new Vector2(0.85f, 0.80f));
            layer.Portrait = AdUi.Image(layer.PortraitRt, null, Color.white);
            layer.Portrait.color = Color.white;
            layer.Portrait.preserveAspect = true;
            layer.Portrait.raycastTarget = false;
            layer.PortraitRt.gameObject.SetActive(false);
            return layer;
        }

        private void OnDestroy()
        {
            if (title != null) title.Started -= OnTitleStarted;
        }
    }
}
