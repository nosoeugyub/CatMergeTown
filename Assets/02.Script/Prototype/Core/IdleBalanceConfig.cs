using UnityEngine;

namespace IdleRpg
{
    /// <summary>전투/성장 밸런스 수치. 기획 조정은 이 에셋(Assets/10.SO/IdleRpg/IdleBalance.asset)에서 한다.</summary>
    [CreateAssetMenu(menuName = "IdleRpg/Balance Config", fileName = "IdleBalance")]
    public sealed class IdleBalanceConfig : ScriptableObject
    {
        [HideInInspector] public int dataVersion;

        [Header("시작")]
        public int startGold = 100;
        public int startGems = 0;

        [Header("영웅 성장")]
        [Tooltip("레벨당 공격력/체력 증가율")]
        public float heroStatGrowth = 0.12f;
        public int levelUpBaseCost = 10;
        public float levelUpCostGrowth = 1.11f;

        [Header("스테이지")]
        [Tooltip("보스 도전까지 필요한 처치 수")]
        public int killsToBoss = 12;
        public int stagesPerChapter = 10;
        public int minEnemiesPerWave = 2;
        public int maxEnemiesPerWave = 4;
        public float waveSpacing = 9f;
        public float advanceSpeed = 2.6f;

        [Header("적 스케일링")]
        public float enemyHpGrowth = 1.17f;
        public float enemyAtkGrowth = 1.14f;

        [Header("보스")]
        public float bossHpMultiplier = 14f;
        public float bossAtkMultiplier = 2.2f;
        public float bossTimeLimit = 40f;
        public int bossGemReward = 10;

        [Header("보상")]
        public int goldPerKillBase = 4;
        public float goldGrowth = 1.13f;
        public float bossGoldMultiplier = 15f;

        [Header("회복")]
        [Tooltip("웨이브 클리어 시 생존 영웅 회복 비율")]
        public float waveClearHeal = 0.25f;
        [Tooltip("웨이브 클리어 시 쓰러진 영웅 부활 체력 비율")]
        public float waveClearRevive = 0.3f;
        public float wipeRetryDelay = 2f;

        [Header("방치 보상")]
        public int offlineCapSeconds = 28800;
        [Tooltip("방치 중 분당 처치 수로 환산")]
        public float offlineKillsPerMinute = 6f;

        public float LevelScale(int level) => 1f + heroStatGrowth * (level - 1);
        public int LevelUpCost(int level) => Mathf.RoundToInt(levelUpBaseCost * Mathf.Pow(levelUpCostGrowth, level - 1));
        public float EnemyHpScale(int stage) => Mathf.Pow(enemyHpGrowth, stage - 1);
        public float EnemyAtkScale(int stage) => Mathf.Pow(enemyAtkGrowth, stage - 1);
        public int GoldPerKill(int stage) => Mathf.RoundToInt(goldPerKillBase * Mathf.Pow(goldGrowth, stage - 1));

        public string StageLabel(int stage)
        {
            int chapter = (stage - 1) / stagesPerChapter + 1;
            int sub = (stage - 1) % stagesPerChapter + 1;
            return chapter + "-" + sub;
        }
    }
}
