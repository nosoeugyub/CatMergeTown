using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Audio;
using CatMergeTown.Services;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>광고 개인정보 설정 (구글 UMP): 동의 지역에서만 설정 화면에 단추가 보이고, 누르면 선택 창을 띄운다.</summary>
    public class AdPrivacyTests
    {
        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private ServicesConfig _savedConfig;

        [SetUp]
        public void SetUp()
        {
            AdPrivacy.Clear();
            _savedConfig = ServicesConfig.Current;
            ServicesConfig.Current = new ServicesConfig(); // 처리방침·문의·서버 저장 단추는 없는 상태
        }

        [TearDown]
        public void TearDown()
        {
            AdPrivacy.Clear();
            ServicesConfig.Current = _savedConfig;
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        [TestCase(true, true, 132, true)]
        [TestCase(true, true, 128, false)]
        [TestCase(true, true, 68, false)]
        [TestCase(true, true, 14, false)]
        [TestCase(true, true, 0, false)]
        [TestCase(true, false, 132, false)]
        [TestCase(false, true, 132, false)]
        public void ClosedQa_DoesNotUsePriorConsentOrProduction(bool closedQa, bool notice, int decision, bool permitted)
        {
            Assert.AreEqual(permitted, ClosedQaAdPolicy.CanRequest(closedQa, notice, decision));
        }

        private SettingsScreenView NewSettings()
        {
            var go = new GameObject("Settings", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<SettingsScreenView>();
            view.Settings = new SoundSettings(new MemorySoundSettingsStore());
            view.BuildUi();
            return view;
        }

        [Test]
        public void 연결_안_됐으면_필요없음_창도_안_뜸()
        {
            Assert.IsFalse(AdPrivacy.Required);
            Assert.IsFalse(AdPrivacy.TryShow());
            AdPrivacy.IsRequired = () => true; // 창 띄우는 칸이 비면 여전히 못 띄운다
            Assert.IsFalse(AdPrivacy.Required);
        }

        [Test]
        public void 확인_중_오류가_나면_필요없음으로()
        {
            AdPrivacy.IsRequired = () => throw new InvalidOperationException("SDK 준비 전");
            AdPrivacy.ShowOptions = done => done(null);
            Assert.IsFalse(AdPrivacy.Required);
        }

        [Test]
        public void 동의_지역_아니면_설정에_단추_없음()
        {
            AdPrivacy.IsRequired = () => false;
            AdPrivacy.ShowOptions = done => done(null);
            var view = NewSettings();
            view.Open();
            Assert.IsFalse(view.AdPrivacyButton.gameObject.activeSelf);
        }

        [Test]
        public void 동의_지역이면_단추가_보이고_누르면_선택_창()
        {
            bool required = false;
            int shown = 0;
            AdPrivacy.IsRequired = () => required;
            AdPrivacy.ShowOptions = done => { shown++; done(null); };
            var view = NewSettings();
            view.Open();
            Assert.IsFalse(view.AdPrivacyButton.gameObject.activeSelf, "켠 직후에는 아직 모름");
            view.Close();

            required = true; // 광고 SDK 가 동의 지역이라고 알려 온 뒤
            view.Open();
            Assert.IsTrue(view.AdPrivacyButton.gameObject.activeSelf, "다시 열면 단추가 보인다");
            view.AdPrivacyButton.onClick.Invoke();
            Assert.AreEqual(1, shown);
        }

        [Test]
        public void 창이_닫히면_오류_문구를_한_번_넘김()
        {
            AdPrivacy.IsRequired = () => true;
            AdPrivacy.ShowOptions = done => done("네트워크 없음");
            string got = null;
            int calls = 0;
            Assert.IsTrue(AdPrivacy.TryShow(e => { got = e; calls++; }));
            Assert.AreEqual("네트워크 없음", got);
            Assert.AreEqual(1, calls);
        }
    }
}
