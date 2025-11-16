using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GameEventManager;
using static Utill_Eum;

[RequireComponent(typeof(PlayerInteraction), typeof(PlayerMovement))]
public class PlayerController : Character
{
    [Header("Pickup Settings")]
    [SerializeField]
    [Tooltip("아이템을 연속으로 줍는 시간 간격 (초)")]
    private float pickupInterval = 0.2f;
    private float pickupCooldownTimer = 0f;

    private PlayerInteraction interaction;
    private PlayerMovement movement;
    private PlayerCarrier carrier;
    [SerializeField] private JoystickController joystick;

    private Dictionary<IInteractable, (Coroutine Coroutine, InteractionAction Action)> runningActions = new Dictionary<IInteractable, (Coroutine, InteractionAction)>();
    private bool isInteracting = false; // private으로 변경하여 외부에서의 수정을 막음

    public bool IsTryingToMove() => joystick.InputDirection != Vector2.zero;

    // 💡 추가: 현재 그룹 수확이 진행 중인지 추적하는 변수 (Group Harvest 전용)
    private HarvestAction currentGroupHarvestAction = null;

    // 💡 추가: 그룹 수확을 유발한 트리거 IInteractable
    private IInteractable groupHarvestTrigger = null;

    protected override void Awake()
    {
        base.Awake();
        interaction = GetComponent<PlayerInteraction>();
        movement = GetComponent<PlayerMovement>();
        carrier = GetComponent<PlayerCarrier>();

        GameEventManager.CharacterStopEvent += CharterStop; //캐릭터 이동을 금지하는 이벤트
        GameEventManager.CharacterPlayEvent += CharterPlay; //캐릭터 이동을 허용하는 이벤트
    }

    private void CharterPlay(GameObject character)
    {
        if (joystick != null)
        {
            joystick.EnableJoystick();
        }
    }

    private void CharterStop(GameObject character)
    {
        if (joystick != null)
        {
            joystick.DisableJoystick();
        }
    }

    private void Update()
    {
        //if (UnityEngine.InputSystem.Keyboard.current.dKey.wasPressedThisFrame)
        //{
        //    DB.DataManager.User.SelectedStage = Stage.TTest;
        //    DB.DataManager.SaveUser();
        //}
        //if (UnityEngine.InputSystem.Keyboard.current.fKey.wasPressedThisFrame)
        //{
        //    DB.DataManager.Tutorial.TutorialCount++;
        //}

        if (pickupCooldownTimer > 0)
        {
            pickupCooldownTimer -= Time.deltaTime;
        }

        bool isMoving = IsTryingToMove();

        // ✅ 1. 상호작용 상태를 먼저 결정하고 업데이트합니다.
        // 이 메소드 안에서 isInteracting이 true로 바뀔 수 있습니다.
        HandleInteractions(isMoving);

        // ✅ 2. 업데이트된 isInteracting 상태를 기반으로 애니메이션과 이동을 처리합니다.
        if (isMoving)
        {
            movement.HandleMovement(joystick.InputDirection);
        }
       

        // isInteracting이 HandleInteractions에 의해 이미 true로 바뀐 후이므로,
        // 이 프레임에서 else 구문으로 들어가지 않아 애니메이션이 덮어씌워지지 않습니다.
        if (isInteracting)
        {
            // 상호작용 중에는 Action이 애니메이션을 제어하므로 아무것도 하지 않습니다.
            HandleToolAnimation(isMoving);
        }
        else
        {
            HandleToolAnimation(isMoving);
        }
    }

    private void HandleInteractions(bool isMoving)
    {
        // 💡 1. [공통 로직] (모드와 상관없이) 플레이어 기준 유효 상호작용 대상을 먼저 가져옵니다.
        List<IInteractable> validInteractables = interaction.GetValidInteractablesInRange();

        // 1. '새로운 시작' 로직 (bestInteractable은 내부적으로 validInteractables를 사용합니다)
        IInteractable bestInteractable = interaction.GetBestInteractable();
        // 💡 2. [공통 로직] '중단' 로직을 먼저 수행합니다.
        // (이 로직은 'MANUAL MODE'의 runningActions만 관리합니다)
        List<IInteractable> actionsToStop = new List<IInteractable>();

        // B. 이동 시 중단 (Pickup/Harvest 제외)
        if (isMoving)
        {
            foreach (var runningAction in runningActions)
            {
                if (!(runningAction.Key is ItemPickup) && !(runningAction.Key is FruitTree) && !actionsToStop.Contains(runningAction.Key))
                {
                    actionsToStop.Add(runningAction.Key);
                }
            }
        }

        // C. 대상이 유효하지 않을 때 (GetAction == null)
        foreach (var entry in runningActions)
        {
            if (entry.Key is FruitTree) { continue; } // 그룹 수확 예외

            if (entry.Key.GetAction() == null && !actionsToStop.Contains(entry.Key))
            {
                actionsToStop.Add(entry.Key);
            }
        }

        // 최종 중단 실행
        foreach (var interactable in actionsToStop.Distinct())
        {
            StopAction(interactable);
        }

        // 💡 3. [분기 로직] '새로운 시작' 로직을 모드에 따라 분리합니다.
        EquipmentType equippedTool = GetEquippedToolType();

        if (equippedTool != EquipmentType.None)
        {
            // ✅ --- [TOOL MODE] ---
            // 💡 요청하신 대로 'validInteractables' (플레이어 범위의 목록)를 넘겨줍니다.
            StartToolAction(ActionType.Gather, bestInteractable, OnToolActionComplete);
        }
        else
        {
            // ✅ --- [MANUAL MODE] ---

            if (bestInteractable == null)
            {
                return;
            }

            // 2. 그룹 Harvest 중복 방지
            bool isHarvestingAlready = runningActions.Keys.Any(i => i is FruitTree);
            if (isHarvestingAlready)
            {
                return;
            }

            // 3. 그룹 Harvest 시작 (validInteractables 목록을 사용)
            if (bestInteractable is FruitTree)
            {
                List<IInteractable> validHarvestables = validInteractables
                  .Where(i => i is FruitTree)
                  .ToList();

                if (validHarvestables.Count > 0)
                {
                    InteractionAction groupAction = new HarvestAction(validHarvestables);
                    StartAction(bestInteractable, groupAction);
                    return;
                }
            }

            // 4. 기존 단일 액션 시작 (Pickup 등)
            if (!runningActions.ContainsKey(bestInteractable))
            {
                InteractionAction action = bestInteractable.GetAction();
                if (action != null)
                {
                    if (bestInteractable is FruitTree) { return; } // 위에서 처리

                    if (action is PickupAction)
                    {
                        StartAction(bestInteractable, action);
                    }
                    else if (!(action is PickupAction) && !isMoving)
                    {
                        StartAction(bestInteractable, action);
                    }
                }
            }
        } // else (MANUAL MODE) 끝
    }

    private void StartAction(IInteractable interactable, InteractionAction action)
    {
        if (!(action is PickupAction))
        {
            isInteracting = true;
        }

        if (action is PickupAction)
        {
            pickupCooldownTimer = pickupInterval;
        }
        Coroutine newCoroutine = StartCoroutine(ActionRoutine(interactable, action));
        runningActions.Add(interactable, (newCoroutine, action));
    }

    private void StopAction(IInteractable interactable)
    {
        // ✅ TryGetValue로 (코루틴, 액션) 쌍을 가져옵니다.
        if (runningActions.TryGetValue(interactable, out var runningActionInfo))
        {
            // 이 때, actor는 자기 자신(this.gameObject)입니다.
            runningActionInfo.Action.Stop();

            // 그 다음에 코루틴을 멈춥니다.
            StopCoroutine(runningActionInfo.Coroutine);

            runningActions.Remove(interactable);

            if (runningActions.Count == 0)
            {
                isInteracting = false;
            }
        }
    }

    private void StopGroupHarvest()
    {
        if (groupHarvestTrigger == null) return;

        // 💡 트리거 IInteractable을 사용하여 StopAction을 호출하여 정리합니다.
        // 이 StopAction이 runningActions에서 트리거를 제거하고 isInteracting을 false로 만듭니다.
        StopAction(groupHarvestTrigger);

        // 플래그 초기화
        currentGroupHarvestAction = null;
        groupHarvestTrigger = null;
    }

    private IEnumerator ActionRoutine(IInteractable interactable, InteractionAction action)
    {
        bool naturallyFinished = false;
        try
        {
            yield return action.Execute(this.gameObject);
            naturallyFinished = true; // 코루틴이 자연스럽게 끝났을 때만 true
        }
        finally
        {
            if (runningActions.ContainsKey(interactable))
            {
                // 🚨 자연 종료 시, StopAction을 통해 확실하게 Cleanup을 수행합니다.
                if (naturallyFinished)
                {
                    // 💡 핵심 수정: 그룹 HarvestAction인지 확인하고 전용 cleanup 메서드 호출
                    if (action is HarvestAction)
                    {
                        // HarvestAction이므로, StopGroupHarvest를 호출하여 트리거와 플래그를 모두 정리합니다.
                        StopGroupHarvest();
                    }
                    else
                    {
                        // 기존의 단일 액션 cleanup 로직
                        StopAction(interactable);
                    }
                }
                else // 강제 중단(StopCoroutine)된 경우
                {
                    // 강제 중단 시 이미 HandleInteractions에서 StopAction이 호출되었을 수 있지만,
                    // 안전을 위해 다시 확인하고 제거합니다.
                    runningActions.Remove(interactable);

                    if (runningActions.Count == 0)
                    {
                        isInteracting = false;
                    }
                }
            }
        }
    }



    private void HandleToolAnimation(bool isMoving)
    {
        // 1. Character에서 현재 장착된 도구의 타입을 가져옵니다.
        EquipmentType equippedTool = GetEquippedToolType();

        CharacterAnimState newState;

        //// PlayerCarrier.cs의 IsCarryingBox (주스 스택 여부)를 확인합니다.
        bool isCarryingJuice = (carrier != null) && carrier.IsCarryingBox;

        if (equippedTool == EquipmentType.None)
        {
            // 2. 도구가 장착되지 않았을 때의 기본 로직 (기존 isCarryingInHands 로직 유지)
            bool isCarryingInHands = (carrier != null)/* && carrier.IsCarryingAtLocation(Utill_Eum.StackLocation.Hands)*/ && false;

            if (isMoving)
            {
                // newState = isCarryingInHands ? CharacterAnimState.WalkCarriage : CharacterAnimState.Walk;
                newState = isCarryingJuice ? CharacterAnimState.CarrageJuice_Walk : CharacterAnimState.Walk;
                
            }
            else
            {
                newState = isCarryingJuice ? CharacterAnimState.CarrageJuice_Idle : CharacterAnimState.Idle;
            }
        }
        else
        {
            // 3. 도구 타입에 따라 애니메이션 상태를 결정합니다.
            (CharacterAnimState IdleState, CharacterAnimState WalkState) toolAnimStates = DetermineToolAnimationState(equippedTool);

            if (isMoving)
            {
                newState = toolAnimStates.WalkState;
            }
            else
            {
                newState = toolAnimStates.IdleState;
            }
        }

        ChangeAnimationState(newState);
    }

    /// <summary>
    /// 장착된 도구 타입에 따른 Idle/Walk 애니메이션 상태를 결정합니다.
    /// </summary>
    private (CharacterAnimState IdleState, CharacterAnimState WalkState) DetermineToolAnimationState(EquipmentType toolType)
    {
        switch (toolType)
        {
            case EquipmentType.Vaccum: // 예: 청소기
                return (CharacterAnimState.VaccumIdle, CharacterAnimState.VaccumWalk);
            case EquipmentType.Cutter:
                return (CharacterAnimState.CutterIdle, CharacterAnimState.CutterWalk);
            case EquipmentType.RodStrategy:
                return (CharacterAnimState.pick_top , CharacterAnimState.pick_top);
            case EquipmentType.Seed:
                return (CharacterAnimState.Sowing_idle, CharacterAnimState.Sowing_Walk);
            case EquipmentType.WateriongPot:
                return (CharacterAnimState.Watering_Idle, CharacterAnimState.Watering_Walk);
            case EquipmentType.Kick:
                return (CharacterAnimState.Kick, CharacterAnimState.Walk);
            default:
                // 알 수 없는 도구 타입은 기본 Idle/Walk로 폴백
                return (CharacterAnimState.Idle, CharacterAnimState.Walk);
        }
    }


    #region 도구 관련
    private void OnToolActionComplete()
    {
        isInteracting = false;
    }


    #endregion

}