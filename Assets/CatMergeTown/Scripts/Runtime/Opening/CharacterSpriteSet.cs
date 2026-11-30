using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 캐릭터 표정 (콘텐츠 §2-2: 모카 표정 4 = 기본·웃음·놀람·곤란, 주민 표정 2 = 기본·웃음).
    /// 그림 파일 이름 끝(Art/Characters/{id}_{이름}_{표정}.png)과 1:1 이다 (T-062).
    /// </summary>
    public enum CharacterExpression
    {
        Normal = 0,    // 기본
        Smile = 1,     // 웃음
        Surprised = 2, // 놀람
        Troubled = 3,  // 곤란
    }

    /// <summary>대사 줄이 말하는 캐릭터의 표정을 바꾸는 값 (T-062). Keep = 그대로 둔다.</summary>
    public enum ExpressionCue
    {
        Keep = 0,
        Normal = 1,
        Smile = 2,
        Surprised = 3,
        Troubled = 4,
    }

    public static class CharacterExpressions
    {
        /// <summary>그림 파일 이름 끝의 표정 글자.</summary>
        public static string FileSuffix(CharacterExpression e)
        {
            switch (e)
            {
                case CharacterExpression.Smile: return "웃음";
                case CharacterExpression.Surprised: return "놀람";
                case CharacterExpression.Troubled: return "곤란";
                default: return "기본";
            }
        }

        /// <summary>파일 이름 끝 글자 → 표정. 모르는 글자면 false.</summary>
        public static bool TryParseSuffix(string suffix, out CharacterExpression e)
        {
            foreach (CharacterExpression v in Enum.GetValues(typeof(CharacterExpression)))
                if (FileSuffix(v) == suffix)
                {
                    e = v;
                    return true;
                }
            e = CharacterExpression.Normal;
            return false;
        }

        /// <summary>Keep 이 아니면 표정으로 바꾼다.</summary>
        public static bool TryGet(ExpressionCue cue, out CharacterExpression e)
        {
            e = cue == ExpressionCue.Keep ? CharacterExpression.Normal : (CharacterExpression)((int)cue - 1);
            return cue != ExpressionCue.Keep;
        }
    }

    /// <summary>
    /// 캐릭터 id(PC01·N01…) → 표정별 스탠딩 스프라이트 (T-032·T-033·T-034 그림, T-062).
    /// 에셋: Data/CharacterSpriteSet.asset — 에디터 셋업(CatMergeTownOpeningSetup)이 Art/Characters 파일 이름으로 채운다.
    /// </summary>
    [CreateAssetMenu(menuName = "CatMergeTown/Character Sprite Set", fileName = "CharacterSpriteSet")]
    public sealed class CharacterSpriteSet : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("캐릭터 id (콘텐츠 §2-2: PC01 모카, N01~N09 주민)")]
            public string characterId;

            [Tooltip("이름 (그림 파일 이름 가운데 부분)")]
            public string displayName;

            public Sprite normal;
            public Sprite smile;
            public Sprite surprised;
            public Sprite troubled;

            /// <summary>그 표정 그림. 없으면 null (대체하지 않는다).</summary>
            public Sprite Get(CharacterExpression e)
            {
                switch (e)
                {
                    case CharacterExpression.Smile: return smile;
                    case CharacterExpression.Surprised: return surprised;
                    case CharacterExpression.Troubled: return troubled;
                    default: return normal;
                }
            }

            public void Set(CharacterExpression e, Sprite sprite)
            {
                switch (e)
                {
                    case CharacterExpression.Smile: smile = sprite; break;
                    case CharacterExpression.Surprised: surprised = sprite; break;
                    case CharacterExpression.Troubled: troubled = sprite; break;
                    default: normal = sprite; break;
                }
            }
        }

        public List<Entry> characters = new List<Entry>();

        public Entry Find(string characterId)
        {
            if (characters == null || string.IsNullOrEmpty(characterId)) return null;
            foreach (var c in characters)
                if (c != null && c.characterId == characterId) return c;
            return null;
        }

        /// <summary>정확히 그 표정 그림 (없으면 null) — 데이터 연결 검사용.</summary>
        public Sprite GetExact(string characterId, CharacterExpression e) => Find(characterId)?.Get(e);

        /// <summary>화면에 그릴 그림: 그 표정이 없으면 기본 표정.</summary>
        public Sprite Resolve(string characterId, CharacterExpression e)
        {
            var c = Find(characterId);
            if (c == null) return null;
            var s = c.Get(e);
            return s != null ? s : c.normal;
        }
    }
}
