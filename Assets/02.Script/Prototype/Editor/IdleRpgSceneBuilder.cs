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
/// Main.unity에 "냥이 원정대" 방치형 RPG 프로토타입(세븐나이츠 키우기 스타일)을 만들어 저장한다.
/// 여러 번 실행해도 [Systems]/[World]/[UI] 루트를 지우고 다시 만들기 때문에 안전하다.
/// 씬에서 손으로 배치를 바꿨다면 다시 빌드하면 덮어써지니 주의.
/// </summary>
public static class IdleRpgSceneBuilder
{
    private const string ScenePath = "Assets/01.Scene/Main.unity";
    private const string DataDir = "Assets/10.SO/IdleRpg";
    private const string BalancePath = DataDir + "/IdleBalance.asset";
    private const string DatabasePath = DataDir + "/HeroDatabase.asset";
    private const string AnimatorDir = "Assets/12.Animator/IdleRpg";
    private const string CatControllerPath = AnimatorDir + "/IdleCat.controller";
    private const string SdControllerPath = AnimatorDir + "/IdleSD.controller";
    private const string LegacyControllerPath = AnimatorDir + "/IdleUnit.controller";
    private const string CatAnimDir = "Assets/99.Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@";
    private const string SdAnimDir = "Assets/99.Assets/Suriyun/Animations/Animations_v3/AnimSD@";
    private const string Suriyun = "Assets/99.Assets/Suriyun/";
    private const string Cats = Suriyun + "Pspsps/Prefab/Characters/";
    private const string CatProps = Suriyun + "Pspsps/Prefab/Accessory/";
    private const string Voxel = Suriyun + "Voxel_Environments/Prefab/";
    private const string Guards = Suriyun + "Characters/";
    private const string Suntail = "Assets/99.Assets/Suntail Village/Prefabs/";
    private const string FontPath = "Assets/07.Asset/Font/NotoSansCJKkr-Black.otf";
    private const string SpriteDir = "Assets/02.Script/Prototype/Generated2D";

    private const int DataVersion = 2;
    private const float SegmentLength = 20f;
    private const int SegmentCount = 4;
    private static readonly Vector3 CameraOffset = new Vector3(0f, 9f, -22f);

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
        HeroDatabase database = GetOrCreateDatabase();
        if (AssetDatabase.LoadAssetAtPath<Object>(LegacyControllerPath) != null) AssetDatabase.DeleteAsset(LegacyControllerPath);
        AnimatorController catController = CreateController(CatControllerPath, CatAnimDir, "IdleA", "Run", "NormalATK", "Shoot", "ATK3", "Damage", "DieA", "Victory");
        AnimatorController sdController = CreateController(SdControllerPath, SdAnimDir, "IdleA", "Run", "ATK1", "Shoot", "ATK3", "Damage", "Die1", "Victory");

        // 3D 원본을 정면 2D 캐릭터 이미지로 구워 런타임에서는 SpriteRenderer만 사용한다.
        foreach (HeroDefinition hero in database.heroes)
            hero.sprite = BakeSprite(hero.prefab, "Hero_" + hero.id, catController);
        EditorUtility.SetDirty(database);
        AssetDatabase.SaveAssets();

        // ----- 계층 루트 -----
        GameObject systems = new GameObject("[Systems]");
        GameObject world = new GameObject("[World]");
        GameObject ui = new GameObject("[UI]");

        Transform environment = Child(world.transform, "Environment");
        Transform battlefield = Child(world.transform, "Battlefield");
        Transform anchor = Child(battlefield, "PartyAnchor");
        anchor.position = new Vector3(0f, -1.35f, 0f);
        Transform heroRoot = Child(battlefield, "Heroes");
        Transform enemyRoot = Child(battlefield, "Enemies");

        // ----- 시스템 -----
        GameObject managerGo = new GameObject("GameManager");
        managerGo.transform.SetParent(systems.transform);
        IdleGameManager manager = managerGo.AddComponent<IdleGameManager>();
        BattleController battle = managerGo.AddComponent<BattleController>();

        Camera camera = ConfigureCameraAndLight(battle);
        BuildEnvironment(environment, camera.transform);

        SetRefs(battle, so =>
        {
            so.FindProperty("partyAnchor").objectReferenceValue = anchor;
            so.FindProperty("heroRoot").objectReferenceValue = heroRoot;
            so.FindProperty("enemyRoot").objectReferenceValue = enemyRoot;
            so.FindProperty("heroController").objectReferenceValue = catController;
            so.FindProperty("enemyController").objectReferenceValue = sdController;
            so.FindProperty("heroHeight").floatValue = 2.2f;

            SerializedProperty enemies = so.FindProperty("enemies");
            enemies.arraySize = 2;
            WriteEnemy(enemies.GetArrayElementAtIndex(0), "왕국 창병", Guards + "Castle Guard/Prefab/M02.prefab", "Enemy_GuardMelee", sdController, 1.75f, 70f, 4f, 1.4f, 1.5f, 2.6f, false);
            WriteEnemy(enemies.GetArrayElementAtIndex(1), "왕국 궁병", Guards + "Castle Guard Archer/Prefab/M03.prefab", "Enemy_GuardArcher", sdController, 1.75f, 45f, 5f, 1.8f, 5.5f, 2.4f, true);
            WriteEnemy(so.FindProperty("boss"), "경비대장", Guards + "Dragoon/Prefab/F02.prefab", "Enemy_Boss", sdController, 2.8f, 70f, 8f, 1.4f, 1.9f, 2.2f, false);
        });

        SetRefs(manager, so =>
        {
            so.FindProperty("balance").objectReferenceValue = balance;
            so.FindProperty("database").objectReferenceValue = database;
            so.FindProperty("battle").objectReferenceValue = battle;
        });

        // ----- UI -----
        BuildHud(ui.transform, manager);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = managerGo;
        Debug.Log("[IdleRpg] Main 씬 빌드 완료. Game 뷰 해상도를 1080x1920(세로)로 맞추고 Play 하세요.");
    }

    [MenuItem("IdleRpg/Delete Save Data", priority = 20)]
    public static void DeleteSave()
    {
        IdleSaveSystem.Delete();
        Debug.Log("[IdleRpg] 세이브 삭제 완료");
    }

    [MenuItem("IdleRpg/Reset Balance and Hero Data", priority = 21)]
    public static void ResetData()
    {
        if (!EditorUtility.DisplayDialog("IdleRpg", "밸런스/영웅 데이터 에셋을 기본값으로 되돌립니다. 계속할까요?", "초기화", "취소")) return;
        AssetDatabase.DeleteAsset(BalancePath);
        AssetDatabase.DeleteAsset(DatabasePath);
        GetOrCreateBalance();
        GetOrCreateDatabase();
        Debug.Log("[IdleRpg] 데이터 초기화 완료");
    }

    // =====================================================================
    // 데이터 에셋
    // =====================================================================

    private static IdleBalanceConfig GetOrCreateBalance()
    {
        IdleBalanceConfig balance = AssetDatabase.LoadAssetAtPath<IdleBalanceConfig>(BalancePath);
        // 마을 컨셉(v1) 에셋이면 필드 구성이 달라서 새로 만든다. 이미 v2면 기획 수치를 덮어쓰지 않는다.
        if (balance != null && balance.dataVersion >= DataVersion) return balance;
        if (balance != null) AssetDatabase.DeleteAsset(BalancePath);
        EnsureFolder(DataDir);
        balance = ScriptableObject.CreateInstance<IdleBalanceConfig>();
        balance.dataVersion = DataVersion;
        AssetDatabase.CreateAsset(balance, BalancePath);
        AssetDatabase.SaveAssets();
        return balance;
    }

    private static HeroDatabase GetOrCreateDatabase()
    {
        HeroDatabase database = AssetDatabase.LoadAssetAtPath<HeroDatabase>(DatabasePath);
        if (database != null) return database;
        EnsureFolder(DataDir);
        database = ScriptableObject.CreateInstance<HeroDatabase>();
        database.heroes.Add(Hero("cheese", "치즈", HeroClass.Warrior, "Chibi_Cat_01", "Baton_wood", new Color(1f, 0.75f, 0.3f),
            14f, 160f, 1.0f, 1.4f, false, "냥냥 펀치", SkillType.Strike, 4f, 8f, true, 0, 0));
        database.heroes.Add(Hero("calico", "삼색", HeroClass.Archer, "Chibi_Cat_03", null, new Color(0.55f, 0.85f, 0.45f),
            12f, 90f, 1.1f, 6f, true, "화살비", SkillType.AreaBlast, 1.8f, 10f, false, 100, 2));
        database.heroes.Add(Hero("kkamang", "까망", HeroClass.Tank, "Chibi_Cat_02", "Pan", new Color(0.55f, 0.6f, 0.75f),
            7f, 320f, 1.3f, 1.4f, false, "냥철벽", SkillType.Guard, 8f, 12f, false, 300, 1));
        database.heroes.Add(Hero("luna", "루나", HeroClass.Mage, "Chibi_Cat_05", null, new Color(0.7f, 0.5f, 1f),
            16f, 80f, 1.6f, 5.5f, true, "별똥별", SkillType.AreaBlast, 3f, 12f, false, 1500, 3));
        database.heroes.Add(Hero("mochi", "모찌", HeroClass.Healer, "Chibi_Cat_07", null, new Color(1f, 0.6f, 0.75f),
            8f, 100f, 1.4f, 5f, true, "츄르 파티", SkillType.HealAll, 3f, 11f, false, 4000, 4));
        AssetDatabase.CreateAsset(database, DatabasePath);
        AssetDatabase.SaveAssets();
        return database;
    }

    private static HeroDefinition Hero(string id, string name, HeroClass heroClass, string cat, string weapon, Color color,
        float atk, float hp, float interval, float range, bool ranged, string skillName, SkillType skillType, float power, float cooldown,
        bool unlocked, int recruitCost, int slot)
    {
        return new HeroDefinition
        {
            id = id,
            displayName = name,
            heroClass = heroClass,
            prefab = LoadPrefab(Cats + cat + ".prefab"),
            weaponPrefab = weapon != null ? LoadPrefab(CatProps + weapon + ".prefab") : null,
            themeColor = color,
            attack = atk,
            maxHp = hp,
            attackInterval = interval,
            range = range,
            ranged = ranged,
            moveSpeed = 3.6f,
            skill = new SkillDefinition { name = skillName, type = skillType, power = power, cooldown = cooldown },
            unlockedAtStart = unlocked,
            recruitCost = recruitCost,
            formationSlot = slot,
        };
    }

    private static void WriteEnemy(SerializedProperty prop, string displayName, string prefabPath, string spriteName, RuntimeAnimatorController controller, float height, float hp, float atk, float interval, float range, float speed, bool ranged)
    {
        prop.FindPropertyRelative("displayName").stringValue = displayName;
        GameObject prefab = LoadPrefab(prefabPath);
        prop.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        prop.FindPropertyRelative("sprite").objectReferenceValue = BakeSprite(prefab, spriteName, controller);
        prop.FindPropertyRelative("height").floatValue = height;
        prop.FindPropertyRelative("maxHp").floatValue = hp;
        prop.FindPropertyRelative("attack").floatValue = atk;
        prop.FindPropertyRelative("attackInterval").floatValue = interval;
        prop.FindPropertyRelative("range").floatValue = range;
        prop.FindPropertyRelative("moveSpeed").floatValue = speed;
        prop.FindPropertyRelative("ranged").boolValue = ranged;
    }

    private static Sprite BakeSprite(GameObject prefab, string fileName, RuntimeAnimatorController controller)
    {
        if (prefab == null) return null;
        EnsureFolder(SpriteDir);
        string pngPath = SpriteDir + "/" + fileName + ".png";
        string absolutePath = Path.GetFullPath(pngPath);
        GameObject preview = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        preview.hideFlags = HideFlags.HideAndDontSave;
        preview.transform.position = Vector3.zero;
        preview.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (Animator animator in preview.GetComponentsInChildren<Animator>(true))
        {
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Play("Idle", 0, 0.15f);
            animator.Update(0.1f);
        }
        if (!PrototypeVisuals.TryGetBounds(preview, out Bounds bounds) || bounds.size.y < 0.01f)
        {
            Object.DestroyImmediate(preview);
            Debug.LogWarning("[IdleRpg] 2D 스프라이트를 만들 캐릭터 렌더러가 없습니다: " + prefab.name);
            return null;
        }

        GameObject cameraGo = new GameObject("Sprite Bake Camera") { hideFlags = HideFlags.HideAndDontSave };
        Camera camera = cameraGo.AddComponent<Camera>();
        foreach (Transform item in preview.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 31;
        camera.cullingMask = 1 << 31;
        camera.orthographic = true;
        camera.orthographicSize = bounds.size.y * 0.64f;
        camera.aspect = 1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = 100f;
        camera.transform.position = bounds.center + Vector3.back * Mathf.Max(8f, bounds.size.magnitude * 2f);
        camera.transform.rotation = Quaternion.identity;

        GameObject lightGo = new GameObject("Sprite Bake Light") { hideFlags = HideFlags.HideAndDontSave };
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.25f;
        light.transform.rotation = Quaternion.Euler(28f, -25f, 0f);
        camera.targetTexture = new RenderTexture(384, 384, 24, RenderTextureFormat.ARGB32);
        camera.targetTexture.Create();
        RenderTexture previous = RenderTexture.active;
        camera.Render();
        RenderTexture.active = camera.targetTexture;
        Texture2D image = new Texture2D(384, 384, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0f, 0f, 384f, 384f), 0, 0);
        image.Apply();
        File.WriteAllBytes(absolutePath, image.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture.Release();
        Object.DestroyImmediate(camera.targetTexture);
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(cameraGo);
        Object.DestroyImmediate(lightGo);
        Object.DestroyImmediate(preview);

        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePivot = new Vector2(0.5f, 0f);
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
    }

    // =====================================================================
    // 애니메이터
    // =====================================================================

    /// <summary>Idle↔Run(Moving 파라미터) + 원샷 상태(끝나면 Idle 복귀) + Die로 구성된 컨트롤러를 만든다.</summary>
    private static AnimatorController CreateController(string path, string clipPrefix, string idle, string run, string attack, string shoot, string skill, string hit, string die, string victory)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
        EnsureFolder(AnimatorDir);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter(UnitAnimator.MovingParam, AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState(UnitAnimator.Idle, new Vector3(300f, 0f));
        idleState.motion = LoadClip(clipPrefix, idle);
        sm.defaultState = idleState;

        AnimatorState runState = sm.AddState(UnitAnimator.Run, new Vector3(300f, 120f));
        runState.motion = LoadClip(clipPrefix, run);
        AnimatorStateTransition toRun = idleState.AddTransition(runState);
        toRun.hasExitTime = false;
        toRun.duration = 0.1f;
        toRun.AddCondition(AnimatorConditionMode.If, 0f, UnitAnimator.MovingParam);
        AnimatorStateTransition toIdle = runState.AddTransition(idleState);
        toIdle.hasExitTime = false;
        toIdle.duration = 0.1f;
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, UnitAnimator.MovingParam);

        AddOneShot(sm, idleState, UnitAnimator.Attack, LoadClip(clipPrefix, attack), 0);
        AddOneShot(sm, idleState, UnitAnimator.Shoot, LoadClip(clipPrefix, shoot), 1);
        AddOneShot(sm, idleState, UnitAnimator.Skill, LoadClip(clipPrefix, skill), 2);
        AddOneShot(sm, idleState, UnitAnimator.Hit, LoadClip(clipPrefix, hit), 3);
        AddOneShot(sm, idleState, UnitAnimator.Victory, LoadClip(clipPrefix, victory), 4);

        AnimatorState dieState = sm.AddState(UnitAnimator.Die, new Vector3(600f, 360f));
        dieState.motion = LoadClip(clipPrefix, die);

        AssetDatabase.SaveAssets();
        return controller;
    }

    private static void AddOneShot(AnimatorStateMachine sm, AnimatorState idle, string stateName, AnimationClip clip, int row)
    {
        AnimatorState state = sm.AddState(stateName, new Vector3(600f, row * 60f));
        state.motion = clip;
        AnimatorStateTransition back = state.AddTransition(idle);
        back.hasExitTime = true;
        back.exitTime = 0.9f;
        back.duration = 0.1f;
    }

    private static AnimationClip LoadClip(string prefix, string name)
    {
        string path = prefix + name + ".fbx";
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) Debug.LogWarning("[IdleRpg] 애니메이션 클립 없음: " + path);
        return clip;
    }

    // =====================================================================
    // 월드
    // =====================================================================

    private static Camera ConfigureCameraAndLight(BattleController battle)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camera = camGo.GetComponent<Camera>();
        }
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.64f, 0.84f, 0.98f);
        camera.orthographic = true;
        camera.orthographicSize = 9.5f;
        camera.farClipPlane = 300f;
        // 세로 화면 하단 40%를 UI가 덮으므로 전장이 화면 위쪽에 오도록 조금 더 내려다본다
        camera.transform.position = new Vector3(0f, -5.85f, -20f);
        camera.transform.rotation = Quaternion.identity;

        BattleCamera follow = camera.GetComponent<BattleCamera>();
        if (follow == null) follow = camera.gameObject.AddComponent<BattleCamera>();
        follow.Setup(battle, new Vector3(0f, 0f, -20f));

        foreach (Transform child in camera.transform.Cast<Transform>().ToArray())
            if (child.name == "Backdrop") Object.DestroyImmediate(child.gameObject);

        Light sun = Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
        if (sun != null)
        {
            sun.enabled = false;
        }
        return camera;
    }

    private static void BuildEnvironment(Transform parent, Transform cameraTransform)
    {
        Material soil = TwoDMaterial("M_2D_Ground", new Color(0.57f, 0.37f, 0.24f));
        Material grass = TwoDMaterial("M_2D_Grass", new Color(0.31f, 0.67f, 0.34f));
        Material grassLight = TwoDMaterial("M_2D_GrassLight", new Color(0.48f, 0.79f, 0.38f));
        Material trunk = TwoDMaterial("M_2D_Trunk", new Color(0.39f, 0.24f, 0.15f));
        Transform[] segments = new Transform[SegmentCount];
        for (int s = 0; s < SegmentCount; s++)
        {
            float x0 = -SegmentLength + s * SegmentLength;
            Transform seg = Child(parent, "Segment " + s);
            seg.position = new Vector3(x0, 0f, 0f);
            segments[s] = seg;
            float center = SegmentLength * 0.5f;
            Block2D(seg, "Soil", new Vector3(center, -4.25f, 6f), new Vector2(SegmentLength + 0.1f, 5.8f), soil);
            Block2D(seg, "Grass", new Vector3(center, -1.35f, 5f), new Vector2(SegmentLength + 0.1f, 0.22f), grass);
            Block2D(seg, "Grass Highlight", new Vector3(center, -1.21f, 4.9f), new Vector2(SegmentLength + 0.1f, 0.08f), grassLight);
            for (int i = 0; i < 5; i++)
            {
                float x = 2f + i * 4f + (s % 2 == 0 ? 0.5f : 1.5f);
                Block2D(seg, "Flower Stem " + i, new Vector3(x, -1.02f, 3.8f), new Vector2(0.035f, 0.28f), grass);
                Circle2D(seg, "Flower " + i, new Vector3(x, -0.86f, 3.7f), new Vector2(0.16f, 0.16f), i % 2 == 0 ? new Color(1f, 0.83f, 0.3f) : new Color(1f, 0.65f, 0.73f), 8);
            }
            for (int i = 0; i < 2; i++)
            {
                float x = 5f + i * 10f + (s % 2) * 3f;
                Block2D(seg, "Tree Trunk " + i, new Vector3(x, -0.16f, 4f), new Vector2(0.3f, 1.7f), trunk);
                Circle2D(seg, "Tree Canopy A " + i, new Vector3(x, 0.9f, 3.8f), new Vector2(2.2f, 2.1f), new Color(0.25f, 0.58f, 0.3f), 9);
                Circle2D(seg, "Tree Canopy B " + i, new Vector3(x - 0.55f, 0.62f, 3.7f), new Vector2(1.5f, 1.55f), new Color(0.36f, 0.69f, 0.34f), 10);
            }
        }
        ScrollingGround scroller = parent.gameObject.AddComponent<ScrollingGround>();
        scroller.Setup(segments, SegmentLength, cameraTransform);

        Transform backdrop = new GameObject("Backdrop").transform;
        backdrop.position = cameraTransform.position;
        backdrop.SetParent(cameraTransform, true);
        Material hill = TwoDMaterial("M_2D_Hill", new Color(0.39f, 0.72f, 0.42f));
        Material hillBack = TwoDMaterial("M_2D_HillBack", new Color(0.52f, 0.79f, 0.48f));
        for (int i = 0; i < 5; i++)
        {
            float x = -22f + i * 12f;
            Circle2D(backdrop, "Far Hill " + i, new Vector3(x, 4.6f + (i % 2) * 0.5f, 30f), new Vector2(16f, 7f), hillBack.color, 1);
            Circle2D(backdrop, "Near Hill " + i, new Vector3(x + 4f, 3.2f + (i % 2) * 0.3f, 28f), new Vector2(14f, 5.5f), hill.color, 2);
        }
    }
    // =====================================================================
    // UI (세로 1080x1920)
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
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.3f;

        GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        es.transform.SetParent(parent);

        IdleHud hud = canvasGo.AddComponent<IdleHud>();
        hud.SetGame(manager);
        Transform root = canvasGo.transform;
        Color panel = new Color(0.08f, 0.1f, 0.14f, 0.92f);

        // 월드 위 레이어 (버튼보다 뒤)
        RectTransform hpLayer = Rect(root, "HP Bars", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        HpBarLayer hpBars = hpLayer.gameObject.AddComponent<HpBarLayer>();
        hpBars.SetSprite(uiSprite);
        hud.hpBars = hpBars;
        RectTransform popupLayer = Rect(root, "Popups", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        DamagePopupSpawner popups = popupLayer.gameObject.AddComponent<DamagePopupSpawner>();
        popups.SetFont(font);
        hud.damagePopups = popups;

        // ----- 상단 재화 -----
        RectTransform top = Panel(root, "Top Bar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -45f), new Vector2(0f, 90f), panel);
        hud.goldText = Label(top, "Gold", "골드 0", 32, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0.36f, 1f), new Color(1f, 0.83f, 0.3f), 30f);
        hud.gemText = Label(top, "Gems", "보석 0", 32, TextAnchor.MiddleLeft, new Vector2(0.36f, 0f), new Vector2(0.62f, 1f), new Color(0.55f, 0.85f, 1f));
        hud.powerText = Label(top, "Power", "전투력 0", 32, TextAnchor.MiddleRight, new Vector2(0.62f, 0f), new Vector2(1f, 1f), Color.white, -30f);

        // ----- 스테이지 / 진행 게이지 / 보스 도전 -----
        RectTransform stage = Panel(root, "Stage Panel", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -160f), new Vector2(-30f, 130f), new Color(0.08f, 0.1f, 0.14f, 0.75f));
        hud.stageText = Label(stage, "Stage", "1-1", 36, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0.64f, 1f), Color.white, 26f);
        RectTransform barBg = Panel(stage, "Progress", new Vector2(0.025f, 0.14f), new Vector2(0.64f, 0.44f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
        hud.progressFill = FillImage(barBg, new Color(0.95f, 0.7f, 0.2f));
        hud.progressText = Label(barBg, "Progress Text", "처치 0 / 0", 24, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Color.white);
        hud.autoBossButton = MakeButton(stage, "Auto Boss", "자동\n보스", new Vector2(0.66f, 0.1f), new Vector2(0.79f, 0.9f), 24);
        hud.bossButton = MakeButton(stage, "Boss Button", "보스\n도전", new Vector2(0.81f, 0.1f), new Vector2(0.98f, 0.9f), 30);

        // ----- 보스 HP -----
        RectTransform boss = Panel(root, "Boss Panel", new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0f, -285f), new Vector2(0f, 96f), new Color(0.25f, 0.05f, 0.05f, 0.85f));
        hud.bossPanel = boss.gameObject;
        hud.bossNameText = Label(boss, "Boss Name", "보스", 28, TextAnchor.MiddleLeft, new Vector2(0f, 0.52f), new Vector2(0.75f, 1f), Color.white, 20f);
        hud.bossTimerText = Label(boss, "Boss Timer", "40.0초", 28, TextAnchor.MiddleRight, new Vector2(0.75f, 0.52f), new Vector2(1f, 1f), new Color(1f, 0.85f, 0.4f), -20f);
        RectTransform bossBar = Panel(boss, "Boss HP", new Vector2(0.02f, 0.12f), new Vector2(0.98f, 0.48f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
        hud.bossHpFill = FillImage(bossBar, new Color(0.9f, 0.2f, 0.18f));

        // ----- 우측 토글 -----
        hud.speedButton = MakeButton(root, "Speed", "x1", new Vector2(1f, 1f), new Vector2(1f, 1f), 30, new Vector2(-75f, -400f), new Vector2(120f, 90f));
        hud.autoSkillButton = MakeButton(root, "Auto Skill", "자동\n스킬", new Vector2(1f, 1f), new Vector2(1f, 1f), 24, new Vector2(-75f, -500f), new Vector2(120f, 90f));

        // ----- 중앙 배너 -----
        hud.bannerText = Label(root, "Banner", "", 80, TextAnchor.MiddleCenter, new Vector2(0f, 0.68f), new Vector2(1f, 0.78f), Color.white);
        hud.bannerText.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3f, -3f);

        // ----- 하단 패널 -----
        RectTransform bottom = Panel(root, "Bottom Panel", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 380f), new Vector2(0f, 760f), panel);
        hud.statusText = Label(bottom, "Status", "", 26, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Color(0.88f, 0.92f, 0.88f));
        hud.statusText.rectTransform.offsetMin = new Vector2(20f, -58f);
        hud.statusText.rectTransform.offsetMax = new Vector2(-20f, -6f);

        RectTransform skills = Rect(bottom, "Skill Row", new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        skills.offsetMin = new Vector2(16f, -225f);
        skills.offsetMax = new Vector2(-16f, -62f);
        HorizontalLayoutGroup skillLayout = skills.gameObject.AddComponent<HorizontalLayoutGroup>();
        skillLayout.spacing = 12f;
        skillLayout.childControlWidth = skillLayout.childControlHeight = true;
        skillLayout.childForceExpandWidth = skillLayout.childForceExpandHeight = true;
        for (int i = 0; i < 5; i++)
            hud.skillButtons.Add(MakeButton(skills, "Skill " + i, "스킬", Vector2.zero, Vector2.one, 22, withCooldown: true));

        RectTransform rows = Rect(bottom, "Hero Rows", Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        rows.offsetMin = new Vector2(16f, 16f);
        rows.offsetMax = new Vector2(-16f, -240f);
        VerticalLayoutGroup rowLayout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rowLayout.spacing = 8f;
        rowLayout.childControlWidth = rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = true;
        for (int i = 0; i < 5; i++) hud.heroRows.Add(MakeHeroRow(rows, i));
    }

    private static HeroRowView MakeHeroRow(Transform parent, int index)
    {
        RectTransform row = Panel(parent, "Hero Row " + index, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.06f));
        var view = new HeroRowView { root = row.gameObject };
        view.chip = Panel(row, "Chip", new Vector2(0f, 0.1f), new Vector2(0.12f, 0.9f), new Vector2(12f, 0f), new Vector2(-18f, 0f), Color.white).GetComponent<Image>();
        view.nameText = Label(row, "Name", "영웅", 30, TextAnchor.LowerLeft, new Vector2(0f, 0.5f), new Vector2(0.75f, 1f), Color.white, 132f);
        view.nameText.supportRichText = true;
        view.statText = Label(row, "Stats", "", 22, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(0.75f, 0.5f), new Color(0.78f, 0.82f, 0.86f), 132f, -4f);
        view.action = MakeButton(row, "Action", "레벨업", new Vector2(0.76f, 0.1f), new Vector2(0.99f, 0.9f), 24);
        return view;
    }

    private static HudButton MakeButton(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax, int fontSize,
        Vector2? anchoredPos = null, Vector2? size = null, bool withCooldown = false)
    {
        RectTransform rect = Panel(parent, name, anchorMin, anchorMax, anchoredPos ?? Vector2.zero, size ?? Vector2.zero, new Color(0.3f, 0.6f, 0.35f));
        Image image = rect.GetComponent<Image>();
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        button.colors = colors;

        var view = new HudButton { button = button };
        if (withCooldown)
        {
            Image cd = Panel(rect, "Cooldown", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f)).GetComponent<Image>();
            cd.type = Image.Type.Filled;
            cd.fillMethod = Image.FillMethod.Vertical;
            cd.fillOrigin = (int)Image.OriginVertical.Top;
            cd.fillAmount = 0f;
            cd.raycastTarget = false;
            view.cooldownFill = cd;
        }
        view.label = Label(rect, "Label", text, fontSize, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Color.white);
        view.label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
        return view;
    }

    private static Image FillImage(Transform parent, Color color)
    {
        Image fill = Panel(parent, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, color).GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0f;
        return fill;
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

    private static GameObject LoadPrefab(string path)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) Debug.LogWarning("[IdleRpg] 프리팹 없음: " + path);
        return prefab;
    }

    private static GameObject Place(Transform parent, string path, Vector3 position, float yaw, float height)
    {
        GameObject prefab = LoadPrefab(path);
        if (prefab == null) return null;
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
        Object.DestroyImmediate(block.GetComponent<Collider>());
        return block;
    }

    private static Material TwoDMaterial(string name, Color color)
    {
        Material material = SavedMaterial(name, color);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader != null) material.shader = shader;
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Block2D(Transform parent, string name, Vector3 localPosition, Vector2 size, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Quad);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = localPosition;
        block.transform.localScale = new Vector3(size.x, size.y, 1f);
        block.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(block.GetComponent<Collider>());
    }

    private static void Circle2D(Transform parent, string name, Vector3 localPosition, Vector2 size, Color color, int order)
    {
        GameObject shape = new GameObject(name);
        shape.transform.SetParent(parent, false);
        shape.transform.localPosition = localPosition;
        shape.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer renderer = shape.AddComponent<SpriteRenderer>();
        renderer.sprite = uiSprite;
        renderer.color = color;
        renderer.sortingOrder = order;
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
        else
        {
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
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
