using CatMergeTown.Ads;
using CatMergeTown.Dialogue;
using CatMergeTown.Tutorial;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 섬 홈 튜토리얼 화면 (T-097, first_flow_island_home.md §1 2~5 · 가십하버 초반 흐름).
    /// 1. 튜토리얼을 마치지 않고 섬 홈에 들어오면 카메라가 첫 마을(무너진 집터, LobbyLayout 핀 위치)을 비추고
    ///    그 자리에 핀포인트를 띄운다. 짧은 대사(TutorialScript.islandLines)를 터치로 넘긴다 (한 글자씩, 다 보인 뒤 터치 = 다음).
    /// 2. 화면이 어두워지고 손가락이 오른쪽 아래 [머지] 하나만 가리킨다. 지도 끌기·핀·퀘스트 말풍선 등 다른 입력은 막는다.
    /// 3. [머지] → 보드가 열리고 보드 등장 연출(BoardView.PlayAppearWave)이 끝나면 마을 1 튜토리얼 첫 단계(주문 소개)가 시작된다.
    ///    그동안 마을 1 튜토리얼 안내(TutorialGuideView)는 잡아 둔다.
    /// 4. 진행은 기기 저장(SaveData.islandTutorialStep)에 기록한다. 마친 뒤에는 다시 나오지 않는다.
    /// LobbyScreenView 가 플레이 중에 붙인다 (섬 홈 = pinsEnterVillage false). EditMode 테스트는 Init·Tick·Tap 을 직접 부른다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IslandHomeTutorialView : MonoBehaviour
    {
        public const string OverlayName = "IslandTutorialOverlay";

        /// <summary>대사 단계 덮개 (살짝 어둡게 — 집터가 보이게).</summary>
        private static readonly Color DialogueDim = new Color(0f, 0f, 0f, 0.25f);

        /// <summary>[머지] 안내 덮개 (어둡게 — [머지] 만 밝게).</summary>
        private static readonly Color MergeDim = new Color(0f, 0f, 0f, 0.6f);

        /// <summary>[머지] 버튼을 덮개 위로 올리는 정렬 차이.</summary>
        private const int RaiseSortingOffset = 10;

        private LobbyScreenView _lobby;
        private IslandHomeTutorial _tutorial;
        private TutorialGuideView _guide;
        private TutorialScript _script;
        private ITutorialProgressStore _store, _boardStore;
        private readonly DialogueTypewriter _typer = new DialogueTypewriter();
        private float _time, _appearLeft;
        private string _villageId;

        // UI
        private RectTransform _root, _box, _pinpoint, _finger;
        private Image _blockerImage;
        private Button _blocker;
        private TMP_Text _speaker, _text, _advanceMark;
        private RectTransform _portraitClip;
        private Image _portrait;
        private Canvas _raisedCanvas;
        private GraphicRaycaster _raisedRaycaster;

        // ───────── 연결 ─────────

        /// <summary>마을 1 튜토리얼 문구·손가락 그림 (없으면 Guide 의 것, 그것도 없으면 기본값).</summary>
        public TutorialScript Script
        {
            get => _script != null ? _script : (_guide != null ? _guide.Script : TutorialScript.DefaultInstance);
            set => _script = value;
        }

        /// <summary>마을 1 보드 튜토리얼 안내 화면. 섬 홈 안내·보드 등장이 끝날 때까지 잡아 둔다.</summary>
        public TutorialGuideView Guide
        {
            get => _guide;
            set
            {
                if (_guide != null && _guide != value) _guide.Hold = null;
                _guide = value;
                if (_guide != null) _guide.Hold = HoldsBoardGuide;
            }
        }

        private NpcDialogueView _dialogue;

        /// <summary>
        /// T-099: 보드 주민 대사 창. 섬 홈 안내·보드 등장이 끝날 때까지 잡아 둔다 (인트로 중 뒤에서 열린 주문 1 요청 대사가
        /// 섬 홈 아래에서 다 출력된 채 남아 마을 1 튜토리얼 안내를 가리지 않게). 정하지 않으면 Init 이 로비의 보드 화면에서 찾는다.
        /// </summary>
        public NpcDialogueView Dialogue
        {
            get => _dialogue;
            set
            {
                if (_dialogue != null && _dialogue != value) _dialogue.Hold = null;
                _dialogue = value;
                if (_dialogue != null) _dialogue.Hold = HoldsBoardGuide;
            }
        }

        /// <summary>선택: 진행 저장소 (정하지 않으면 기기 저장 파일, 없으면 PlayerPrefs/메모리).</summary>
        public ITutorialProgressStore Store
        {
            get => _store;
            set { _store = value; _tutorial = null; }
        }

        /// <summary>선택: 마을 1 보드 튜토리얼 저장소 (이미 진행한 저장본이면 섬 홈 안내를 하지 않는다).</summary>
        public ITutorialProgressStore BoardStore
        {
            get => _boardStore;
            set { _boardStore = value; _tutorial = null; }
        }

        /// <summary>
        /// T-099: true 인 동안 대사 글자 출력·터치를 멈춘다. 인트로 컷 5 가 드러나기 시작할 때 섬 홈이 먼저 열리는데,
        /// 인트로가 끝날 때까지는 인트로 화면이 위에서 터치를 받으므로 첫 줄을 그 뒤에 처음부터 보여 준다.
        /// 플레이 중에는 씬의 OpeningView.IsPlaying 을 쓴다 (Init 이 연결). EditMode 테스트는 직접 넣는다.
        /// </summary>
        public System.Func<bool> CoverHold { get; set; }

        /// <summary>
        /// 12-06: 대사 상자 위 말하는 캐릭터 반신 그림(나비·모카). 이름(displayName)으로 찾는다.
        /// 정하지 않으면 Init 이 씬의 인트로 대본(OpeningScript.characters)에서 가져온다.
        /// </summary>
        public CatMergeTown.Opening.CharacterSpriteSet Characters { get; set; }

        /// <summary>지금 대사 상자 위에 보이는 캐릭터 그림 (없으면 null).</summary>
        public Sprite ShownPortrait => IsOverlayVisible && _portraitClip != null && _portraitClip.gameObject.activeSelf ? _portrait.sprite : null;

        private Sprite PortraitOf(string speaker)
        {
            if (Characters == null || Characters.characters == null || string.IsNullOrEmpty(speaker)) return null;
            foreach (var c in Characters.characters)
                if (c != null && c.displayName == speaker) return c.normal;
            return null;
        }

        /// <summary>인트로가 아직 화면을 덮고 있다 (대사 출력·터치 대기).</summary>
        public bool IsCovered => CoverHold != null && CoverHold();

        public void Init(LobbyScreenView lobby)
        {
            if (_lobby != null) Detach();
            _lobby = lobby;
            if (_lobby == null) return;
            _lobby.Shown += OnShown;
            _lobby.VillageEntered += OnVillageEntered;
            _lobby.InputLock = () => _tutorial != null && _tutorial.LocksIslandInput && _lobby.IsShown;
            _lobby.MergeLock = () => _tutorial != null && _tutorial.LocksMerge && _lobby.IsShown;
            if (_guide == null && Application.isPlaying) Guide = FindObjectOfType<TutorialGuideView>(true);
            if (_dialogue == null)
            {
                var screen = _lobby.Screen != null ? _lobby.Screen : (_guide != null ? _guide.Controller : null);
                if (screen != null && screen.Dialogue != null) Dialogue = screen.Dialogue;
            }
            if (CoverHold == null && Application.isPlaying)
            {
                var opening = FindObjectOfType<CatMergeTown.Opening.OpeningView>(true);
                if (opening != null) CoverHold = () => opening != null && opening.IsPlaying;
            }
            if (Characters == null && Application.isPlaying)
            {
                var opening = FindObjectOfType<CatMergeTown.Opening.OpeningView>(true);
                if (opening != null && opening.Script != null) Characters = opening.Script.characters;
            }
            if (_lobby.IsShown) OnShown();
        }

        private void Detach()
        {
            if (_lobby == null) return;
            _lobby.Shown -= OnShown;
            _lobby.VillageEntered -= OnVillageEntered;
            _lobby.InputLock = null;
            _lobby.MergeLock = null;
        }

        private void OnDestroy()
        {
            Detach();
            if (_guide != null) _guide.Hold = null;
            if (_dialogue != null) _dialogue.Hold = null;
        }

        /// <summary>진행 (처음 쓸 때 저장소를 정해 만든다).</summary>
        public IslandHomeTutorial Tutorial
        {
            get
            {
                if (_tutorial != null) return _tutorial;
                var boot = _lobby != null ? _lobby.Boot : null;
                var store = _store
                            ?? (boot != null && boot.Save != null ? boot.Save.IslandTutorialStore : null)
                            ?? (Application.isPlaying ? new IslandPlayerPrefsStore() : (ITutorialProgressStore)new MemoryTutorialProgressStore());
                var boardStore = _boardStore
                                 ?? (boot != null && boot.Screen != null ? boot.Screen.TutorialStore : null)
                                 ?? (boot != null && boot.Save != null ? boot.Save.TutorialStore : null);
                _tutorial = new IslandHomeTutorial(Script, store, boardStore);
                _tutorial.StepChanged += OnStepChanged;
                return _tutorial;
            }
        }

        /// <summary>마을 1 튜토리얼 안내를 잡아 두는가: 섬 홈이 떠 있거나, 섬 홈 안내·보드 등장 중.</summary>
        private bool HoldsBoardGuide() =>
            (_lobby != null && _lobby.IsShown) || (_tutorial != null && _tutorial.HoldsBoardTutorial);

        // ───────── 상태 (테스트) ─────────

        public IslandHomeStep Step => _tutorial != null ? _tutorial.Step : IslandHomeStep.NotStarted;
        public bool IsOverlayVisible => _root != null && _root.gameObject.activeSelf;
        public bool IsPinpointVisible => IsOverlayVisible && _pinpoint != null && _pinpoint.gameObject.activeSelf;
        public bool IsFingerVisible => IsOverlayVisible && _finger != null && _finger.gameObject.activeSelf;
        public string ShownText => IsOverlayVisible && _text != null ? _text.text : "";
        public string ShownSpeaker => IsOverlayVisible && _speaker != null ? _speaker.text : "";
        public bool IsTextComplete => IsOverlayVisible && _typer.IsComplete;

        /// <summary>안내 덮개(화면 전체 입력 막기)가 켜져 있다.</summary>
        public bool IsBlockerActive => IsOverlayVisible && _blockerImage != null && _blockerImage.raycastTarget;

        /// <summary>[머지] 버튼이 덮개 위로 올라와 있다 (덮개보다 높은 정렬 + 자체 입력).</summary>
        public bool IsMergeButtonRaised => _raisedCanvas != null && _raisedCanvas.enabled && _raisedCanvas.overrideSorting;

        /// <summary>핀포인트가 가리키는 지도 위치 (정규화).</summary>
        public Vector2 PinpointMapPosition { get; private set; }

        /// <summary>보드 등장 연출 남은 시간 (초).</summary>
        public float BoardAppearRemaining => _tutorial != null && _tutorial.Step == IslandHomeStep.BoardAppearing ? _appearLeft : 0f;

        public RectTransform OverlayRect => _root;
        public RectTransform FingerRect => _finger;
        public RectTransform BoxRect => _box;

        // ───────── 흐름 ─────────

        private void OnShown()
        {
            var t = Tutorial;
            _villageId = _lobby.CurrentVillageId;
            if (!t.TryBegin(_villageId) || t.Step == IslandHomeStep.BoardAppearing)
            {
                Refresh();
                return;
            }
            // 첫 마을(무너진 집터)을 가깝게 비춘다 = 첫 번째 핀포인트
            PinpointMapPosition = _lobby.GetPinPosition(_villageId);
            _lobby.FocusCamera(PinpointMapPosition);
            BeginLine();
            Refresh();
        }

        private void OnStepChanged(IslandHomeStep step)
        {
            if (step == IslandHomeStep.Dialogue || step == IslandHomeStep.PressMerge) BeginLine();
            Refresh();
        }

        private void BeginLine()
        {
            var line = _tutorial != null ? _tutorial.CurrentLine : null;
            _typer.CharsPerSecond = Script.charsPerSecond;
            _typer.Begin(line != null ? line.text : "");
        }

        /// <summary>[머지] 를 눌러 보드가 열렸다 → 보드 등장 연출이 끝나기를 기다린다.</summary>
        private void OnVillageEntered(string villageId)
        {
            if (_tutorial == null || !_tutorial.MergePressed()) return;
            var board = _lobby.Boot != null ? _lobby.Boot.Board : null;
            _appearLeft = board != null ? board.PlayAppearWave() : 0f;
            if (_appearLeft <= 0f) FinishBoardAppear();
        }

        private void FinishBoardAppear()
        {
            if (_tutorial == null || !_tutorial.BoardAppeared()) return;
            _appearLeft = 0f;
            // 섬 홈 안내 끝 → 마을 1 튜토리얼 첫 단계(주문 소개)를 처음부터 보여 준다
            if (_guide != null) _guide.RestartText();
        }

        private void Update() => Tick(Time.unscaledDeltaTime);

        /// <summary>글자 출력·손가락·보드 등장 시간을 흘린다 (Update, 테스트에서는 직접).</summary>
        public void Tick(float deltaSec)
        {
            float dt = Mathf.Max(0f, deltaSec);
            _time += dt;
            if (_tutorial != null && _tutorial.Step == IslandHomeStep.BoardAppearing)
            {
                _appearLeft -= dt;
                if (_appearLeft <= 0f) FinishBoardAppear();
            }
            if (IsOverlayVisible && !IsCovered) _typer.Tick(dt);
            Refresh();
        }

        /// <summary>
        /// 덮개 터치 1회. 대사 단계: 출력 중이면 전부 보이기, 다 보였으면 다음 줄 (마지막 줄 다음 = [머지] 안내).
        /// [머지] 안내 단계: 아무것도 하지 않는다 ([머지] 만 받는다).
        /// </summary>
        public DialogueTapResult Tap()
        {
            if (_tutorial == null || _tutorial.Step != IslandHomeStep.Dialogue || !IsOverlayVisible || IsCovered) return DialogueTapResult.None;
            var r = _typer.Tap();
            if (r == DialogueTapResult.Advance) _tutorial.AdvanceLine();
            Refresh();
            return r;
        }

        // ───────── 그리기 ─────────

        public void Refresh()
        {
            var step = _tutorial != null ? _tutorial.Step : IslandHomeStep.NotStarted;
            bool show = _lobby != null && _lobby.IsShown && (step == IslandHomeStep.Dialogue || step == IslandHomeStep.PressMerge);
            if (show) BuildUi();
            var quest = _lobby != null ? _lobby.GetComponent<LobbyQuestLayer>() : null;
            if (quest != null) quest.ApplyInputLock();
            SetMergeRaised(show && step == IslandHomeStep.PressMerge);
            if (_root == null) return;
            _root.gameObject.SetActive(show);
            if (!show) return;
            _root.SetAsLastSibling();

            bool merge = step == IslandHomeStep.PressMerge;
            var line = _tutorial.CurrentLine;
            _text.text = line != null ? line.text : "";
            _text.maxVisibleCharacters = _typer.MaxVisibleCharacters;
            _speaker.text = line != null ? line.speaker : "";
            _speaker.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(_speaker.text));
            var face = merge ? null : PortraitOf(_speaker.text);
            if (face != null) CmtImage.ApplyIcon(_portrait, face);
            _portraitClip.gameObject.SetActive(face != null);
            _blockerImage.color = merge ? MergeDim : DialogueDim;
            bool mark = !merge && _typer.IsComplete;
            _advanceMark.gameObject.SetActive(mark);

            PlacePinpoint(!merge);
            PlaceBoxAndFinger(merge);
        }

        /// <summary>집터 위 핀포인트: 지도 위치를 화면 좌표로 옮겨 덮개 위에 그린다 (통통 튀며 강조).</summary>
        private void PlacePinpoint(bool on)
        {
            _pinpoint.gameObject.SetActive(on);
            var map = _lobby.MapRect;
            if (!on || map == null) return;
            var size = map.rect.size;
            var local = new Vector2((PinpointMapPosition.x - map.pivot.x) * size.x, (PinpointMapPosition.y - map.pivot.y) * size.y);
            Vector2 p = _root.InverseTransformPoint(map.TransformPoint(local));
            float bob = TutorialBoxLayout.FingerBob * Mathf.Abs(Mathf.Sin(_time * 4f));
            _pinpoint.anchoredPosition = p - _root.rect.center + new Vector2(0f, bob);
            float pulse = 1f + TutorialBoxLayout.HighlightPulse * Mathf.Sin(_time * 6f);
            _pinpoint.localScale = Vector3.one * pulse;
        }

        private void PlaceBoxAndFinger(bool merge)
        {
            var btn = _lobby.MergeButton;
            var target = btn != null ? (RectTransform)btn.transform : null;
            bool finger = merge && target != null;
            _finger.gameObject.SetActive(finger);

            // 대사 단계: 화면 아래쪽 / [머지] 안내: [머지] 바로 위에 한 줄 (손가락과 겹치지 않게 그 위)
            float yMin = 0.08f, yMax = 0.22f;
            if (finger)
            {
                var c = new Vector3[4];
                target.GetWorldCorners(c);
                Vector2 min = _root.InverseTransformPoint(c[0]);
                Vector2 max = _root.InverseTransformPoint(c[2]);
                float bob = TutorialBoxLayout.FingerBob * Mathf.Sin(_time * 5f);
                var center = (min + max) * 0.5f;
                _finger.anchoredPosition = new Vector2(center.x, max.y + TutorialBoxLayout.FingerGap + bob) - _root.rect.center;
                float h = _root.rect.height;
                if (h > 1f)
                {
                    float top01 = (max.y - _root.rect.yMin + TutorialBoxLayout.FingerGap + TutorialBoxLayout.FingerSize.y) / h;
                    yMin = Mathf.Clamp(top01 + 0.01f, 0f, 0.8f);
                    yMax = yMin + 0.12f;
                }
            }
            _box.anchorMin = new Vector2(0.06f, yMin);
            _box.anchorMax = new Vector2(0.94f, yMax);
            _box.offsetMin = _box.offsetMax = Vector2.zero;
        }

        /// <summary>[머지] 안내 중에는 [머지] 버튼을 덮개 위로 올린다 (덮개가 나머지 입력을 모두 받는다).</summary>
        private void SetMergeRaised(bool raise)
        {
            var btn = _lobby != null ? _lobby.MergeButton : null;
            if (btn == null) return;
            if (raise)
            {
                if (_raisedCanvas == null || _raisedCanvas.gameObject != btn.gameObject)
                {
                    _raisedCanvas = btn.GetComponent<Canvas>();
                    if (_raisedCanvas == null) _raisedCanvas = btn.gameObject.AddComponent<Canvas>();
                    _raisedRaycaster = btn.GetComponent<GraphicRaycaster>();
                    if (_raisedRaycaster == null) _raisedRaycaster = btn.gameObject.AddComponent<GraphicRaycaster>();
                }
                var rootCanvas = _lobby.RootRect != null ? _lobby.RootRect.GetComponent<Canvas>() : null;
                _raisedCanvas.enabled = true;
                _raisedCanvas.overrideSorting = true;
                _raisedCanvas.sortingOrder = (rootCanvas != null ? rootCanvas.sortingOrder : 0) + RaiseSortingOffset;
                _raisedRaycaster.enabled = true;
                if (!UiTween.IsLooping(btn.transform)) UiTween.PulseLoop(btn.transform);
            }
            else if (_raisedCanvas != null)
            {
                // 꺼 두기만 하면 안 된다: 버튼에 붙은 Canvas 를 끄면 그 아래 그래픽이 통째로 안 그려져
                // 안내가 끝난 뒤 [머지] 버튼이 사라진다 (폰에서 보드 → [홈] 복귀 후 재현). 붙였던 컴포넌트를 떼어 낸다.
                if (UiTween.IsLooping(btn.transform)) UiTween.StopLoop(btn.transform);
                if (_raisedRaycaster != null) DestroyComponent(_raisedRaycaster); // GraphicRaycaster 는 Canvas 를 요구하므로 먼저
                DestroyComponent(_raisedCanvas);
                _raisedRaycaster = null;
                _raisedCanvas = null;
            }
        }

        private static void DestroyComponent(Component c)
        {
            if (c == null) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        /// <summary>덮개 정렬 (로비 루트 Canvas 와 같은 층, 형제 중 맨 위).</summary>
        public int RaisedMergeSortingOrder => _raisedCanvas != null ? _raisedCanvas.sortingOrder : 0;

        private void BuildUi()
        {
            if (_root != null || _lobby == null || _lobby.RootRect == null) return;
            var s = Script;
            _root = AdUi.Stretch(OverlayName, _lobby.RootRect);

            // 화면 전체 덮개 = 다른 입력 막기 + 대사 넘기기 터치
            var blockRt = AdUi.Stretch("Blocker", _root);
            FullBleedRect.Attach(blockRt);
            _blockerImage = CmtImage.CreateSolidImage(blockRt, DialogueDim); // 반투명 덮개 (단색)
            _blockerImage.raycastTarget = true;
            _blocker = blockRt.gameObject.AddComponent<Button>();
            _blocker.targetGraphic = _blockerImage;
            _blocker.transition = Selectable.Transition.None;
            _blocker.onClick.AddListener(() => Tap());

            // 첫 번째 핀포인트 (무너진 집터)
            _pinpoint = AdUi.Rect("Pinpoint", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _pinpoint.pivot = new Vector2(0.5f, 0.05f); // 핀 끝이 집터 위치
            var layout = _lobby.Layout;
            _pinpoint.sizeDelta = layout != null ? layout.pinSize : new Vector2(160f, 160f);
            CmtImage.CreateIconImage(_pinpoint, layout != null ? layout.pinOpen : null, s.highlightColor).raycastTarget = false;

            // 손가락 ([머지] 위)
            _finger = AdUi.Rect("Finger", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _finger.sizeDelta = TutorialBoxLayout.FingerSize;
            if (s.fingerSprite != null) CmtImage.CreateIconImage(_finger, s.fingerSprite, Color.white).raycastTarget = false;
            else
            {
                var arrow = AdUi.Text(AdUi.Stretch("Arrow", _finger), "▼", 96, s.highlightColor);
                arrow.raycastTarget = false;
                arrow.outlineColor = new Color(0f, 0f, 0f, 0.6f);
                arrow.outlineWidth = 0.2f;
            }

            // 말하는 캐릭터 반신 (12-06, 주민 대사 창과 같은 반신 규칙): 상자 위 끝이 허리, 상자 뒤에 그린다
            _portraitClip = HalfBodyPortrait.AddClip(AdUi.Rect("Portrait", _root, new Vector2(0.74f, 0.22f), new Vector2(0.74f, 0.22f)));
            HalfBodyPortrait.PlaceClipAt(_portraitClip, new Vector2(0.74f, 0.22f));
            var body = AdUi.Rect("Body", _portraitClip, Vector2.zero, Vector2.zero);
            HalfBodyPortrait.PlaceInClip(body);
            _portrait = CmtImage.CreateIconImage(body); // Simple + Preserve Aspect
            _portrait.raycastTarget = false;
            _portraitClip.gameObject.SetActive(false);

            // 대사 상자 (마을 1 튜토리얼 안내 상자와 같은 모양)
            _box = AdUi.Rect("Box", _root, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.22f));
            CmtImage.CreateSlicedImage(_box, s.boxSprite, new Color(1f, 0.97f, 0.9f, 0.96f)).raycastTarget = false; // ui_panel: Sliced
            _text = AdUi.Text(AdUi.Rect("Text", _box, new Vector2(DialogueBoxSpec.TextLeft, DialogueBoxSpec.TextBottom), new Vector2(DialogueBoxSpec.TextRight, DialogueBoxSpec.TextTop)), "", 36,
                new Color(0.25f, 0.18f, 0.14f, 1f));
            CmtText.Fit(_text, TextSlots.TutorialText);
            DialogueStyle.Body(_text); // 12-05 대화창 폴리싱
            _text.alignment = TextAlignmentOptions.MidlineLeft; // 12-08: 모든 대사 상자 왼쪽 정렬 (주문 대사·인트로와 같게)
            _text.raycastTarget = false;
            var plate = AdUi.Rect("NamePlate", _box, TutorialBoxLayout.NamePlateMin, TutorialBoxLayout.NamePlateMax);
            CmtImage.CreateSolidImage(plate, DialogueStyle.NamePlateColor).raycastTarget = false; // 이름표 띠 (단색)
            _speaker = AdUi.Text(AdUi.Stretch("Name", plate), "", 30, Color.white);
            DialogueStyle.Name(_speaker);
            _speaker.raycastTarget = false;
            var markRt = AdUi.Rect("AdvanceMark", _box, new Vector2(1f, 0f), new Vector2(1f, 0f));
            markRt.pivot = new Vector2(1f, 0f);
            markRt.sizeDelta = new Vector2(40f, 40f);
            markRt.anchoredPosition = new Vector2(-12f, 10f);
            _advanceMark = AdUi.Text(markRt, "▼", 30, new Color(0.77f, 0.38f, 0.24f, 1f));
            _advanceMark.enableAutoSizing = false;
            _advanceMark.raycastTarget = false;

            _root.gameObject.SetActive(false);
        }

        /// <summary>기기 저장 파일이 연결되지 않았을 때 (플레이 중) 쓰는 PlayerPrefs 저장소.</summary>
        private sealed class IslandPlayerPrefsStore : ITutorialProgressStore
        {
            private const string Key = "CatMergeTown.IslandTutorial.Step";
            public int LoadStep() => PlayerPrefs.GetInt(Key, 0);

            public void SaveStep(int step)
            {
                PlayerPrefs.SetInt(Key, step);
                PlayerPrefs.Save();
            }
        }
    }
}
