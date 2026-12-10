using System;
using System.Collections.Generic;
using CatMergeTown.Board;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Generators
{
    /// <summary>하우징(섬 홈)으로 이사한 생산기 목록 (12-08 A안). 마을을 옮겨도 남는다.</summary>
    [Serializable]
    public sealed class GeneratorHousingState
    {
        public List<string> genIds = new List<string>();

        /// <summary>짙은 안개(12-09)를 이미 깐 마을. 다시 켜서 같은 마을에 들어와도 또 깔지 않는다.</summary>
        public List<string> thickFogVillages = new List<string>();

        /// <summary>"새 기능" 안내를 이미 띄운 마을 (12-10 3-2 기능 해금 표). 마을마다 한 번만.</summary>
        public List<string> featureNoticeVillages = new List<string>();

        /// <summary>마을 회색 칸 (12-11 5-6, villages.csv seal_keys) — "마을ID:x,y". 다음 마을에 들어가면 풀고 지운다.</summary>
        public List<string> villageSeals = new List<string>();

        public GeneratorHousingState Clone() => new GeneratorHousingState
        {
            genIds = new List<string>(genIds ?? new List<string>()),
            thickFogVillages = new List<string>(thickFogVillages ?? new List<string>()),
            featureNoticeVillages = new List<string>(featureNoticeVillages ?? new List<string>()),
            villageSeals = new List<string>(villageSeals ?? new List<string>()),
        };
    }

    public interface IGeneratorHousingStore
    {
        bool TryLoad(out GeneratorHousingState state);
        void Save(GeneratorHousingState state);
        void Clear();
    }

    /// <summary>기기 저장 (마을 진행과 같은 방식, JSON 1개 키).</summary>
    public sealed class PlayerPrefsGeneratorHousingStore : IGeneratorHousingStore
    {
        public const string Key = "CatMergeTown.GeneratorHousing";

        public bool TryLoad(out GeneratorHousingState state)
        {
            state = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try
            {
                state = JsonUtility.FromJson<GeneratorHousingState>(PlayerPrefs.GetString(Key));
                return state != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public void Save(GeneratorHousingState state)
        {
            if (state == null) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트·에디터용).</summary>
    public sealed class MemoryGeneratorHousingStore : IGeneratorHousingStore
    {
        private GeneratorHousingState _saved;

        public bool TryLoad(out GeneratorHousingState state)
        {
            state = _saved?.Clone();
            return state != null;
        }

        public void Save(GeneratorHousingState state)
        {
            if (state != null) _saved = state.Clone();
        }

        public void Clear() => _saved = null;
    }

    /// <summary>마을에 들어갈 때 생산기를 정리한 결과.</summary>
    public sealed class GeneratorHousingResult
    {
        /// <summary>보드에서 빠져 하우징으로 간 생산기.</summary>
        public readonly List<string> MovedToHousing = new List<string>();

        /// <summary>하우징에서 보드로 돌아온 생산기 (앞 체인을 다시 쓰는 마을).</summary>
        public readonly List<string> ReturnedToBoard = new List<string>();

        /// <summary>돌아와야 하는데 빈칸이 없어 하우징에 남은 생산기.</summary>
        public readonly List<string> NoRoom = new List<string>();

        public bool Changed => MovedToHousing.Count > 0 || ReturnedToBoard.Count > 0;
    }

    /// <summary>
    /// 보드 생산기 포화 규칙 A안 (12-07 확정, 12-08 구현). 보드는 게임 전체 1개라 마을이 늘면 생산기가 쌓인다.
    /// 마을에 들어갈 때 villages.csv board_gens 에 없는 생산기는 보드에서 빼서 하우징으로 보내고,
    /// board_gens 에 있는데 하우징에 가 있던 생산기는 보드로 돌려놓는다.
    /// - board_gens 가 비어 있는 마을은 아무것도 하지 않는다 (지금 보드 그대로).
    /// - 소멸형 생산기는 손대지 않는다 (마을 안에서 다 쓰고 사라진다).
    /// - 아직 얻지 못한 생산기(보드에도 하우징에도 없음)는 새로 놓지 않는다. 그건 섬 홈 건물 수리(gen_spots)가 놓는다.
    /// - 보드에 남은 그 체인 아이템은 그대로 둔다.
    /// 생산기 상태(충전·쿨타임, GeneratorService)는 gen_id 기준이라 따로 옮기지 않는다.
    /// </summary>
    public static class GeneratorHousing
    {
        public static GeneratorHousingResult Apply(BoardModel board, GameDatabase db, string villageId, GeneratorHousingState state)
        {
            var result = new GeneratorHousingResult();
            if (board == null || db == null || state == null) return result;
            var village = db.GetVillage(villageId);
            if (village == null || village.BoardGens.Count == 0) return result;
            if (state.genIds == null) state.genIds = new List<string>();

            var allowed = new HashSet<string>(village.BoardGens);
            var onBoard = new HashSet<string>();

            // 1) 이 마을에서 쓰지 않는 생산기 → 하우징
            var leaving = new List<KeyValuePair<Vector2Int, BoardPiece>>();
            foreach (var pair in board.Pieces())
            {
                var p = pair.Value;
                if (p == null || !p.IsGenerator || p.IsTempGenerator) continue;
                if (p.IsFragment) { onBoard.Add(p.GenId); continue; } // 12-10 조각은 보드에 둔다 (조립하면 생산기)
                if (allowed.Contains(p.GenId)) onBoard.Add(p.GenId);
                else leaving.Add(pair);
            }
            foreach (var pair in leaving)
            {
                board.Remove(pair.Key);
                string genId = pair.Value.GenId;
                if (!state.genIds.Contains(genId)) state.genIds.Add(genId);
                if (!result.MovedToHousing.Contains(genId)) result.MovedToHousing.Add(genId);
            }

            // 2) 이 마을에서 쓰는데 하우징에 가 있는 생산기 → 보드 (정한 자리, 차 있으면 가장 가까운 빈칸)
            foreach (string genId in village.BoardGens)
            {
                if (onBoard.Contains(genId) || !state.genIds.Contains(genId)) continue;
                if (BoardSetup.TryPlaceGenerator(board, genId, out _, BoardSetup.LayoutCell(db, genId)))
                {
                    state.genIds.Remove(genId);
                    result.ReturnedToBoard.Add(genId);
                }
                else result.NoRoom.Add(genId);
            }
            return result;
        }

        /// <summary>하우징으로 보낸 생산기 안내 문구 (하우징 화면이 오기 전까지 토스트로만 알린다).</summary>
        public static string MovedMessage(GameDatabase db, IReadOnlyList<string> genIds)
        {
            if (genIds == null || genIds.Count == 0) return null;
            var names = new List<string>();
            foreach (string id in genIds)
            {
                var g = db?.GetGenerator(id);
                names.Add(g != null && !string.IsNullOrEmpty(g.Name) ? g.Name : id);
            }
            return "하우징으로 이사했어요: " + string.Join(", ", names);
        }
    }
}
