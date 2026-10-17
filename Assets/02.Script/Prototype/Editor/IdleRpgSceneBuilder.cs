using System.IO;
using System.Linq;
using IdleRpg;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main.unity에 방치형 RPG 프로토타입 씬 계층을 만들어 저장한다.
/// 여러 번 실행해도 [Systems]/[World]/[UI] 루트를 지우고 다시 만들기 때문에 안전하다.
/// 씬에서 손으로 배치를 바꿨다면 다시 빌드하면 덮어써지니 주의.
/// </summary>
public static class IdleRpgSceneBuilder
{
    private const string ScenePath = "Assets/01.Scene/Main.unity";
    private const string BalancePath = "Assets/10.SO/IdleRpg/IdleBalance.asset";
    private const string ControllerPath = "Assets/12.Animator/IdleRpg/IdleUnit.controller";
    private const string AnimDir = "Assets/99.Assets/Suriyun/Animations/Animations_v3/";
    private const string Suriyun = "Assets/99.Assets/Suriyun/Characters/";
    private const string Suntail = "Assets/99.Assets/Suntail Village/Prefabs/";
    private const string FontPath = "Assets/07.Asset/Font/NotoSansCJKkr-Black.otf";

    private static readonly string[] RootNames = { "[Systems]", "[World]", "[UI]", "Idle RPG Prototype", "EventSystem", "Prototype HUD" };

    private static Font font;
    private static Sprite uiSprite;

    [MenuItem("IdleRpg/Build Main Scene", priority = 0)]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        foreach (GameObject root in scene.GetRootGameObjects())
            if (RootNames.Contains(root.name)) Object.DestroyImmediate(root);

        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        IdleBalanceConfig balance = GetOrCreateBalance();
        AnimatorController unitController = CreateUnitController();

        // ----- 계층 루트 -----
        GameObject systems = new GameObject("[Systems]");
        GameObject world = new GameObject("[World]");
        GameObject ui = new GameObject("[UI]");

        Transform environment = Child(world.transform, "Environment");
        Transform village = Child(world.transform, "Village");
        Transform party = Child(world.transform, "Party");
        Transform battlefield = Child(world.transform, "Battlefield");

        ConfigureCameraAndLight();
        BuildEnvironment(environment);
        BuildingSlot inn = BuildBuilding(village, BuildingType.Inn, "여관", "Buildings/House_2.prefab", new Vector3(-6.5f, 0f, 5.5f), 160f);
        BuildingSlot workshop = BuildBuilding(village, BuildingType.Workshop, "작업장", "Buildings/House_4.prefab", new Vector3(6.5f, 0f, 6f), 200f);

        HeroUnit knight = BuildHero(party, HeroRole.Knight, "Knight", Suriyun + "Castle Guard/Prefab/M02.prefab", new Vector3(-1.4f, 0f, -0.6f), unitController, 0.25f, 1f);
        HeroUnit archer = BuildHero(party, HeroRole.Archer, "Archer", Suriyun + "Castle Guard Archer/Prefab/M03.prefab", new Vector3(-3.2f, 0f, 0.7f), unitController, 0.35f, 0.85f);

        Transform spawnPoint = Child(battlefield, "EnemySpawnPoint");
        spawnPoint.position = new Vector3(2.4f, 0f, -0.3f);
        Transform enemyRoot = Child(battlefield, "Enemies");

        // ----- 시스템 -----
        GameObject managerGo = new GameObject("GameManager");
        managerGo.transform.SetParent(systems.transform);
        IdleGameManager manager = managerGo.AddComponent<IdleGameManager>();
        BattleController battle = managerGo.AddComponent<BattleController>();

        SetRefs(battle, so =>
        {
            SerializedProperty heroes = so.FindProperty("heroes");
            heroes.arraySize = 2;
            heroes.GetArrayElementAtIndex(0).objectReferenceValue = knight;
            heroes.GetArrayElementAtIndex(1).objectReferenceValue = archer;
            so.FindProperty("enemySpawnPoint").objectReferenceValue = spawnPoint;
            so.FindProperty("enemyRoot").objectReferenceValue = enemyRoot;
            so.FindProperty("unitController").objectReferenceValue = unitController;

            var defs = new[]
            {
                ("숲 도적", Suriyun + "RedKnight/Prefab/M05/M05.prefab", 1.55f, new Color(0.7f, 0.25f, 0.2f)),
                ("붉은 마법사", Suriyun + "RedMage/Prefab/F05.prefab", 1.5f, new Color(0.55f, 0.23f, 0.62f)),
            };
            SerializedProperty enemies = so.FindProperty("enemies");
            enemies.arraySize = defs.Length;
            for (int i = 0; i < defs.Length; i++)
                WriteEnemy(enemies.GetArrayElementAtIndex(i), defs[i].Item1, defs[i].Item2, defs[i].Item3, defs[i].Item4);
            WriteEnemy(so.FindProperty("boss"), "용기병 두목", Suriyun + "Dragoon/Prefab/F02.prefab", 2.3f, new Color(0.8f, 0.4f, 0.1f));
        });

        SetRefs(manager, so =>
        {
            so.FindProperty("balance").objectReferenceValue = balance;
            so.FindProperty("battle").objectReferenceValue = battle;
            so.FindProperty("inn").objectReferenceValue = inn;
            so.FindProperty("workshop").objectReferenceValue = workshop;
        });

        // ----- UI -----
        BuildHud(ui.transform, manager);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = managerGo;
        Debug.Log("[IdleRpg] Main 씬 빌드 완료: " + ScenePath);
    }

    [MenuItem("IdleRpg/Delete Save Data", priority = 20)]
    public static void DeleteSave()
    {
        IdleSaveSystem.Delete();
        Debug.Log("[IdleRpg] 세이브 삭제 완료");
    }

    // =====================================================================
    // 에셋
    // =====================================================================

    private static IdleBalanceConfig GetOrCreateBalance()
    {
        IdleBalanceConfig balance = AssetDatabase.LoadAssetAtPath<IdleBalanceConfig>(BalancePath);
        if (balance != null) return balance; // 기획 수치를 덮어쓰지 않는다
        EnsureFolder(Path.GetDirectoryName(BalancePath));
        balance = ScriptableObject.CreateInstance<IdleBalanceConfig>();
        AssetDatabase.CreateAsset(balance, BalancePath);
        AssetDatabase.SaveAssets();
        return balance;
    }

    private static AnimatorController CreateUnitController()
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);
        EnsureFolder(Path.GetDirectoryName(ControllerPath));

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idle = sm.AddState(UnitAnimator.Idle, new Vector3(300f, 0f));
        idle.motion = LoadClip("IdleA");
        sm.defaultState = idle;

        AddOneShot(sm, idle, UnitAnimator.Attack, "ATK1", 0);
        AddOneShot(sm, idle, UnitAnimator.Shoot, "Shoot", 1);
        AddOneShot(sm, idle, UnitAnimator.Skill, "ATK3", 2);
        AddOneShot(sm, idle, UnitAnimator.Hit, "Damage", 3);
        AddOneShot(sm, idle, UnitAnimator.Victory, "Victory", 4);

        AnimatorState die = sm.AddState(UnitAnimator.Die, new Vector3(600f, 360f));
        die.motion = LoadClip("Die1");

        AssetDatabase.SaveAssets();
        return controller;
    }

    private static void AddOneShot(AnimatorStateMachine sm, AnimatorState idle, string stateName, string clipName, int row)
    {
        AnimatorState state = sm.AddState(stateName, new Vector3(600f, row * 60f));
        state.motion = LoadClip(clipName);
        AnimatorStateTransition back = state.AddTransition(idle);
        back.hasExitTime = true;
        back.exitTime = 0.9f;
        back.duration = 0.1f;
    }

    private static AnimationClip LoadClip(string name)
    {
        string path = AnimDir + "AnimSD@" + name + ".fbx";
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) Debug.LogWarning("[IdleRpg] 애니메이션 클립 없음: " + path);
        return clip;
    }

    // =====================================================================
    // 월드
    // =====================================================================

    private static void ConfigureCameraAndLight()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camera = camGo.GetComponent<Camera>();
        }
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.62f, 0.80f, 0.90f);
        camera.fieldOfView = 38f;
        camera.transform.position = new Vector3(0f, 7.5f, -11.5f);
        camera.transform.rotation = Quaternion.Euler(27f, 0f, 0f);

        Light sun = Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
        }
    }

    private static void BuildEnvironment(Transform parent)
    {
        Material grass = SavedMaterial("M_Grass", new Color(0.42f, 0.62f, 0.33f));
        Material dirt = SavedMaterial("M_Road", new Color(0.68f, 0.55f, 0.38f));

        Block(parent, "Ground", new Vector3(0f, -0.5f, 2f), new Vector3(40f, 1f, 30f), grass);
        Block(parent, "Road", new Vector3(0f, 0.005f, -0.2f), new Vector3(40f, 0.02f, 3.4f), dirt);
        Block(parent, "Village Path", new Vector3(0f, 0.004f, 3.5f), new Vector3(3f, 0.02f, 5f), dirt);

        Transform nature = Child(parent, "Nature");
        var rng = new System.Random(7);
        string[] trees = { "Nature/Broadleaf_1.prefab", "Nature/Broadleaf_2.prefab", "Nature/Broadleaf_3.prefab" };
        Vector3[] treeSpots =
        {
            new Vector3(-13f, 0f, 9f), new Vector3(-10f, 0f, 11f), new Vector3(-2.5f, 0f, 11.5f), new Vector3(1.5f, 0f, 12f),
            new Vector3(10.5f, 0f, 11f), new Vector3(13.5f, 0f, 8.5f), new Vector3(-14f, 0f, 2.5f), new Vector3(14.5f, 0f, 2f),
            new Vector3(11f, 0f, -4.5f), new Vector3(-11.5f, 0f, -4f),
        };
        foreach (Vector3 spot in treeSpots)
            Place(nature, trees[rng.Next(trees.Length)], spot, (float)rng.NextDouble() * 360f, 4.5f + (float)rng.NextDouble() * 1.5f);

        string[] small = { "Nature/Bush_1.prefab", "Nature/Bush_2.prefab", "Nature/Stone_1.prefab", "Nature/Stone_2.prefab", "Nature/Flowers_Yellow.prefab", "Nature/Flowers_Purple.prefab" };
        for (int i = 0; i < 16; i++)
        {
            float x = Mathf.Lerp(-13f, 13f, (float)rng.NextDouble());
            float z = rng.NextDouble() < 0.5 ? Mathf.Lerp(2f, 9f, (float)rng.NextDouble()) : Mathf.Lerp(-5f, -2.4f, (float)rng.NextDouble());
            if (Mathf.Abs(x) < 2f && z > 1.5f) continue; // 마을 길은 비워둔다
            Place(nature, small[rng.Next(small.Length)], new Vector3(x, 0f, z), (float)rng.NextDouble() * 360f, 0.5f + (float)rng.NextDouble() * 0.5f);
        }

        Transform props = Child(parent, "Props");
        Place(props, "Environment/Cart_1.prefab", new Vector3(-3.2f, 0f, 4.2f), 30f, 1.3f);
        Place(props, "Environment/Barrel.prefab", new Vector3(3.2f, 0f, 3.6f), 0f, 0.9f);
        Place(props, "Environment/Box_1.prefab", new Vector3(3.9f, 0f, 3.2f), 20f, 0.6f);
        Place(props, "Environment/Bonfire.prefab", new Vector3(-0.1f, 0f, 2.6f), 0f, 0.6f);
    }

    private static BuildingSlot BuildBuilding(Transform parent, BuildingType type, string label, string prefabPath, Vector3 position, float yaw)
    {
        GameObject slotGo = new GameObject("Building - " + label);
        slotGo.transform.SetParent(parent);
        slotGo.transform.position = position;
        BuildingSlot slot = slotGo.AddComponent<BuildingSlot>();

        // 복구된 모습
        GameObject restored = Place(slotGo.transform, prefabPath, position, yaw, 4.5f);
        if (restored == null) restored = Block(slotGo.transform, "Restored (temp)", position + Vector3.up * 1.5f, new Vector3(4f, 3f, 3f), SavedMaterial("M_TempBuilding", new Color(0.7f, 0.55f, 0.4f)));
        restored.name = "Restored";

        // 폐허 모습: 통나무/돌 더미
        GameObject ruined = new GameObject("Ruined");
        ruined.transform.SetParent(slotGo.transform);
        ruined.transform.position = position;
        Material rubble = SavedMaterial("M_Rubble", new Color(0.35f, 0.29f, 0.24f));
        Block(ruined.transform, "Foundation", position + new Vector3(0f, 0.15f, 0f), new Vector3(4.2f, 0.3f, 3.4f), rubble);
        Place(ruined.transform, "Props/Log_1.prefab", position + new Vector3(-1f, 0.3f, 0.4f), 70f, 0.35f);
        Place(ruined.transform, "Props/Log_1.prefab", position + new Vector3(0.6f, 0.3f, -0.5f), 15f, 0.35f);
        Place(ruined.transform, "Nature/Stone_3.prefab", position + new Vector3(1.4f, 0.3f, 0.8f), 0f, 0.6f);
        Place(ruined.transform, "Nature/Stone_4.prefab", position + new Vector3(-1.5f, 0.3f, -0.9f), 90f, 0.5f);
        Place(ruined.transform, "Environment/Box_2.prefab", position + new Vector3(0.2f, 0.3f, 1f), 40f, 0.55f);

        slot.Setup(type, label, ruined, restored);
        slot.SetRepaired(false, false);
        return slot;
    }

    private static HeroUnit BuildHero(Transform parent, HeroRole role, string name, string prefabPath, Vector3 position, RuntimeAnimatorController controller, float hitDelay, float intervalScale)
    {
        GameObject go = Place(parent, prefabPath, position, 90f, 1.6f, false);
        if (go == null) go = PrototypeVisuals.MakeFallbackUnit(name, role == HeroRole.Knight ? new Color(0.22f, 0.34f, 0.72f) : new Color(0.25f, 0.58f, 0.32f), 1.6f);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.position = position;

        Animator animator = go.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
        }
        UnitAnimator anim = go.AddComponent<UnitAnimator>();
        anim.SetAnimator(animator);
        HeroUnit hero = go.AddComponent<HeroUnit>();
        hero.Setup(role, anim, hitDelay, intervalScale);
        return hero;
    }

    private static void WriteEnemy(SerializedProperty prop, string displayName, string prefabPath, float height, Color color)
    {
        prop.FindPropertyRelative("displayName").stringValue = displayName;
        prop.FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        prop.FindPropertyRelative("height").floatValue = height;
        prop.FindPropertyRelative("fallbackColor").colorValue = color;
    }

    // =====================================================================
    // UI
    // =====================================================================

    private static void BuildHud(Transform parent, IdleGameManager manager)
    {
        GameObject canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(parent);
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        es.transform.SetParent(parent);

        IdleHud hud = canvasGo.AddComponent<IdleHud>();
        hud.SetGame(manager);
        Transform root = canvasGo.transform;

        // 데미지 숫자 레이어 (버튼보다 뒤)
        RectTransform popupLayer = Rect(root, "Damage Popups", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        DamagePopupSpawner popups = popupLayer.gameObject.AddComponent<DamagePopupSpawner>();
        popups.SetFont(font);
        hud.damagePopups = popups;

        // ----- 상단 바 -----
        Color panel = new Color(0.09f, 0.13f, 0.16f, 0.9f);
        RectTransform top = Panel(root, "Top Bar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -40f), new Vector2(0f, 80f), panel);
        Label(top, "Title", "마을을 지키는 용병단", 30, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0.4f, 1f), Color.white, 28f);
        hud.stageText = Label(top, "Stage", "지역 1", 26, TextAnchor.MiddleCenter, new Vector2(0.4f, 0f), new Vector2(0.6f, 1f), new Color(0.85f, 0.92f, 1f));
        hud.goldText = Label(top, "Gold", "골드 0", 26, TextAnchor.MiddleRight, new Vector2(0.6f, 0f), new Vector2(0.82f, 1f), new Color(1f, 0.83f, 0.3f));
        hud.woodText = Label(top, "Wood", "나무 0", 26, TextAnchor.MiddleRight, new Vector2(0.82f, 0f), new Vector2(1f, 1f), new Color(0.86f, 0.72f, 0.5f), -28f);

        // ----- 적 정보 -----
        RectTransform enemy = Panel(root, "Enemy Panel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -135f), new Vector2(560f, 84f), new Color(0.09f, 0.13f, 0.16f, 0.75f));
        hud.enemyPanel = enemy.gameObject;
        hud.enemyNameText = Label(enemy, "Name", "적", 24, TextAnchor.MiddleCenter, new Vector2(0f, 0.52f), new Vector2(1f, 1f), Color.white);
        RectTransform barBg = Panel(enemy, "HP Bar", new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.48f), Vector2.zero, Vector2.zero, new Color(0.2f, 0.06f, 0.06f, 1f));
        Image fill = Panel(barBg, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.86f, 0.22f, 0.2f)).GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        hud.enemyHpFill = fill;
        hud.enemyHpText = Label(barBg, "HP Text", "0 / 0", 18, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Color.white);

        // ----- 하단 패널 -----
        RectTransform bottom = Panel(root, "Bottom Panel", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 95f), new Vector2(0f, 190f), panel);
        hud.partyText = Label(bottom, "Party", "기사 Lv.1   궁수 Lv.1", 22, TextAnchor.UpperLeft, new Vector2(0f, 0.5f), new Vector2(0.42f, 1f), Color.white, 28f, -18f);
        hud.statusText = Label(bottom, "Status", "", 20, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(0.42f, 0.5f), new Color(0.84f, 0.9f, 0.84f), 28f, 0f);

        RectTransform buttons = Rect(bottom, "Buttons", new Vector2(0.43f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        HorizontalLayoutGroup layout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(10, 24, 22, 22);
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleRight;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;

        hud.knightUpgrade = MakeButton(buttons, "Knight Upgrade", "기사 강화");
        hud.archerUpgrade = MakeButton(buttons, "Archer Upgrade", "궁수 강화");
        hud.innRepair = MakeButton(buttons, "Inn Repair", "여관 복구");
        hud.workshopRepair = MakeButton(buttons, "Workshop Repair", "작업장 복구");
        hud.skill = MakeButton(buttons, "Skill", "연계 스킬", withCooldown: true);
        hud.skill.button.targetGraphic.color = new Color(0.55f, 0.32f, 0.62f);
    }

    private static HudButton MakeButton(Transform parent, string name, string text, bool withCooldown = false)
    {
        RectTransform rect = Panel(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.33f, 0.55f, 0.36f));
        Image image = rect.GetComponent<Image>();
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.8f);
        button.colors = colors;

        var view = new HudButton { button = button };
        if (withCooldown)
        {
            Image cd = Panel(rect, "Cooldown", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f)).GetComponent<Image>();
            cd.type = Image.Type.Filled;
            cd.fillMethod = Image.FillMethod.Vertical;
            cd.fillOrigin = (int)Image.OriginVertical.Top;
            cd.fillAmount = 0f;
            cd.raycastTarget = false;
            view.cooldownFill = cd;
        }
        view.label = Label(rect, "Label", text, 21, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Color.white);
        view.label.raycastTarget = false;
        return view;
    }

    private static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
    {
        RectTransform rect = Rect(parent, name, anchorMin, anchorMax, anchoredPos, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = uiSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        return rect;
    }

    private static Text Label(Transform parent, string name, string value, int size, TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Color color, float padLeft = 0f, float padTop = 0f)
    {
        RectTransform rect = Rect(parent, name, anchorMin, anchorMax, Vector2.zero, Vector2.zero);
        // padLeft 음수는 오른쪽 여백으로 사용
        rect.offsetMin = new Vector2(Mathf.Max(0f, padLeft), 0f);
        rect.offsetMax = new Vector2(Mathf.Min(0f, padLeft), padTop);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.alignment = align;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    // =====================================================================
    // 유틸
    // =====================================================================

    private static GameObject Place(Transform parent, string prefabPath, Vector3 position, float yaw, float height, bool suntailRelative = true)
    {
        string path = suntailRelative ? Suntail + prefabPath : prefabPath;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("[IdleRpg] 프리팹 없음: " + path);
            return null;
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        PrototypeVisuals.FitToHeight(go, height);
        // 피벗이 바닥이 아닌 에셋도 있어서 바운드 기준으로 지면에 붙인다
        if (PrototypeVisuals.TryGetBounds(go, out Bounds b))
            go.transform.position += Vector3.up * (position.y - b.min.y);
        return go;
    }

    private static GameObject Block(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent);
        block.transform.position = position;
        block.transform.localScale = scale;
        block.GetComponent<Renderer>().sharedMaterial = material;
        return block;
    }

    private static Transform Child(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        return go.transform;
    }

    /// <summary>씬 오브젝트가 참조하는 머티리얼은 에셋이어야 저장 후에도 유지된다.</summary>
    private static Material SavedMaterial(string name, Color color)
    {
        const string dir = "Assets/05.Materials/IdleRpg";
        EnsureFolder(dir);
        string path = dir + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = PrototypeVisuals.MakeMaterial(color);
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    private static void SetRefs(Object target, System.Action<SerializedObject> write)
    {
        SerializedObject so = new SerializedObject(target);
        write(so);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolder(string path)
    {
        path = path.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
