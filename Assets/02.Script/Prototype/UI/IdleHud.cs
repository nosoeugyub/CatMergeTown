using System;
using System.Collections;
using System.Collections.Generic;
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

    [Serializable]
    public sealed class HeroRowView
    {
        public GameObject root;
        public Image chip;
        public Text nameText;
        public Text statText;
        public HudButton action;
    }

    /// <summary>
    /// HUD 표시 전용 (세로 1080x1920 기준). 게임 상태는 IdleGameManager/BattleController 이벤트로만 받고,
    /// 버튼 입력은 매니저 API로 넘긴다. 영웅 행/스킬 버튼은 HeroDatabase 순서와 인덱스로 대응한다.
    /// </summary>
    public sealed class IdleHud : MonoBehaviour
    {
        [SerializeField] private IdleGameManager game;

        [Header("상단")]
        public Text goldText;
        public Text gemText;
        public Text powerText;

        [Header("스테이지")]
        public Text stageText;
        public Image progressFill;
        public Text progressText;
        public HudButton bossButton;
        public HudButton autoBossButton;

        [Header("보스")]
        public GameObject bossPanel;
        public Text bossNameText;
        public Image bossHpFill;
        public Text bossTimerText;

        [Header("우측 토글")]
        public HudButton speedButton;
        public HudButton autoSkillButton;

        [Header("하단")]
        public Text statusText;
        public List<HudButton> skillButtons = new List<HudButton>();
        public List<HeroRowView> heroRows = new List<HeroRowView>();

        [Header("연출")]
        public Text bannerText;
        public DamagePopupSpawner damagePopups;
        public HpBarLayer hpBars;

        private static readonly Color OnColor = new Color(0.95f, 0.65f, 0.2f);
        private static readonly Color OffColor = new Color(0.3f, 0.32f, 0.36f);
        private static readonly Color BuyColor = new Color(0.3f, 0.6f, 0.35f);
        private static readonly Color LockedColor = new Color(0.32f, 0.34f, 0.36f);
        private static readonly Color RecruitColor = new Color(0.25f, 0.45f, 0.75f);

        private Coroutine bannerRoutine;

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
            game.Banner += ShowBanner;
            BattleController battle = game.Battle;
            if (battle != null)
            {
                battle.UnitSpawned += OnUnitSpawned;
                battle.UnitDamaged += OnUnitDamaged;
                battle.UnitHealed += OnUnitHealed;
                battle.SkillCast += OnSkillCast;
                battle.BossStarted += OnBossStarted;
                battle.BossEnded += OnBossEnded;
            }

            Bind(bossButton, game.ChallengeBoss);
            Bind(autoBossButton, game.ToggleAutoBoss);
            Bind(speedButton, game.ToggleSpeed);
            Bind(autoSkillButton, game.ToggleAutoSkill);

            for (int i = 0; i < heroRows.Count; i++)
            {
                int index = i;
                Bind(heroRows[i].action, () => OnHeroAction(index));
            }
            for (int i = 0; i < skillButtons.Count; i++)
            {
                int index = i;
                Bind(skillButtons[i], () => OnSkillPressed(index));
            }

            if (bossPanel != null) bossPanel.SetActive(false);
            if (bannerText != null) bannerText.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (game == null) return;
            game.StateChanged -= Refresh;
            game.Message -= ShowMessage;
            game.Banner -= ShowBanner;
            BattleController battle = game.Battle;
            if (battle == null) return;
            battle.UnitSpawned -= OnUnitSpawned;
            battle.UnitDamaged -= OnUnitDamaged;
            battle.UnitHealed -= OnUnitHealed;
            battle.SkillCast -= OnSkillCast;
            battle.BossStarted -= OnBossStarted;
            battle.BossEnded -= OnBossEnded;
        }

        private HeroDefinition HeroAt(int index) => index < game.Database.heroes.Count ? game.Database.heroes[index] : null;

        // ---------- 매 프레임 ----------

        private void Update()
        {
            BattleController battle = game.Battle;
            if (battle == null) return;

            for (int i = 0; i < skillButtons.Count; i++)
            {
                HudButton view = skillButtons[i];
                HeroDefinition def = HeroAt(i);
                CombatUnit unit = def != null ? battle.GetHeroUnit(def) : null;
                if (view.button == null) continue;
                view.button.gameObject.SetActive(def != null);
                if (def == null) continue;

                if (unit == null)
                {
                    view.label.text = "잠김";
                    if (view.cooldownFill != null) view.cooldownFill.fillAmount = 1f;
                    continue;
                }
                float ratio = unit.IsAlive ? Mathf.Clamp01(unit.SkillCooldown / Mathf.Max(0.01f, def.skill.cooldown)) : 1f;
                if (view.cooldownFill != null) view.cooldownFill.fillAmount = ratio;
                view.label.text = !unit.IsAlive ? def.displayName + "\n쓰러짐"
                    : unit.SkillCooldown > 0f ? $"{def.skill.name}\n{unit.SkillCooldown:0.0}s"
                    : $"{def.skill.name}\n준비!";
            }

            if (bossPanel != null && bossPanel.activeSelf)
            {
                CombatUnit boss = battle.BossUnit;
                if (boss != null && bossHpFill != null) bossHpFill.fillAmount = boss.Hp / boss.MaxHp;
                if (bossTimerText != null) bossTimerText.text = $"{battle.BossTimeRemaining:0.0}초";
            }
        }

        // ---------- 상태 갱신 ----------

        private void Refresh()
        {
            IdleSaveData d = game.Data;
            IdleBalanceConfig b = game.Balance;
            if (goldText != null) goldText.text = $"골드 {d.gold:N0}";
            if (gemText != null) gemText.text = $"보석 {d.gems:N0}";
            if (powerText != null) powerText.text = $"전투력 {game.CombatPower:N0}";

            if (stageText != null) stageText.text = $"{b.StageLabel(d.stage)}  {ChapterName(d.stage, b)}";
            float progress = (float)d.killProgress / Mathf.Max(1, b.killsToBoss);
            if (progressFill != null) progressFill.fillAmount = progress;
            if (progressText != null) progressText.text = d.killProgress >= b.killsToBoss ? "보스 도전 가능!" : $"처치 {d.killProgress} / {b.killsToBoss}";
            if (bossButton != null && bossButton.button != null)
                SetColor(bossButton, d.killProgress >= b.killsToBoss ? new Color(0.85f, 0.25f, 0.2f) : LockedColor);

            SetToggle(autoBossButton, d.autoBoss, "자동\n보스");
            SetToggle(autoSkillButton, d.autoSkill, "자동\n스킬");
            SetToggle(speedButton, d.doubleSpeed, d.doubleSpeed ? "x2" : "x1");

            for (int i = 0; i < heroRows.Count; i++) RefreshHeroRow(heroRows[i], HeroAt(i));
            for (int i = 0; i < skillButtons.Count; i++)
            {
                HeroDefinition def = HeroAt(i);
                if (def != null && skillButtons[i].button != null) SetColor(skillButtons[i], def.themeColor * 0.8f + Color.black * 0.2f);
            }
        }

        private void RefreshHeroRow(HeroRowView row, HeroDefinition def)
        {
            if (row.root == null) return;
            row.root.SetActive(def != null);
            if (def == null) return;

            HeroProgress p = game.GetProgress(def);
            if (row.chip != null)
            {
                row.chip.sprite = def.sprite;
                row.chip.type = Image.Type.Simple;
                row.chip.preserveAspect = true;
                row.chip.color = p.unlocked ? Color.white : new Color(0.62f, 0.62f, 0.66f, 1f);
            }
            if (p.unlocked)
            {
                row.nameText.text = $"{def.displayName}  <size=22>{IdleGameManager.ClassName(def.heroClass)}</size>  Lv.{p.level}";
                row.statText.text = $"공격 {game.GetHeroAttack(def):N0}   체력 {game.GetHeroMaxHp(def):N0}   {def.skill.name}";
                int cost = game.GetLevelUpCost(def);
                row.action.label.text = $"레벨업\n{cost:N0}";
                SetColor(row.action, game.Data.gold >= cost ? BuyColor : LockedColor);
            }
            else
            {
                row.nameText.text = $"{def.displayName}  <size=22>{IdleGameManager.ClassName(def.heroClass)}</size>  미영입";
                row.statText.text = $"스킬: {def.skill.name}";
                row.action.label.text = $"영입\n{def.recruitCost:N0}";
                SetColor(row.action, game.Data.gold >= def.recruitCost ? RecruitColor : LockedColor);
            }
        }

        private static string ChapterName(int stage, IdleBalanceConfig b)
        {
            string[] names = { "국경 초소", "밀밭 검문소", "성벽 앞 야영지", "왕성 정문", "왕궁 정원" };
            int chapter = (stage - 1) / b.stagesPerChapter;
            return names[chapter % names.Length];
        }

        // ---------- 입력 ----------

        private void OnHeroAction(int index)
        {
            HeroDefinition def = HeroAt(index);
            if (def == null) return;
            if (game.GetProgress(def).unlocked) game.LevelUp(def);
            else game.Recruit(def);
        }

        private void OnSkillPressed(int index)
        {
            HeroDefinition def = HeroAt(index);
            CombatUnit unit = def != null && game.Battle != null ? game.Battle.GetHeroUnit(def) : null;
            if (unit == null) return;
            if (!game.Battle.CastSkill(unit) && unit.SkillCooldown > 0f) ShowMessage($"{def.skill.name} 재사용 대기 중");
        }

        // ---------- 전투 이벤트 ----------

        private void OnUnitSpawned(CombatUnit unit)
        {
            if (hpBars != null) hpBars.Track(unit);
        }

        private void OnUnitDamaged(CombatUnit unit, float damage, bool crit)
        {
            if (damagePopups == null) return;
            Color color = unit.Team == Team.Hero ? new Color(1f, 0.45f, 0.45f) : crit ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.95f, 0.65f);
            damagePopups.Show(unit.HeadPoint, Mathf.RoundToInt(damage).ToString("N0") + (crit ? "!" : ""), color, crit || unit.IsBoss);
        }

        private void OnUnitHealed(CombatUnit unit, float amount)
        {
            if (damagePopups != null && amount >= 1f)
                damagePopups.Show(unit.HeadPoint, "+" + Mathf.RoundToInt(amount).ToString("N0"), new Color(0.45f, 1f, 0.5f), false);
        }

        private void OnSkillCast(CombatUnit hero, SkillDefinition skill)
        {
            if (damagePopups != null) damagePopups.Show(hero.HeadPoint + Vector3.up * 0.5f, skill.name, hero.Hero.themeColor, true);
        }

        private void OnBossStarted(CombatUnit boss)
        {
            if (bossPanel != null) bossPanel.SetActive(true);
            if (bossNameText != null) bossNameText.text = boss.DisplayName;
            ShowBanner("보스 등장!");
        }

        private void OnBossEnded(bool win)
        {
            if (bossPanel != null) bossPanel.SetActive(false);
        }

        private void ShowMessage(string message)
        {
            if (statusText != null) statusText.text = message;
        }

        private void ShowBanner(string message)
        {
            if (bannerText == null) return;
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(BannerRoutine(message));
        }

        private IEnumerator BannerRoutine(string message)
        {
            bannerText.gameObject.SetActive(true);
            bannerText.text = message;
            RectTransform rect = bannerText.rectTransform;
            float t = 0f;
            const float duration = 1.6f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float n = t / duration;
                float scale = n < 0.15f ? Mathf.Lerp(1.6f, 1f, n / 0.15f) : 1f;
                rect.localScale = Vector3.one * scale;
                Color c = bannerText.color;
                c.a = n < 0.75f ? 1f : 1f - (n - 0.75f) / 0.25f;
                bannerText.color = c;
                yield return null;
            }
            bannerText.gameObject.SetActive(false);
        }

        // ---------- 유틸 ----------

        private static void Bind(HudButton view, Action onClick)
        {
            if (view == null || view.button == null) return;
            view.button.onClick.AddListener(() => onClick());
        }

        private static void SetColor(HudButton view, Color color)
        {
            if (view.button.targetGraphic != null) view.button.targetGraphic.color = color;
        }

        private static void SetToggle(HudButton view, bool on, string label)
        {
            if (view == null || view.button == null) return;
            SetColor(view, on ? OnColor : OffColor);
            if (view.label != null) view.label.text = label;
        }
    }
}
