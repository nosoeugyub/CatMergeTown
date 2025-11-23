using ALBUSDEV.Sound;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.GridBrushBase;
using static Utill_Eum;
public abstract class Character : MonoBehaviour
{
    [Header("Visual Effects")]
    public CharacterSeeding characterSeeding;
    
    public HarvestableZone CurrentZone { get; private set; }
    [Space(10)]
    public ToolComponent[] tools;
    private PlayerInteraction playerInteraction;
    public float moveSpeed;
    public CharacterAnimator characterAnimator; // 애니메이션 전문가에 대한 참조
    private IPlayerable _currentTool;
    protected virtual void Awake()
    {
        // PlayerInteraction 컴포넌트 참조 가져오기
        if (playerInteraction == null)
        {
            playerInteraction = GetComponent<PlayerInteraction>();
        }
    }
    /// <summary>
    /// 캐릭터의 애니메이션 상태를 변경합니다.
    /// </summary>
    /// <param name="newState">새로운 애니메이션 상태</param>
    public virtual void ChangeAnimationState(CharacterAnimState newState)
    {
        if (characterAnimator != null)
        {
            characterAnimator.ChangeState(newState);
        }
    }
    /// <summary>
    /// 특정 행동 애니메이션을 재생합니다.
    /// </summary>
    /// <param name="triggerName">재생할 애니메이션의 트리거 이름</param>
    public virtual void PlayActionAnimation(string triggerName)
    {
        if (characterAnimator != null)
        {
            characterAnimator.SetTrigger(triggerName);
        }
    }
    /// <summary>
    /// 새로운 장비를 장착합니다.
    /// </summary>
    /// <param name="tooltype">장착할 장비의 데이터.</param>
    internal void EquipTool(EquipmentType tooltype)
    {
        // 1. 기존 장비 해제 (현재 장비가 있다면 해제)
        if (_currentTool != null)
        {
            // :전구: 현재 장착된 장비의 타입을 UnequipTool에 전달하여 해제 로직 실행
            UnequipTool();
            playerInteraction.UpdateInteractionRange(null);
        }
        // 2. tools 배열에서 EquipmentData.type과 일치하는 ToolComponent를 찾습니다.
        ToolComponent targetTool = null;
        EquipmentData equipmentData = null;
        if (true)
        {
        }
        foreach (ToolComponent tool in tools)
        {
            if (tool == null) continue;
            // :전구: ToolComponent가 IEquipable을 구현하고, 그 타입이 원하는 타입과 일치하는지 확인
            if (tool._epuipmenttpye == tooltype)
            {
                targetTool = tool;
                equipmentData = targetTool._data;
                break;
            }
        }
        // 3. 찾은 ToolComponent를 활성화하고 현재 장비로 설정합니다.
        if (targetTool != null)
        {
            // :전구: 중요: toolData로 초기화 (Init은 한 번만 되어야 하지만, 안전을 위해 호출할 수 있습니다.)
            targetTool.Initialize(equipmentData);
            targetTool.OnEquip(); // 모델 활성화, 자식 GameObject 활성화 로직이 여기에 포함됨
            _currentTool = targetTool;
            playerInteraction.UpdateInteractionRange(targetTool);
        }
        else
        {
        }
    }
    /// <summary>
    /// 현재 장착된 장비를 해제합니다.
    /// </summary>
    internal void UnequipTool() // requiredEquipment는 선택적 조건으로 간주
    {
        if (_currentTool == null) return;
        // :전구: requiredEquipment가 현재 장비와 일치하는지 확인하는 로직 추가 가능
        _currentTool.OnUnequip();
        // 장비 GameObject 제거 (MonoBehaviour로 캐스팅하여 Destroy)
        //Destroy((_currentTool as MonoBehaviour)?.gameObject);
        _currentTool = null;
        playerInteraction.UpdateInteractionRange(null);
        Debug.Log("장비 해제 완료.");
        if (soundid != DEFAULT_SOUND_ID)
        {
            SoundManager.Instance.StopSFX(soundid);
            soundid = DEFAULT_SOUND_ID;
        }
    }
    /// <summary>
    /// 장착된 장비를 사용하여 특정 동작(수확/채집)을 시작합니다.
    /// </summary>
    public void StartToolAction(ActionType action, IInteractable targets, Action onComplete)
    {
        if (_currentTool == null)
        {
            Debug.Log("장착된 장비가 없어 기본 동작으로 대체됩니다.");
            // 장비가 없을 경우 기본 애니메이션 실행 후 콜백 호출 로직 추가 가능
            onComplete?.Invoke();
            return;
        }
        // :전구: 장비 사용 애니메이션 트리거 설정 (캐릭터 애니메이터가 장비 사용 애니메이션을 가집니다.)
        // PlayActionAnimation(_currentTool.GetComponent<ToolComponent>().toolData.animationTrigger);
        // 장비의 사용 코루틴 실행
        StartCoroutine(_currentTool.UseTool(action, targets, onComplete));
    }
    /// <summary>
    /// 현재 장착된 도구의 타입을 안전하게 반환합니다.
    /// </summary>
    public EquipmentType GetEquippedToolType()
    {
        if (_currentTool == null)
        {
            return EquipmentType.None; // 도구가 없으면 None 반환
        }
        // IEquipable 인터페이스를 통해 타입을 가져옵니다.
        return _currentTool.GetType();
    }
    public ToolComponent Get_CharacterToolCompoment()
    {
        if (_currentTool == null)
            return null;
        if (_currentTool is ToolComponent toolComponent)
            return toolComponent;
        return null;
    }
    /// <summary>
    /// :전구: [추가] 플레이어가 들어간 Zone을 설정합니다.
    /// </summary>
    public void SetCurrentZone(HarvestableZone zone)
    {
        CurrentZone = zone;
    }
    private long soundid = DEFAULT_SOUND_ID;
    private const long DEFAULT_SOUND_ID = 99999;
    /// <summary>
    /// 애니메이션 이벤트로 호출되는 함수 (애니메이션 클립에 설정 필요)
    /// </summary>
    public void kickStack()
    {
        if (CurrentZone != null)
        {
            //나뭇잎 떨어지는 이펙트
            CurrentZone.Tree_ShakeAndEffect();
        }
        else
        {
            return;
        }
    }
    public void Kick_Sound()
    {
        if (soundid == DEFAULT_SOUND_ID)
        {
            soundid = SoundManager.Instance.PlaySFXAndGetHandle(SFX.SE_Kick, this.transform.position);
        }
    }
    public void Set_Speed(float _speed)
    {
        int _maxItemCount = 50;
        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
        int totalItemCount = (int)number.Value;
        int _currentItemCount = totalItemCount;
        _currentItemCount = Mathf.Clamp(_currentItemCount, 0, _maxItemCount);
        if (_currentItemCount >= _maxItemCount) //가득찼으면
        {
            moveSpeed = 3;
            return;
        }
        moveSpeed = _speed;
    }

    public void TriggerSeedingVisual()
    {
        if (characterSeeding != null)
        {
            characterSeeding.SpreadSeed();
        }
    }
}