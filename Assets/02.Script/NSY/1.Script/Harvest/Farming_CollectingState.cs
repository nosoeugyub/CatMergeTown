// Farming_CollectingState.cs (전체 수정본)
using ALBUSDEV.Sound;
using System.Collections;
using System.Collections.Generic;
using System.Linq; // ⭐️ 실시간 아이템 목록 관리를 위해 Linq 추가
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;

public class Farming_CollectingState : ZoneState
{
    // ⭐️ 1. 현재 밭에 떨어진 실제 아이템 목록 (실시간으로 관리됨)
    public List<IInteractable> DroppedItems { get; private set; }
    private readonly object _lock = new object(); // 리스트 동시 접근 방지용

    // ⭐️ 2. 생성자 변경: 이제 '수집할 아이템 목록'을 반드시 받아야 함
    public Farming_CollectingState(HarvestableZone zone, List<IInteractable> itemsToCollect) : base(zone)
    {
        // 3. 받은 목록을 저장 (null일 경우 빈 리스트 생성)
        this.DroppedItems = itemsToCollect ?? new List<IInteractable>();
    }

    private Dictionary<Character, CancellationTokenSource> ctsDict = new();

    private Coroutine _coroutine;

    public override void Enter()
    {
        Debug.Log("FarmingZone: 수집 상태 진입");

        int totalDroppedFruits = 0;
        lock (_lock)
        {
            // ⭐️ 4. (안전 장치) 목록에서 null이거나 파괴된 아이템 제거
            DroppedItems = DroppedItems.Where(item => item != null && (item as MonoBehaviour) != null).ToList();
            totalDroppedFruits = DroppedItems.Count;
        }

        // 5. 수집해야 할 과일 수 설정
        zone.currentProgress = 0;
        zone.requiredProgress = totalDroppedFruits;

        // 6. Zone에 *이미* 들어와 있는 캐릭터들의 상태 갱신
        if (zone.PlayerCararcterInZone != null)
        {
            // 플레이어는 즉시 청소기 장착 및 속도 조절
            OnPlayerTrigger(zone.PlayerCararcterInZone, true);
        }
        if (zone.WorkerCharacterInZone != null)
        {
            // 워커는 속도만 조절
            OnPlayerTrigger(zone.WorkerCharacterInZone, true);
        }

        if (_coroutine != null)
        {
            zone.StopCoroutine(_coroutine);
            _coroutine = null;
        }
        _coroutine = zone.StartCoroutine(Cor_Update());
    }

    public override void Execute() { }

    public override void Exit()
    {
        // ⭐️ 상태가 끝날 때, 모든 캐릭터의 사운드를 정리하고 속도를 복구
        if (ctsDict.Count > 0)
        {
            foreach (var kv in ctsDict)
            {
                kv.Value.Cancel();
            }
            ctsDict.Clear();
        }

        if (zone.PlayerCararcterInZone != null)
        {

            if (ctsDict.TryGetValue(zone.PlayerCararcterInZone, out CancellationTokenSource cts))
            {
                cts.Cancel();
                ctsDict.Remove(zone.PlayerCararcterInZone);
            }
        }
        if (zone.WorkerCharacterInZone != null)
        {

            if (ctsDict.TryGetValue(zone.WorkerCharacterInZone, out CancellationTokenSource cts))
            {
                cts.Cancel();
                ctsDict.Remove(zone.WorkerCharacterInZone);
            }
        }


    }

    public override void OnProgressReport(Utill_Eum.ZoneStateEvent eventType, GameObject reporter)
    {
        if (eventType == Utill_Eum.ZoneStateEvent.Collectiong)
        {
            // --- [🚀 NEW VALIDATION (새 검증)] ---

            // 1. 'reporter'(수집된 과일)에서 ItemPickup 컴포넌트를 가져옵니다.
            ItemPickup itemPickup = reporter.GetComponent<ItemPickup>();
            if (itemPickup == null)
            {
                // 픽업 정보가 없는 아이템(예: 풀에서 잘못 나옴)이면 무시
                return;
            }

            // 2. [!!!] 아이템에 각인된 "출신 Zone"이
            // 3. [!!!] 현재 이 상태가 관리하는 Zone(this.zone)과 일치하는지 확인합니다.
            if (itemPickup.OriginZone != this.zone)
            {
                // 일치하지 않으면 (예: 1번 밭에 서서 2번 밭의 사과를 주움)
                return;
            }

            // --- [검증 통과] ---
            // 이 Zone에서 생성된 올바른 과일이 맞습니다.

            zone.currentProgress++;

            // (필요 시 % 게이지 업데이트)

            // 모든 과일 수집 완료
            if (zone.currentProgress >= zone.requiredProgress)
            {
                // 사이클 초기화 (첫 상태로 복귀)
                zone.ChangeState(new Farming_SeedingState(zone));
                if (_coroutine != null)
                {
                    zone.StopCoroutine(_coroutine);
                    _coroutine = null;
                }
            }
        }
    }


    public override void OnPlayerTrigger(Character character, bool isEnter)
    {
        // ⭐️ 8. [핵심 수정] 캐릭터의 레이어를 검사하여 로직 분리
        if (isEnter)
        {
            // --- 캐릭터 진입 ---
            if (character.gameObject.layer == LayerMask.NameToLayer("Player"))
            {
                if (character.GetComponent<PlayerCarrier>().IsAvailableCarry == false)
                {
                    character.UnequipTool();
                    if (ctsDict.TryGetValue(character, out CancellationTokenSource cts_2))
                    {
                        cts_2.Cancel();
                        ctsDict.Remove(character);
                    }
                    return;
                }

                // ⭐️ 'Player' 전용 로직
                character.EquipTool(Utill_Eum.EquipmentType.Vaccum);

                CancellationTokenSource cts = new();
                if (!ctsDict.ContainsKey(character))
                {
                    _ = SoundManager.Instance.PlaySFXLoop(SFX.SE_Vacuum, cts, character.transform);
                    ctsDict.Add(character, cts);
                }
            }
            if (character.gameObject.layer == LayerMask.NameToLayer("Worker"))
            {
                // ⭐️ 'Worker' 전용 로직
                character.EquipTool(Utill_Eum.EquipmentType.Vaccum);
            }
        }
        else
        {
            // --- 캐릭터 이탈 ---
            if (character.gameObject.layer == LayerMask.NameToLayer("Player"))
            {
                // ⭐️ 'Player' 전용 로직
                character.UnequipTool();

                if (ctsDict.TryGetValue(character, out CancellationTokenSource cts))
                {
                    cts.Cancel();
                    ctsDict.Remove(character);
                }
            }
         
        }
    }

    private IEnumerator Cor_Update()
    {
        yield return new WaitForSeconds(5f); // 초기 대기 (예: 스폰 시간 확보)

        while (true)
        {
            // ✅ 1. 과일 이름 결정
            string targetName = zone.Zone_FruitType switch
            {
                Utill_Eum.JuiceType.Strawberry => "Strawberry",
                Utill_Eum.JuiceType.Blueberry => "Blueberry",
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(targetName))
            {
                Debug.LogWarning("Zone_FruitType이 올바르지 않습니다.");
                yield break;
            }

            // ✅ 2. 모든 Transform 수집 (비활성화 포함 + DontDestroyOnLoad 포함)
            var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();

            // ✅ 3. 루트(부모가 없는) 오브젝트 중에서 이름이 일치하는 것만 필터링
            var matchingRoots = allTransforms
                .Where(t =>
                    t != null &&
                    t.parent == null &&                           // 루트 오브젝트만
                    t.name == targetName &&                       // 이름 일치
                    t.gameObject.hideFlags == HideFlags.None &&   // 에디터 숨김 객체 제외
                    (Application.isPlaying == false || t.gameObject.scene.isLoaded || string.IsNullOrEmpty(t.gameObject.scene.name)) // 런타임 기준
                )
                .ToList();

            int count = matchingRoots.Count;

            // ✅ 4. 아무 오브젝트도 없으면 상태 전환
            if (count <= 0)
            {
                Debug.Log($"[Cor_Update] 루트(비활성 포함)에 '{targetName}' 오브젝트 없음 → 시딩 상태로 전환");
                zone.ChangeState(new Farming_SeedingState(zone));
                yield break;
            }

            // ✅ 5. 너무 자주 돌지 않도록 대기
            yield return new WaitForSeconds(0.5f);
        }
    }




}