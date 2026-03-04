using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GlobalEnum;

[CreateAssetMenu(fileName = "ParticleDataBase", menuName = "Combat/ParticleDataBase")]
public class ParticleDataBase : ScriptableObject
{
    // --- 1. 피격 이펙트 (비트 플래그 기반) ---
    [System.Serializable]
    public struct HitMapping
    {
        public HitParticleType type;
        public string poolKey;
    }
    public List<HitMapping> hitEffects;

    // --- 2. 사망 이펙트 (EnemyType 기반) ---
    [System.Serializable]
    public struct DeathMapping
    {
        public EnemyType type;
        public string poolKey;
    }
    public List<DeathMapping> deathEffects;

    // --- 3. 기타 공용 이펙트 (문자열 기반 혹은 다른 Enum) ---
    [System.Serializable]
    public struct GeneralMapping
    {
        public string effectId; // 예: "LevelUp", "StageClear"
        public string poolKey;
    }
    public List<GeneralMapping> generalEffects;

    // --- 검색 메서드들 (기존의 switch 문을 대체함) ---

    public string GetHitEffectKey(HitParticleType singleType)
    {
        if(singleType == HitParticleType.None)
            return null; // 또는 기본 이펙트 키 반환

        string poolkey = hitEffects.FirstOrDefault(m => m.type == singleType).poolKey;

        return poolkey;
    }
        

    public string GetDeathEffectKey(EnemyType enemyType) =>
        deathEffects.FirstOrDefault(m => m.type == enemyType).poolKey;

    public string GetGeneralEffectKey(string id) =>
        generalEffects.FirstOrDefault(m => m.effectId == id).poolKey;
}