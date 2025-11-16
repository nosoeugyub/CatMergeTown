// Harvester.cs (전체 코드 수정본)

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DG.Tweening;
using static Utill_Eum;


#if UNITY_EDITOR
using UnityEditor;
#endif

public class Harvester : Worker
{
    private List<HarvestableZone> _harvestableZones = new();
    private List<(HarvestableZone zone, FruitTree tree)> _paths = new();

    // ⭐️ 1. 순찰 반경 (새치기 검사 시 사용)
    private const float PATROL_CHECK_RADIUS = 3.0f;

    protected override void PostInitialize()
    {
        StartCoroutine(Cor_Ready());
    }

    private IEnumerator Cor_Ready()
    {
        int id = 0;
        switch (_juiceType)
        {
            case Utill_Eum.JuiceType.Strawberry: id = 0; break;
            case Utill_Eum.JuiceType.Blueberry: id = 1; break;
            case Utill_Eum.JuiceType.Lemon: id = 2; break;
            case Utill_Eum.JuiceType.Coconut: id = 3; break;
            case Utill_Eum.JuiceType.Apple: id = 4; break;
        }

        while (true)
        {
            var treeZone = CraftManager.Instance.GetTreeZone((CRAFT_NUMBER)id);
            if (treeZone != null && treeZone.Count > 0)
            {
                _harvestableZones.Clear();
                foreach (var craft in treeZone)
                    if (craft.TryGetComponent(out HarvestableZone harvestZone))
                        _harvestableZones.Add(harvestZone);

                StartCoroutine(MoveToEmptySeedSlotPos());
                yield break;
            }
            yield return Utill_Standard.WaitForSec1;
        }
    }

    // 1. 경로 생성 및 행동 분기
    private IEnumerator MoveToEmptySeedSlotPos()
    {
        _paths.Clear();
        _harvestableZones.Sort((a, b) => a.PathPriority.CompareTo(b.PathPriority));
        foreach (var zone in _harvestableZones)
        {
            List<FruitTree> trees = new List<FruitTree>();
            foreach (var obj in zone.zoneInteractables)
                if (obj.TryGetComponent<FruitTree>(out var tree))
                    trees.Add(tree);
            trees.Sort((a, b) => a.PathPriority.CompareTo(b.PathPriority));
            foreach (var tree in trees)
                _paths.Add((zone, tree));
        }

        yield return null;

        if (_harvestableZones == null || _harvestableZones.Count == 0)
        {
            StartCoroutine(Cor_Ready());
            yield break;
        }

        // ⭐️ --- [핵심 수정] ---
        // Zone 타입이 아닌 '현재 상태'로 행동 결정
        var currentState = _harvestableZones[0].CurrentState;

        // ⭐️ A. 밭(Farming) 전용 로직
        if (_harvestableZones[0].zoneType == Utill_Eum.ZoneType.Farming)
        {
            if (currentState is Farming_SeedingState)
            {
                // 1. 씨앗 심기 상태 -> '씨앗 심기 순찰' 시작
                Debug.Log("Harvester: 밭이 '씨앗 심기' 상태입니다. 씨앗 심기 순찰을 시작합니다.");
                StartCoroutine(Cor_PatrolAndSowSeeds());
            }
            else
            {
                // 2. 성장 중이거나 수집 상태 -> '수확 대기/순찰' 시작
                Debug.Log("Harvester: 밭이 '성장/수집' 상태입니다. '수확'을 대기/시작합니다.");
                StartCoroutine(MoveToFruitPos());
            }
        }
        // ⭐️ B. 그 외 (과수원 등)
        else
        {
            // 과수원은 기존 로직 (씨앗 심기 AI 없음)
            StartCoroutine(MoveToGrowWaitingPos());
        }
    }

    // 2-A. 밭 씨앗 심기 전용 순찰 (Farming Only)
    private IEnumerator Cor_PatrolAndSowSeeds()
    {
        // 1. 씨앗 도구 장착
        EquipTool(EquipmentType.Seed);

        for (int i = 0; i < _paths.Count; i++)
        {
            var path = _paths[i];
            var targetTree = path.tree;
            var targetZone = path.zone;

            // ⭐️ 1. 현재 상태가 SeedingState인지 확인하고, 상태 객체를 가져옵니다.
            if (targetZone.CurrentState is not Farming_SeedingState seedingState)
            {
                Debug.Log("Harvester: 씨앗 심기 중 플레이어가 완료! 순찰을 중단하고 수확 대기로 전환합니다.");
                UnequipTool(); // 씨앗 도구 해제
                StartCoroutine(MoveToFruitPos()); // 수확 대기 시작
                yield break;
            }

            // (IsSeeding 함수가 '심겨졌으면 true'를 반환한다고 가정)
            if (seedingState.IsSeeding(targetTree.gameObject))
            {
                Debug.Log($"Harvester (Sowing): {i}번 목표({targetTree.name})는 이미 심어져서 건너뜁니다.");
                continue;
            }

            // 3. 이동
            Move(targetTree.PathPoint.position);

            // 4. "이동 중 검사" (플레이어 새치기)
            while (_movement.IsMove == true)
            {
                // ⭐️ 상태 변경 실시간 감지 (새로운 SeedingState 객체로 갱신 필요)
                if (targetZone.CurrentState is not Farming_SeedingState updatedSeedingState)
                {
                    _movement.StopMove();
                    Debug.Log("Harvester: 이동 중 상태 변경 감지! 순찰 중단.");
                    UnequipTool();
                    StartCoroutine(MoveToFruitPos());
                    yield break;
                }

                // 이동 중 새치기 검사
                if (updatedSeedingState.IsSeeding(targetTree.gameObject))
                {
                    Debug.Log($"Harvester (Sowing): 이동 중 {i}번 목표({targetTree.name})가 '새치기' 당했습니다! 이동 중단.");
                    _movement.StopMove();
                    break;
                }
                yield return null;
            }
            
        }

        // 순찰이 모두 끝났다면 (플레이어가 완료 안 함)
        UnequipTool();
        StartCoroutine(MoveToFruitPos()); // 수확 대기 시작
    }


    // 2-B. 과수원 순찰 (Orchard Only)
    private IEnumerator MoveToGrowWaitingPos()
    {
        for (int i = 0; i < _paths.Count; i++)
        {
            var path = _paths[i];
            var targetTree = path.tree;
            var targetZone = path.zone;

            yield return new WaitUntil(() => targetZone.FruitBox.IsAvailableCarry == true);

            // "이동 전 검사"
            bool hasTreeAction = (targetTree.GetAction() != null);
            bool hasNearbyItems = !hasTreeAction && targetZone.HasCollectableItemsNear(targetTree.PathPoint.position, PATROL_CHECK_RADIUS);
            if (!hasTreeAction && !hasNearbyItems)
            {
                Debug.Log($"Harvester (Orchard): {i}번 목표({targetTree.name})는 이미 완료되어 건너뜁니다.");
                continue;
            }

            // ⭐️ 과수원 상태에 따라 필요한 도구 장착 (예시)
            if (targetZone.CurrentState is Orchard_CollectingState)
                EquipTool(EquipmentType.Kick); // (예시: 발차기)
            else if (targetZone.CurrentState is Orchard_WateringState)
                EquipTool(EquipmentType.WateriongPot); // (예시: 물뿌리개)


            Move(targetTree.PathPoint.position);

            // "이동 중 검사"
            while (_movement.IsMove == true)
            {
                bool isTreeStillValid = (targetTree.GetAction() != null);
                bool areItemsStillValid = !isTreeStillValid && targetZone.HasCollectableItemsNear(targetTree.PathPoint.position, PATROL_CHECK_RADIUS);

                if (!isTreeStillValid && !areItemsStillValid)
                {
                    _movement.StopMove();
                    break;
                }

                if (_carrier.IsAvailableCarry == false)
                {
                    UnequipTool(); // ⭐️ 상자 가기 전 도구 해제
                    yield return StartCoroutine(PopItemsAndReturn(targetTree.PathPoint.position));
                    // ⭐️ 돌아왔으니 도구 다시 장착 (다음 루프에서 장착됨)
                }

                yield return null;
            }

            // 도착 후 작업 대기
            if (_movement.IsMove == false && (targetTree.GetAction() != null || targetZone.HasCollectableItemsNear(targetTree.PathPoint.position, PATROL_CHECK_RADIUS)))
            {
                float timeout = 10f;
                float timer = 0f;
                while ((targetTree.GetAction() != null || targetZone.HasCollectableItemsNear(targetTree.PathPoint.position, PATROL_CHECK_RADIUS)) && timer < timeout)
                {
                    yield return null;
                    timer += Time.deltaTime;
                }
            }

            // 작업 끝났으니 도구 해제
            UnequipTool();

            // Orchard 상태 대기 로직
            if (path.zone.zoneType == Utill_Eum.ZoneType.Orchard)
            {
                if (path.zone.CurrentState is Orchard_WateringState)
                    yield return new WaitUntil(() => path.zone.CurrentState is Orchard_GrowingState);
                else if (path.zone.CurrentState is Orchard_CollectingState)
                    yield return new WaitUntil(() => path.zone.kickStackAmount == -1);
                else if (path.zone.CurrentState is Orchard_GrowingState)
                    continue;
            }
        }

        yield return StartCoroutine(MoveToOriginPos());
        StartCoroutine(Cor_Ready());
    }

    // 2-C. 밭 수확 (Farming Only)
    private IEnumerator MoveToFruitPos()
    {
        // 1. 수집 상태가 될 때까지 대기
        yield return new WaitUntil(() => _harvestableZones[0].CurrentState is Farming_CollectingState);

        // 2. ⭐️ 청소기 장착
        EquipTool(EquipmentType.Vaccum);

        // 3. 전체 위치 순회
        for (int i = 0; i < _paths.Count; i++)
        {
            var path = _paths[i];
            var targetTree = path.tree;
            var targetZone = path.zone;

            yield return new WaitUntil(() => targetZone.FruitBox.IsAvailableCarry == true);

            // "이동 전 검사"
            bool hasNearbyItems = targetZone.HasCollectableItemsNear(targetTree.PathPoint.position, PATROL_CHECK_RADIUS);

            if (!hasNearbyItems)
            {
                Debug.Log($"Harvester (Farming): {i}번 목표({targetTree.name})는 아이템이 없어 건너뜁니다.");
                continue;
            }

            Move(targetTree.PathPoint.position);

            // "이동 중 검사"
            while (_movement.IsMove == true)
            {
                bool areItemsStillValid = targetZone.HasCollectableItemsNear(targetTree.PathPoint.position, PATROL_CHECK_RADIUS);

                if (!areItemsStillValid)
                {
                    Debug.Log($"Harvester (Farming): 이동 중 {i}번 목표({targetTree.name}) 아이템이 '새치기' 당했습니다! 이동 중단.");
                    _movement.StopMove();
                    break;
                }

                if (_carrier.IsAvailableCarry == false)
                {
                    // ⭐️ 청소기 든 채로 상자에 감
                    yield return StartCoroutine(PopItemsAndReturn(targetTree.PathPoint.position));
                }
                yield return null;
            }
        }
        yield return null;

        // 4. ⭐️ 순찰 끝났으니 청소기 해제
        UnequipTool();

        yield return StartCoroutine(MoveToFruitBoxPos());
        yield return StartCoroutine(PopItemsAtBox()); // (남은 아이템 버리기)
        yield return StartCoroutine(MoveToOriginPos());
        StartCoroutine(Cor_Ready());
    }

    // --- (PopItemsAndReturn, PopItemsAtBox, MoveTo... 등 나머지 헬퍼 함수들은 동일) ---

    private IEnumerator MoveToFruitBoxPos()
    {
        Move(_harvestableZones[0].WorkerFruitBoxPos.position);
        yield return new WaitUntil(() => _movement.IsMove == false);
    }

    private IEnumerator MoveToOriginPos()
    {
        Move(_harvestableZones[0].WorkerOriginPos.position);
        yield return new WaitUntil(() => _movement.IsMove == false);
    }

    private IEnumerator PopItemsAndReturn(Vector3 returnPosition)
    {
        _movement.StopMove();

        Move(_harvestableZones[0].WorkerFruitBoxPos.position);
        yield return new WaitUntil(() => _movement.IsMove == false);

        yield return StartCoroutine(PopItemsAtBox());

        Move(returnPosition);
        yield return new WaitUntil(() => _movement.IsMove == false);
    }

    private IEnumerator PopItemsAtBox()
    {
        int count = _carrier.CurrentItemCount;
        for (int i = 0; i < count; i++)
        {
            yield return new WaitUntil(() => _harvestableZones[0].FruitBox.IsAvailableCarry == true);
            //var item = _carrier.PopItem(Utill_Eum.ItemCategory.RawMaterial);
            //if (item != null)
            //{
            //    yield return StartCoroutine(_harvestableZones[0].FruitBox.AddItem(item));
            //}
        }
    }


    private IEnumerator MoveToFruitBoxStackPos()
    {
        yield return null;
    }

#if UNITY_EDITOR
    // ... (OnDrawGizmos) ...
#endif
}