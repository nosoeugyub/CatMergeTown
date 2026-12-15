using CatMergeTown.Editor;
using CatMergeTown.Telemetry;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>분석·오류 수집 규칙 (SDK 없이 확인되는 부분).</summary>
    public class GameEventsTests
    {
        private MemoryAnalyticsSink _sink;
        private double _now;

        [SetUp]
        public void SetUp()
        {
            _sink = new MemoryAnalyticsSink();
            GameEvents.Sink = _sink;
            GameEvents.SetVillage(null);
            _now = 0;
            GameEvents.Now = () => _now;
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Sink = null;
            GameEvents.SetVillage(null);
            GameEvents.Now = () => 0;
        }

        [Test]
        public void 받는_곳이_없으면_아무것도_하지_않는다()
        {
            GameEvents.Sink = null;
            Assert.DoesNotThrow(() => GameEvents.Log("level_start", ("level_name", "V01")));
            Assert.AreEqual(0, _sink.Events.Count);
        }

        [Test]
        public void 값은_글자_정수_실수로_바뀌고_마을이_붙는다()
        {
            GameEvents.SetVillage("V03");
            GameEvents.Log("shop_buy", ("product", "dia_s"), ("price", 1200), ("rate", 0.5f), ("ok", true), ("kind", AdTypeLike.Energy));
            var (name, v) = _sink.Events[0];
            Assert.AreEqual("shop_buy", name);
            Assert.AreEqual("V03", v["village"]);
            Assert.AreEqual("dia_s", v["product"]);
            Assert.AreEqual(1200L, v["price"]);
            Assert.AreEqual(0.5d, v["rate"]);
            Assert.AreEqual(1L, v["ok"]);
            Assert.AreEqual("Energy", v["kind"]);
            Assert.AreEqual("V03", _sink.Keys["village"]);
        }

        private enum AdTypeLike { Energy }

        [Test]
        public void 이름_규칙에_안_맞으면_버린다()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("이름 규칙"));
            GameEvents.Log("Level-Start");
            Assert.AreEqual(0, _sink.Events.Count);
            Assert.IsFalse(GameEvents.IsValidName("firebase_x", 40));
            Assert.IsFalse(GameEvents.IsValidName("1abc", 40));
            Assert.IsFalse(GameEvents.IsValidName(new string('a', 41), 40));
            Assert.IsTrue(GameEvents.IsValidName("level_end", 40));
        }

        [Test]
        public void 긴_글자는_100자로_자르고_값은_25개까지()
        {
            var many = new (string, object)[30];
            for (int i = 0; i < many.Length; i++) many[i] = ("k" + i, new string('x', 150));
            GameEvents.Log("many_values", many);
            var v = _sink.Events[0].values;
            Assert.AreEqual(GameEvents.MaxValues, v.Count);
            Assert.AreEqual(GameEvents.MaxValueLength, ((string)v["k0"]).Length);
        }

        [Test]
        public void 연달아_나는_이벤트는_간격을_둔다()
        {
            GameEvents.LogThrottled("energy_empty", 60);
            _now = 30;
            GameEvents.LogThrottled("energy_empty", 60);
            _now = 61;
            GameEvents.LogThrottled("energy_empty", 60);
            Assert.AreEqual(2, _sink.Events.Count);
        }

        [Test]
        public void 오류는_같은_것을_한_번만_정해진_수까지_보낸다()
        {
            GameEvents.OnLog("boom", "stack", LogType.Exception);
            GameEvents.OnLog("boom", "stack", LogType.Exception);
            GameEvents.OnLog("just info", "", LogType.Log);
            GameEvents.OnLog("warn", "", LogType.Warning);
            Assert.AreEqual(1, _sink.Errors.Count);
            for (int i = 0; i < 50; i++) GameEvents.OnLog("err " + i, "", LogType.Error);
            Assert.AreEqual(GameEvents.MaxErrorsPerRun, _sink.Errors.Count);
        }

        [Test]
        public void 받는_곳이_오류를_내도_게임은_계속된다()
        {
            GameEvents.Sink = new ThrowingSink();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("보내기 실패"));
            Assert.DoesNotThrow(() => GameEvents.Log("level_start"));
        }

        private sealed class ThrowingSink : IAnalyticsSink
        {
            public void Log(string name, System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<string, object>> values) =>
                throw new System.InvalidOperationException("x");
            public void SetUserProperty(string name, string value) { }
            public void SetKey(string key, string value) { }
            public void RecordError(string message, string stack) { }
        }

        // ── 빌드할 때 google-services.json → 안드로이드 리소스 ──

        private const string Json = @"{
  ""project_info"": { ""project_number"": ""123"", ""project_id"": ""moka-test"", ""storage_bucket"": ""moka-test.appspot.com"" },
  ""client"": [
    { ""client_info"": { ""mobilesdk_app_id"": ""1:123:android:other"", ""android_client_info"": { ""package_name"": ""com.other"" } },
      ""api_key"": [ { ""current_key"": ""KEY_OTHER"" } ] },
    { ""client_info"": { ""mobilesdk_app_id"": ""1:123:android:moka"", ""android_client_info"": { ""package_name"": ""com.nosoeugyub.catmergetown"" } },
      ""api_key"": [ { ""current_key"": ""KEY_MOKA"" } ] }
  ]
}";

        [Test]
        public void 우리_패키지의_값으로_리소스를_만든다()
        {
            string xml = CatMergeTownFirebaseConfig.BuildXml(Json, "com.nosoeugyub.catmergetown", "abc123", out string error);
            Assert.IsNull(error);
            StringAssert.Contains("name=\"google_app_id\" translatable=\"false\">1:123:android:moka<", xml);
            StringAssert.Contains(">KEY_MOKA<", xml);
            StringAssert.DoesNotContain("KEY_OTHER", xml);
            StringAssert.Contains("name=\"project_id\" translatable=\"false\">moka-test<", xml);
            StringAssert.Contains("name=\"gcm_defaultSenderId\" translatable=\"false\">123<", xml);
            StringAssert.Contains("name=\"com.google.firebase.crashlytics.mapping_file_id\" translatable=\"false\">abc123<", xml);
        }

        [Test]
        public void 우리_패키지가_없으면_만들지_않는다()
        {
            Assert.IsNull(CatMergeTownFirebaseConfig.BuildXml(Json, "com.nope", "x", out string error));
            StringAssert.Contains("com.nope", error);
            Assert.IsNull(CatMergeTownFirebaseConfig.BuildXml("not json", "com.nope", "x", out _));
        }
    }
}
