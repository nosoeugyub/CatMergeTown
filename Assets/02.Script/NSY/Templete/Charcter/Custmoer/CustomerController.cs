using ALBUSDEV.Sound;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Utill_Eum;

public enum CustomerAnim
{
    idle,
    walk,
    grab_idle,
    grab_walk
}

[RequireComponent(typeof(AIInteraction))]
[RequireComponent(typeof(tttttttttttttttttttttttttttttt))]
public class CustomerController : Character
{
    private AIInteraction _interaction;
    private tttttttttttttttttttttttttttttt _movement;

    private Dictionary<IInteractable, Coroutine> _runningActions = new();

    public bool IsMove => _movement != null && _movement.IsMove;
    private CustomerManager _manager;

    [Header("Customer Settings")]
    [SerializeField] private Transform handTransform; // 아이템을 붙일 손 Transform
    [SerializeField] private float itemScaleInHand = 0.8f; // 손에 들었을 때 아이템 크기
    [SerializeField] private Transform modelTrf;
    //해당 유저가 지불해야할 금액
    LargeNumber setllprice;

    protected override void Awake()
    {
        base.Awake();
        _interaction = GetComponent<AIInteraction>();
        _movement = GetComponent<tttttttttttttttttttttttttttttt>();
    } 

    public void Initialize(CustomerManager manager)
    {
        _manager = manager;
        GenerateCustomerModel();
        if (_receivedItem != null)
        {
            _receivedItem = null;
        } 
    }

    private void GenerateCustomerModel()
    {
        int random = UnityEngine.Random.Range(1, 5);
        var model = ObjectPool.Instance.GetObjectFromPool($"Visitor_Girl0{random}");
        model.transform.SetParent(modelTrf);
        model.transform.SetLocalPositionAndRotation(Utill_Standard.vector3zero, Quaternion.identity);
        model.transform.localScale = Utill_Standard.vector3one;
        characterAnimator = model.GetComponent<CharacterAnimator>();
        characterAnimator.character = this;
        handTransform = characterAnimator.HandTransform;
        model.SetActive(true);
    }

    private void Update()
    {
        if (IsMove)
        {
            StopAllActions();
        }
        else
        {
            EvaluateInteractions();
        }
    }


    private void EvaluateInteractions()
    {
        // 1. 현재 상호작용 가능한 모든 후보 목록을 가져옵니다.
        List<IInteractable> validInteractables = _interaction.GetValidInteractablesInRange();

        // 2. (새로운 행동 시작) 후보 목록에 있는데 아직 실행 중이 아니라면, 새로 시작합니다.
        foreach (var interactable in validInteractables)
        {
            if (!_runningActions.ContainsKey(interactable))
            {
                InteractionAction action = interactable.GetAction();
                if (action != null)
                {
                    Coroutine newCoroutine = StartCoroutine(ActionRoutine(interactable, action));
                    _runningActions.Add(interactable, newCoroutine);
                }
            }
        }

        // 3. (진행 중인 행동 중단) 실행 중인 액션이 더 이상 후보 목록에 없다면, 중단합니다.
        List<IInteractable> actionsToStop = _runningActions.Keys.Except(validInteractables).ToList();
        foreach (var interactable in actionsToStop)
        {
            Debug.Log($"상호작용 중단 (범위 벗어남): {interactable}");
            StopCoroutine(_runningActions[interactable]);
            _runningActions.Remove(interactable);
        }
    }

    // 각각의 액션을 실행하고, 끝나면 스스로 목록에서 제거하는 관리자 코루틴
    private IEnumerator ActionRoutine(IInteractable interactable, InteractionAction action)
    {
        // 실제 액션 코루틴을 실행하고 끝날 때까지 기다립니다.
        yield return StartCoroutine(action.Execute(this.gameObject));

        // 액션이 정상적으로 완료되면, 실행 목록에서 스스로를 제거합니다.
        if (_runningActions.ContainsKey(interactable))
        {
            _runningActions.Remove(interactable);
        }
    }

    private void StopAllActions()
    {
        if (_runningActions.Count > 0)
        {
            Debug.Log("움직임 감지! 모든 상호작용 중단.");
            foreach (var coroutine in _runningActions.Values)
            {
                StopCoroutine(coroutine);
            }
            _runningActions.Clear();
        }
    }

    public void Move(Vector3 destination, Action onComplete = null)
    {
        if (_movement == null)
        {
            if (!TryGetComponent(out _movement))
            {
                Debug.LogError($":::: Movement를 찾을 수 없습니다.");
                return;
            }
        }
        onComplete += () =>
        {
            if (_receivedItem == null)
            {
                ChangeAnimationState(CharacterAnimState.Idle);
            }
            else
            {
                ChangeAnimationState(CharacterAnimState.IdleCarriage);
            }
        };
        _movement.Move(destination, onComplete);
        CharacterAnimState newState;

        if (_receivedItem == null)
        {
            newState = CharacterAnimState.Walk;
        }
        else
        {
            newState = CharacterAnimState.WalkCarriage;
        }
        ChangeAnimationState(newState);
    }

    private GameObject _receivedItem;
    public IEnumerator ReceiveItem(GameObject item)
    {
        // 1. 손님이 잠시 대기하며 UI 연출을 보여줍니다.
        _receivedItem = item;
        var pooledObj = ObjectPool.Instance.GetObjectFromPool(PoolType.TaskGauge.ToString());
        pooledObj.gameObject.SetActive(true);
        // TaskGauge가 끝날 때까지 기다립니다.
        if (pooledObj.TryGetComponent(out TaskGauge gauge) == false)
        {
            Debug.LogError($":::: 문제 발생, Task gauge is null");
            yield break;
        }
        yield return gauge.Initialize(2f, () =>
        {
            ObjectPool.Instance.ReturnObjectToPool(pooledObj);
        }, this.transform);

        // 2. 손님의 애니메이션을 '줍는' 상태로 바꾸고, 아이템을 손으로 이동시킵니다.
        ChangeAnimationState(CharacterAnimState.IdleCarriage); // "Pickup" 애니메이션 상태가 있다고 가정

        // 애니메이션이 시작될 약간의 시간 여유
        yield return new WaitForSeconds(0.1f);

        // 아이템의 기존 애니메이션을 모두 정리하고, 손의 자식으로 만듭니다.
        item.transform.DOKill();
        item.transform.SetParent(handTransform, true);
        item.gameObject.SetActive(true);// 음료 오브젝트 활성화
        // Utill_Tween을 사용하여 아이템을 손의 중심으로 부드럽게 이동시킵니다.
        Vector3 targetLocalPos = Vector3.zero;
        targetLocalPos.y = 0.06f;

        yield return Utill_Tween.AnimateLocalJump(item, targetLocalPos, 0.1f, 0.5f, () =>
        {
            // 3. 애니메이션 완료 후, 음료수의 위치, 회전, 크기를 최종 설정합니다.
            item.transform.localPosition = targetLocalPos;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = Vector3.one * itemScaleInHand;
        });
    }

    public void Payment(MoneySpawner moneySpawner = null)
    {
        // 손님이 갖고있는 주스에대한 돈을 얻어야함 //버프류 증가는 여기서 진행해야함
        JuiceMaker juiceMaker = null;
        if (moneySpawner != null)
        {
            //switch(_receivedItem.name)
            //{
            //    case "AppleJuice":  juiceMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.AppleJuiceMaker); break;
            //    case "StrawberryJuice":  juiceMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.StBerryJuiceMaker); break;
            //    case "BlueberryJuice":  juiceMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.BlueBerryuiceMaker); break;
            //    case "LemonJucie":  juiceMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.LemonJuiceMaker); break;
            //    case "CoconutJuice":  juiceMaker = CraftManager.Instance.GetJuiceMaker(CRAFT_NUMBER.CoconumJucieMaker); break;
            //    default:
            //        Debug.LogError($":::: 잘못된 네임 {_receivedItem.name}");
            //        return;
            //}
            moneySpawner.AddMoney(setllprice);
        }
        else
        {
            CurrencyManager.Instance.AddCurrency(CurrencyType.Money, new LargeNumber(setllprice));
        }
        // 연출
        //var pool = ObjectPool.Instance.GetObjectFromPool(PoolType.Money_fx.ToString());
        //var pool = ObjectPoolManager.Instance.GetPool<ParticleSystem>(PoolType.Money_fx);
        //if (pool.TryGetComponent(out ParticleSystem particleSystem)== false)
        //{
        //    Debug.LogError($":::: particle system is null");
        //    return;
        //}
        //pool.transform.SetParent(GamePlayData.Player.transform);
        //pool.transform.SetLocalPositionAndRotation(Vector3.up*0.5f, Quaternion.identity);
        //pool.transform.localScale = Utill_Standard.vector3one * 1.5f;
        //pool.SetActive(true);



        //particleSystem.Play();

        missionClearCondition_Target tpye = missionClearCondition_Target.Strawberry;
        switch (_receivedItem.GetComponent<ItemHolder>().itemData.prefabType)
        {
          
            case PoolType.AppleJuice:
                tpye = missionClearCondition_Target.Apple;
                break;
            case PoolType.StrawberryJuice:
                tpye = missionClearCondition_Target.Strawberry;

                //튜토리얼
                GameEventManager.NotifyTutorialConditionMet(
           TutorialCondition.Counter_7,
           TutorialAction.StrawberryJuiceSell
       );

                break;
            case PoolType.BlueberryJuice:
                tpye = missionClearCondition_Target.Blueberry;
                break;
            case PoolType.LemonJucie:
                tpye = missionClearCondition_Target.Lemon ;
                break;
            case PoolType.CoconutJuice:
                tpye = missionClearCondition_Target.Coconut;
                break;
           
            default:
                break;
        }
        //미션체크
        GameEventManager.ReportAction(Utill_Eum.MissionClearConditionType.JuiceSell, tpye, 1);

        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CashRegister_v2, this.transform.position);

        //DOVirtual.DelayedCall(1.5f, () => ObjectPool.Instance.ReturnObjectToPool(pool));
    }

    //public void MoveToLeave()
    //{
    //    _manager.LeaveCustomer();
    //    Move(_manager.Exit.position, () =>
    //    {
    //        ItemHolder itemHolder = _receivedItem.GetComponent<ItemHolder>();
    //        var poolType = itemHolder.itemData.prefabType;

    //        ObjectPool.Instance.ReturnObjectToPool(_receivedItem);

    //        handTransform = null;
    //        characterAnimator.character = null;
    //        ObjectPool.Instance.ReturnObjectToPool(characterAnimator.gameObject);
    //        characterAnimator = null;
    //        _manager.Despawn(this.gameObject);
    //    });
    //}

    /// <summary>
    /// 여러 지점을 순차적으로 이동하는 코루틴
    /// </summary>
    public IEnumerator MoveAlongPath(Transform[] path)
    {
        if (path == null || path.Length == 0)
        {
            yield break;
        }

        for (int i = 0; i < path.Length; i++)
        {
            bool moveComplete = false;

            Move(path[i].position, () =>
            {
                moveComplete = true;
            });

            while(true)
            {
                if (moveComplete == true) break;
                yield return null;
            }
            //yield return new WaitUntil(() => moveComplete);

            //if (i < path.Length - 1)
            //{
            //    yield return new WaitForSeconds(0.05f);
            //}
        }
    }

    /// <summary>
    /// 맵 밖으로 퇴장
    /// </summary>
    public void MoveToLeave(SalesCounter counter = null)  // ← counter 파라미터 추가
    {
        _manager.LeaveCustomer();

        if (counter != null)
        {
            // SalesCounter에서 나가는 경우
            StartCoroutine(LeaveRoutine(counter));
        }
        else
        {
            // 직접 퇴장하는 경우 (안전장치)
            StartCoroutine(DirectLeaveRoutine());
        }
    }

    private IEnumerator LeaveRoutine(SalesCounter counter)
    {
        // ★ 1. 카운터 줄에서 나가는 경로를 따라 이동
        Transform[] exitPath = counter.GetExitPath(this);

        if (exitPath != null && exitPath.Length > 0)
        {
            Debug.Log($"{name} - 카운터 퇴장 경로 사용: {exitPath.Length}개 포인트");
            yield return MoveAlongPath(exitPath);
        }
        else
        {
            Debug.LogWarning($"{name} - 카운터 퇴장 경로가 없습니다!");
        }

        // 2. 최종 맵 밖으로 이동
        bool finalMoveComplete = false;
        Move(_manager.Exit.position, () =>
        {
            finalMoveComplete = true;
        });

        yield return new WaitUntil(() => finalMoveComplete);

        // 3. 정리
        CleanupAndDespawn();
    }

    private IEnumerator DirectLeaveRoutine()
    {
        // counter 없이 직접 퇴장
        bool finalMoveComplete = false;
        Move(_manager.Exit.position, () =>
        {
            finalMoveComplete = true;
        });

        yield return new WaitUntil(() => finalMoveComplete);

        CleanupAndDespawn();
    }

    private void CleanupAndDespawn()
    {
        if (_receivedItem != null)
        {
            ItemHolder itemHolder = _receivedItem.GetComponent<ItemHolder>();
            var poolType = itemHolder.itemData.prefabType;

            ObjectPool.Instance.ReturnObjectToPool(_receivedItem);
        }

        handTransform = null;

        if (characterAnimator != null)
        {
            characterAnimator.character = null;
            ObjectPool.Instance.ReturnObjectToPool(characterAnimator.gameObject);
            characterAnimator = null;
        }

        _manager.Despawn(this.gameObject);
    }

    internal void Init_Pay(LargeNumber price)
    {
        setllprice = price;
    }


    public float QueueJoinTime { get; private set; }

    public void SetQueueJoinTime(float time)
    {
        QueueJoinTime = time;
    }
}
