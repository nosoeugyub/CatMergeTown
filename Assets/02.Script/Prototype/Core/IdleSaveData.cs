using System;
using UnityEngine;

namespace IdleRpg
{
    /// <summary>저장되는 진행 상태 전체. 필드 추가 시 기본값이 안전해야 한다(구버전 세이브 호환).</summary>
    [Serializable]
    public sealed class IdleSaveData
    {
        public int gold;
        public int wood;
        public int stage = 1;
        public int knightLevel = 1;
        public int archerLevel = 1;
        public bool innRepaired;
        public bool workshopRepaired;
        public long lastSeenUtcTicks;
    }

    /// <summary>PlayerPrefs JSON 저장소. 프로토타입 전용 키를 사용해 기존 게임 저장과 섞이지 않게 한다.</summary>
    public static class IdleSaveSystem
    {
        private const string Key = "IdleRpg_Save_v1";

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        public static IdleSaveData Load(IdleBalanceConfig balance)
        {
            if (HasSave)
            {
                try
                {
                    IdleSaveData loaded = JsonUtility.FromJson<IdleSaveData>(PlayerPrefs.GetString(Key));
                    if (loaded != null) return loaded;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[IdleRpg] 세이브 파싱 실패, 새로 시작합니다: " + e.Message);
                }
            }
            return new IdleSaveData { gold = balance.startGold, wood = balance.startWood };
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
            PlayerPrefs.Save();
        }
    }
}
