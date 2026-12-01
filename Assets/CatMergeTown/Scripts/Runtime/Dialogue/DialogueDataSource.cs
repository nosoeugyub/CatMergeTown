using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Dialogue
{
    /// <summary>주민 스탠딩 표정 (콘텐츠 §2-2: 주민 표정 2).</summary>
    public enum NpcExpression
    {
        Normal, // 기본
        Smile,  // 웃음
    }

    /// <summary>주민 1명의 스탠딩 스프라이트. 비어 있으면 실루엣 + 이름표로 표시한다 (볼륨 §2 컷 대체).</summary>
    [Serializable]
    public class NpcPortrait
    {
        public string npcId;
        public Sprite normal;
        public Sprite smile;

        public Sprite Get(NpcExpression expression)
        {
            var s = expression == NpcExpression.Smile ? smile : normal;
            return s != null ? s : normal; // 웃음이 없으면 기본으로
        }
    }

    /// <summary>
    /// 주민 표·주문 대사 CSV 와 주민 스탠딩 스프라이트를 묶는 에셋
    /// (Assets/CatMergeTown/Data/DialogueDataSource.asset). 메뉴 CatMergeTown/Data/Create or Relink Dialogue Assets 로 만든다.
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueDataSource", menuName = "CatMergeTown/Dialogue Data Source")]
    public class DialogueDataSource : ScriptableObject
    {
        public TextAsset npcs;
        public TextAsset orderDialogues;
        public List<NpcPortrait> portraits = new List<NpcPortrait>();

        /// <summary>요청 대사에 쓸 표정.</summary>
        public NpcExpression requestExpression = NpcExpression.Normal;

        /// <summary>감사 대사(납품 시 주민 반응, 메커닉 §5)에 쓸 표정.</summary>
        public NpcExpression thanksExpression = NpcExpression.Smile;

        /// <summary>에셋이 없을 때 쓰는 글자 출력 속도 (초당 글자 수).</summary>
        public const float DefaultCharsPerSecond = 30f;

        [Header("대사 진행 (T-098: 터치로만 넘김)")]
        [Tooltip("대사 글자가 나오는 속도 (초당 글자 수). 0 이면 바로 전부 보인다. 시간으로 다음 줄로 넘어가지는 않는다")]
        [Min(0f)] public float charsPerSecond = DefaultCharsPerSecond;

        /// <summary>스탠딩 스프라이트. 연결이 없으면 null (→ 실루엣).</summary>
        public Sprite GetPortrait(string npcId, NpcExpression expression)
        {
            if (portraits == null || string.IsNullOrEmpty(npcId)) return null;
            foreach (var p in portraits)
                if (p != null && p.npcId == npcId) return p.Get(expression);
            return null;
        }
    }
}
