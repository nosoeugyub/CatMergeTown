using System;
using CatMergeTown.Data;
using CatMergeTown.Economy;

namespace CatMergeTown.Inventory
{
    public enum SlotBuyResult
    {
        Bought,
        NotEnoughDiamonds,
        MaxReached,
        Invalid,
    }

    /// <summary>
    /// 인벤토리 칸 구매 (12-11 남은 작업 5-7, 다이아 소모처). 가십하버 InventorySlotConfig 처럼 한 칸씩 사고 값이 지수로 오른다
    /// (구조만 참고: 우리 다이아 규모에 맞춰 첫 칸 10, ×1.6, 최대 8칸 → 10·16·26·41·66·105·168·268).
    /// 산 칸은 모든 마을 공유 (저장 purchasedSlots).
    /// </summary>
    public static class InventorySlotShop
    {
        /// <summary>n 번째로 살 칸(0부터)의 다이아 값. 더 못 사면 0.</summary>
        public static int PriceFor(GameConfig config, int alreadyBought)
        {
            if (config == null || alreadyBought < 0 || alreadyBought >= config.inventorySlotMaxBuy) return 0;
            return (int)Math.Round(config.inventorySlotGemBase * Math.Pow(config.inventorySlotGemGrowth, alreadyBought), MidpointRounding.AwayFromZero);
        }

        public static int NextPrice(VillageInventory inventory, GameConfig config) =>
            inventory == null ? 0 : PriceFor(config, inventory.PurchasedSlots);

        public static bool IsMaxed(VillageInventory inventory, GameConfig config) =>
            inventory != null && config != null && inventory.PurchasedSlots >= config.inventorySlotMaxBuy;

        /// <summary>다이아를 써서 칸 1개를 늘린다. 모자라거나 최대면 아무것도 하지 않는다.</summary>
        public static SlotBuyResult TryBuy(VillageInventory inventory, GameConfig config)
        {
            if (inventory == null || config == null) return SlotBuyResult.Invalid;
            if (IsMaxed(inventory, config)) return SlotBuyResult.MaxReached;
            int price = NextPrice(inventory, config);
            if (!Diamonds.TrySpend(price)) return SlotBuyResult.NotEnoughDiamonds;
            inventory.SetPurchasedSlots(inventory.PurchasedSlots + 1);
            return SlotBuyResult.Bought;
        }

        /// <summary>버튼 글자 (예: "칸 +1 · 다이아 16", 다 샀으면 "칸을 다 늘렸어요").</summary>
        public static string ButtonLabel(VillageInventory inventory, GameConfig config) =>
            IsMaxed(inventory, config) ? "칸을 다 늘렸어요" : $"칸 +1 · {CatMergeTown.Hud.CurrencyIcons.DiamondAmount(NextPrice(inventory, config))}";

        public static string Message(SlotBuyResult result) => result switch
        {
            SlotBuyResult.Bought => "선반 칸이 하나 늘었어요!",
            SlotBuyResult.NotEnoughDiamonds => "다이아가 모자라요",
            SlotBuyResult.MaxReached => "칸을 다 늘렸어요",
            _ => "",
        };
    }
}
