// Scripts/Equipment/EquipmentData.cs
using UnityEngine;
using static Utill_Eum;

[System.Serializable]
public class EquipmentData 
{
    [Header("도구 타입(청소기 / 바구니 등등..")]
    public EquipmentType type;
    [Header("도구의 채집/수확 /All  타입")]
    public ActionType availableActions; // 이 장비가 수행 가능한 역할
    public string prefabname;          // 장비 모델 이름 (플레이어 손에 쥐여질)

    [Header("DOTween & VFX Settings")]
    public float actionDuration = 0.5f; // 장비 사용 애니메이션/딜레이 시간
    public string animationTrigger = "UseTool"; // 장비 사용 애니메이션 트리거


    // 💡 코드에서 동적으로 인스턴스를 생성할 전략 필드
    private IActionStrategy _strategyInstance;

    // 💡 도구 타입에 따라 전략 인스턴스를 반환하는 메서드
    public IActionStrategy GetStrategy()
    {
        if (_strategyInstance == null)
        {
            // 💡 도구 타입에 따라 전략 인스턴스를 생성하는 팩토리 로직을 추가
            switch (this.type)
            {
                case EquipmentType.Vaccum: // 청소기
                    _strategyInstance = new VacuumStrategy();
                    break;
                case EquipmentType.RodStrategy: // 막대기
                    _strategyInstance = new RodStrategy();
                    break;
                case EquipmentType.None:
                    break;
                case EquipmentType.Cutter:
                    _strategyInstance = new CutterStartegy();
                    break;
                default:

                    break;
            }
        }
        return _strategyInstance;
    }


}

