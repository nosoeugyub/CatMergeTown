// FruitAnimationHandler.cs
using UnityEngine;
using DG.Tweening;

public class FruitAnimationHandler : MonoBehaviour
{
    // 현재 이 오브젝트에서 실행 중인 메인 시퀀스를 저장합니다.
    public Sequence CurrentSequence { get; set; }
}