using System;
using System.Collections.Generic;
using UnityEngine;

namespace IdleRpg
{
    public enum HeroClass
    {
        Tank,
        Warrior,
        Archer,
        Mage,
        Healer,
    }

    public enum SkillType
    {
        /// <summary>현재 타겟에게 큰 피해</summary>
        Strike,
        /// <summary>모든 적에게 피해</summary>
        AreaBlast,
        /// <summary>아군 전체 회복</summary>
        HealAll,
        /// <summary>자신 보호막 + 적 어그로</summary>
        Guard,
    }

    [Serializable]
    public sealed class SkillDefinition
    {
        public string name = "필살기";
        public SkillType type = SkillType.Strike;
        [Tooltip("공격력 대비 배율 (힐은 공격력 대비 회복량)")]
        public float power = 3f;
        public float cooldown = 10f;
    }

    [Serializable]
    public sealed class HeroDefinition
    {
        public string id = "hero";
        public string displayName = "영웅";
        public HeroClass heroClass = HeroClass.Warrior;
        public GameObject prefab;
        [Tooltip("2D 전투에 표시할 캐릭터 스프라이트. 씬 빌더가 3D 원본에서 생성한다.")]
        public Sprite sprite;
        [Tooltip("손에 들려줄 소품 (선택)")]
        public GameObject weaponPrefab;
        public Color themeColor = Color.white;

        [Header("기본 능력치 (Lv.1)")]
        public float attack = 10f;
        public float maxHp = 100f;
        public float attackInterval = 1.2f;
        public float range = 1.4f;
        public float moveSpeed = 3.5f;
        public bool ranged;

        [Header("스킬")]
        public SkillDefinition skill = new SkillDefinition();

        [Header("영입")]
        public bool unlockedAtStart;
        public int recruitCost = 300;
        [Tooltip("진형 위치: 0 전열 중앙, 1 전열 위, 2 중열 아래, 3 후열 위, 4 최후열")]
        public int formationSlot;
    }

    /// <summary>영웅 목록. 영웅 추가는 이 에셋에 항목을 추가하면 된다.</summary>
    [CreateAssetMenu(menuName = "IdleRpg/Hero Database", fileName = "HeroDatabase")]
    public sealed class HeroDatabase : ScriptableObject
    {
        public List<HeroDefinition> heroes = new List<HeroDefinition>();

        public HeroDefinition Find(string id) => heroes.Find(h => h.id == id);
    }

    [Serializable]
    public sealed class EnemyDefinition
    {
        public string displayName = "경비병";
        public GameObject prefab;
        [Tooltip("2D 전투에 표시할 적 스프라이트. 씬 빌더가 3D 원본에서 생성한다.")]
        public Sprite sprite;
        public float height = 1.6f;
        public float attack = 6f;
        public float maxHp = 60f;
        public float attackInterval = 1.4f;
        public float range = 1.3f;
        public float moveSpeed = 2.5f;
        public bool ranged;
        public Color fallbackColor = new Color(0.6f, 0.62f, 0.68f);
    }
}
