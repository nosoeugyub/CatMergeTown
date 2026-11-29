using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 스프라이트 임포트 규칙 (T-072). Art/README_ResourceSpec.md 규격표 §2 를 폴더별 규칙 한 표로 옮긴 것이다.
    /// 규격표를 고치면 아래 <see cref="Rules"/> 도 같이 고친다 (SpriteImportSpecTests 가 두 값이 같은지 본다).
    /// - ArtImportRules.OnPreprocessTexture 가 임포트마다 적용한다.
    /// - 메뉴 CatMergeTown/Setup/Apply Sprite Import Settings 로 이미 들어온 파일에 일괄 적용한다
    ///   (에디터를 열 때 어긋난 파일이 있으면 자동으로 한 번 적용).
    /// - 규칙에 이미 맞는 파일은 건드리지 않으므로 여러 번 실행해도 .meta 가 더 바뀌지 않는다.
    /// - 9-slice Border 는 아트 쪽 값(.meta 의 spriteBorder)을 그대로 두고 건드리지 않는다.
    /// </summary>
    [InitializeOnLoad]
    public static class SpriteImportPolicy
    {
        public const string ArtRoot = "Assets/CatMergeTown/Art";

        /// <summary>폴더 하나의 임포트 규칙.</summary>
        public sealed class FolderRule
        {
            public readonly string Folder;
            public readonly float PixelsPerUnit;
            public readonly SpriteMeshType MeshType;
            public readonly int MaxTextureSize;

            public FolderRule(string folder, float ppu, SpriteMeshType meshType, int maxTextureSize)
            {
                Folder = folder;
                PixelsPerUnit = ppu;
                MeshType = meshType;
                MaxTextureSize = maxTextureSize;
            }
        }

        /// <summary>규격표 §2 폴더별 표.</summary>
        public static readonly FolderRule[] Rules =
        {
            new FolderRule("UI", 200f, SpriteMeshType.FullRect, 2048),
            new FolderRule("Items", 100f, SpriteMeshType.Tight, 2048),
            new FolderRule("Augments", 100f, SpriteMeshType.Tight, 2048),
            new FolderRule("Characters", 100f, SpriteMeshType.Tight, 2048),
            new FolderRule("Effects", 100f, SpriteMeshType.Tight, 2048),
            new FolderRule("Backgrounds", 100f, SpriteMeshType.Tight, 4096),
            new FolderRule("Restore", 200f, SpriteMeshType.Tight, 2048),
            new FolderRule("Lobby", 200f, SpriteMeshType.Tight, 2048),
            new FolderRule("Opening", 200f, SpriteMeshType.Tight, 2048),
        };

        /// <summary>규격표에 없는 Art 하위 폴더에 쓰는 규칙 (T-072 이전 ArtImportRules 의 기본값과 같다).</summary>
        public static readonly FolderRule Fallback = new FolderRule("", 100f, SpriteMeshType.Tight, 2048);

        // 규격표 §2 공통 설정
        public const FilterMode Filter = FilterMode.Bilinear;
        public const TextureWrapMode Wrap = TextureWrapMode.Clamp;
        public const TextureImporterCompression Compression = TextureImporterCompression.Compressed; // 기본(Normal Quality)
        public const SpriteAlignment Pivot = SpriteAlignment.Center;

        private const string AutoSessionKey = "CatMergeTown.SpriteImportChecked";

        static SpriteImportPolicy()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                int fixedCount = ApplyAll();
                if (fixedCount > 0) Debug.Log($"[CatMergeTown] 스프라이트 임포트 설정을 {fixedCount}개 파일에 다시 적용했다 (T-072)");
            };
        }

        public static bool IsArtPath(string assetPath) =>
            assetPath != null && assetPath.Replace('\\', '/').StartsWith(ArtRoot + "/");

        /// <summary>경로가 속한 폴더 규칙. Art 밖이면 null, 표에 없는 폴더면 <see cref="Fallback"/>.</summary>
        public static FolderRule RuleFor(string assetPath)
        {
            if (!IsArtPath(assetPath)) return null;
            var p = assetPath.Replace('\\', '/');
            foreach (var r in Rules)
                if (p.StartsWith(ArtRoot + "/" + r.Folder + "/")) return r;
            return Fallback;
        }

        /// <summary>임포터에 규칙을 적용한다 (바뀐 게 있으면 true). 저장·재임포트는 부르는 쪽이 한다.</summary>
        public static bool Apply(TextureImporter ti)
        {
            var rule = RuleFor(ti.assetPath);
            if (rule == null) return false;
            bool changed = false;

            if (ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            if (!IsConform(st, rule))
            {
                st.spriteMode = (int)SpriteImportMode.Single;
                st.alphaIsTransparency = true;
                st.mipmapEnabled = false;
                st.spritePixelsPerUnit = rule.PixelsPerUnit;
                st.spriteMeshType = rule.MeshType;
                st.spriteAlignment = (int)Pivot;
                st.filterMode = Filter;
                st.wrapModeU = Wrap;
                st.wrapModeV = Wrap;
                st.wrapModeW = Wrap;
                ti.SetTextureSettings(st);
                changed = true;
            }

            if (ti.maxTextureSize != rule.MaxTextureSize)
            {
                ti.maxTextureSize = rule.MaxTextureSize;
                changed = true;
            }
            if (ti.textureCompression != Compression)
            {
                ti.textureCompression = Compression;
                changed = true;
            }
            return changed;
        }

        private static bool IsConform(TextureImporterSettings st, FolderRule rule) =>
            st.spriteMode == (int)SpriteImportMode.Single &&
            st.alphaIsTransparency &&
            !st.mipmapEnabled &&
            st.spritePixelsPerUnit == rule.PixelsPerUnit &&
            st.spriteMeshType == rule.MeshType &&
            st.spriteAlignment == (int)Pivot &&
            st.filterMode == Filter &&
            st.wrapModeU == Wrap && st.wrapModeV == Wrap && st.wrapModeW == Wrap;

        /// <summary>임포터가 규칙에 맞는지 (바꾸지 않고 확인만).</summary>
        public static bool IsConform(TextureImporter ti)
        {
            var rule = RuleFor(ti.assetPath);
            if (rule == null) return true;
            if (ti.textureType != TextureImporterType.Sprite) return false;
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            return IsConform(st, rule) && ti.maxTextureSize == rule.MaxTextureSize && ti.textureCompression == Compression;
        }

        /// <summary>Art 아래 모든 이미지(TextureImporter) 경로. 폰트 에셋 안의 텍스처는 제외된다.</summary>
        public static List<string> AllTexturePaths()
        {
            var list = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter && !list.Contains(path)) list.Add(path);
            }
            list.Sort(System.StringComparer.Ordinal);
            return list;
        }

        [MenuItem("CatMergeTown/Setup/Apply Sprite Import Settings")]
        public static int ApplyAllFromMenu()
        {
            int n = ApplyAll();
            Debug.Log($"[CatMergeTown] 스프라이트 임포트 설정 일괄 적용: {n}개 파일 수정");
            return n;
        }

        /// <summary>규칙에 어긋난 이미지를 고쳐 다시 임포트한다. 고친 파일 수를 돌려준다.</summary>
        public static int ApplyAll()
        {
            int count = 0;
            foreach (var path in AllTexturePaths())
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                if (!Apply(ti)) continue;
                ti.SaveAndReimport();
                count++;
            }
            return count;
        }
    }
}
