using System;
using UnityEngine;
using UnityEngine.UI;

namespace IdleRpg
{
    [Serializable]
    public sealed class HudButton
    {
        public Button button;
        public Text label;
        public Image cooldownFill;
    }

    /// <summary>HUD 표시 전용. 게임 상태는 IdleGameManager 이벤트로만 받고, 버튼 입력은 매니저 API로 넘긴다.</summary>
    public sealed class IdleHud : MonoBehaviour
    {
        [SerializeField] private IdleGameManager game;

        [Header("상단")]
        public Text goldText;
        public Text woodText;
        public Text stageText;

        [Header("적 정보")]
        public GameObject enemyPanel;
        public Text enemyNameText;
        public Text enemyHpText;
        public Image enemyHpFill;

        [Header("하단")]
        public Text statusText;
        public Text partyText;
        public HudButton knightUpgrade;
        public HudButton archerUpgrade;
        public HudButton innRepair;
        public HudButton workshopRepair;
        public HudButton skill;

        [Header("연출")]
        public DamagePopupSpawner damagePopups;

        private static readonly Color AffordableColor = new Color(0.33f, 0.55f, 0.36f);
        private static readonly Color LockedColor = new Color(0.32f, 0.34f, 0.36f);
        private static readonly Color DoneColor = new Color(0.22f, 0.40f, 0.55f);

        private EnemyUnit trackedEnemy;
        private float shownHpRatio = 1f;

        public void SetGame(IdleGameManager manager) => game = manager;

        private void Awake()
        {
            if (game == null) game = FindObjectOfType<IdleGameManager>();
            if (game == null)
            {
                Debug.LogError("[IdleRpg] IdleGameManager를 찾을 수 없습니다.", this);
                enabled = false;
                return;
            }

            game.StateChanged += Refresh;
            game.Message += ShowMessage;
            if (game.Battle != null)
            {
                game.Battle.EnemySpawned += OnEnemySpawned;
                game.Battle.EnemyDamaged += OnEnemyDamaged;
            }

            Bind(knightUpgrade, () => game.UpgradeHero(HeroRole.Knight));
            Bind(archerUpgrade, () => game.UpgradeHero(HeroRole.Archer));
            Bind(innRepair, () => game.Repair(BuildingType.Inn));
            Bind(workshopRepair, () => game.Repair(BuildingType.Workshop));
            Bind(skill, game.UseSkill);
        }

        private void OnDestroy()
        {
            if (game == null) return;
            game.StateChanged -= Refresh;
            game.Message -= ShowMessage;
            if (game.Battle != null)
            {
                game.Battle.EnemySpawned -= OnEnemySpawned;
                game.Battle.EnemyDamaged -= OnEnemyDamaged;
            }
        }

        private void Update()
        {
            // HP바는 부드럽게 따라가게
            if (trackedEnemy != null && enemyHpFill != null)
            {
                float target = (float)trackedEnemy.Hp / trackedEnemy.MaxHp;
                shownHpRatio = Mathf.MoveTowards(shownHpRatio, target, Time.deltaTime * 2.5f);
                enemyHpFill.fillAmount = shownHpRatio;
            }

            if (skill != null && game.Battle != null)
            {
                float remain = game.Battle.SkillCooldownRemaining;
                if (skill.cooldownFill != null) skill.cooldownFill.fillAmount = remain / Mathf.Max(0.01f, game.Balance.skillCooldown);
                if (skill.label != null) skill.label.text = remain > 0f ? $"연계 스킬\n{remain:0.0}s" : "연계 스킬\n준비 완료";
            }
        }

        private void Refresh()
        {
            IdleSaveData d = game.Data;
            if (goldText != null) goldText.text = $"골드 {d.gold:N0}";
            if (woodText != null) woodText.text = $"나무 {d.wood:N0}";
            if (stageText != null) stageText.text = game.Balance.IsBossStage(d.stage) ? $"지역 {d.stage}  ·  보스" : $"지역 {d.stage}";
            if (partyText != null)
                partyText.text = $"기사 Lv.{d.knightLevel} (공격 {game.Balance.HeroDamage(d.knightLevel)})   궁수 Lv.{d.archerLevel} (공격 {game.Balance.HeroDamage(d.archerLevel)})";

            RefreshUpgrade(knightUpgrade, HeroRole.Knight);
            RefreshUpgrade(archerUpgrade, HeroRole.Archer);
            RefreshRepair(innRepair, BuildingType.Inn, "여관");
            RefreshRepair(workshopRepair, BuildingType.Workshop, "작업장");
        }

        private void RefreshUpgrade(HudButton view, HeroRole role)
        {
            if (view == null || view.button == null) return;
            int cost = game.GetUpgradeCost(role);
            view.label.text = $"{IdleGameManager.HeroName(role)} 강화\n골드 {cost:N0}";
            SetColor(view, game.Data.gold >= cost ? AffordableColor : LockedColor);
        }

        private void RefreshRepair(HudButton view, BuildingType type, string name)
        {
            if (view == null || view.button == null) return;
            if (game.IsRepaired(type))
            {
                view.label.text = $"{name}\n복구 완료";
                SetColor(view, DoneColor);
                view.button.interactable = false;
                return;
            }
            int cost = game.GetRepairCost(type);
            view.label.text = $"{name} 복구\n나무 {cost}";
            SetColor(view, game.Data.wood >= cost ? AffordableColor : LockedColor);
        }

        private void OnEnemySpawned(EnemyUnit enemy)
        {
            trackedEnemy = enemy;
            shownHpRatio = 1f;
            if (enemyPanel != null) enemyPanel.SetActive(true);
            if (enemyNameText != null) enemyNameText.text = enemy.DisplayName;
            UpdateEnemyHpText(enemy);
            Refresh();
        }

        private void OnEnemyDamaged(EnemyUnit enemy, int damage)
        {
            UpdateEnemyHpText(enemy);
            if (damagePopups != null) damagePopups.Show(enemy.HitPoint, damage, enemy.IsBoss);
        }

        private void UpdateEnemyHpText(EnemyUnit enemy)
        {
            if (enemyHpText != null) enemyHpText.text = $"{enemy.Hp:N0} / {enemy.MaxHp:N0}";
        }

        private void ShowMessage(string message)
        {
            if (statusText != null) statusText.text = message;
        }

        private static void Bind(HudButton view, Action onClick)
        {
            if (view == null || view.button == null) return;
            view.button.onClick.AddListener(() => onClick());
        }

        private static void SetColor(HudButton view, Color color)
        {
            if (view.button.targetGraphic != null) view.button.targetGraphic.color = color;
        }
    }
}
