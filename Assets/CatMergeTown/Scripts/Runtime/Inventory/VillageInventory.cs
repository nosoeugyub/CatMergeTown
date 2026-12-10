using System;
using System.Collections.Generic;
using CatMergeTown.Board;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Inventory
{
    /// <summary>인벤토리에 넣기 결과.</summary>
    public enum InventoryAddResult
    {
        Added,

        /// <summary>칸이 모두 찼다.</summary>
        Full,

        /// <summary>생산기 등 넣을 수 없는 조각 (M9 "생산기는 넣을 수 없다").</summary>
        NotAllowed,
    }

    /// <summary>
    /// 마을 인벤토리 (M9). 순수 C# 이라 EditMode 테스트로 확인한다.
    /// - 칸 수 = 기본 칸(GameConfig.villageInventoryBase, 매번 읽음) + 구매한 슬롯 수.
    /// - 구매한 슬롯 수는 레드다이아 구매로 늘지만 첫 테스트에서는 구매 기능이 없어 0 이다 (볼륨 §2 제외).
    /// - 생산기는 넣을 수 없다. 아이템만 담는다.
    /// - 마을을 옮기면 내용물만 지우고 구매한 슬롯 수는 유지한다 (ClearForVillageChange).
    /// 칸은 빈자리 없이 앞에서부터 채운다 (꺼내면 뒤 칸이 앞으로 당겨진다).
    /// </summary>
    public sealed class VillageInventory
    {
        private readonly Func<int> _baseSlots;
        private readonly List<BoardPiece> _items = new List<BoardPiece>();

        /// <summary>내용물·칸 수가 바뀌면 호출된다 (뷰 갱신용).</summary>
        public event Action Changed;

        /// <summary>기본 칸 수를 GameConfig 에서 매번 읽는다.</summary>
        public VillageInventory(GameConfig config, int purchasedSlots = 0)
            : this(() => config != null ? config.villageInventoryBase : 0, purchasedSlots) { }

        public VillageInventory(Func<int> baseSlots, int purchasedSlots = 0)
        {
            _baseSlots = baseSlots ?? throw new ArgumentNullException(nameof(baseSlots));
            PurchasedSlots = Mathf.Max(0, purchasedSlots);
        }

        /// <summary>기본 칸 (village_inventory_base).</summary>
        public int BaseSlots => Mathf.Max(0, _baseSlots());

        /// <summary>구매한 추가 칸 수. 모든 마을 공유 (첫 테스트 0).</summary>
        public int PurchasedSlots { get; private set; }

        public int Capacity => BaseSlots + PurchasedSlots;
        public int Count => _items.Count;
        public bool IsFull => _items.Count >= Capacity;
        public IReadOnlyList<BoardPiece> Items => _items;

        /// <summary>저장 복원·(출시 후) 구매 처리용. 첫 테스트에서는 호출하지 않는다.</summary>
        public void SetPurchasedSlots(int count)
        {
            count = Mathf.Max(0, count);
            if (count == PurchasedSlots) return;
            PurchasedSlots = count;
            Changed?.Invoke();
        }

        /// <summary>인벤토리에 넣을 수 있는 종류인지 (아이템만, 생산기 불가).</summary>
        public static bool CanStore(BoardPiece piece) => piece != null && piece.IsItem && !piece.IsBubble && !CatMergeTown.Board.BoardRewards.IsReward(piece); // 12-10 코인·에너지 조각은 탭해서 받는다

        public bool Contains(BoardPiece piece) => piece != null && _items.Contains(piece);

        public int IndexOf(BoardPiece piece) => piece == null ? -1 : _items.IndexOf(piece);

        public BoardPiece Get(int index) => index >= 0 && index < _items.Count ? _items[index] : null;

        public InventoryAddResult TryAdd(BoardPiece piece)
        {
            if (!CanStore(piece)) return InventoryAddResult.NotAllowed;
            if (_items.Contains(piece)) throw new InvalidOperationException($"{piece} 는 이미 인벤토리에 있다");
            if (IsFull) return InventoryAddResult.Full;
            _items.Add(piece);
            Changed?.Invoke();
            return InventoryAddResult.Added;
        }

        /// <summary>칸의 아이템을 빼낸다 (없으면 null).</summary>
        public BoardPiece RemoveAt(int index)
        {
            var p = Get(index);
            if (p == null) return null;
            _items.RemoveAt(index);
            Changed?.Invoke();
            return p;
        }

        public bool Remove(BoardPiece piece)
        {
            int i = IndexOf(piece);
            if (i < 0) return false;
            RemoveAt(i);
            return true;
        }

        /// <summary>마을 이동 시: 내용물 삭제, 구매한 슬롯 수는 유지 (M9, 컨셉 "마을 이동 시 초기화·유지").</summary>
        public void ClearForVillageChange()
        {
            if (_items.Count == 0) return;
            _items.Clear();
            Changed?.Invoke();
        }
    }
}
