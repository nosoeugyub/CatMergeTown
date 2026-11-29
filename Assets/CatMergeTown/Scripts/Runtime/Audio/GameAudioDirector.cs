using System;
using System.Collections.Generic;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Audio
{
    /// <summary>
    /// 연출 이펙트·사운드 연결 (T-026, 메커닉 §5 연출 · 콘텐츠 §4 SFX/BGM).
    /// - 머지(BoardView.Merged) → 머지 효과음 + 결과 칸에 머지 팝
    /// - 생산(GeneratorService.Produced) → 생산 효과음 + 나온 칸에 이펙트
    /// - 납품(OrderService.OrderCompleted) → 납품 효과음 + 주민 반응(대사 창 위 하트)
    /// - 복구 단계 전환(RestoreSceneView.TransitionStarted, 없으면 RestoreService.StageChanged) → 복구 효과음 + 대표 장소 이펙트
    /// - 증강 선택 → AugmentSelectionView 가 GameAudio.Play(AugmentSelect) 를 부른다 (획득 연출은 그 화면이 그린다)
    /// - 버튼 탭 → 씬의 모든 Button 에 버튼 효과음을 붙인다 (같은 프레임에 다른 효과음이 나면 생략)
    /// - BGM: 타이틀·오프닝·로비 화면이면 로비 곡, 마을 진행 중이면 마을 곡. 화면이 바뀌면 곡을 바꾼다.
    /// 마을이 바뀌면 서비스 인스턴스가 새로 만들어지므로 매 프레임 참조를 비교해 다시 연결한다.
    /// 효과음·이펙트는 프레임 끝(LateUpdate)에 한 번에 정리해 같은 이벤트를 1회만 낸다.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameAudioDirector : MonoBehaviour
    {
        [SerializeField] private AudioFxConfig config;

        [Tooltip("머지 보드 화면 (비우면 씬에서 찾는다)")]
        [SerializeField] private BoardScreenController screen;

        [Tooltip("로비 BGM 을 트는 화면들 (비우면 씬에서 찾는다)")]
        [SerializeField] private LobbyScreenView lobby;
        [SerializeField] private TitleScreenView title;
        [SerializeField] private OpeningView opening;

        [Tooltip("씬의 모든 Button 에 버튼 효과음을 붙인다")]
        [SerializeField] private bool hookAllButtons = true;

        private readonly SfxQueue _sfx = new SfxQueue();
        private readonly FxBurstPlayer _fx = new FxBurstPlayer();
        private readonly HashSet<Button> _hookedButtons = new HashSet<Button>();
        private float _nextButtonScan;
        private bool _initialized;

        // 연결된 대상 (바뀌면 다시 연결)
        private BoardView _board;
        private GeneratorService _generators;
        private OrderService _orders;
        private RestoreSceneView _restoreView;
        private RestoreService _restoreService;

        // BGM
        private AudioSource _sfxSource;
        private AudioSource _bgmSource;
        private AudioClip _targetBgmClip;
        private bool _fadingOut;
        private bool _fadingIn;

        public AudioFxConfig Config
        {
            get => config;
            set
            {
                config = value;
                _sfx.YieldButton = config == null || config.buttonSfxYieldsToEventSfx;
            }
        }

        public BoardScreenController Screen
        {
            get => screen;
            set => screen = value;
        }

        public LobbyScreenView Lobby
        {
            get => lobby;
            set => lobby = value;
        }

        public TitleScreenView Title
        {
            get => title;
            set => title = value;
        }

        public OpeningView Opening
        {
            get => opening;
            set => opening = value;
        }

        public bool HookAllButtons
        {
            get => hookAllButtons;
            set => hookAllButtons = value;
        }

        /// <summary>
        /// 생산기 서비스를 직접 정한다 (테스트용). null 이면 보드의 BoardGeneratorController.Service 를 쓴다.
        /// </summary>
        public GeneratorService GeneratorsOverride { get; set; }

        public SfxQueue Sfx => _sfx;
        public FxBurstPlayer Fx => _fx;

        /// <summary>지금 틀고 있는(틀려는) 배경음.</summary>
        public BgmTrack CurrentBgm { get; private set; }

        /// <summary>배경음을 바꾼 횟수 (테스트용).</summary>
        public int BgmChangeCount { get; private set; }

        public AudioSource BgmSource => _bgmSource;
        public AudioSource SfxSource => _sfxSource;

        /// <summary>효과음 1개를 냈다 (재생 클립이 없어도 알린다).</summary>
        public event Action<SfxEvent> SfxPlayed;

        /// <summary>배경음이 바뀌었다.</summary>
        public event Action<BgmTrack> BgmChanged;

        // ───────── 생명 주기 ─────────

        private void OnEnable() => Initialize();

        private void OnDisable() => Shutdown();

        private void LateUpdate()
        {
            Sync();
            RefreshBgm();
            if (hookAllButtons && Time.unscaledTime >= _nextButtonScan)
            {
                _nextButtonScan = Time.unscaledTime + (config != null ? config.buttonScanIntervalSec : 0.5f);
                ScanButtons();
            }
            FlushSfx();
            float dt = Time.unscaledDeltaTime; // 연출은 게임 시간 배율과 무관
            _fx.Tick(dt);
            TickBgm(dt);
        }

        /// <summary>켜기 (플레이 중엔 OnEnable, EditMode 테스트는 직접 부른다).</summary>
        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            GameAudio.Active = this;
            _sfx.YieldButton = config == null || config.buttonSfxYieldsToEventSfx;
            EnsureSources();
            FindMissingRefs();
            Sync();
            RefreshBgm();
        }

        public void Shutdown()
        {
            if (!_initialized) return;
            _initialized = false;
            if (GameAudio.Active == this) GameAudio.Active = null;
            SetBoard(null);
            SetGenerators(null);
            SetOrders(null);
            SetRestoreView(null);
            SetRestoreService(null);
            _fx.Clear();
        }

        private void EnsureSources()
        {
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
            }
            if (_bgmSource == null)
            {
                _bgmSource = gameObject.AddComponent<AudioSource>();
                _bgmSource.playOnAwake = false;
                _bgmSource.loop = true;
                _bgmSource.volume = 0f;
            }
        }

        private void FindMissingRefs()
        {
            if (screen == null) screen = FindObjectOfType<BoardScreenController>(true);
            if (lobby == null) lobby = FindObjectOfType<LobbyScreenView>(true);
            if (title == null) title = FindObjectOfType<TitleScreenView>(true);
            if (opening == null) opening = FindObjectOfType<OpeningView>(true);
        }

        // ───────── 이벤트 연결 ─────────

        /// <summary>보드·생산기·주문·복구 참조가 바뀌었으면 다시 연결한다.</summary>
        public void Sync()
        {
            SetBoard(screen != null ? screen.Board : null);

            var gen = GeneratorsOverride;
            if (gen == null && _board != null)
            {
                var ctrl = _board.GetComponent<BoardGeneratorController>();
                if (ctrl != null) gen = ctrl.Service;
            }
            SetGenerators(gen);

            SetOrders(screen != null ? screen.Orders : null);

            // 복구: 연출 화면이 있으면 연출 시작에 맞추고, 없으면 단계 변경 이벤트로 낸다.
            var view = screen != null ? screen.RestoreView : null;
            SetRestoreView(view);
            SetRestoreService(view == null && screen != null ? screen.Restore : null);
        }

        private void SetBoard(BoardView b)
        {
            if (ReferenceEquals(_board, b)) return;
            if (_board != null) _board.Merged -= OnMerged;
            _board = b;
            if (_board != null) _board.Merged += OnMerged;
        }

        private void SetGenerators(GeneratorService g)
        {
            if (ReferenceEquals(_generators, g)) return;
            if (_generators != null) _generators.Produced -= OnProduced;
            _generators = g;
            if (_generators != null) _generators.Produced += OnProduced;
        }

        private void SetOrders(OrderService o)
        {
            if (ReferenceEquals(_orders, o)) return;
            if (_orders != null) _orders.OrderCompleted -= OnOrderCompleted;
            _orders = o;
            if (_orders != null) _orders.OrderCompleted += OnOrderCompleted;
        }

        private void SetRestoreView(RestoreSceneView v)
        {
            if (ReferenceEquals(_restoreView, v)) return;
            if (_restoreView != null) _restoreView.TransitionStarted -= OnRestoreTransition;
            _restoreView = v;
            if (_restoreView != null) _restoreView.TransitionStarted += OnRestoreTransition;
        }

        private void SetRestoreService(RestoreService r)
        {
            if (ReferenceEquals(_restoreService, r)) return;
            if (_restoreService != null) _restoreService.StageChanged -= OnRestoreStageChanged;
            _restoreService = r;
            if (_restoreService != null) _restoreService.StageChanged += OnRestoreStageChanged;
        }

        private void OnMerged(MergeEvent e)
        {
            RequestSfx(SfxEvent.Merge);
            SpawnOnBoardCell(FxEvent.MergePop, e.Cell);
        }

        private void OnProduced(string genId, Vector2Int cell, ItemRef item)
        {
            RequestSfx(SfxEvent.Produce);
            SpawnOnBoardCell(FxEvent.Produce, cell);
        }

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            RequestSfx(SfxEvent.Deliver);
            // 주민 반응: 감사 대사 창(T-024) 위, 없으면 주문 패널 위.
            RectTransform target = null;
            if (screen != null && screen.Dialogue != null && screen.Dialogue.gameObject.activeInHierarchy)
                target = screen.Dialogue.transform as RectTransform;
            if (target == null && screen != null && screen.OrderPanel != null)
                target = screen.OrderPanel.transform as RectTransform;
            SpawnOnRect(FxEvent.Deliver, target);
        }

        private void OnRestoreTransition(RestoreTransition t)
        {
            RequestSfx(SfxEvent.RestoreStage);
            SpawnOnRect(FxEvent.RestoreStage, _restoreView != null ? _restoreView.transform as RectTransform : null);
        }

        private void OnRestoreStageChanged(RestoreStageChange change) => RequestSfx(SfxEvent.RestoreStage);

        // ───────── 이펙트 ─────────

        private void SpawnOnBoardCell(FxEvent evt, Vector2Int cell)
        {
            if (config == null || _board == null || _board.Model == null) return;
            var layout = _board.Layout;
            // 보드 RectTransform 의 가운데 원점 = 조각 표시와 같은 좌표. 조각보다 위에 그린다.
            _fx.Spawn(config.GetFx(evt), _board.BoardRect, layout.CellCenter(cell), layout.CellSize);
        }

        private void SpawnOnRect(FxEvent evt, RectTransform target)
        {
            if (config == null || target == null) return;
            var entry = config.GetFx(evt);
            if (entry == null) return;
            var size = target.rect.size;
            float baseSize = Mathf.Min(size.x, size.y);
            _fx.Spawn(entry, target, entry.offset * baseSize, baseSize);
        }

        // ───────── 효과음 ─────────

        /// <summary>효과음 요청 (이번 프레임 끝에 1회 재생).</summary>
        public void RequestSfx(SfxEvent evt) => _sfx.Request(evt);

        /// <summary>모인 효과음을 재생한다 (LateUpdate, 테스트는 직접).</summary>
        public void FlushSfx()
        {
            if (_sfx.PendingCount == 0) return;
            foreach (var evt in _sfx.Flush())
            {
                var entry = config != null ? config.GetSfx(evt) : null;
                if (entry != null && entry.clip != null && _sfxSource != null && Application.isPlaying)
                    _sfxSource.PlayOneShot(entry.clip, entry.volume);
                SfxPlayed?.Invoke(evt);
            }
        }

        // ───────── 버튼 ─────────

        /// <summary>씬의 버튼(꺼진 것 포함)을 훑어 새 버튼에 효과음을 붙인다. 화면은 런타임에 만들어지므로 주기적으로 부른다.</summary>
        public void ScanButtons()
        {
            _hookedButtons.RemoveWhere(b => b == null);
            foreach (var b in FindObjectsOfType<Button>(true)) HookButton(b);
        }

        /// <summary>버튼 1개에 효과음을 붙인다 (이미 붙었으면 false).</summary>
        public bool HookButton(Button button)
        {
            if (button == null || !_hookedButtons.Add(button)) return false;
            button.onClick.AddListener(OnButtonClicked);
            return true;
        }

        private void OnButtonClicked() => RequestSfx(SfxEvent.Button);

        // ───────── BGM ─────────

        /// <summary>지금 화면 상태로 배경음을 정한다 (바뀌면 교체). 정한 곡을 돌려준다.</summary>
        public BgmTrack RefreshBgm()
        {
            bool lobbyLike = (lobby != null && lobby.IsShown) || (title != null && title.IsShown) ||
                             (opening != null && opening.IsShown);
            bool village = screen != null && screen.Orders != null;
            var track = BgmSelector.Decide(lobbyLike, village);
            if (track != BgmTrack.None && track != CurrentBgm) SwitchBgm(track);
            return CurrentBgm;
        }

        private void SwitchBgm(BgmTrack track)
        {
            CurrentBgm = track;
            BgmChangeCount++;
            _targetBgmClip = config != null ? config.GetBgm(track) : null;
            EnsureSources();
            float fade = config != null ? config.bgmFadeSec : 0f;
            if (fade <= 0f || _bgmSource.clip == null || !_bgmSource.isPlaying)
            {
                ApplyBgmClip();
                _bgmSource.volume = BgmVolume;
                _fadingOut = _fadingIn = false;
            }
            else
            {
                _fadingOut = true;
                _fadingIn = false;
            }
            BgmChanged?.Invoke(track);
        }

        private float BgmVolume => config != null ? config.bgmVolume : 1f;

        private void ApplyBgmClip()
        {
            _bgmSource.clip = _targetBgmClip;
            _bgmSource.loop = true;
            if (_targetBgmClip != null && Application.isPlaying) _bgmSource.Play();
            else _bgmSource.Stop();
        }

        private void TickBgm(float dt)
        {
            if (_bgmSource == null || (!_fadingOut && !_fadingIn)) return;
            float half = Mathf.Max(0.01f, (config != null ? config.bgmFadeSec : 0f) * 0.5f);
            float step = BgmVolume * dt / half;
            if (_fadingOut)
            {
                _bgmSource.volume = Mathf.Max(0f, _bgmSource.volume - step);
                if (_bgmSource.volume > 0f) return;
                ApplyBgmClip();
                _fadingOut = false;
                _fadingIn = true;
                return;
            }
            _bgmSource.volume = Mathf.Min(BgmVolume, _bgmSource.volume + step);
            if (_bgmSource.volume >= BgmVolume) _fadingIn = false;
        }
    }
}
