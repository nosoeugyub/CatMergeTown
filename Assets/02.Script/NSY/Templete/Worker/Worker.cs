using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Utill_Eum;

public abstract class Worker: AIController
{
    private int _level;
    private WorkerStatus _status;

    protected JuiceType _juiceType;
    protected WorkType _workType;
    public WorkType CurrentWorkType => _workType;
    private int _count;

    private PlayerInteraction _interaction;
    protected tttttttttttttttttttttttttttttt _movement;
    protected PlayerCarrier _carrier;

    private Dictionary<IInteractable, Coroutine> _runningActions = new();
    private bool _isInitialize = false;
    public bool IsMove => _movement != null && _movement.IsMove;

    protected Transform _transform;

    public void Initialize(JuiceType juiceType, WorkType workType, int count = 1)
    {
        if (_isInitialize == true) return;
        _isInitialize = true;
        // 저장된 데이터로부터 워커 데이터 받아오기
        // 지금은 임시 데이터
        WorkerStatus status = new WorkerStatus(1, 1);
        _status = status;
        _level = 1;

        _juiceType = juiceType;
        _workType = workType;
        _count = count;

        _interaction = GetComponent<PlayerInteraction>();
        _movement = GetComponent<tttttttttttttttttttttttttttttt>();
        _carrier = GetComponent<PlayerCarrier>();

        _transform = this.transform;
        GetComponent<Collider>().isTrigger = true;
        _movement.StopMove();

        PostInitialize();    
    }

    protected abstract void PostInitialize();

    protected override void Update()
    {
        if (_isInitialize == false) return;
        base.Update();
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
        onComplete += () => ChangeAnimationState(CharacterAnimState.Idle);
        _movement.Move(destination, onComplete);
        CharacterAnimState newState = CharacterAnimState.Walk;

        ChangeAnimationState(newState);
    }
}
