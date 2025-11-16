using UnityEngine;
using static Utill_Eum;

/// <summary>
/// 튜토리얼의 목표물이 되는 오브젝트에 부착합니다.
/// (예: StrawberryZone, StrawberryJuiceMaker 등)
/// 카메라나 화살표가 이 오브젝트를 찾아 참조합니다.
/// </summary>
public class TutorialTarget : MonoBehaviour
{
    public TutorialCondition Condition;

    // 필요시 카메라가 바라볼 위치, 화살표가 생성될 위치를
    // 오프셋으로 지정할 수 있습니다.
    public Vector3 CameraFocusOffset ;
    public Vector3 ArrowSpawnTutorialOffset ; //화f살표가 튜토리얼을 가리킬떄 생성되는 위치

}