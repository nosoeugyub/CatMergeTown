using System;
using UnityEngine;

/// <summary>
/// JuiceMaker에서 제작(craft)에 사용되는 연출을 구현하는 클래스입니다.
/// </summary>
public abstract class JuiceCraftProduction: MonoBehaviour
{
    /// <summary>
    /// 주스 제작 연출 시작
    /// </summary>
    /// <param name="fruit">제작에 사용될 주스 오브젝트</param>
    public abstract void StartProduction(GameObject fruit);

    /// <summary>
    /// 주스 제작 연출 종료
    /// </summary>
    /// <param name="onComplete">종료 후 실행될 행동</param>
    public abstract void StopProduction(Action onComplete = null);
}

