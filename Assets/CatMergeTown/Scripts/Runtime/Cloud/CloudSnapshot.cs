using System;
using System.Collections.Generic;
using System.Globalization;
using CatMergeTown.Save;
using UnityEngine;

namespace CatMergeTown.Cloud
{
    /// <summary>서버에 올리는 저장 1개: save.json 내용 + 기기에 따로 저장하던 진행 값.</summary>
    [Serializable]
    public sealed class CloudSnapshot
    {
        [Serializable]
        public struct Pref
        {
            public string key;

            /// <summary>s = 글자, i = 정수, f = 소수.</summary>
            public string type;
            public string value;
        }

        public const int CurrentFormat = 1;
        public int format = CurrentFormat;

        /// <summary>올릴 때마다 새로 만드는 번호. 이 폰이 마지막으로 올리거나 받은 것과 다르면 다른 기기가 바꾼 것이다.</summary>
        public string revision = "";
        public long savedAtUnix;

        /// <summary>유저가 고를 때 보여 줄 요약.</summary>
        public int completedVillages;
        public int diamonds;

        public string saveJson = "";
        public List<Pref> prefs = new List<Pref>();

        // 소리·진동 같은 기기 설정과 로그인 정보, 개발용 값은 올리지 않는다.
        private static readonly (string key, string type)[] Fixed =
        {
            (Economy.PlayerPrefsDiamondStore.Key, "i"),
            (Economy.PurchaseLedger.Key, "s"),
            (Economy.DevOffers.PaidKey, "s"),
            ("cmt.materials", "s"),
            (Economy.PlayerPrefsStarterBundleStore.Key, "s"),
            (Economy.PlayerPrefsDailyRewardStore.Key, "s"),
            (Economy.TreasureChests.RandomOrderCountKey, "i"),
            ("cmt.recipes.found", "s"),
            ("CatMergeTown.GeneratorHousing", "s"),
            ("CatMergeTown.UpgradeHintSeen.v1", "i"),
            ("CMT.FirstUpgrade.v1", "i"),
            ("CatMergeTown.Time.AnchorReal", "s"),
            ("CatMergeTown.Time.AnchorGame", "s"),
            ("CatMergeTown.Time.Scale", "f"),
        };

        private const int MaxVillages = 60;

        public static IEnumerable<(string key, string type)> Keys()
        {
            foreach (var k in Fixed) yield return k;
            for (int i = 1; i <= MaxVillages; i++)
            {
                string v = $"V{i:00}";
                yield return ("cmt.home." + v, "s");
                yield return ("cmt.extras." + v, "s");
            }
        }

        public static CloudSnapshot Capture(SaveData save, long nowUnix)
        {
            var s = new CloudSnapshot
            {
                revision = Guid.NewGuid().ToString("N"),
                savedAtUnix = nowUnix,
                completedVillages = save.progress?.completedIds?.Count ?? 0,
                diamonds = PlayerPrefs.GetInt(Economy.PlayerPrefsDiamondStore.Key, 0),
                saveJson = JsonUtility.ToJson(save),
            };
            foreach (var (key, type) in Keys())
            {
                if (!PlayerPrefs.HasKey(key)) continue;
                string value = type == "i" ? PlayerPrefs.GetInt(key).ToString(CultureInfo.InvariantCulture)
                    : type == "f" ? PlayerPrefs.GetFloat(key).ToString("R", CultureInfo.InvariantCulture)
                    : PlayerPrefs.GetString(key);
                s.prefs.Add(new Pref { key = key, type = type, value = value });
            }
            return s;
        }

        public string ToJson() => JsonUtility.ToJson(this);

        public static bool TryParse(string json, out CloudSnapshot snapshot)
        {
            snapshot = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try { snapshot = JsonUtility.FromJson<CloudSnapshot>(json); }
            catch (ArgumentException) { return false; }
            if (snapshot == null || snapshot.format < 1 || snapshot.format > CurrentFormat || string.IsNullOrEmpty(snapshot.revision)
                || !GameSaveService.TryParse(snapshot.saveJson, out _))
            {
                snapshot = null;
                return false;
            }
            return true;
        }

        /// <summary>이 폰의 진행을 통째로 바꾼다. 게임 화면이 하나도 없을 때(로딩 화면)만 부른다.</summary>
        public void Apply(ISaveStorage storage)
        {
            storage.Write(saveJson); // 파일 쓰기가 실패하면 예외 → 나머지 값도 건드리지 않는다
            var allowed = new Dictionary<string, string>();
            foreach (var (key, type) in Keys())
            {
                allowed[key] = type;
                PlayerPrefs.DeleteKey(key);
            }
            foreach (var p in prefs)
            {
                if (!allowed.TryGetValue(p.key ?? "", out var type)) continue;
                if (type == "i") { if (int.TryParse(p.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) PlayerPrefs.SetInt(p.key, i); }
                else if (type == "f") { if (float.TryParse(p.value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) PlayerPrefs.SetFloat(p.key, f); }
                else PlayerPrefs.SetString(p.key, p.value);
            }
            PlayerPrefs.Save();
        }
    }
}
