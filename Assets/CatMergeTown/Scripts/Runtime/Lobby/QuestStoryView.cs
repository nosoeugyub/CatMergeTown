using System;
using System.Collections;
using CatMergeTown.Ads;
using CatMergeTown.AssetLoading;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 섬 홈 복구 과제의 사연 창과 복구 연출 (12-03).
    /// 말풍선 → 사연 창(주민 얼굴·사연·비용) → [고쳐 주기] → 카메라가 그 집으로 → 먼지·망치질 → 새 집이 튀어나오며 반짝 → 주민의 고맙다는 한마디.
    /// LobbyQuestLayer 가 붙인다. 골드 차감·완료 기록은 LobbyQuestLayer 가 한다.
    /// </summary>
    public sealed class QuestStoryView : MonoBehaviour
    {
        /// <summary>사연·고맙다는 말 글자 크기 (12-04 T-111: 30 → 38).</summary>
        public const int StoryFontSize = 38;

        private const float CameraSec = 0.45f, HammerSec = 1.1f, ThanksSec = 2.6f, StepThanksSec = 1.4f;

        private LobbyScreenView _lobby;
        private RectTransform _root, _portrait;
        private Image _portraitImage;
        private TMP_Text _title, _story, _buttonText;
        private Button _fix, _close;
        private Action _onFix;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        /// <summary>복구 연출 중 (지도 끌기·말풍선·[머지] 를 막는다).</summary>
        public bool IsPlaying { get; private set; }

        public Button FixButton => _fix;
        public Button CloseButton => _close;
        public string StoryText => _story != null ? _story.text : "";

        public void Init(LobbyScreenView lobby) => _lobby = lobby;

        private LobbyLayout Fx => _lobby.Layout;

        // ───────── 사연 창 ─────────

        private Image _costIcon;
        private TMP_Text _costText;

        /// <summary>수리 버튼의 비용 글자 (코인 그림 옆): "×20".</summary>
        public static string CostLabel(int cost) => "×" + cost;

        // 12-14 한 채를 3번에 나눠 고치기: 1단계는 과제마다 다른 사연, 2·3단계와 중간 한마디는 공통
        internal static readonly string[] StepButtons = { "치워 주기", "고쳐 주기", "꾸며 주기" };
        internal static readonly string[] StepStories = { "깨끗이 치웠으니 이제 튼튼하게 고칠 차례야!", "거의 다 됐어! 마지막으로 예쁘게 꾸며 볼까?" };
        internal static readonly string[] StepThanks = { "치우기만 했는데도 벌써 달라 보여!", "우아, 다시 제 모습을 찾았어!" };

        /// <summary>수리 버튼 비용 글자 (테스트용).</summary>
        public string CostText => _costText != null ? _costText.text : "";

        public void Open(LobbyLayout.HomeTask task, int step, int gold, Sprite panel, Sprite button, Sprite portrait, string npcName, Action onFix)
        {
            Build(panel, button);
            int cost = CatMergeTown.Data.RepairSteps.Cost(task.cost, step);
            bool can = gold >= cost;
            _onFix = onFix;
            _title.text = $"{task.DisplayTitle} <color=#8A6A4A>{step + 1}/{CatMergeTown.Data.RepairSteps.Count}</color>";
            string line = step > 0 ? StepStories[Mathf.Min(step, StepStories.Length) - 1] : string.IsNullOrEmpty(task.story) ? "이곳을 고쳐 볼까?" : task.story;
            _story.text = string.IsNullOrEmpty(npcName) || (step == 0 && string.IsNullOrEmpty(task.story)) ? line : npcName + "\n" + line;
            // 12-08 피드백: "(코인20)" 글자 대신 코인 그림 + ×20
            _buttonText.text = can ? StepButtons[Mathf.Clamp(step, 0, StepButtons.Length - 1)] : "코인이 모자라요";
            _costText.text = can ? CostLabel(cost) : $"{gold}/{cost}";
            CmtImage.ApplyIcon(_costIcon, CatMergeTown.Hud.TopHudView.CoinSprite());
            _fix.interactable = can;
            _fix.targetGraphic.color = can ? Color.white : new Color(0.75f, 0.75f, 0.75f);
            CmtImage.ApplyIcon(_portraitImage, portrait, Color.clear);
            _portrait.gameObject.SetActive(portrait != null);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            if (UiTween.Live) UiTween.ScaleFromTo(_root.Find("Panel"), 0.85f, 1f, 0.22f, UiTween.OutBack);
        }

        public void Close()
        {
            if (_root != null) _root.gameObject.SetActive(false);
            _onFix = null;
        }

        private void Build(Sprite panelSprite, Sprite buttonSprite)
        {
            if (_root != null) return;
            _root = AdUi.Stretch("QuestStory", _lobby.RootRect);
            var dim = AdUi.Stretch("Dim", _root);
            FullBleedRect.Attach(dim);
            CmtImage.CreateSolidImage(dim, new Color(0.12f, 0.08f, 0.05f, 0.45f)); // 사연 창 뒤 덮개 (탭 막기)
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);

            var panel = AdUi.Rect("Panel", _root, new Vector2(0.05f, 0.28f), new Vector2(0.95f, 0.52f));
            // 주민 반신: 창 윗변에 선다 (대사 창과 같은 반신 규칙)
            _portrait = AdUi.Rect("PortraitClip", panel, new Vector2(0.28f, 1f), new Vector2(0.28f, 1f));
            HalfBodyPortrait.PlaceClipAt(_portrait, new Vector2(0.28f, 1f));
            _portrait.anchoredPosition = new Vector2(0f, -10f);
            HalfBodyPortrait.AddClip(_portrait);
            var body = AdUi.Rect("Portrait", _portrait, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            HalfBodyPortrait.PlaceInClip(body);
            _portraitImage = CmtImage.CreateIconImage(body);
            _portraitImage.raycastTarget = false;

            var frame = AdUi.Stretch("Frame", panel);
            LetterFrame(frame, panelSprite);
            AddSeal(frame);
            var dark = new Color(0.3f, 0.18f, 0.1f);
            _title = AdUi.Text(AdUi.Rect("Title", frame, new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.94f)), "", 32, new Color(0.72f, 0.34f, 0.16f));
            _title.fontStyle = FontStyles.Bold;
            _title.margin = new Vector4(4f, 0f, 4f, 0f); // 굵은 글자는 계산 폭보다 조금 넓다
            _story = AdUi.Text(AdUi.Rect("Story", frame, new Vector2(0.07f, 0.34f), new Vector2(0.93f, 0.77f)), "", StoryFontSize, dark); // 12-04 T-111
            CmtText.Fit(_story, TextSlots.DialogueLine);
            DialogueStyle.Body(_story); // 12-05 대화창 폴리싱
            _story.fontSizeMax = StoryFontSize;
            _fix = AdUi.Button("FixButton", frame, new Vector2(0.3f, 0.07f), new Vector2(0.94f, 0.32f), buttonSprite, new Color(1f, 0.8f, 0.3f), "", 32, OnFix, out _buttonText);
            _buttonText.fontStyle = FontStyles.Bold;
            // 버튼 안: [글자 | 코인 그림 ×비용]
            var btnRt = (RectTransform)_fix.transform;
            var labelRt = _buttonText.rectTransform;
            labelRt.anchorMin = new Vector2(0.04f, 0f);
            labelRt.anchorMax = new Vector2(0.64f, 1f);
            labelRt.offsetMin = labelRt.offsetMax = Vector2.zero;
            _costIcon = CmtImage.CreateIconImage(AdUi.Rect("CostIcon", btnRt, new Vector2(0.64f, 0.2f), new Vector2(0.76f, 0.8f)));
            _costIcon.raycastTarget = false;
            _costText = AdUi.Text(AdUi.Rect("Cost", btnRt, new Vector2(0.76f, 0f), new Vector2(0.97f, 1f)), "", 32, new Color(0.3f, 0.17f, 0.08f), TextAnchor.MiddleLeft);
            _costText.fontStyle = FontStyles.Bold;
            _costText.margin = new Vector4(0f, 0f, 6f, 0f); // 네 자리 비용(×1000)이 칸을 넘지 않게
            _costText.raycastTarget = false;
            var second = Fx != null && Fx.secondaryButtonSprite != null ? Fx.secondaryButtonSprite : buttonSprite;
            _close = AdUi.Button("CloseButton", frame, new Vector2(0.06f, 0.07f), new Vector2(0.28f, 0.32f), second, new Color(0.6f, 0.88f, 0.78f), "다음에", 28, Close, out _);
            _root.gameObject.SetActive(false);
        }

        private void OnFix()
        {
            var act = _onFix;
            Close();
            act?.Invoke();
        }

        // ───────── 복구 연출 ─────────

        /// <summary>복구 연출을 재생한다. swap = 그림을 새것으로 바꾸는 순간, done = 끝.</summary>
        public void PlayRestore(string villageId, LobbyLayout.HomeTask task, int step, Sprite panel, Sprite portrait, string npcName, Action swap, Action done, int energyReward = 0)
        {
            if (!isActiveAndEnabled) { swap?.Invoke(); done?.Invoke(); return; }
            StartCoroutine(Restore(villageId, task, step, panel, portrait, npcName, swap, done, energyReward));
        }

        public static void ShowEnergyReward(LobbyScreenView lobby, string villageId, LobbyLayout.HomeTask task, int energy)
        {
            if (!Application.isPlaying || energy <= 0 || lobby == null || task == null || lobby.RootRect == null) return;
            var obj = lobby.GetVillageObject(villageId, task.taskId);
            // The camera has centred on the repaired object. The overlay does not intercept input.
            Vector3 at = obj != null ? obj.TransformPoint(obj.rect.center) : lobby.RootRect.TransformPoint(lobby.RootRect.rect.center);
            FloatingReward.Spawn(lobby.RootRect, at, CatMergeTown.Hud.TopHudView.EnergySprite(), energy);
        }

        private IEnumerator Restore(string villageId, LobbyLayout.HomeTask task, int step, Sprite panel, Sprite portrait, string npcName, Action swap, Action done, int energyReward)
        {
            IsPlaying = true;
            var obj = _lobby.GetVillageObject(villageId, task.taskId);
            Vector2 center = obj != null ? _lobby.MapPositionOf(obj) : task.mapPosition;

            // 1) 카메라가 그 집으로
            Vector2 from = _lobby.CameraPosition;
            for (float t = 0f; t < CameraSec; t += Time.unscaledDeltaTime)
            {
                _lobby.MoveCamera(Vector2.Lerp(from, center, UiTween.InOutSine(t / CameraSec)));
                yield return null;
            }
            _lobby.MoveCamera(center);

            // 2) 먼지 + 흔들림 (뚝딱뚝딱)
            float size = obj != null ? Mathf.Max(obj.rect.width, obj.rect.height) : 260f;
            Vector2 home = obj != null ? obj.anchoredPosition : Vector2.zero;
            float next = 0f;
            for (float t = 0f; t < HammerSec; t += Time.unscaledDeltaTime)
            {
                if (t >= next)
                {
                    next += 0.18f;
                    Haptics.Light();
                    for (int k = 0; k < 2; k++) Puff(Fx.fxPoof, center, size * 0.36f, size * UnityEngine.Random.Range(0.35f, 0.6f), 0.5f, new Color(1f, 0.97f, 0.9f, 0.95f));
                }
                if (obj != null) obj.anchoredPosition = home + new Vector2(Mathf.Sin(t * 55f) * 5f, Mathf.Abs(Mathf.Sin(t * 28f)) * 4f);
                yield return null;
            }
            if (obj != null) obj.anchoredPosition = home;
            for (int k = 0; k < 6; k++) Puff(Fx.fxPoof, center, size * 0.4f, size * 0.75f, 0.6f, Color.white);
            yield return new WaitForSecondsRealtime(0.1f);

            // 3) 새 집이 톡 튀어나온다
            swap?.Invoke();
            ShowEnergyReward(_lobby, villageId, task, energyReward);
            Haptics.Heavy();
            if (obj != null) UiTween.ScaleFromTo(obj, 0.82f, 1f, 0.45f, UiTween.OutBack);
            for (int k = 0; k < 14; k++)
                Puff(k % 3 == 0 ? Fx.fxStar : Fx.fxSparkle, center, size * 0.55f, size * UnityEngine.Random.Range(0.12f, 0.24f), UnityEngine.Random.Range(0.8f, 1.4f), Color.white);
            yield return new WaitForSecondsRealtime(0.7f);

            // 4) 고맙다는 한마디
            bool last = step >= CatMergeTown.Data.RepairSteps.Count - 1;
            string words = last ? task.thanks : StepThanks[Mathf.Clamp(step, 0, StepThanks.Length - 1)];
            if (!string.IsNullOrEmpty(words))
            {
                var say = AdUi.Rect("Thanks", _lobby.RootRect, new Vector2(0.06f, 0.16f), new Vector2(0.72f, 0.25f));
                var clip = AdUi.Rect("PortraitClip", say, new Vector2(0.2f, 1f), new Vector2(0.2f, 1f));
                const float scale = 0.62f;
                clip.pivot = new Vector2(0.5f, 0f);
                clip.sizeDelta = new Vector2(HalfBodyPortrait.Size, HalfBodyPortrait.Visible) * scale;
                clip.anchoredPosition = new Vector2(0f, -8f);
                HalfBodyPortrait.AddClip(clip);
                var body = AdUi.Rect("Portrait", clip, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                HalfBodyPortrait.PlaceInClip(body, scale);
                CmtImage.CreateIconImage(body, portrait, Color.clear).raycastTarget = false;
                var frame = AdUi.Stretch("Frame", say);
                LetterFrame(frame, panel).raycastTarget = false;
                var thanks = AdUi.Text(AdUi.Rect("Text", frame, new Vector2(0.06f, 0.1f), new Vector2(0.94f, 0.9f)), words, StoryFontSize, new Color(0.3f, 0.18f, 0.1f));
                CmtText.Fit(thanks, TextSlots.DialogueLine);
                DialogueStyle.Body(thanks);
                thanks.fontSizeMax = StoryFontSize;
                UiTween.ScaleFromTo(say, 0.7f, 1f, 0.25f, UiTween.OutBack);
                for (float t = 0f; t < (last ? ThanksSec : StepThanksSec); t += Time.unscaledDeltaTime) yield return null;
                Destroy(say.gameObject);
            }
            IsPlaying = false;
            done?.Invoke();
        }

        private void OnDisable() => IsPlaying = false;

        // A32 (12-12): 사연 창·고맙다는 한마디 틀은 받은 편지지(ui_letter), 창 오른쪽 위에 밀랍 봉인(ui_letter_seal). 없으면 예전 판넬.
        internal const string LetterKey = "ui_letter", SealKey = "ui_letter_seal", SealName = "Seal";
        internal const float SealSize = 84f;

        internal static Image LetterFrame(RectTransform frame, Sprite fallbackPanel)
        {
            var letter = AddressableAssetStore.Find<Sprite>(LetterKey);
            var img = CmtImage.CreateSlicedImage(frame, letter != null ? letter : fallbackPanel, new Color(1f, 0.97f, 0.88f));
            img.color = letter != null ? Color.white : new Color(1f, 0.97f, 0.88f);
            return img;
        }

        internal static void AddSeal(RectTransform frame)
        {
            var seal = AddressableAssetStore.Find<Sprite>(SealKey);
            if (seal == null) return;
            var rt = AdUi.Rect(SealName, frame, new Vector2(0.92f, 0.95f), new Vector2(0.92f, 0.95f));
            rt.sizeDelta = new Vector2(SealSize, SealSize);
            rt.localEulerAngles = new Vector3(0f, 0f, -12f);
            CmtImage.CreateIconImage(rt, seal, Color.clear).raycastTarget = false;
        }

        /// <summary>지도 위에 잠깐 떴다 사라지는 그림 (먼지·반짝임).</summary>
        private void Puff(Sprite sprite, Vector2 mapPos, float spread, float size, float life, Color color)
        {
            if (sprite == null) return;
            var rt = AdUi.Rect("QuestFx", _lobby.MapRect, mapPos, mapPos);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = UnityEngine.Random.insideUnitCircle * spread;
            var img = CmtImage.CreateIconImage(rt, sprite, Color.clear);
            img.color = color;
            img.raycastTarget = false;
            StartCoroutine(FadeOut(rt, img, life));
        }

        private static IEnumerator FadeOut(RectTransform rt, Image img, float life)
        {
            var c = img.color;
            for (float t = 0f; t < life && rt != null; t += Time.unscaledDeltaTime)
            {
                float k = t / life;
                rt.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.15f, UiTween.OutCubic(k));
                rt.anchoredPosition += Vector2.up * (70f * Time.unscaledDeltaTime);
                img.color = new Color(c.r, c.g, c.b, c.a * (1f - k * k));
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }
    }
}
