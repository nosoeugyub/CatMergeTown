using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Data;
using CatMergeTown.Energy;
using UnityEngine;

namespace CatMergeTown.Economy
{
    // 판매 조건과 혜택 상태를 관리한다. 개발용 지급 기록은 출시용과 분리한다.
    public sealed class DevOffers
    {
        public const string Key = "CMT.DevOffers.v1";
        public const string PaidKey = "CMT.PaidOffers.v1";
        public static readonly IReadOnlyList<string> PaidIds = Array.AsReadOnly(new[] { "skip_30", "energy_pack" });

        // 승인 후 늦게 도착한 주문은 마을과 판매창 상태에 관계없이 원래 상품으로 처리한다.
        public ShopProduct PaidProduct(string id) =>
            PaidIds.Contains(id) && offers.TryGetValue(id, out var p) ? p : null;
        public static DevOffers Current { get; private set; }
        public static bool Skip => Current != null && Current.SkipActive;
        public static string AdLabel => Skip ? "바로 받기" : "광고 보기";
        public static void SetCurrent(DevOffers value) => Current = value;
        [Serializable] public sealed class State
        {
            public long expires, season, day, packDay, lastSkip, priorSkip, lastPack, shownSeason;
            public int ads, empty, orders, freeTier, paidTier, views;
            public bool paid;
            public List<string> completed = new List<string>();
        }
        readonly State state;
        readonly Func<DateTimeOffset> clock;
        readonly Func<string> village;
        readonly Action<State> save;
        readonly EnergyService energy;
        readonly Action<int> addDiamonds;
        readonly Dictionary<string,CsvRow> rules;
        readonly List<CsvRow> pass;
        readonly Dictionary<string,ShopProduct> offers = new Dictionary<string,ShopProduct>();
        readonly HashSet<string> placements;
        readonly int days;
        int previous;
        long lastSession;
        const long Period = 30L * 86400;
        const long Anchor = 1796083200L; // 2026-12-01 UTC. QA 시즌 기준
        long Now => clock().ToUnixTimeSeconds();
        public bool SkipActive => Now < state.expires;
        public bool CanSkip(AdType type) => SkipActive && placements.Contains(type.ToString());
        public int CatalogCount { get; }
        public int Orders => state.orders;
        public static string Read(string key) => Resources.Load<TextAsset>("CatMergeTown/BM/"+key).text;
        public static DevOffers Start(EnergyService energy, Func<string> village, bool test = true)
        {
            string storageKey = test ? Key : PaidKey;
            var state = JsonUtility.FromJson<State>(PlayerPrefs.GetString(storageKey,"{}")) ?? new State();
            var value = new DevOffers(state,energy,village,()=>DateTimeOffset.UtcNow,
                s=>{PlayerPrefs.SetString(storageKey,JsonUtility.ToJson(s)); PlayerPrefs.Save();}, Diamonds.Add);
            SetCurrent(value);
            return value;
        }
        public DevOffers(State s, EnergyService wallet, Func<string> place, Func<DateTimeOffset> time,
            Action<State> persist, Action<int> diamonds)
        {
            state=s; energy=wallet; village=place; clock=time; save=persist; addDiamonds=diamonds;
            if(state.completed==null) state.completed=new List<string>();
            rules=CsvTable.Parse("Triggers",Read("Triggers")).Rows.ToDictionary(r=>r.Get("id"));
            pass=CsvTable.Parse("Pass",Read("Pass")).Rows;
            placements=new HashSet<string>(CsvTable.Parse("Ads",Read("Ads")).Rows
                .Where(r=>r.Get("skip_p1")=="true").Select(r=>r.Get("ad_type")));
            var rows=CsvTable.Parse("Products",Read("Products")).Rows.ToDictionary(r=>r.Get("id"));
            CatalogCount=rows.Count;
            foreach(var pair in rows)
            {
                var r=pair.Value;
                if(!rules.ContainsKey(pair.Key)) throw new FormatException(pair.Key);
                if(r.Get("phase")!="P1") continue;
                if(pair.Key!="season_30" && pair.Key!="skip_30" && pair.Key!="energy_pack") continue;
                var p=new ShopProduct {Id=pair.Key, Name=r.Get("name"), PriceType=ShopPrice.Money,
                    Price=int.Parse(r.Get("price")), GiveEnergy=int.Parse(r.Get("energy_now")), GiveDiamonds=int.Parse(r.Get("diamond_now"))};
                if(p.Price<=0 || p.GiveEnergy<0 || p.GiveDiamonds<0 || r.Get("currency")!="KRW") throw new FormatException(p.Id);
                offers.Add(p.Id,p);
            }
            days=int.Parse(rows["skip_30"].Get("skip_days"));
            previous=energy.Current;
            energy.Changed+=Balance;
            Tick();
        }
        public void Stop()
        {
            energy.Changed-=Balance;
            if(Current==this) SetCurrent(null);
        }
        public void Tick()
        {
            long day=clock().ToLocalTime().Date.Ticks;
            long season=1+Math.Max(0,Now-Anchor)/Period;
            bool dirty=false;
            if(state.day!=day)
            {
                state.day=day; state.ads=state.empty=state.views=0; dirty=true;
            }
            if(season>state.season)
            {
                state.season=season; state.completed.Clear(); state.orders=state.freeTier=state.paidTier=0;
                state.paid=false; dirty=true;
            }
            if(dirty) save(state);
        }
        void Balance(int value)
        {
            if(previous>0 && value==0 && Eligible("energy_pack")){Tick(); state.empty++; save(state);}
            previous=value;
        }
        public void AdCompleted()
        {
            Tick(); state.ads++; save(state);
        }
        public void Delivered(OrderRow order)
        {
            if(order==null || !order.IsRandom || !Eligible("season_30")) return;
            Tick();
            string id=order.VillageId+"-"+order.OrderNo;
            if(state.orders>=int.Parse(pass.Last().Get("completed_orders")) || state.completed.Contains(id)) return;
            state.completed.Add(id); state.orders++;
            PayTiers();
        }
        void PayTiers()
        {
            int e=0,d=0;
            foreach(var row in pass)
            {
                if(state.orders<int.Parse(row.Get("completed_orders"))) continue;
                int tier=int.Parse(row.Get("tier"));
                if(tier>state.freeTier){state.freeTier=tier;e+=int.Parse(row.Get("free_energy"));}
                if(state.paid && tier>state.paidTier)
                {
                    state.paidTier=tier;
                    e+=int.Parse(row.Get("paid_energy")); d+=int.Parse(row.Get("paid_diamonds"));
                }
            }
            save(state);
            if(e>0) energy.Grant(e);
            if(d>0) addDiamonds(d);
            if(e+d>0) Log("pass_claim","season_30",e+"E "+d+"D");
        }
        bool Eligible(string id)
        {
            if(!offers.ContainsKey(id)) return false;
            string v=village();
            if(string.IsNullOrEmpty(v) || v.Length<2 || !int.TryParse(v.Substring(1),out int level)) return false;
            var unlock=rules[id].Get("unlock");
            if(unlock=="shop_and_ads") return level>=2; // 12-15 상점이 V02 부터
            return unlock.StartsWith("V") && int.TryParse(unlock.Substring(1),out int min) && level>=min;
        }
        public IEnumerable<ShopProduct> Visible()
        {
            Tick();
            return offers.Values.Where(p=>Eligible(p.Id));
        }
        public bool Owns(ShopProduct p) => p!=null && offers.TryGetValue(p.Id,out var found) && ReferenceEquals(found,p);
        public bool CanBuy(ShopProduct p)
        {
            Tick();
            return Owns(p) && Eligible(p.Id) && (p.Id=="skip_30" ? !SkipActive :
                p.Id=="energy_pack" ? state.packDay!=state.day : !state.paid);
        }
        public void Record(ShopProduct p)
        {
            if(p.Id=="skip_30"){state.expires=Math.Max(Now,state.expires)+days*86400L; state.ads=0;}
            else if(p.Id=="energy_pack") state.packDay=state.day;
            else if(p.Id=="season_30"){state.paid=true; PayTiers();}
            save(state);
        }
        public string Price(ShopProduct p) => CanBuy(p) ? p.PriceLabel :
            p.Id=="energy_pack" ? "내일 다시" : p.Id=="skip_30" ? "이용 중" : "구매 완료";
        public string Description(ShopProduct p)
        {
            if(p.Id=="skip_30") return SkipActive ? "광고 없이 받기 · "+DateTimeOffset.FromUnixTimeSeconds(state.expires).LocalDateTime.ToString("MM/dd HH:mm")+"까지" :
                "광고 없이 받기 "+days+"일\n종류별 한도 유지 · 갱신 없음";
            if(p.Id=="energy_pack") return $"에너지 +{p.GiveEnergy} · 하루 1회\n보유 {energy.Current} → {energy.Current+p.GiveEnergy}";
            long end=Anchor+state.season*Period;
            return $"시즌 패스 · {state.orders}/100 · {DateTimeOffset.FromUnixTimeSeconds(end).LocalDateTime:MM/dd HH:mm}까지\n"+
                (state.paid ? "단계 보상 자동 지급 중" : $"즉시 +{p.GiveEnergy} · 주문 10건마다 보상");
        }
        public string Recommend()
        {
            Tick();
            long now=Now;
            if(state.views>=2 || (lastSession!=0 && now-lastSession<1800)) return null;
            foreach(var p in Visible().OrderByDescending(v=>int.Parse(rules[v.Id].Get("priority"))))
            {
                if(!CanBuy(p)) continue;
                var rule=rules[p.Id];
                long delay=3600L*int.Parse(rule.Get("cooldown_hours"));
                string evt=rule.Get("highlight_event");
                if(p.Id=="skip_30" && int.TryParse(evt.Split('_').Last(),out var n) && state.ads>=n
                    && now-state.lastSkip>=delay && now-state.priorSkip>=604800)
                {state.priorSkip=state.lastSkip;state.lastSkip=now;}
                else if(p.Id=="energy_pack" && int.TryParse(evt.Split('_').Last(),out var m) && state.empty>=m
                    && now-state.lastPack>=delay) state.lastPack=now;
                else if(p.Id=="season_30" && state.freeTier>0 && state.shownSeason!=state.season) state.shownSeason=state.season;
                else continue;
                lastSession=now; state.views++;save(state);return p.Id;
            }
            return null;
        }
        public void Log(string evt,string id,string result="") =>
            Debug.Log($"[CMT-BM DEV] {evt} item={id} village={village()} utc={Now} {result}");
    }
}
