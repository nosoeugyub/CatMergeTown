using System;

namespace CatMergeTown.Economy
{
    /// <summary>
    /// 골드 보유량 (컨셉 재화 표: 주문 보상·스테이지 보상으로 얻고, 첫 테스트에서는 모으기만 한다).
    /// 저장은 저장 작업에서 연결한다 — 지금은 메모리 값만 가진다.
    /// </summary>
    public sealed class GoldWallet
    {
        public int Amount { get; private set; }

        /// <summary>골드 값이 바뀌면 새 값을 알린다.</summary>
        public event Action<int> Changed;

        public GoldWallet(int initial = 0)
        {
            Amount = Math.Max(0, initial);
        }

        /// <summary>골드 사용. 모자라면 아무것도 하지 않고 false (플레이테스트: 골드 사용처가 없었다).</summary>
        public bool TrySpend(int amount)
        {
            if (amount <= 0 || Amount < amount) return false;
            Amount -= amount;
            Changed?.Invoke(Amount);
            return true;
        }

        /// <summary>골드 지급. amount 가 1 미만이면 무시.</summary>
        public void Add(int amount)
        {
            if (amount <= 0) return;
            Amount += amount;
            Changed?.Invoke(Amount);
        }
    }
}
