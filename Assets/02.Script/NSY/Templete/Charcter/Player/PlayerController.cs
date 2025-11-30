using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GameEventManager;
using static Utill_Eum;

[RequireComponent(typeof(PlayerInputHandler))]
[RequireComponent(typeof(PlayerInteraction), typeof(PlayerMovement))]
public class PlayerController : Character
{
    public Animator animator;

    [Header("Dependencies")]
    private PlayerInputHandler inputHandler; // 조이스틱 대신 InputHandler 사용
    private PlayerInteraction interaction;
    private PlayerMovement movement;
    private PlayerCarrier carrier;



    [Header("Interaction Settings")]
    [SerializeField, Tooltip("아이템을 연속으로 줍는 시간 간격 (초)")]
    private float pickupInterval = 0.2f;
    private float pickupCooldownTimer = 0f;

    // 상태 관리
    private Dictionary<IInteractable, (Coroutine Coroutine, InteractionAction Action)> runningActions = new Dictionary<IInteractable, (Coroutine, InteractionAction)>();

    private bool isInteracting = false;
    private bool isControlEnabled = true; // 이벤트로 제어되는 입력 활성화 여부

    // 그룹 수확 관련
    private IInteractable groupHarvestTrigger = null;

    // 이동 중인지 판단 (InputHandler의 입력값 확인)
    public bool IsTryingToMove => inputHandler != null && inputHandler.InputValue != Vector2.zero;

    // 최적화를 위한 Animator 파라미터 해시값 캐싱
    private readonly int hashSeedValue = Animator.StringToHash("SeedValue");
    private const string UPPER_BODY_LAYER_NAME = "SeedBody";
    private int upperBodyLayerIndex = -1;

    protected override void Awake()
    {
        base.Awake();
        // 컴포넌트 가져오기
        inputHandler = GetComponent<PlayerInputHandler>();
        interaction = GetComponent<PlayerInteraction>();
        movement = GetComponent<PlayerMovement>();
        carrier = GetComponent<PlayerCarrier>();

        // [추가] 레이어 인덱스 찾아오기
        if (animator != null)
        {
            upperBodyLayerIndex = animator.GetLayerIndex(UPPER_BODY_LAYER_NAME);
        }
    }

    private void OnEnable()
    {
        // 게임 이벤트 구독
        GameEventManager.CharacterStopEvent += OnCharacterStop;
        GameEventManager.CharacterPlayEvent += OnCharacterPlay;

        // E키 입력 이벤트 구독 (InputHandler에서 발생)
        if (inputHandler != null)
        {
            inputHandler.OnInteractEvent += OnInteractKeyPressed;
            inputHandler.OnInventoryEvent += HandleInventoryToggle;
        }
    }

    private void OnDisable()
    {
        GameEventManager.CharacterStopEvent -= OnCharacterStop;
        GameEventManager.CharacterPlayEvent -= OnCharacterPlay;

        if (inputHandler != null)
        {
            inputHandler.OnInteractEvent -= OnInteractKeyPressed;
            inputHandler.OnInventoryEvent -= HandleInventoryToggle;
        }
    }

    #region Game Events & Input

    private void OnCharacterPlay(GameObject character)
    {
        isControlEnabled = true;
    }

    private void OnCharacterStop(GameObject character)
    {
        isControlEnabled = false;
        movement.StopMoving(); // 즉시 정지
    }

    // E키가 눌렸을 때 호출되는 함수
    private void OnInteractKeyPressed()
    {
        if (!isControlEnabled) return;

        // E키를 눌렀을 때 수행할 상호작용 (수동 모드) 시도
        TryStartManualInteraction();
    }
    private void HandleInventoryToggle()
    {
        ObjectPool.Instance.GetObjectFromPool("Inventroy");
        // 싱글톤 인스턴스를 통해 호출
        InventorySystem.Instance.ToggleInventory();
    }

    #endregion

    private void Update()
    {
        // 1. 쿨타임 업데이트
        if (pickupCooldownTimer > 0) pickupCooldownTimer -= Time.deltaTime;

        if (!isControlEnabled) return;

        bool isMoving = IsTryingToMove;

        // 2. 지속적인 상호작용 상태 관리 (중단 로직 & 자동 줍기 등)
        HandleContinuousInteractions(isMoving);

        // 3. 이동 처리 (InputHandler의 값을 Movement로 전달)
        if (isMoving)
        {
            movement.Move(inputHandler.InputValue);
        }
        else
        {
            movement.StopMoving();
        }

        // 4. 애니메이션 처리
        UpdateAnimationState(isMoving);
    }

    #region Interaction Logic (상호작용)

    // 매 프레임 체크해야 하는 로직 (자동 줍기, 액션 중단 체크)
    private void HandleContinuousInteractions(bool isMoving)
    {
        // A. 유효하지 않거나 중단해야 할 액션 정리 (Cleanup)
        CleanupInvalidActions(isMoving);

        // B. 자동 상호작용 (아이템 줍기 등 E키 없이 되는 것들)
        TryAutoInteractions(isMoving);
    }

    private void CleanupInvalidActions(bool isMoving)
    {
        List<IInteractable> actionsToStop = new List<IInteractable>();

        foreach (var entry in runningActions)
        {
            IInteractable target = entry.Key;
            InteractionAction action = entry.Value.Action;

            // 1. 그룹 수확 중인 나무는 개별 중단 X (Trigger가 관리)
            if (target is FruitTree) continue;

            // 2. 액션이 더 이상 유효하지 않음
            if (target.GetAction() == null)
            {
                actionsToStop.Add(target);
                continue;
            }

            // 3. 이동 시 중단 로직
            if (isMoving)
            {
                // 줍기(Pickup)나 수확(Harvest) 같은 즉발성/그룹 액션이 아니면 이동 시 취소
                bool isInstantAction = action is PickupAction || target is FruitTree;

                if (!isInstantAction)
                {
                    actionsToStop.Add(target);
                }
            }
        }

        foreach (var target in actionsToStop)
        {
            StopAction(target);
        }
    }

    // 아이템 줍기 등 "자동"으로 일어나는 상호작용
    private void TryAutoInteractions(bool isMoving)
    {
        // 쿨타임 중이면 패스
        if (pickupCooldownTimer > 0) return;

        IInteractable bestInteractable = interaction.GetBestInteractable();
        if (bestInteractable == null) return;

        InteractionAction action = bestInteractable.GetAction();

        // PickupAction인 경우에만 자동으로 시작
        if (action != null && action is PickupAction)
        {
            if (!runningActions.ContainsKey(bestInteractable))
            {
                StartAction(bestInteractable, action);
            }
        }
    }

    // E키를 눌렀을 때 실행되는 로직 (나무 베기 등)
    private void TryStartManualInteraction()
    {
        // 이동 중이라면 수동 상호작용 제한 (필요에 따라 제거 가능)
        if (IsTryingToMove) return;

        EquipmentType equippedTool = GetEquippedToolType();
        IInteractable bestInteractable = interaction.GetBestInteractable();

        if (equippedTool != EquipmentType.None)
        {
            // [도구 모드] 도구 액션 실행
            StartToolAction(ActionType.Gather, bestInteractable, OnToolActionComplete);
        }
        else
        {
            // [맨손 모드]
            if (bestInteractable == null) return;
            if (runningActions.ContainsKey(bestInteractable)) return; // 이미 실행 중

            // 1. 그룹 수확 (나무) - 트리거
            if (bestInteractable is FruitTree)
            {
                // 이미 다른 그룹 수확 중인지 체크
                if (!runningActions.Keys.Any(k => k is FruitTree))
                {
                    TryStartGroupHarvest(bestInteractable);
                }
                return;
            }

            // 2. 일반 상호작용 (대화, 상자 열기 등 - Pickup 제외)
            InteractionAction action = bestInteractable.GetAction();
            if (action != null && !(action is PickupAction))
            {
                StartAction(bestInteractable, action);
            }
        }
    }

    private void TryStartGroupHarvest(IInteractable triggerTarget)
    {
        var validHarvestables = interaction.GetValidInteractablesInRange()
                                           .Where(i => i is FruitTree)
                                           .ToList();

        if (validHarvestables.Count > 0)
        {
            groupHarvestTrigger = triggerTarget;
            InteractionAction groupAction = new HarvestAction(validHarvestables);
            StartAction(triggerTarget, groupAction);
        }
    }

    private void StartAction(IInteractable interactable, InteractionAction action)
    {
        if (!(action is PickupAction))
        {
            isInteracting = true;
        }
        else
        {
            pickupCooldownTimer = pickupInterval; // 줍기 쿨타임 적용
        }

        Coroutine co = StartCoroutine(ActionRoutine(interactable, action));
        runningActions.Add(interactable, (co, action));
    }

    private void StopAction(IInteractable interactable)
    {
        if (runningActions.TryGetValue(interactable, out var info))
        {
            info.Action.Stop();
            if (info.Coroutine != null) StopCoroutine(info.Coroutine);
            runningActions.Remove(interactable);
        }

        if (runningActions.Count == 0) isInteracting = false;
    }

    private void StopGroupHarvest()
    {
        if (groupHarvestTrigger != null)
        {
            StopAction(groupHarvestTrigger);
            groupHarvestTrigger = null;
        }
    }

    private IEnumerator ActionRoutine(IInteractable interactable, InteractionAction action)
    {
        bool naturallyFinished = false;
        try
        {
            yield return action.Execute(this.gameObject);
            naturallyFinished = true;
        }
        finally
        {
            if (naturallyFinished)
            {
                if (action is HarvestAction) StopGroupHarvest();
                else StopAction(interactable);
            }
        }
    }

    private void OnToolActionComplete()
    {
        isInteracting = false;
    }

    #endregion

    #region Animation Logic (애니메이션)

    private void UpdateAnimationState(bool isMoving)
    {
        if (isInteracting && !isMoving) return;

        // 1. 현재 장착된 도구 확인 (밭을 나가면 None이 됨)
        EquipmentType equippedTool = GetEquippedToolType();
        bool isCarryingJuice = (carrier != null) && carrier.IsCarryingBox;

        // ============================================================
        // ⭐️ [핵심 수정] Seed일 때만 상체 켜기(1), 아니면 끄기(0)
        // ============================================================
        if (animator != null && upperBodyLayerIndex != -1)
        {
            if (equippedTool == EquipmentType.Seed)
            {
                // 밭 안: 상체 분리 ON
                animator.SetLayerWeight(upperBodyLayerIndex, 1f);

                float targetValue = isMoving ? 0.5f : 0f;
                animator.SetFloat(hashSeedValue, targetValue);
            }
            else
            {
                // ⭐️⭐️ 밭 밖: 여기가 실행되어야 정상으로 돌아옵니다! ⭐️⭐️
                // 상체 분리 OFF (다시 전신 애니메이션 사용)
                animator.SetLayerWeight(upperBodyLayerIndex, 0f);

                // 파라미터도 0으로 초기화
                animator.SetFloat(hashSeedValue, 0f);
            }
        }

        // 2. 하체(전신) 애니메이션 상태 결정
        CharacterAnimState newState;

        if (equippedTool == EquipmentType.None)
        {
            // ⭐️ 밭을 나가면 equippedTool이 None이 되므로 이쪽으로 들어옵니다.
            if (isMoving)
                newState = isCarryingJuice ? CharacterAnimState.CarrageJuice_Walk : CharacterAnimState.Run;
            else
                newState = isCarryingJuice ? CharacterAnimState.CarrageJuice_Idle : CharacterAnimState.Idle;
        }
        else
        {
            var toolStates = DetermineToolAnimationState(equippedTool);

            // Seed일 때는 하체는 기본 걷기 사용
            if (equippedTool == EquipmentType.Seed && isMoving)
            {
                newState = CharacterAnimState.Walk;
            }
            else
            {
                newState = isMoving ? toolStates.WalkState : toolStates.IdleState;
            }
        }

        ChangeAnimationState(newState);
    }



    private (CharacterAnimState IdleState, CharacterAnimState WalkState) DetermineToolAnimationState(EquipmentType toolType)
    {
        return toolType switch
        {
            EquipmentType.Vaccum => (CharacterAnimState.VaccumIdle, CharacterAnimState.VaccumWalk),
            EquipmentType.Cutter => (CharacterAnimState.CutterIdle, CharacterAnimState.CutterWalk),
            EquipmentType.RodStrategy => (CharacterAnimState.pick_top, CharacterAnimState.pick_top),
            EquipmentType.Seed => (CharacterAnimState.Sowing_idle, CharacterAnimState.Sowing_Walk),
            EquipmentType.WateriongPot => (CharacterAnimState.Watering_Idle, CharacterAnimState.Watering_Walk),
            EquipmentType.Kick => (CharacterAnimState.Kick, CharacterAnimState.Walk),
            _ => (CharacterAnimState.Idle, CharacterAnimState.Walk),
        };
    }

    #endregion


}