using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-053 완료 기준: items.csv·generators.csv 의 모든 sprite 키, 사운드 연결표의 모든 사운드가 Addressables 주소로 등록되어 있다.
    /// 주소 = 파일 이름(확장자 제외) = 데이터 sprite 키. 그룹·라벨 구성도 함께 본다.
    /// </summary>
    public class AddressablesSetupTests
    {
        private static AddressableAssetSettings Settings()
        {
            if (!CatMergeTownAddressablesSetup.IsUpToDate()) CatMergeTownAddressablesSetup.Apply();
            var s = AddressableAssetSettingsDefaultObject.Settings;
            Assert.IsNotNull(s, "Addressables 설정 파일이 없다");
            return s;
        }

        private static Dictionary<string, AddressableAssetEntry> EntriesByAddress(AddressableAssetSettings s)
        {
            var list = new List<AddressableAssetEntry>();
            s.GetAllAssets(list, false);
            var map = new Dictionary<string, AddressableAssetEntry>();
            foreach (var e in list) map[e.address] = e;
            return map;
        }

        private static GameDatabase LoadDb()
        {
            var source = CatMergeTownDataAssets.EnsureAssets();
            Assert.IsNotNull(source, "GameDataSource.asset 없음");
            return GameDatabase.Load(source);
        }

        [Test]
        public void SettingsFile_IsUnderCatMergeTownFolder()
        {
            var s = Settings();
            StringAssert.StartsWith(CatMergeTownAddressablesSetup.SettingsFolder + "/", AssetDatabase.GetAssetPath(s));
        }

        [Test]
        public void ItemsAndGenerators_EverySpriteKey_IsRegisteredAddress_InItemsGroup()
        {
            var map = EntriesByAddress(Settings());
            var db = LoadDb();
            Assert.IsNotEmpty(db.Items);
            Assert.IsNotEmpty(db.Generators);

            foreach (var row in db.Items)
            {
                Assert.IsTrue(map.TryGetValue(row.Sprite, out var e), $"items.csv {row.Ref} sprite '{row.Sprite}' 가 Addressables 주소에 없다");
                Assert.AreEqual(CatMergeTownAddressablesSetup.GroupItems, e.parentGroup.Name, row.Sprite);
                Assert.IsTrue(e.labels.Contains("item"), $"{row.Sprite} 에 item 라벨이 없다");
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>(e.AssetPath), $"{row.Sprite} 가 Sprite 로 읽히지 않는다");
            }
            foreach (var gen in db.Generators)
            {
                Assert.IsTrue(map.TryGetValue(gen.Sprite, out var e), $"generators.csv {gen.GenId} sprite '{gen.Sprite}' 가 Addressables 주소에 없다");
                Assert.AreEqual(CatMergeTownAddressablesSetup.GroupItems, e.parentGroup.Name, gen.Sprite);
                Assert.IsTrue(e.labels.Contains("generator"), $"{gen.Sprite} 에 generator 라벨이 없다");
            }
        }

        [Test]
        public void SoundTable_EverySound_IsRegisteredAddress_InSoundGroup()
        {
            var map = EntriesByAddress(Settings());
            var sounds = CatMergeTownAudioSetup.SfxFiles.Values.ToList();
            sounds.Add(CatMergeTownAudioSetup.LobbyBgmFile);
            sounds.Add(CatMergeTownAudioSetup.VillageBgmFile);

            foreach (var name in sounds)
            {
                Assert.IsTrue(map.TryGetValue(name, out var e), $"사운드 '{name}' 가 Addressables 주소에 없다");
                Assert.AreEqual(CatMergeTownAddressablesSetup.GroupSound, e.parentGroup.Name, name);
                Assert.IsTrue(e.labels.Contains("sound"), $"{name} 에 sound 라벨이 없다");
                Assert.IsTrue(e.labels.Contains(name.StartsWith("bgm_") ? "bgm" : "sfx"), $"{name} 에 bgm/sfx 라벨이 없다");
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(e.AssetPath), $"{name} 가 AudioClip 으로 읽히지 않는다");
            }
        }

        [Test]
        public void Groups_AllSixKinds_Exist()
        {
            var s = Settings();
            var full = CatMergeTownAddressablesSetup.BuildFullPlan();
            foreach (var g in CatMergeTownAddressablesSetup.FixedGroups)
            {
                var group = s.FindGroup(g);
                Assert.IsNotNull(group, $"그룹 {g} 없음");
                Assert.IsTrue(full.Any(p => p.Group == g), $"그룹 {g} 에 해당하는 Art 에셋이 없다");
                // T-054: 씬·프리팹·데이터가 직접 쓰는 공용 UI·캐릭터·오프닝 에셋은 등록하지 않는다 (번들과 중복 포함 방지).
                // 그 밖의 에셋은 모두 이 그룹에 등록되어 있어야 한다.
                foreach (var p in full.Where(p => p.Group == g && !p.SceneOwned))
                    Assert.IsTrue(group.entries.Any(e => e.AssetPath == p.Path), $"{p.Path} 가 그룹 {g} 에 없다");
                foreach (var p in full.Where(p => p.Group == g && p.SceneOwned))
                    Assert.IsNull(s.FindAssetEntry(AssetDatabase.AssetPathToGUID(p.Path)), $"{p.Path} 는 씬이 직접 쓰므로 등록하지 않는다");
                if (CatMergeTownAddressablesSetup.IsRuntimeLoadedGroup(g))
                    Assert.IsNotEmpty(group.entries, $"그룹 {g} 가 비었다");
            }

            // 마을별 배경: villages.csv 의 마을마다 그룹 1개
            var db = LoadDb();
            foreach (var v in db.Villages)
            {
                // 12-13: 마을 3부터는 마을별 보드 배경·옛 복구 그림을 만들지 않는다 (보드는 1개, 복구는 섬 지도) → 그림이 있는 마을만 그룹이 있다
                if (!full.Any(p => p.Group == CatMergeTownAddressablesSetup.GroupVillagePrefix + v.VillageId)) continue;
                var group = s.FindGroup(CatMergeTownAddressablesSetup.GroupVillagePrefix + v.VillageId);
                Assert.IsNotNull(group, $"마을 {v.VillageId} 배경 그룹 없음");
                Assert.AreEqual(v.VillageId == "V01", group.entries.Any(e => e.labels.Contains("board_bg")), $"{v.VillageId}: 보드 배경·덮개는 첫 마을 것 1벌만 (12-12)");
                Assert.IsTrue(group.entries.All(e => e.labels.Contains(v.VillageId)), $"{v.VillageId} 라벨 누락");
            }
        }

        /// <summary>완료 기준 3: Build &gt; New Build &gt; Default Build Script 와 같은 빌드가 오류 없이 끝난다 (느림).</summary>
        [Test, Category("Slow"), Timeout(600000)]
        public void NewBuild_DefaultBuildScript_FinishesWithoutError()
        {
            string err = CatMergeTownAddressablesSetup.BuildContent();
            Assert.IsNull(err, "Addressables 빌드 오류: " + err);
        }

        [Test]
        public void ArtFolders_EveryRegisteredAsset_AddressIsFileName_NoDuplicates()
        {
            // 주소 중복은 씬이 직접 쓰는 에셋까지 포함해 본다 (나중에 등록될 수 있음)
            var full = CatMergeTownAddressablesSetup.BuildFullPlan();
            var dup = full.GroupBy(p => p.Address).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            Assert.IsEmpty(dup, "주소 중복: " + string.Join(", ", dup));

            var map = EntriesByAddress(Settings());
            foreach (var p in full)
            {
                Assert.AreEqual(System.IO.Path.GetFileNameWithoutExtension(p.Path), p.Address);
                if (p.SceneOwned)
                    Assert.IsFalse(map.ContainsKey(p.Address), $"{p.Path} 는 씬이 직접 쓰므로 등록하지 않는다 (T-054)");
                else
                    Assert.IsTrue(map.ContainsKey(p.Address), $"{p.Path} 미등록");
            }
            // 캐릭터·오프닝도 빠짐없이 규칙에 잡힌다
            Assert.IsTrue(full.Any(p => p.Group == CatMergeTownAddressablesSetup.GroupCharacters && p.Address.StartsWith("PC01_")));
            Assert.IsTrue(full.Count(p => p.Group == CatMergeTownAddressablesSetup.GroupOpening) >= 1);
        }
    }
}
