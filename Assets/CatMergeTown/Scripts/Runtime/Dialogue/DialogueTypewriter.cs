using System;

namespace CatMergeTown.Dialogue
{
    /// <summary>대사 창을 터치했을 때 일어난 일.</summary>
    public enum DialogueTapResult
    {
        /// <summary>보여 줄 대사가 없다 (무시).</summary>
        None,

        /// <summary>글자 출력 중이었다 → 이번 줄을 한 번에 전부 보여 줬다.</summary>
        RevealedAll,

        /// <summary>이미 다 보였다 → 다음 줄로 넘어가야 한다 (마지막 줄이면 닫는다).</summary>
        Advance,
    }

    /// <summary>
    /// 대사 1줄 진행 규칙 (T-098). 화면과 분리된 순수 로직 — 주민 대사 창·튜토리얼 안내 상자가 같이 쓴다.
    /// - Begin: 새 줄 시작. 글자는 Tick 으로 시간이 흐를 때 초당 CharsPerSecond 글자씩 보인다 (0 이하면 바로 전부).
    /// - Tap: 글자 출력 중이면 전부 보이고(RevealedAll), 다 보인 뒤면 Advance 를 돌려준다.
    /// - 시간으로는 절대 다음 줄로 넘어가지 않는다 — 넘김은 Tap 의 Advance 결과로만 일어난다.
    /// </summary>
    public sealed class DialogueTypewriter
    {
        /// <summary>글자 수를 모를 때(빈 줄) 쓰는 TMP maxVisibleCharacters 값 = 모두 보이기.</summary>
        public const int AllVisible = 99999;

        private float _shown; // 보인 글자 수 (소수 포함)
        private int _drawnChars; // 화면에 그려지는 글자 수 (번역하면 원문과 길이가 다르다)

        public DialogueTypewriter(float charsPerSecond = 0f)
        {
            CharsPerSecond = charsPerSecond;
        }

        /// <summary>초당 보일 글자 수. 0 이하면 줄을 시작하자마자 전부 보인다.</summary>
        public float CharsPerSecond { get; set; }

        /// <summary>진행 중인 줄 (Clear 뒤에는 null).</summary>
        public string Text { get; private set; }

        public bool HasLine => Text != null;

        public int TotalChars => Text != null ? Text.Length : 0;

        /// <summary>지금 보이는 글자 수.</summary>
        public int VisibleChars => IsComplete ? TotalChars : (int)Math.Floor(_shown);

        /// <summary>이번 줄 글자가 전부 보였다 (= 다음 터치로 넘어갈 수 있다 → ▼ 표시).</summary>
        public bool IsComplete => HasLine && _shown >= TotalChars;

        /// <summary>글자 출력 중이다.</summary>
        public bool IsTyping => HasLine && !IsComplete;

        /// <summary>새 줄을 시작한다.</summary>
        public void Begin(string text)
        {
            Text = text ?? "";
            _drawnChars = CatMergeTown.UI.Loc.Translate(Text).Length;
            _shown = CharsPerSecond > 0f ? 0f : TotalChars;
        }

        /// <summary>줄을 비운다 (대사 창을 닫았을 때).</summary>
        public void Clear()
        {
            Text = null;
            _shown = 0f;
        }

        /// <summary>시간을 흘려 글자를 더 보인다. 다음 줄로는 넘어가지 않는다.</summary>
        public void Tick(float deltaSec)
        {
            if (!IsTyping || deltaSec <= 0f) return;
            _shown = Math.Min(TotalChars, _shown + deltaSec * CharsPerSecond);
        }

        /// <summary>이번 줄을 바로 전부 보인다.</summary>
        public void RevealAll()
        {
            if (HasLine) _shown = TotalChars;
        }

        /// <summary>터치 1회 처리: 출력 중이면 전부 보이기, 다 보였으면 Advance.</summary>
        public DialogueTapResult Tap()
        {
            if (!HasLine) return DialogueTapResult.None;
            if (IsTyping)
            {
                RevealAll();
                return DialogueTapResult.RevealedAll;
            }
            return DialogueTapResult.Advance;
        }

        /// <summary>TMP maxVisibleCharacters 에 넣을 값 (다 보였으면 제한 없음).</summary>
        public int MaxVisibleCharacters => !HasLine || IsComplete ? AllVisible : VisibleChars * _drawnChars / Math.Max(1, TotalChars);
    }
}
