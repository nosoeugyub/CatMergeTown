using ALBUSDEV.Sound;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.TextCore.Text;

public class Orchard_CollectingState : ZoneState
{
    public Orchard_CollectingState(HarvestableZone zone) : base(zone) { }




    private Dictionary<Character, CancellationTokenSource> ctsDict = new();

    public override void Enter()
    {
        //주워야할 코코넛 갯수 
        int totalDroppedFruits = 0;
        foreach (var Tree in zone.zoneInteractables)
        {
            FruitTree frutitrtree = Tree.GetComponent<FruitTree>();
            if (frutitrtree != null)
            {
                int fruit = frutitrtree.attachedFruits.Count;
                totalDroppedFruits += fruit; //
            }
            //발차기 트리거 비활성화
            frutitrtree.KickTrigger?.gameObject.SetActive(false);

        }
        //나무 변수 초기화
        zone.currentProgress = 0;
        zone.requiredProgress = totalDroppedFruits;

        // 6. Zone에 *이미* 들어와 있는 캐릭터들의 상태 갱신
        if (zone.PlayerCararcterInZone != null)
        {
            // 플레이어는 즉시 청소기 장착 및 속도 조절
            zone.PlayerCararcterInZone.Set_Spped(1.5f);
            OnPlayerTrigger(zone.PlayerCararcterInZone, true);
        }
        if (zone.WorkerCharacterInZone != null)
        {
            // 워커는 속도만 조절
            zone.WorkerCharacterInZone.Set_Spped(1.5f);
            OnPlayerTrigger(zone.WorkerCharacterInZone, true);
        }

    }

    public override void Execute() 
    {
        if (zone.currentProgress >= zone.requiredProgress)
        {
            // 사이클 초기화 (첫 상태로 복귀)
            zone.ChangeState(new Orchard_CollectingState(zone));
        }
    }

    public override void Exit() 
    {
        foreach (var Tree in zone.zoneInteractables)
        {
            FruitTree frutitrtree = Tree.GetComponent<FruitTree>();
            //발차기 트리거 비활성화
            frutitrtree.KickTrigger?.gameObject.SetActive(false);
        }

        if (zone.PlayerCararcterInZone != null)
        {
            zone.PlayerCararcterInZone.Set_Spped(3f);
            if (ctsDict.TryGetValue(zone.PlayerCararcterInZone, out CancellationTokenSource cts))
            {
                cts.Cancel();
                ctsDict.Remove(zone.PlayerCararcterInZone);
            }
        }
        if (zone.WorkerCharacterInZone != null)
        {
            zone.WorkerCharacterInZone.Set_Spped(3f);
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
            if (itemPickup.OriginZone.gameObject.name != this.zone.gameObject.name)
            {
                //일치하지않은대신 해단 zone의 숫자를 올림
                itemPickup.OriginZone.currentProgress++;
                return;
            }

            // --- [검증 통과] ---
            // 이 Zone에서 생성된 올바른 과일이 맞습니다.

            zone.currentProgress++;
            // 모든 과일 수집 완료
            if (zone.currentProgress >= zone.requiredProgress)
            {
                // 사이클 초기화 (첫 상태로 복귀)
                zone.ChangeState(new Orchard_GrowingState(zone));
            }
        }
    }

    public override void OnPlayerTrigger(Character character, bool isEnter)
    {
        // 6. 플레이어에게 청소기 장착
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
                character.Set_Spped(1.5f);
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
                character.Set_Spped(3);
                if (ctsDict.TryGetValue(character, out CancellationTokenSource cts))
                {
                    cts.Cancel();
                    ctsDict.Remove(character);
                }
            }

        }

    }
}