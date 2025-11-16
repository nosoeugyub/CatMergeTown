// JumpDisplayStrategy.cs (수정)
using System.Collections;
using UnityEngine;
using DG.Tweening;

public class JumpDisplayStrategy : IDisplayStrategy
{
    private float duration = 0.5f;
    private float jumpPower = 1f;

    public IEnumerator Display(GameObject item, Vector3 startPos, Transform targetSlot, float targetScale)
    {
        // 1. 아이템 활성화 (부모 설정 전에!)
        item.gameObject.SetActive(true);
        // 3. ⭐ 월드 좌표로 점프 애니메이션 (startPos → targetSlot.position)
        yield return Utill_Tween.AnimateWorldJump(item, targetSlot.position, duration, jumpPower, () =>
        {
            // 4. 애니메이션 완료 후 부모 설정 및 로컬 좌표 고정
            item.transform.SetParent(targetSlot, true);
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = Vector3.one;
        });

        // 5. 슬롯 활성화
        targetSlot.gameObject.SetActive(true);
    }
}