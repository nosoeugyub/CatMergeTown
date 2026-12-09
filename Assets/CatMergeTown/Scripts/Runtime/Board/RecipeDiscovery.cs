using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 이종머지 레시피 발견 기록 (12-09). 처음 만든 레시피면 "새 레시피 발견!" 팝업, 두 번째부터는 반짝 효과만 (기획 초안).
    /// 플레이 중에는 PlayerPrefs, 에디터 테스트에서는 메모리에 둔다.
    /// </summary>
    public static class RecipeDiscovery
    {
        public const string Key = "cmt.recipes.found";

        private static HashSet<string> _memory;

        /// <summary>처음 발견한 레시피 (팝업 연결용).</summary>
        public static event Action<RecipeRow> Discovered;

        public static bool IsFound(string recipeId) => Load().Contains(recipeId);

        public static IReadOnlyCollection<string> Found => Load();

        /// <summary>이종머지가 일어났을 때 부른다. 처음 만든 레시피면 기록하고 Discovered 를 알린 뒤 true.</summary>
        public static bool OnCrossMerge(RecipeRow recipe)
        {
            if (recipe == null || string.IsNullOrEmpty(recipe.RecipeId)) return false;
            var set = Load();
            if (!set.Add(recipe.RecipeId)) return false;
            Save(set);
            Discovered?.Invoke(recipe);
            return true;
        }

        public static void ResetForTests()
        {
            _memory = null;
            Discovered = null;
        }

        private static HashSet<string> Load()
        {
            if (!Application.isPlaying) return _memory ??= new HashSet<string>(StringComparer.Ordinal);
            var text = PlayerPrefs.GetString(Key, "");
            return new HashSet<string>(text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
        }

        private static void Save(HashSet<string> set)
        {
            if (!Application.isPlaying) { _memory = set; return; }
            PlayerPrefs.SetString(Key, string.Join(",", set.OrderBy(s => s, StringComparer.Ordinal)));
            PlayerPrefs.Save();
        }
    }
}
