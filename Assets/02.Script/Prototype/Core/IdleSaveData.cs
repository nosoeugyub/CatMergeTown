using System;
using System.Collections.Generic;
using UnityEngine;

namespace IdleRpg
{
    [Serializable]
    public sealed class HeroProgress
    {
        public string id;
        public int level = 1;
        public bool unlocked;
    }

    /// <summary>저장되는 진행 상태 전체. 필드 추가 시 기본값이 안전해야 한다(구버전 세이브 호환).</summary>
    [Serializable]
    public sealed class IdleSaveData
    {
        public long gold;
        public int gems;
        public int stage = 1;
        public int killProgress;
        public List<HeroProgress> heroes = new List<HeroProgress>();

        public bool autoSkill = true;
        public bool autoBoss = true;
        public bool doubleSpeed;

        public long lastSeenUtcTicks;

        public HeroProgress GetHero(string id)
        {
            HeroProgress hero = heroes.Find(h => h.id == id);
            if (hero == null)
            {
                hero = new HeroProgress { id = id };
                heroes.Add(hero);
            }
            return hero;
        }
    }

    /// <summary>PlayerPrefs JSON 저장소. 프로토타입 전용 키를 사용해 기존 게임 저장과 섞이지 않게 한다.</summary>
    public static class IdleSaveSystem
    {
        // v1(마을 컨셉)과 구조가 달라 키를 올렸다
        private const string Key = "IdleRpg_Save_v2";

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        public static IdleSaveData Load(IdleBalanceConfig balance, HeroDatabase database)
        {
            IdleSaveData data = null;
            if (HasSave)
            {
                try
                {
                    data = JsonUtility.FromJson<IdleSaveData>(PlayerPrefs.GetString(Key));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[IdleRpg] 세이브 파싱 실패, 새로 시작합니다: " + e.Message);
                }
            }
            if (data == null) data = new IdleSaveData { gold = balance.startGold, gems = balance.startGems };

            // 데이터베이스에 새로 추가된 영웅도 세이브에 반영
            foreach (HeroDefinition def in database.heroes)
            {
                HeroProgress progress = data.GetHero(def.id);
                if (def.unlockedAtStart) progress.unlocked = true;
            }
            return data;
        }

        public static void Save(IdleSaveData data)
        {
            data.lastSeenUtcTicks = DateTime.UtcNow.Ticks;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public static void Delete()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey("IdleRpg_Save_v1");
            PlayerPrefs.Save();
        }
    }
}
