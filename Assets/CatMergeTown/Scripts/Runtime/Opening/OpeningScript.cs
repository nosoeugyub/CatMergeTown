using System;
using System.Collections.Generic;
using CatMergeTown.Hud;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>컷이 시작될 때 앞 컷에서 넘어오는 방식 (T-081).</summary>
    public enum OpeningTransition
    {
        None = 0,
        Fade = 1,
        Dissolve = 2,
    }

    /// <summary>
    /// 오프닝 장면·대사와 그림 (T-023, 콘텐츠 §2-3 오프닝·§2-5 오프닝 컷·볼륨 §5 컷 라인 1).
    /// 장면마다 컷 그림(cut)이 있으면 그림을, 없으면 텍스트 오프닝(배경색 + 글 + 선택 스탠딩)을 보여 준다.
    /// T-081: 컷마다 연출 값(길이·줌·흔들림·전환·비)과 한 컷 안에서 차례로 넘어가는 대사 줄(lines)을 넣을 수 있다.
    /// 전체 길이의 상한·스킵 여부는 GameConfig(openingMaxSec·openingSkippable) 에서 읽는다.
    /// 에셋: Data/OpeningScript.asset — 메뉴 CatMergeTown/Setup/Add Opening To Main Scene 이 만들고 그림(Art/Opening)을 연결한다.
    /// </summary>
    [CreateAssetMenu(menuName = "CatMergeTown/Opening Script", fileName = "OpeningScript")]
    public sealed class OpeningScript : ScriptableObject
    {
        /// <summary>DefaultPages 대본 판 번호. 에셋의 scriptVersion 이 이보다 낮으면 에디터 셋업이 대본을 새로 채운다.</summary>
        public const int CurrentScriptVersion = 6; // 3 = T-083 컷 1 번개 시각 추가, 4 = T-084 컷 5 보드 배경·생산기 반짝임, 5 = T-062 컷 캐릭터(cast)·말하는 캐릭터·표정, 6 = T-095 컷 5 끝 = 로비 전환(반짝임 뺌)

        /// <summary>캐릭터 id (콘텐츠 §2-2).</summary>
        public const string MokaId = "PC01";
        public const string BoriId = "N01";

        /// <summary>한 컷 안의 대사 한 줄 (말하는 사람·문구·표정 스프라이트).</summary>
        [Serializable]
        public sealed class Line
        {
            [Tooltip("말하는 사람 이름. 비우면 내레이션")]
            public string speaker;

            [TextArea(2, 4)] public string text;

            [Tooltip("선택: 이 줄의 표정 스탠딩 (예전 방식. 컷에 cast 가 있으면 쓰지 않는다)")]
            public Sprite portrait;

            [Tooltip("T-062: 말하는 캐릭터 id (컷 cast 의 characterId). 이 캐릭터만 '말할 때' 동작. 비우면 아무도 말하지 않음 (내레이션)")]
            public string speakerId;

            [Tooltip("T-062: 이 줄부터 말하는 캐릭터의 표정. Keep = 그대로")]
            public ExpressionCue expression = ExpressionCue.Keep;
        }

        [Serializable]
        public sealed class Page
        {
            [Tooltip("말하는 사람 이름. 비우면 내레이션")]
            public string speaker;

            [TextArea(2, 4)] public string text;

            [Tooltip("선택: 컷 그림 (T-043). 비우면 텍스트 오프닝으로 보여 준다")]
            public Sprite cut;

            [Tooltip("선택: 컷 그림이 없을 때 보여 줄 스탠딩 (예전 방식. cast 가 있으면 쓰지 않는다)")]
            public Sprite portrait;

            [Header("캐릭터 (T-062)")]
            [Tooltip("이 컷에 서 있는 캐릭터 (스탠딩 애니메이션: 대기 숨쉬기·말할 때 통통·등장·퇴장·표정)")]
            public List<CastMember> cast = new List<CastMember>();

            [Tooltip("lines 가 비었을 때 한 줄의 말하는 캐릭터 id (cast 의 characterId)")]
            public string speakerId;

            [Tooltip("lines 가 비었을 때 한 줄의 표정 바꾸기")]
            public ExpressionCue expression = ExpressionCue.Keep;

            [Header("연출 (T-081)")]
            [Tooltip("컷 길이(초). 0 이면 컷 길이를 쓰지 않고 openingMaxSec 를 컷 수로 똑같이 나눈다 (예전 에셋)")]
            [Min(0f)] public float duration;

            [Tooltip("컷 시작 확대 배율 (1 = 원래 크기)")]
            [Min(0.01f)] public float zoomFrom = 1f;

            [Tooltip("컷 끝 확대 배율. zoomFrom 보다 작으면 줌아웃")]
            [Min(0.01f)] public float zoomTo = 1f;

            [Tooltip("화면 흔들림 세기 (기준 화면 px). 0 = 흔들림 없음")]
            [Min(0f)] public float shake;

            [Tooltip("앞 컷에서 넘어오는 방식")]
            public OpeningTransition transitionIn = OpeningTransition.None;

            [Tooltip("비 내림 (T-083: 켜진 컷에서만 비 파티클을 보여 준다)")]
            public bool rain;

            [Tooltip("번개 번쩍임 시각 (컷 시작 뒤 초, T-083). 컷 길이가 줄면 같은 비율로 당겨진다. 비우면 번개 없음")]
            public List<float> lightningTimes = new List<float>();

            public bool HasLightning => lightningTimes != null && lightningTimes.Count > 0;

            [Header("보드로 이어지기 (T-084)")]
            [Tooltip("켜면 컷 그림 대신 오프닝이 이어지는 마을의 보드 배경(BoardBackgroundSet)을 보드 화면과 같은 방식(꽉 채움 + 덮개)으로 그린다. 배경을 못 찾으면 cut 을 쓴다")]
            public bool useBoardBackground;

            [Tooltip("켜면 revealBoardAt 초부터 Playback.boardRevealSec 동안 오프닝 화면이 투명해져 아래 화면이 드러난다 (T-095: 로비가 있으면 로비 지도, 없으면 보드)")]
            public bool revealBoard;

            [Tooltip("보드가 드러나기 시작하는 시각 (컷 시작 뒤 초). 컷 길이가 줄면 같은 비율로 당겨진다")]
            [Min(0f)] public float revealBoardAt;

            [Tooltip("켜면 sparkleAt 초에 첫 생산기 자리에서 반짝임(OpeningScript.sparkleSprite = fx_sparkle)을 재생한다")]
            public bool sparkle;

            [Tooltip("반짝임 시작 시각 (컷 시작 뒤 초). 컷 길이가 줄면 같은 비율로 당겨진다")]
            [Min(0f)] public float sparkleAt;

            [Tooltip("선택: 한 컷 안에서 차례로 넘어가는 대사 줄. 비우면 speaker·text·portrait 한 줄로 보여 준다")]
            public List<Line> lines = new List<Line>();

            public bool HasCut => cut != null;

            /// <summary>줌 값이 0 이하(예전 데이터 등)이면 1 로 본다.</summary>
            public float ZoomFromOrOne => zoomFrom > 0f ? zoomFrom : 1f;
            public float ZoomToOrOne => zoomTo > 0f ? zoomTo : 1f;

            public bool HasLines => lines != null && lines.Count > 0;

            public bool HasCast => cast != null && cast.Count > 0;

            /// <summary>보여 줄 대사 줄 수 (lines 가 비면 1).</summary>
            public int LineCount => HasLines ? lines.Count : 1;

            /// <summary>i 번째 대사 줄. lines 가 비면 speaker·text·portrait·speakerId·expression 으로 만든 한 줄.</summary>
            public Line GetLine(int i)
            {
                if (!HasLines)
                    return new Line { speaker = speaker, text = text, portrait = portrait, speakerId = speakerId, expression = expression };
                return lines[Mathf.Clamp(i, 0, lines.Count - 1)];
            }
        }

        /// <summary>재생 설정 (T-082). 기획서에 값이 없어 가장 단순한 기본값을 두고 에셋에서 바꾼다.</summary>
        [Serializable]
        public sealed class Playback
        {
            [Tooltip("화면 탭으로 다음 줄·컷으로 넘길지. 끄면 컷 길이대로 자동 재생만 한다 (12-06 성엽님: 터치로 넘김 = 기본 켬)")]
            public bool tapAdvances = true;

            [Tooltip("Fade·Dissolve 전환 길이(초). 컷 길이보다 길면 컷 길이로 줄인다")]
            [Min(0f)] public float transitionSec = 1f;

            [Tooltip("흔들림 빠르기 (노이즈 진동수, 1초당)")]
            [Min(0f)] public float shakeFrequency = 18f;

            [Header("비 (T-083)")]
            [Tooltip("화면에 동시에 떨어지는 빗줄기 수")]
            [Min(0)] public int rainDropCount = 70;

            [Tooltip("빗줄기 낙하 속도 (기준 화면 px/초)")]
            [Min(0f)] public float rainSpeed = 2400f;

            [Tooltip("빗줄기 하나의 길이·굵기 (기준 화면 px)")]
            [Min(1f)] public float rainDropLength = 90f;
            [Min(1f)] public float rainDropWidth = 4f;

            [Tooltip("빗줄기 기울기 (도, 0 = 수직)")]
            [Range(-45f, 45f)] public float rainAngleDeg = 12f;

            public Color rainColor = new Color(0.80f, 0.88f, 1f, 0.45f);

            [Header("번개 (T-083)")]
            [Tooltip("번쩍일 때 흰 화면이 최대로 밝아지는 데 걸리는 시간 (초)")]
            [Min(0f)] public float lightningRiseSec = 0.05f;

            [Tooltip("최대 밝기에서 사라지는 데 걸리는 시간 (초)")]
            [Min(0f)] public float lightningFallSec = 0.35f;

            [Tooltip("흰 화면 최대 알파 (0~1)")]
            [Range(0f, 1f)] public float lightningMaxAlpha = 0.8f;

            [Header("보드로 이어지기 (T-084)")]
            [Tooltip("보드가 드러나는 데 걸리는 시간 (초, 0 = 바로)")]
            [Min(0f)] public float boardRevealSec = 0.6f;

            [Tooltip("첫 생산기 반짝임 재생 길이 (초)")]
            [Min(0f)] public float sparkleDurationSec = 1f;

            [Tooltip("반짝임 크기 = 생산기 조각 한 변 × 이 값")]
            [Min(0f)] public float sparkleSizeScale = 1.6f;

            [Tooltip("반짝임 시작·끝 배율")]
            public float sparkleStartScale = 0.4f;
            public float sparkleEndScale = 1.2f;

            [Tooltip("재생 동안 회전 (도)")]
            public float sparkleSpinDeg = 90f;
        }

        [Tooltip("대본 판 번호 (에디터 셋업이 오래된 대본을 새로 채울 때 쓴다)")]
        public int scriptVersion;

        [Header("재생 (T-082)")]
        public Playback playback = new Playback();

        public List<Page> pages = new List<Page>();

        [Header("캐릭터 (T-062)")]
        [Tooltip("캐릭터 id·표정 → 스탠딩 그림 (Data/CharacterSpriteSet.asset). 비우면 캐릭터를 그리지 않는다")]
        public CharacterSpriteSet characters;

        [Tooltip("캐릭터 애니메이션 값 (숨쉬기·통통·등장·퇴장·배치)")]
        public CharacterMotionSettings characterMotion = new CharacterMotionSettings();

        [Header("텍스트 오프닝 (컷 그림이 없을 때)")]
        public Color textBackground = new Color(0.20f, 0.27f, 0.36f);

        [Header("UI")]
        public Sprite textBoxSprite;
        public Sprite buttonSprite;
        public string skipLabel = "스킵";

        [Tooltip("스킵 버튼 크기 (기준 화면 1080x1920 단위, T-085). 규격표 ui_btn_: 최소 화면 높이 64")]
        public Vector2 skipButtonSize = new Vector2(240f, 96f);

        [Tooltip("세이프에어리어 오른쪽 위 모서리에서 스킵 버튼까지 띄우는 거리 (기준 화면 단위, 오른쪽·위)")]
        public Vector2 skipButtonMargin = new Vector2(24f, 24f);

        [Tooltip("스킵 버튼 글자 크기")]
        [Min(1)] public int skipFontSize = 44;

        [Header("보드로 이어지기 (T-084)")]
        [Tooltip("useBoardBackground 컷이 그릴 마을별 보드 배경 (Data/BoardBackgroundSet.asset — 보드 화면과 같은 에셋). 비우면 씬의 BoardBackgroundView 설정을 쓴다")]
        public BoardBackgroundSet boardBackgrounds;

        [Tooltip("첫 생산기 반짝임 그림 (Art/Effects/fx_sparkle, T-041). 비우면 반짝임 없이 넘어간다")]
        public Sprite sparkleSprite;

        [Header("소리 (T-083)")]
        [Tooltip("선택: 번개가 번쩍일 때 내는 천둥 효과음. 비우면 소리 없이 번쩍임만 보여 준다")]
        public AudioClip thunderClip;

        [Range(0f, 1f)] public float thunderVolume = 1f;

        /// <summary>컷 길이 합 (초). 길이가 0 인 컷은 0 으로 센다.</summary>
        public float TotalDuration => TotalDurationOf(pages);

        public static float TotalDurationOf(IReadOnlyList<Page> list)
        {
            if (list == null) return 0f;
            float sum = 0f;
            foreach (var p in list) if (p != null) sum += Mathf.Max(0f, p.duration);
            return sum;
        }

        /// <summary>
        /// 안 A 개선 인트로 5컷·23초 대본 (T-076 구성안, T-081).
        /// 그림·표정 스프라이트는 에디터 셋업(CatMergeTownOpeningSetup)이 연결한다. 에셋이 없을 때도 이 대본으로 재생한다.
        /// </summary>
        public static List<Page> DefaultPages() => new List<Page>
        {
            // ① 태풍 밤바다 — 흔들림·비·번개 2번 (T-083)
            new Page
            {
                speaker = "", text = "그날 밤, 큰 태풍이 지나갔어요.", duration = 4f, shake = 12f, rain = true,
                lightningTimes = new List<float> { 0.8f, 2.6f },
            },
            // ② opening_1 아침 망가진 마을 — 페이드인·천천히 줌아웃
            new Page
            {
                speaker = "", text = "아침이 되자… 마을은 엉망이 되었어요.", duration = 5f,
                transitionIn = OpeningTransition.Fade, zoomFrom = 1.15f, zoomTo = 1f,
            },
            // ③ 모카 마을 입구 도착 (놀람)
            //   T-062: 모카가 통 튀어나와 놀란 얼굴로 말한다
            new Page
            {
                speaker = "모카", text = "여기가… 할머니가 말한 마을?", duration = 5f, speakerId = MokaId,
                cast = new List<CastMember>
                {
                    new CastMember { characterId = MokaId, expression = CharacterExpression.Surprised, x = 0.5f, enter = CharacterEntrance.Pop },
                },
            },
            // ④ opening_3 보리의 부탁 — 대사 2줄 (기본 → 웃음)
            new Page
            {
                // T-062: 모카(왼쪽, 대기)·보리(오른쪽, 말함)가 양옆에서 들어오고, 보리 표정이 둘째 줄에서 웃음으로 바뀐다
                speaker = "보리", text = "", duration = 6f,
                cast = new List<CastMember>
                {
                    new CastMember { characterId = MokaId, expression = CharacterExpression.Normal, x = 0.27f, enter = CharacterEntrance.SlideLeft },
                    new CastMember { characterId = BoriId, expression = CharacterExpression.Normal, x = 0.73f, enter = CharacterEntrance.SlideRight },
                },
                lines = new List<Line>
                {
                    new Line { speaker = "보리", speakerId = BoriId, text = "모카야, 부서진 물건 두 개를 합치면 더 좋은 물건이 돼!" },
                    new Line { speaker = "보리", speakerId = BoriId, expression = ExpressionCue.Smile, text = "같이 마을을 고쳐 줄래?" },
                },
            },
            // ⑤ 마을 1 풍경(보드 배경)으로 디졸브 → 오프닝이 투명해지며 아래의 로비 지도가 드러남 → 끝나면 로비 (T-084 → T-095)
            //   0~1초 디졸브, 1.2~1.8초 로비 드러남, 3초 끝. 첫 생산기 반짝임은 보드가 보이지 않으므로 뺐다 (T-095).
            new Page
            {
                speaker = "", text = "", duration = 3f, transitionIn = OpeningTransition.Dissolve,
                useBoardBackground = true, revealBoard = true, revealBoardAt = 1.2f, sparkle = false, sparkleAt = 1.8f,
            },
        };

        public void Reset()
        {
            pages = DefaultPages();
            scriptVersion = CurrentScriptVersion;
        }
    }
}
