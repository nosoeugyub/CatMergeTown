using System.Collections.Generic;
using CatMergeTown.Audio;
using CatMergeTown.Auth;
using CatMergeTown.Services;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    public class DiscordSettingsTests
    {
        private ServicesConfig _originalConfig;
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _originalConfig = ServicesConfig.Current;
            ServicesConfig.Current = new ServicesConfig();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            ServicesConfig.Current = _originalConfig;
        }

        private SettingsScreenView NewSettings()
        {
            _root = new GameObject("Settings", typeof(RectTransform));
            var view = _root.AddComponent<SettingsScreenView>();
            view.Settings = new SoundSettings(new MemorySoundSettingsStore());
            view.BuildUi();
            return view;
        }

        [TestCase("", false)]
        [TestCase("https://discord.gg/Example123", true)]
        [TestCase("https://discord.com/invite/Example-_123", true)]
        [TestCase("http://discord.gg/Example123", false)]
        [TestCase("https://discord.gg.evil.example/Example123", false)]
        [TestCase("https://discord.gg@evil.example/Example123", false)]
        [TestCase("https://evil.example/discord.gg/Example123", false)]
        [TestCase("https://discord.com/channels/123", false)]
        [TestCase("https://discord.gg/Example123?redirect=example", false)]
        [TestCase("https://discord.gg/Example123#fragment", false)]
        [TestCase("https://discord.gg/Example123/", false)]
        public void OnlyCanonicalInviteUrlAccepted(string url, bool expected)
        {
            ServicesConfig.Current.discordInviteUrl = url;
            Assert.AreEqual(expected, ServicesConfig.Current.HasDiscordInvite);
        }

        [Test]
        public void DiscordButtonRequiresVerifiedConfigurationAndExplicitClick()
        {
            const string url = "https://discord.gg/Example123";
            var view = NewSettings();
            var opened = new List<string>();
            view.DiscordUrlOpener = opened.Add;
            view.Open();
            Assert.IsFalse(view.DiscordButton.gameObject.activeSelf);
            view.DiscordButton.onClick.Invoke();
            Assert.IsEmpty(opened);

            ServicesConfig.Current.discordInviteUrl = url;
            view.Close();
            view.Open();
            Assert.IsTrue(view.DiscordButton.gameObject.activeSelf);
            Assert.IsEmpty(opened, "Opening settings must not launch an external app.");
            view.DiscordButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { url }, opened);

            ServicesConfig.Current.discordInviteUrl = "https://evil.example/";
            view.DiscordButton.onClick.Invoke();
            Assert.AreEqual(1, opened.Count, "Configuration must be checked at click time.");
            view.Close();
            view.Open();
            Assert.IsFalse(view.DiscordButton.gameObject.activeSelf);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DiscordButtonHasOwnNonOverlappingRow(bool login)
        {
            var config = ServicesConfig.Current;
            config.discordInviteUrl = "https://discord.gg/Example123";
            config.supportEmail = "support@example.org";
            config.privacyPolicyUrl = "https://example.org/privacy";
            var view = NewSettings();
            if (login) view.Auth = new AuthService(new MemoryAuthStateStore(), null);
            view.Open();
            Assert.IsTrue(view.DiscordButton.gameObject.activeSelf);
            var discord = (RectTransform)view.DiscordButton.transform;
            foreach (var button in discord.parent.GetComponentsInChildren<UnityEngine.UI.Button>(false))
            {
                if (button == view.DiscordButton) continue;
                var other = (RectTransform)button.transform;
                if (other.parent != discord.parent) continue;
                bool overlap = discord.anchorMin.x < other.anchorMax.x &&
                    other.anchorMin.x < discord.anchorMax.x &&
                    discord.anchorMin.y < other.anchorMax.y &&
                    other.anchorMin.y < discord.anchorMax.y;
                Assert.IsFalse(overlap, button.name + " overlaps DiscordButton");
            }
        }
    }
}
