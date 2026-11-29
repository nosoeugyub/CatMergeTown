using System.Collections.Generic;

namespace CatMergeTown.Orders
{
    /// <summary>
    /// 마을별 주문 진행 저장소 (메커닉 §4 저장 값 "주문 진행"). 마을 데이터라서 마을을 떠나면 지운다.
    /// completed = 완료한 order_no, open = 열려 있던 order_no (복구율은 완료 주문에서 다시 계산한다).
    /// </summary>
    public interface IOrderProgressStore
    {
        bool TryLoad(string villageId, out List<int> completed, out List<int> open);
        void Save(string villageId, List<int> completed, List<int> open);
        void Clear(string villageId);
    }

    /// <summary>메모리 저장소 (테스트·임시용).</summary>
    public sealed class MemoryOrderProgressStore : IOrderProgressStore
    {
        private readonly Dictionary<string, (List<int> completed, List<int> open)> _data =
            new Dictionary<string, (List<int>, List<int>)>();

        public bool TryLoad(string villageId, out List<int> completed, out List<int> open)
        {
            completed = null;
            open = null;
            if (villageId == null || !_data.TryGetValue(villageId, out var saved)) return false;
            completed = new List<int>(saved.completed);
            open = new List<int>(saved.open);
            return true;
        }

        public void Save(string villageId, List<int> completed, List<int> open)
        {
            if (villageId == null) return;
            _data[villageId] = (new List<int>(completed ?? new List<int>()), new List<int>(open ?? new List<int>()));
        }

        public void Clear(string villageId)
        {
            if (villageId != null) _data.Remove(villageId);
        }
    }
}
