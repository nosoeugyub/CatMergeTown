using System;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using UnityEngine;
using NUnit.Framework;

namespace CatMergeTown.Tests
{
    public class DevOffersTests
    {
        DateTimeOffset now;
        string village;
        GameConfig cfg;
        EnergyService energy;
        DevOffers offers;
        ShopService shop;
        DevOffers.State data;
        int gems;
        [SetUp] public void Setup()
        {
            cfg=ScriptableObject.CreateInstance<GameConfig>();
            now=new DateTimeOffset(2026,12,14,0,0,0,TimeSpan.Zero);
            village="V05";
            data=new DevOffers.State();
            energy=new EnergyService(cfg,()=>1d,new MemoryEnergyStateStore());
            offers=new DevOffers(data,energy,()=>village,()=>now,s=>{},d=>gems+=d);
            shop=new ShopService(energy){Offers=offers};
            DevOffers.SetCurrent(offers);
        }
        [TearDown] public void End(){offers?.Stop();UnityEngine.Object.DestroyImmediate(cfg);}
        [Test] public void CatalogAndUnlock()
        {
            Assert.AreEqual(20,offers.CatalogCount);
            village="V02";Assert.AreEqual(0,offers.Visible().Count());
            village="V03";Assert.AreEqual(1,offers.Visible().Count());
            village="V04";Assert.AreEqual(2,offers.Visible().Count());
            village="V05";Assert.AreEqual(3,offers.Visible().Count());
            Assert.IsFalse(shop.TryBuy("skip_forever"));
            shop.FakePayments=false;
            Assert.IsFalse(shop.TryBuy("energy_pack"));
        }
        [Test] public void EnergyOncePerDay()
        {
            int start=energy.Current;
            Assert.IsTrue(shop.TryBuy("energy_pack"));
            Assert.AreEqual(start+400,energy.Current);
            Assert.IsFalse(shop.TryBuy("energy_pack"));
            now=now.AddDays(1);
            Assert.IsTrue(shop.TryBuy("energy_pack"));
        }
        [Test] public void FourAdsSkipWithoutReset()
        {
            var ads=new FakeAdService(()=>1);
            var limits=new AdDailyLimits(cfg,()=>now.Date,new MemoryAdDailyStore());
            var rewards=new AdRewardService(cfg,ads,limits);
            limits.Record(AdType.EnergyRefill);
            Assert.IsTrue(shop.TryBuy("skip_30"));
            Assert.IsFalse(shop.TryBuy("skip_30"));
            foreach(AdType t in Enum.GetValues(typeof(AdType)))
            {
                int n=limits.GetRemaining(t),calls=0;
                rewards.Watch(t,()=>true,()=>true,r=>{calls++;Assert.AreEqual(AdWatchOutcome.Rewarded,r);});
                Assert.IsFalse(ads.IsShowing);
                Assert.AreEqual(n-1,limits.GetRemaining(t)); Assert.AreEqual(1,calls);
                rewards.Watch(t,()=>false,()=>true,r=>Assert.AreEqual(AdWatchOutcome.NotApplicable,r));
                Assert.AreEqual(n-1,limits.GetRemaining(t));
            }
            Assert.AreEqual(0,data.ads);
            now=now.AddDays(30).AddSeconds(-1);
            Assert.IsTrue(offers.SkipActive);
            now=now.AddSeconds(1);Assert.IsFalse(offers.SkipActive);
        }
        [Test] public void RetroactivePassAndNextSeason()
        {
            int start=energy.Current;
            for(int i=0;i<100;i++)
            {
                var row=new OrderRow { VillageId=village,OrderNo=100+i,IsRandom=true };
                offers.Delivered(row);offers.Delivered(row);
            }
            Assert.AreEqual(start+25,energy.Current);
            Assert.IsTrue(shop.TryBuy("season_30"));
            Assert.IsFalse(shop.TryBuy("season_30"));
            Assert.AreEqual(start+25+85+50,energy.Current);
            Assert.AreEqual(25,gems);
            now=now.AddDays(30);offers.Tick();
            Assert.AreEqual(0,offers.Orders);
            Assert.IsFalse(data.paid);
        }
        [Test] public void HighlightCooldown()
        {
            offers.AdCompleted(); offers.AdCompleted(); Assert.IsNull(offers.Recommend());
            offers.AdCompleted(); Assert.AreEqual("skip_30",offers.Recommend());
            Assert.IsNull(offers.Recommend());
            now=now.AddHours(71);offers.Tick();
            offers.AdCompleted();offers.AdCompleted();offers.AdCompleted();Assert.IsNull(offers.Recommend());
            now=now.AddHours(1); Assert.AreEqual("skip_30",offers.Recommend());
        }
    }
}
