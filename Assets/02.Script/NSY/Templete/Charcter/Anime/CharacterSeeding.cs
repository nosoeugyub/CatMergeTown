using UnityEngine;
using DG.Tweening; // DOTween을 사용하기 위해 필수입니다.
using ALBUSDEV.Sound;

public class CharacterSeeding : MonoBehaviour
{
    [Header("씨앗 생성 설정")]
    [Tooltip("씨앗이 생성될 위치 (캐릭터 앞쪽 빈 오브젝트)")]
    [SerializeField] private Transform seedSpawnPoint;
    [Tooltip("한 번에 뿌릴 씨앗의 최소 개수")]
    [SerializeField] private int minSeedCount = 10;
    [Tooltip("한 번에 뿌릴 씨앗의 최대 개수")]
    [SerializeField] private int maxSeedCount = 20;

    [Header("씨앗 스케일 설정")]
    [Tooltip("씨앗의 최소 크기")]
    [SerializeField] private float minSeedScale = 0.8f;
    [Tooltip("씨앗의 최대 크기")]
    [SerializeField] private float maxSeedScale = 1.2f;

    [Header("씨앗 흩뿌리기 연출 설정")]
    [Tooltip("씨앗이 퍼지는 부채꼴의 총 각도")]
    [SerializeField] private float spreadAngle = 90f;
    [Tooltip("씨앗이 날아가는 최소 거리")]
    [SerializeField] private float minSpreadDistance = 1.5f;
    [Tooltip("씨앗이 날아가는 최대 거리")]
    [SerializeField] private float maxSpreadDistance = 3.0f;
    [Tooltip("씨앗이 점프하는 높이")]
    [SerializeField] private float jumpPower = 0.5f;
    [Tooltip("씨앗이 땅에 떨어지기까지 걸리는 시간")]
    [SerializeField] private float jumpDuration = 0.6f;


    /// <summary>
    /// 캐릭터 기준 앞방향으로 다수의 씨앗을 뿌립니다. (애니메이션 이벤트에서 호출)
    /// </summary>
    public void SpreadSeed()
    {
        if (seedSpawnPoint == null)
        {
            Debug.LogError("Seed Spawn Point가 할당되지 않았습니다!");
            return;
        }
       // _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Sowing, this.transform.position);

        // 1. n~M 개 사이의 랜덤 갯수 만큼 생성
        int seedCount = Random.Range(minSeedCount, maxSeedCount + 1);

        for (int i = 0; i < seedCount; i++)
        {
            var seed = ObjectPool.Instance.GetObjectFromPool(PoolType.FruitSeed.ToString());
            if (seed == null) continue;

            seed.SetActive(true);
            seed.transform.DOKill(); // 이전 트윈 애니메이션이 남아있을 경우를 대비해 초기화

            // 2. 해당 오브젝트도 N에서 M 사이에 있는 크기로 조절
            float randomScale = Random.Range(minSeedScale, maxSeedScale);
            seed.transform.localScale = Vector3.one * randomScale;
            seed.transform.position = seedSpawnPoint.position;

            // 3. 플레이어 앞방향 기준으로 부채꼴 모양으로 씨가 흩어져 땅에 떨어지는 연출 (닷트윈)

            // 3-1. 부채꼴 각도 내에서 랜덤한 방향 각도 계산
            float angle = Random.Range(-spreadAngle / 2, spreadAngle / 2);
            Quaternion rotation = Quaternion.Euler(0, angle, 0);

            // 3-2. 캐릭터의 앞 방향을 기준으로 회전하여 최종 방향 결정
            Vector3 direction = rotation * this.transform.forward;

            // 3-3. 랜덤한 거리를 곱하여 최종 목표 위치 계산
            float distance = Random.Range(minSpreadDistance, maxSpreadDistance);
            Vector3 endPosition = seedSpawnPoint.position + direction * distance;
            endPosition.y = 0f;
            // 3-4. DOTween 시퀀스로 점프와 회전 애니메이션을 동시에 실행
            Sequence seedSequence = DOTween.Sequence();

            // 점프 애니메이션 (포물선)
            seedSequence.Append(
                seed.transform.DOJump(
                    endPosition,    // 목표 위치
                    jumpPower,      // 점프 높이
                    1,              // 점프 횟수
                    jumpDuration    // 점프 시간
                ).SetEase(Ease.OutQuad) // 부드럽게 떨어지는 효과
            );

            // 공중에서 무작위로 회전하는 애니메이션 (점프와 동시 진행)
            seedSequence.Insert(0,
                seed.transform.DORotate(new Vector3(Random.Range(180, 360), Random.Range(180, 360), Random.Range(180, 360)), jumpDuration, RotateMode.FastBeyond360)
                .SetEase(Ease.Linear)
            );

            // 4. 2초뒤에 회수 
            // 애니메이션이 끝나고 2초 뒤가 아니라, 생성된 시점부터 정확히 2초 뒤에 실행됩니다.
            DOVirtual.DelayedCall(3.0f, () =>
            {
                // 2초 뒤에 씨앗이 다른 이유로 비활성화/파괴되었을 수 있으므로 안전 확인
                if (seed != null && seed.activeInHierarchy)
                {
                    ObjectPool.Instance.ReturnObjectToPool(seed);
                }
            });
        }
    }
}
