using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 글자 칸 하나의 자동 크기 규칙 (T-052). slot = <see cref="TextSlots"/> 의 이름.
    /// min·max = TMP 자동 크기(fontSizeMin·fontSizeMax). max 가 0 이면 글자를 만들 때 정한 크기를 그대로 최대로 쓴다.
    /// </summary>
    [Serializable]
    public struct TextFitRule
    {
        public string slot;
        [Min(1f)] public float min;
        [Min(0f)] public float max;

        [Tooltip("글자 칸 안쪽 여백 (TMP margin, 네 방향 같음). 굵은 글씨는 글자 그림이 자리 폭보다 1~2 넓게 그려져 칸 끝에 붙으면 칸 밖으로 삐져나온다")]
        [Min(0f)] public float padding;

        public TextFitRule(string slot, float min, float max, float padding = 0f)
        {
            this.slot = slot;
            this.min = min;
            this.max = max;
            this.padding = padding;
        }
    }

    /// <summary>
    /// 글자 넘침 방지 설정 (T-052). 모든 글자 칸은 자동 크기(TMP Auto Size)로 칸에 맞춰 줄어들고,
    /// 줄어들어도 <see cref="readableMinSize"/> 보다 작아지지 않는다.
    /// - 기본: 글자를 만들 때 정한 크기가 최대, 그 크기 × <see cref="defaultMinRatio"/> (최소 readableMinSize) 가 최소.
    /// - 칸별 규칙(<see cref="rules"/>): 칸이 작아 기본 최소로는 모자라거나, 일부러 최소를 높여 둔 칸.
    /// 에셋: Resources/CatMergeTown/TextFitConfig (메뉴 CatMergeTown/Setup/Text Fit Config). 없으면 아래 기본값을 쓴다.
    /// 기획서에 글자 크기 수치가 없어 기존 화면 크기(T-048·T-049 앵커링, T-051 폰트)에 맞춘 UI 값이다.
    /// </summary>
    [CreateAssetMenu(menuName = "CatMergeTown/Text Fit Config", fileName = "TextFitConfig")]
    public sealed class TextFitConfig : ScriptableObject
    {
        /// <summary>Resources.Load 경로 (Assets/CatMergeTown/Resources/ 기준).</summary>
        public const string ResourcePath = "CatMergeTown/TextFitConfig";

        [Tooltip("자동 크기로 줄어들어도 이보다 작아지지 않는다 (1080 기준 캔버스 단위). 모든 칸 공통 바닥값")]
        [Min(1f)] public float readableMinSize = 18f;

        [Tooltip("규격(성엽님 11-30): 모든 글자는 자동 크기 18~32. 어떤 칸도 이보다 크게 그려지지 않는다 (1080 기준 캔버스 단위)")]
        [Min(1f)] public float standardMaxSize = 32f;

        /// <summary>규격 글자 크기 범위 (README_ResourceSpec §9).</summary>
        public const float StandardMin = 18f, StandardMax = 32f;

        [Tooltip("12-05 성엽님: 게임 전체 글자를 키운다. 정한 크기·칸별 최대·규격 최대(32)에 곱한다. 최소(readableMinSize)는 그대로라 칸이 좁으면 지금처럼 줄어든다")]
        [Range(1f, 1.5f)] public float fontScale = DefaultFontScale;

        /// <summary>전체 글자 배율 기본값 (12-05: 1.2배).</summary>
        public const float DefaultFontScale = 1.2f;

        [Tooltip("칸별 규칙이 없을 때 최소 크기 = 정한 크기 × 이 비율 (readableMinSize 보다 작으면 readableMinSize)")]
        [Range(0.3f, 1f)] public float defaultMinRatio = 0.6f;

        [Tooltip("칸별 자동 크기 규칙 (slot 이름은 TextSlots)")]
        public List<TextFitRule> rules = DefaultRules();

        private static TextFitConfig _active;
        private static TextFitConfig _fallback;

        /// <summary>지금 쓰는 설정: Resources 에셋, 없으면 기본값 인스턴스.</summary>
        public static TextFitConfig Active
        {
            get
            {
                if (_active != null) return _active;
                _active = Resources.Load<TextFitConfig>(ResourcePath);
                if (_active != null) return _active;
                if (_fallback == null)
                {
                    _fallback = CreateInstance<TextFitConfig>();
                    _fallback.name = "TextFitConfig (기본값)";
                    _fallback.hideFlags = HideFlags.HideAndDontSave;
                }
                return _fallback;
            }
        }

        /// <summary>에셋을 새로 만들거나 바꾼 뒤 다시 읽게 한다 (에디터 셋업·테스트).</summary>
        public static void ResetActive() => _active = null;

        /// <summary>칸별 규칙이 없을 때의 최소 크기.</summary>
        public float DefaultMinFor(float size)
        {
            size = Mathf.Min(size, ScaledMax);
            float min = Mathf.Max(readableMinSize, Mathf.Round(size * defaultMinRatio));
            return Mathf.Min(size, min);
        }

        public bool TryGetRule(string slot, out TextFitRule rule)
        {
            if (rules != null && !string.IsNullOrEmpty(slot))
                foreach (var r in rules)
                    if (r.slot == slot)
                    {
                        rule = r;
                        return true;
                    }
            rule = default;
            return false;
        }

        /// <summary>규격 최대 × 전체 배율 (기본 32 × 1.2 ≈ 38).</summary>
        public float ScaledMax => Mathf.Round(standardMaxSize * Mathf.Max(1f, fontScale));

        /// <summary>대화·안내 글자 최대 (12-04 T-111: 규격 최대 32 의 예외, 폰에서 읽기 편하게). 전체 배율은 따로 곱한다.</summary>
        public const float DialogueMaxSize = 38f; // 12-05 폴리싱: 굵은 글자로 바꾸며 44 → 38 (× 전체 배율 1.2 ≈ 46)

        /// <summary>굵은 글씨 칸의 기본 안쪽 여백 (캔버스 단위).</summary>
        public const float BoldInkPadding = 6f; // 12-05: 글자 1.2배 → 굵은 글자 그림이 더 넓게 삐져나와 4 → 6

        /// <summary>
        /// 칸별 기본 규칙. 예전 코드에 흩어져 있던 자동 크기 값(8·10·16 등)을 모았고,
        /// readableMinSize(18) 보다 작던 최소는 18 로 올렸다 (가장 긴 데이터 문구가 18 이상에서 들어가는지 TextOverflowTests 로 확인).
        /// </summary>
        public static List<TextFitRule> DefaultRules() => new List<TextFitRule>
        {
            // 굵은 글씨 칸(카드 이름·손님 이름·보상)은 안쪽 여백 BoldInkPadding: 자동 크기는 글자 자리 폭으로 맞추는데
            // 굵은 글자 그림은 그보다 1~2 넓어, 칸에 꽉 차면 칸 밖으로 나간다 (TextOverflowTests textBounds 검사).
            new TextFitRule(TextSlots.OrderNpcName, 18f, 32f, BoldInkPadding),
            new TextFitRule(TextSlots.OrderReward, 18f, 32f, BoldInkPadding),
            new TextFitRule(TextSlots.OrderReqName, 18f, 26f),
            new TextFitRule(TextSlots.BoardPieceLabel, 18f, 32f),
            new TextFitRule(TextSlots.HudEnergy, 22f, 0f), // 12-11 "35/35": 최대 0 = 원래 크기(44) 그대로, 칸이 좁으면 22 까지
            new TextFitRule(TextSlots.HomeCost, 18f, 28f),
            new TextFitRule(TextSlots.ShopOffer, 18f, 0f),
            new TextFitRule(TextSlots.GeneratorUpgrade, 22f, 0f),
            new TextFitRule(TextSlots.GeneratorBadge, 18f, 30f),
            new TextFitRule(TextSlots.InventoryText, 18f, 32f),
            new TextFitRule(TextSlots.InventoryBarLabel, 18f, 30f),
            new TextFitRule(TextSlots.TutorialText, 24f, DialogueMaxSize - 2f), // 12-04 T-111: 폰에서 작다 → 크게
            new TextFitRule(TextSlots.DialogueLine, 26f, DialogueMaxSize), // 12-04 T-111
            new TextFitRule(TextSlots.OpeningBody, 24f, 32f), // 규격 최대 32. 최소를 올려 상자(13%)에 비해 글자가 작아지지 않게
        };
    }

    /// <summary>칸별 자동 크기 규칙 이름 (TextFitConfig.rules 의 slot).</summary>
    public static class TextSlots
    {
        public const string OrderNpcName = "order.npc_name";
        public const string OrderReward = "order.reward";
        public const string OrderReqName = "order.req_name";
        public const string BoardPieceLabel = "board.piece_label";
        public const string HudEnergy = "hud.energy"; // 12-11 상단 에너지 "현재/상한" (규칙이 없으면 기본 최소 크기)
        public const string HomeCost = "home.cost"; // 12-14 섬 홈 복구 말풍선 "가진 골드/비용"
        public const string ShopOffer = "shop.offer"; // 12-14 상점 추천 상품 설명 (두 줄)
        public const string GeneratorUpgrade = "generator.upgrade"; // 12-14 생산기 강화 창
        public const string GeneratorBadge = "generator.badge";
        public const string InventoryText = "inventory.text";
        public const string InventoryBarLabel = "inventory.bar_label";
        public const string TutorialText = "tutorial.text";
        public const string DialogueLine = "dialogue.line";
        public const string OpeningBody = "opening.body";
    }
}
