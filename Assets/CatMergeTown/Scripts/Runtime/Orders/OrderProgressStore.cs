using System;
using System.Collections.Generic;
using CatMergeTown.Data;

namespace CatMergeTown.Orders
{
    /// <summary>랜덤 주문 1개 저장 형식 (12-06).</summary>
    [Serializable]
    public sealed class RandomOrderData
    {
        public int no;
        public string npc;
        public string req; // "A:2x1;B:3x1"
        public int gold;
        public int energy;
        public string request;
        public string thanks;

        public static RandomOrderData From(OrderRow o) => new RandomOrderData
        {
            no = o.OrderNo,
            npc = o.NpcId,
            req = string.Join(";", o.Req.ConvertAll(r => r.ToString())),
            gold = o.Gold,
            energy = o.Energy,
            request = o.RequestText ?? "",
            thanks = o.ThanksText ?? "",
        };

        public OrderRow ToRow(string villageId)
        {
            var row = new OrderRow
            {
                VillageId = villageId, OrderNo = no, NpcId = npc, Gold = gold, Energy = energy, UnlockGen = "",
                IsRandom = true, RequestText = request, ThanksText = thanks,
            };
            foreach (var part in (req ?? "").Split(';'))
                if (ItemCount.TryParse(part, out var c)) row.Req.Add(c);
            return row.Req.Count > 0 ? row : null;
        }
    }

    /// <summary>마을 하나의 랜덤 주문 저장 (열린 랜덤 주문·다음 번호·마지막 주민·납품 수).</summary>
    [Serializable]
    public sealed class RandomOrderSave
    {
        public List<RandomOrderData> open = new List<RandomOrderData>();
        public int nextNo;
        public string lastNpc = "";
        public int delivered;
    }

    /// <summary>랜덤 주문도 저장하는 주문 저장소 (12-06). Clear 는 IOrderProgressStore.Clear 가 같이 지운다.</summary>
    public interface IRandomOrderStore
    {
        bool TryLoadRandom(string villageId, out RandomOrderSave save);
        void SaveRandom(string villageId, RandomOrderSave save);
    }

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
    public sealed class MemoryOrderProgressStore : IOrderProgressStore, IRandomOrderStore
    {
        private readonly Dictionary<string, RandomOrderSave> _random = new Dictionary<string, RandomOrderSave>();

        public bool TryLoadRandom(string villageId, out RandomOrderSave save)
        {
            save = null;
            if (villageId == null || !_random.TryGetValue(villageId, out var s)) return false;
            save = UnityEngine.JsonUtility.FromJson<RandomOrderSave>(UnityEngine.JsonUtility.ToJson(s));
            return true;
        }

        public void SaveRandom(string villageId, RandomOrderSave save)
        {
            if (villageId == null) return;
            _random[villageId] = UnityEngine.JsonUtility.FromJson<RandomOrderSave>(UnityEngine.JsonUtility.ToJson(save ?? new RandomOrderSave()));
        }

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
            if (villageId == null) return;
            _data.Remove(villageId);
            _random.Remove(villageId);
        }
    }
}
