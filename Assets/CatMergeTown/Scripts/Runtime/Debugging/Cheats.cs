using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Economy;
using CatMergeTown.Hud;
using CatMergeTown.Timing;
using UnityEngine;

namespace CatMergeTown.Debugging
{
    /// <summary>
    /// 12-14 성엽님 "테스트 때 빠르게 클리어하기 위한 치트": 치트 목록 (화면은 CheatMenu).
    /// 빌드에 넣을지: CMT_NO_CHEATS 심볼(빌드 인자 -cmtCheats off / 메뉴 CatMergeTown/Build Settings/Cheats) 이면 빠진다.
    /// 출시 빌드(CMT_RELEASE)에서는 항상 빠진다.
    /// </summary>
    public static class Cheats
    {
        public const string NoCheatsDefine = "CMT_NO_CHEATS";

        /// <summary>이 빌드에 치트가 들어 있는가 (심볼 기준).</summary>
        public static bool Compiled
        {
            get
            {
#if CMT_RELEASE || CMT_NO_CHEATS
                return false;
#else
                return true;
#endif
            }
        }

        /// <summary>지금 치트를 쓸 수 있는가: 심볼 + 에디터 또는 개발 빌드.</summary>
        public static bool Available => Compiled && (Application.isEditor || Debug.isDebugBuild);

        public sealed class Cheat
        {
            public string Label;
            /// <summary>실행 결과 한 줄 (화면 아래 안내).</summary>
            public Func<string> Run;
        }

        public static readonly IReadOnlyList<Cheat> All = new List<Cheat>
        {
            new Cheat { Label = "골드 +1,000", Run = () => AddGold(1000) },
            new Cheat { Label = "골드 +10,000", Run = () => AddGold(10000) },
            new Cheat { Label = "다이아 +100", Run = () => { Diamonds.Add(100); return $"다이아 {Diamonds.Amount}"; } },
            new Cheat { Label = "에너지 +100", Run = () => AddEnergy(100) },
            new Cheat { Label = "시간 +10분", Run = () => Skip(600) },
            new Cheat { Label = "시간 +1시간 (쿨타임·회복)", Run = () => Skip(3600) },
            new Cheat { Label = "시간 배율 x60 / x1", Run = ToggleSpeed },
            new Cheat { Label = "첫 주문 재료 만들기", Run = () => MakeOrderItems(false) },
            new Cheat { Label = "첫 주문 바로 납품", Run = () => MakeOrderItems(true) },
        };

        private static BoardScreenController Controller => UnityEngine.Object.FindObjectOfType<BoardScreenController>(true);

        public static string AddGold(int amount)
        {
            var c = Controller;
            if (c == null || c.Gold == null) return "골드 지갑 없음";
            c.Gold.Add(amount);
            return $"골드 {c.Gold.Amount:N0}";
        }

        public static string AddEnergy(int amount)
        {
            var c = Controller;
            var energy = c != null ? c.Energy : null;
            if (energy == null) return "에너지 없음 (보드에 들어간 뒤 사용)";
            energy.Grant(amount);
            return $"에너지 {energy.Current}";
        }

        public static string Skip(double seconds)
        {
            if (!GameTime.Service.SkipAhead(seconds)) return "출시 빌드는 시간을 건너뛸 수 없음";
            Controller?.Energy?.Refresh();
            return $"게임 시간 +{seconds / 60d:0}분 → {GameTime.Service.NowUtc:HH:mm}";
        }

        private static string ToggleSpeed()
        {
            var t = GameTime.Service;
            t.TrySetScale(t.Scale >= t.MaxScale ? 1f : t.MaxScale);
            return $"시간 배율 x{t.Scale:0}";
        }

        /// <summary>열린 첫 주문의 모자란 재료를 보드 빈칸에 만든다. deliver 면 바로 납품까지.</summary>
        public static string MakeOrderItems(bool deliver)
        {
            var c = Controller;
            var orders = c != null ? c.Orders : null;
            var model = c != null && c.Board != null ? c.Board.Model : null;
            var order = orders?.OpenOrders.FirstOrDefault();
            if (order == null || model == null) return "열린 주문 없음 (보드에서 사용)";
            int made = 0;
            foreach (var r in orders.GetRequirements(order))
            {
                int need = r.Count - orders.CountOnBoard(r.Item);
                for (int i = 0; i < need; i++)
                {
                    if (!model.TryFindNearestEmpty(Vector2Int.zero, out var cell)) return "보드 빈칸 없음";
                    if (model.TryPlace(BoardPiece.CreateItem(r.Item), cell)) made++;
                }
            }
            if (!deliver) return $"재료 {made}개 만듦";
            var result = orders.TryDeliver(order.OrderNo);
            return $"재료 {made}개 → 납품 {result}";
        }
    }
}
