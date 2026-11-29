using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 장면·대사와 그림 (T-023, 콘텐츠 §2-3 오프닝·§2-5 오프닝 컷·볼륨 §5 컷 라인 1).
    /// 장면마다 컷 그림(cut)이 있으면 그림을, 없으면 텍스트 오프닝(배경색 + 글 + 선택 스탠딩)을 보여 준다.
    /// 길이·스킵 여부는 GameConfig(openingMaxSec·openingSkippable) 에서 읽는다.
    /// 에셋: Data/OpeningScript.asset — 메뉴 CatMergeTown/Setup/Add Opening To Main Scene 이 만들고 그림(Art/Opening)을 연결한다.
    /// </summary>
    [CreateAssetMenu(menuName = "CatMergeTown/Opening Script", fileName = "OpeningScript")]
    public sealed class OpeningScript : ScriptableObject
    {
        [Serializable]
        public sealed class Page
        {
            [Tooltip("말하는 사람 이름. 비우면 내레이션")]
            public string speaker;

            [TextArea(2, 4)] public string text;

            [Tooltip("선택: 컷 그림 (T-043). 비우면 텍스트 오프닝으로 보여 준다")]
            public Sprite cut;

            [Tooltip("선택: 컷 그림이 없을 때 보여 줄 스탠딩")]
            public Sprite portrait;

            public bool HasCut => cut != null;
        }

        public List<Page> pages = new List<Page>();

        [Header("텍스트 오프닝 (컷 그림이 없을 때)")]
        public Color textBackground = new Color(0.20f, 0.27f, 0.36f);

        [Header("UI")]
        public Sprite textBoxSprite;
        public Sprite buttonSprite;
        public string skipLabel = "스킵";

        /// <summary>
        /// 콘텐츠 §2-3 오프닝 문장을 장면 3개로 나눈 기본 대본 (컷 그림 3장과 짝을 맞춘다).
        /// 에셋이 없을 때도 이 대본으로 텍스트 오프닝을 재생한다.
        /// </summary>
        public static List<Page> DefaultPages() => new List<Page>
        {
            new Page { speaker = "", text = "태풍이 지나간 바닷가." },
            new Page { speaker = "", text = "상단 마차가 고장 나 모카 혼자 마을에 남는다." },
            new Page { speaker = "모카", text = "\"돈이 될 만한 일거리… 아, 여기 다 부서졌네.\"" },
        };

        public void Reset() => pages = DefaultPages();
    }
}
