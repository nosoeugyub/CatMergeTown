using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 아이콘 찾기 서비스 (T-045). 보드·주문 패널·인벤토리·증강 미리보기가 모두 이것으로 아이콘을 얻는다.
    /// - 아이템: chain_id + tier → items.csv sprite 칸 → IconCatalog 의 Sprite
    /// - 생산기: gen_id → generators.csv sprite 칸 → IconCatalog 의 Sprite
    /// 못 찾으면 (행 없음·sprite 칸 비어 있음·에셋 없음) 대체 아이콘을 돌려주고, 같은 대상마다 경고 로그를 1번만 찍는다.
    /// </summary>
    public sealed class IconService
    {
        public const string LogPrefix = "[CatMergeTown 아이콘]";

        private static Sprite s_generatedFallback;

        private readonly GameDatabase _db;
        private readonly Dictionary<string, Sprite> _byKey = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);

        public IconService(GameDatabase db, IconCatalog catalog)
        {
            _db = db;
            if (catalog != null && catalog.sprites != null)
                foreach (var s in catalog.sprites)
                    if (s != null && !_byKey.ContainsKey(s.name))
                        _byKey.Add(s.name, s);
            Fallback = catalog != null && catalog.fallback != null ? catalog.fallback : GeneratedFallback();
        }

        /// <summary>대체 아이콘 (null 아님).</summary>
        public Sprite Fallback { get; }

        /// <summary>경고를 찍은 횟수 (테스트·디버그용).</summary>
        public int WarningCount { get; private set; }

        public bool IsFallback(Sprite sprite) => sprite != null && sprite == Fallback;

        /// <summary>아이템 아이콘. 못 찾으면 대체 아이콘 + 경고 1번.</summary>
        public Sprite GetItemIcon(ItemRef item)
        {
            string key = _db != null && _db.TryGetItem(item, out var row) ? row.Sprite : null;
            return Resolve(key, $"{GameDatabase.ItemsTable} {item}");
        }

        public Sprite GetItemIcon(string chainId, int tier) => GetItemIcon(new ItemRef(chainId, tier));

        /// <summary>생산기 아이콘. 못 찾으면 대체 아이콘 + 경고 1번.</summary>
        public Sprite GetGeneratorIcon(string genId)
        {
            string key = _db?.GetGenerator(genId)?.Sprite;
            return Resolve(key, $"{GameDatabase.GeneratorsTable} {genId}");
        }

        /// <summary>sprite 키로 직접 찾는다. 못 찾으면 대체 아이콘 + 경고 1번.</summary>
        public Sprite GetIcon(string key) => Resolve(key, "sprite");

        /// <summary>경고 없이 찾아 본다.</summary>
        public bool TryGetIcon(string key, out Sprite sprite)
        {
            sprite = null;
            return !string.IsNullOrEmpty(key) && _byKey.TryGetValue(key, out sprite) && sprite != null;
        }

        private Sprite Resolve(string key, string owner)
        {
            if (TryGetIcon(key, out var sprite)) return sprite;
            string warnKey = owner + "|" + key;
            if (_warned.Add(warnKey))
            {
                WarningCount++;
                string reason = string.IsNullOrEmpty(key) ? "sprite 칸이 비었거나 행이 없다" : $"sprite '{key}' 에셋이 IconCatalog 에 없다";
                Debug.LogWarning($"{LogPrefix} {owner}: {reason} → 대체 아이콘을 쓴다");
            }
            return Fallback;
        }

        private static Sprite GeneratedFallback()
        {
            if (s_generatedFallback != null) return s_generatedFallback;
            const int size = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "IconFallback", hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(160, 160, 160, 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            s_generatedFallback = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            s_generatedFallback.name = "IconFallback";
            s_generatedFallback.hideFlags = HideFlags.HideAndDontSave;
            return s_generatedFallback;
        }
    }
}
