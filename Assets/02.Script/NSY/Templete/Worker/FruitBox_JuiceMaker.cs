using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using System.Collections;

public class FruitBox_JuiceMaker : MonoBehaviour
{
    [Header("설정")]
    [SerializeField] private Transform[] fruitPositions;
    private Stack<GameObject> fruitsInBox = new Stack<GameObject>();

    // 애니메이션 진행 중인 과일 추적
    private HashSet<GameObject> animatingFruits = new HashSet<GameObject>();

    public bool IsFull => fruitsInBox.Count >= fruitPositions.Length;
    public bool IsEmpty => fruitsInBox.Count == 0;
    public int CurrentCount => fruitsInBox.Count;

    public bool IsAnimating(GameObject fruit) => animatingFruits.Contains(fruit);
    public bool HasAnyAnimating => animatingFruits.Count > 0;

    public void AddFruit(GameObject fruit, float jumpPower = 2f, float duration = 0.3f)
    {
        if (IsFull)
        {
            Debug.LogError("상자가 가득 찼는데 과일을 추가하려 합니다!");
            return;
        }

        // 1. 스택에 추가
        fruitsInBox.Push(fruit);
        animatingFruits.Add(fruit);

        // 2. 목표 위치 가져오기
        int targetIndex = fruitsInBox.Count - 1;
        Transform targetParent = fruitPositions[targetIndex];

        // 3. 기존 애니메이션 중단
        fruit.transform.DOKill();

        // 4. 시작 위치 설정
        fruit.transform.SetParent(null);
        Vector3 startPos = GamePlayData.Player.GetComponent<PlayerCarrier>().ItemTrf.position;
        fruit.transform.position = startPos;
        fruit.transform.rotation = Quaternion.identity;
        fruit.transform.localScale = Utill_Standard.vector3one;

        // 5. 🆕 코루틴으로 애니메이션 시작 (프레임 딜레이)
        StartCoroutine(AnimateFruitToBox(fruit, startPos, targetParent, jumpPower, duration));
    }

    // 🆕 프레임 딜레이를 포함한 애니메이션
    private IEnumerator AnimateFruitToBox(GameObject fruit, Vector3 startPos, Transform targetParent, float jumpPower, float duration)
    {
        if (fruit == null) yield break;

        // 🔥 한 프레임 대기 (중요!)
        yield return null;

        // 목표 월드 위치 (이 시점에 다시 계산)
        Vector3 targetWorldPos = targetParent.position;

        bool animationCompleted = false;

        // 애니메이션 실행
        DOTween.To(() => 0f, t =>
        {
            if (fruit == null) return;

            Vector3 horizontal = Vector3.Lerp(startPos, targetWorldPos, t);
            float height = Mathf.Sin(t * Mathf.PI) * jumpPower;
            fruit.transform.position = horizontal + Vector3.up * height;
        },
        1f,
        duration)
        .SetEase(Ease.OutQuad)
        .OnComplete(() =>
        {
            animationCompleted = true;
            if (fruit != null)
            {
                StartCoroutine(FinalizeFruitPosition(fruit, targetParent, targetWorldPos));
            }
        })
        .OnKill(() =>
        {
            if (!animationCompleted && fruit != null)
            {
                StartCoroutine(FinalizeFruitPosition(fruit, targetParent, targetWorldPos));
            }
        });
    }

    // 🆕 최종 위치 설정 (여러 프레임에 걸쳐 안전하게)
    private IEnumerator FinalizeFruitPosition(GameObject fruit, Transform targetParent, Vector3 targetWorldPos)
    {
        if (fruit == null) yield break;

        // 1단계: 정확한 월드 위치로 이동
        fruit.transform.position = targetWorldPos;
        fruit.transform.rotation = Quaternion.identity;

        // 🔥 한 프레임 대기
        yield return null;

        // 2단계: 부모 설정
        fruit.transform.SetParent(targetParent, true); // worldPositionStays = true

        // 🔥 한 프레임 대기
        yield return null;

        // 3단계: 로컬 좌표 강제 설정
        fruit.transform.localPosition = Vector3.zero;
        fruit.transform.localRotation = Quaternion.identity;

        // 4단계: 스케일 조정
        var holder = fruit.GetComponent<ItemHolder>();
        if (holder != null && holder.itemData != null)
        {
            if (holder.itemData.prefabType == PoolType.Coconut)
                fruit.transform.localScale = Utill_Standard.vector3one * 0.58f;
            else if (holder.itemData.prefabType == PoolType.Apple)
                fruit.transform.localScale = Utill_Standard.vector3one * 0.7f;
            else
                fruit.transform.localScale = Utill_Standard.vector3one;
        }
        else
        {
            fruit.transform.localScale = Utill_Standard.vector3one;
        }

        // 🔥 마지막 프레임 대기
        yield return null;

        // 5단계: 다시 한번 localPosition 확인 (안전장치)
        fruit.transform.localPosition = Vector3.zero;

        // 애니메이션 완료 표시
        animatingFruits.Remove(fruit);

        Debug.Log($"[FruitBox] {fruit.name} 최종 위치: {fruit.transform.localPosition}, 부모: {fruit.transform.parent.name}");
    }

    public GameObject PopFruit()
    {
        if (IsEmpty) return null;

        GameObject fruit = fruitsInBox.Peek();

        // 애니메이션 진행 중이면 꺼낼 수 없음
        if (animatingFruits.Contains(fruit))
        {
            return null;
        }

        fruitsInBox.Pop();

        if (fruit != null)
        {
            fruit.transform.DOKill();
            animatingFruits.Remove(fruit);
        }

        return fruit;
    }

    // 강제로 모든 과일 꺼내기 (긴급 상황용)
    public GameObject ForcePopFruit()
    {
        if (IsEmpty) return null;

        GameObject fruit = fruitsInBox.Pop();

        if (fruit != null)
        {
            fruit.transform.DOKill();
            animatingFruits.Remove(fruit);
        }

        return fruit;
    }

    private void OnDestroy()
    {
        // 모든 애니메이션 정리
        StopAllCoroutines();
        foreach (var fruit in animatingFruits)
        {
            if (fruit != null)
            {
                fruit.transform.DOKill();
            }
        }
        animatingFruits.Clear();
    }
}