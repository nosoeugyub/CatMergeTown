using CatMergeTown.AssetLoading;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 12-11 재화 아이콘 (UI 규칙 1: 재화는 아이콘+숫자만, Docs/아트폴리싱2차_12-11_전체화면.md A01·A33).
    /// Art/UI 의 다이아 그림을 Addressables(라벨 badge, 미리 불러옴)에서 이름으로 찾는다. 못 찾으면 null (다음에 다시 찾는다).
    /// 글자 안에는 <see cref="DiamondTag"/> 를 쓴다 → TMP 가 "cmt_currency" 스프라이트 에셋을 요청하면 여기서 다이아 그림으로 만들어 준다.
    /// </summary>
    public static class CurrencyIcons
    {
        public const string DiamondName = "ui_icon_diamond";   // 256 단독 아이콘
        public const string DiamondBarName = "ui_hud_diamond"; // 320x96 HUD 막대 (골드 막대와 같은 틀, Border 104·40·48·40)
        public const string SpriteAssetName = "cmt_currency";
        public const string DiamondSpriteName = "diamond";

        // ui_icon_diamond 256 안에서 보석이 그려진 영역 (아래 기준 y). 글자 줄 높이에 보석만 꽉 차게.
        private static readonly RectInt DiamondGlyph = new RectInt(41, 38, 163, 170);

        private static Sprite _diamond, _diamondBar;
        private static TMP_SpriteAsset _spriteAsset;
        private static bool _registered;

        public static Sprite Diamond() => _diamond != null ? _diamond : (_diamond = AddressableAssetStore.Find<Sprite>(DiamondName));
        public static Sprite DiamondBar() => _diamondBar != null ? _diamondBar : (_diamondBar = AddressableAssetStore.Find<Sprite>(DiamondBarName));

        /// <summary>글자 속 다이아 아이콘 태그. 그림을 못 찾으면 예전처럼 "다이아 " 글자.</summary>
        public static string DiamondTag
        {
            get
            {
                Register();
                return Diamond() != null ? $"<sprite=\"{SpriteAssetName}\" name=\"{DiamondSpriteName}\">" : "다이아 ";
            }
        }

        /// <summary>"[다이아]10" (아이콘 + 숫자).</summary>
        public static string DiamondAmount(int amount) => DiamondTag + amount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _diamond = null;
            _diamondBar = null;
            _spriteAsset = null;
        }

        private static void Register()
        {
            if (_registered) return;
            _registered = true;
            TMP_Text.OnSpriteAssetRequest += (hash, name) => name == SpriteAssetName ? SpriteAsset() : null;
        }

        /// <summary>다이아 한 장짜리 TMP 스프라이트 에셋 (처음 요청 때 만든다).</summary>
        public static TMP_SpriteAsset SpriteAsset()
        {
            if (_spriteAsset != null) return _spriteAsset;
            var sprite = Diamond();
            if (sprite == null) return null;

            var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = SpriteAssetName;
            asset.hideFlags = HideFlags.DontSave;
            // 버전이 비어 있으면 TMP 가 옛 형식으로 보고 표를 지운다 (UpgradeSpriteAsset) → 새 형식 버전으로 표시
            typeof(TMP_SpriteAsset).GetField("m_Version", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(asset, "1.1.0");
            asset.spriteInfoList = new System.Collections.Generic.List<TMP_Sprite>();
            asset.spriteSheet = sprite.texture;
            var baseMat = TMP_Settings.defaultSpriteAsset != null ? TMP_Settings.defaultSpriteAsset.material : null;
            var mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("TextMeshPro/Sprite"));
            mat.hideFlags = HideFlags.DontSave;
            mat.SetTexture(ShaderUtilities.ID_MainTex, sprite.texture);
            asset.material = mat;

            var r = DiamondGlyph;
            var t = sprite.textureRect; // 아틀라스에 들어가도 맞게 스프라이트 위치 기준
            var rect = new GlyphRect((int)t.x + r.x, (int)t.y + r.y, r.width, r.height);
            // 높이 = 글꼴 윗선(TMP 가 맞춘다). 아래 12% 는 기준선 밑으로 → 숫자 가운데와 맞는다. 오른쪽 여백 10%.
            var metrics = new GlyphMetrics(r.width, r.height, 0, r.height * 0.88f, r.width * 1.1f);
            var glyph = new TMP_SpriteGlyph(0, metrics, rect, 1f, 0);
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xE000, asset, glyph) { name = DiamondSpriteName });
            asset.UpdateLookupTables();
            _spriteAsset = asset;
            return asset;
        }
    }
}
