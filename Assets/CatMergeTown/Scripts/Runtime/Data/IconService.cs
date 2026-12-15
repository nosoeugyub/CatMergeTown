using System;
using System.Collections.Generic;
using CatMergeTown.AssetLoading;
using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 아이콘 찾기 서비스 (T-045, T-054). 보드·주문 패널·인벤토리가 모두 이것으로 아이콘을 얻는다.
    /// - 아이템: chain_id + tier → items.csv sprite 칸(= Addressables 주소) → 에셋 저장소의 Sprite
    /// - 생산기: gen_id → generators.csv sprite 칸 → 에셋 저장소의 Sprite
    /// 에셋 저장소(<see cref="AddressableAssetStore"/>)는 로딩 때 미리 불러온 것만 바로 돌려준다.
    /// - 미리 불러오기 전: 대체 아이콘 (데이터 오류가 아니므로 경고 없음, 끝난 뒤 다시 부르면 진짜 아이콘)
    /// - 미리 불러온 뒤 못 찾으면 (행 없음·sprite 칸 비어 있음·에셋 없음): 대체 아이콘 + 같은 대상마다 경고 로그 1번.
    /// IconCatalog.sprites 는 직접 넣은 아이콘(테스트·임시)용이고 실제 에셋은 넣지 않는다 (Addressables 중복 포함 방지).
    /// </summary>
    public sealed class IconService
    {
        public const string LogPrefix = "[CatMergeTown 아이콘]";

        private static Sprite s_generatedFallback;

        private readonly GameDatabase _db;
        private readonly Func<AddressableAssetStore> _store;
        private readonly Dictionary<string, Sprite> _byKey = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>공용 에셋 저장소(<see cref="AddressableAssetStore.Shared"/>)를 쓴다.</summary>
        public IconService(GameDatabase db, IconCatalog catalog) : this(db, catalog, () => AddressableAssetStore.Shared)
        {
        }

        /// <summary>store: 찾을 때마다 부르는 저장소 (null 이면 저장소 없이 catalog 만).</summary>
        public IconService(GameDatabase db, IconCatalog catalog, Func<AddressableAssetStore> store)
        {
            _db = db;
            _store = store;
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
            if (key == null && _db?.Extras?.GetTempGenerator(genId) is TempGeneratorRow temp)
            {
                // 소멸형 생산기 (12-03): 전용 그림 전까지 같은 체인 생산기 그림을 쓴다
                var same = _db.Generators.Find(g => g.ChainId == temp.ChainId);
                key = same?.Sprite;
            }
            return Resolve(key, $"{GameDatabase.GeneratorsTable} {genId}");
        }

        /// <summary>sprite 키로 직접 찾는다. 못 찾으면 대체 아이콘 + 경고 1번.</summary>
        public Sprite GetIcon(string key) => Resolve(key, "sprite");

        public static Sprite UpgradePiece => Resources.Load<Sprite>("CatMergeTown/ui_upgrade_piece");

        /// <summary>경고 없이 찾아 본다 (직접 넣은 아이콘 → 에셋 저장소).</summary>
        public bool TryGetIcon(string key, out Sprite sprite)
        {
            sprite = null;
            if (string.IsNullOrEmpty(key)) return false;
            if (_byKey.TryGetValue(key, out sprite) && sprite != null) return true;
            var store = _store?.Invoke();
            return store != null && store.TryGet(key, out sprite) && sprite != null;
        }

        /// <summary>에셋 저장소의 미리 불러오기가 끝났는가 (저장소가 없으면 true — 직접 넣은 아이콘만 쓴다).</summary>
        public bool IsReady
        {
            get
            {
                var store = _store?.Invoke();
                return store == null || store.IsPreloaded;
            }
        }

        private Sprite Resolve(string key, string owner)
        {
            if (TryGetIcon(key, out var sprite)) return sprite;
            if (!IsReady) return Fallback; // 아직 불러오는 중: 대체 아이콘, 경고 없음
            string warnKey = owner + "|" + key;
            if (_warned.Add(warnKey))
            {
                WarningCount++;
                string reason = string.IsNullOrEmpty(key) ? "sprite 칸이 비었거나 행이 없다" : $"sprite '{key}' 에셋이 Addressables(라벨 item·generator)에 없다";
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
