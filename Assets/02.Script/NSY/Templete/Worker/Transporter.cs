using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class Transporter : Worker
{
    private Vector3 _originPos;
    private HarvestableZone _targetZone;

    protected override void PostInitialize()
    {
        _originPos = this.transform.position;
        StartCoroutine(Cor_Ready());
    }

    private IEnumerator Cor_Ready()
    {
        if (_targetZone != null && _targetZone.FruitBox.IsAssignable == false)
        {
            _targetZone.FruitBox.UnassignWorker(this);
        }
        _targetZone = null;
        _juiceType = JuiceType.None;

        // 계속 박스를 탐색
        while (true)
        {
            List<HarvestableZone> candidates = new();

            // **모든 Zone 탐색**
            int count = Enum.GetValues(typeof(Utill_Eum.JuiceType)).Length;
            for (int i = 0; i < count; i++)
            {
                JuiceType juiceType = (JuiceType)i;

                int id = 0;
                switch (juiceType)
                {
                    case JuiceType.Strawberry: id = 0; break;
                    case JuiceType.Blueberry: id = 1; break;
                    case JuiceType.Lemon: id = 2; break;
                    case JuiceType.Coconut: id = 3; break;
                    case JuiceType.Apple: id = 4; break;
                }

                var treeZone = CraftManager.Instance.GetTreeZone((CRAFT_NUMBER)id);
                if (treeZone[0].TryGetComponent(out HarvestableZone zone) == false)
                    continue;

                if (zone.FruitBox == null)
                    continue;

                var box = zone.FruitBox;

                // ✅ 우선 조건: Assign 가능 + 아이템 존재
                if (box.IsAssignable && box.CurrentCount > 0)
                {
                    candidates.Add(zone);
                }

                yield return null;
            }

            // ✅ 후보가 있다면 정렬 수행
            if (candidates.Count > 0)
            {
                candidates.Sort((a, b) =>
                {
                    var boxA = a.FruitBox;
                    var boxB = b.FruitBox;

                    // 1️⃣ 저장 Full 우선
                    int fullCompare = (!boxA.IsAvailableCarry).CompareTo(!boxB.IsAvailableCarry);
                    if (fullCompare != 0) return fullCompare;

                    // 2️⃣ 보유 수량 많은 순
                    int countCompare = boxB.CurrentCount.CompareTo(boxA.CurrentCount);
                    if (countCompare != 0) return countCompare;

                    // 3️⃣ Transporter와 가까운 순
                    float distA = (a.WorkerFruitBoxPos.position - _transform.position).sqrMagnitude;
                    float distB = (b.WorkerFruitBoxPos.position - _transform.position).sqrMagnitude;
                    return distA.CompareTo(distB);
                });

                if (candidates[0].FruitBox.AssignWorker(this))
                {
                    _targetZone = candidates[0];
                    _juiceType = _targetZone.Zone_FruitType;
                    break; // ✅ 박스 선택 완료!
                }
            }

            // ✅ 후보가 없는 동안은 원위치 대기
            float threshold = 0.01f;
            if ((_transform.position - _originPos).sqrMagnitude > threshold * threshold)
            {
                Move(_originPos);
            }

            yield return null;
        }

        // ✅ 박스 선택 완료 → 이동
        StartCoroutine(MoveToFruitBox());
    }

    private IEnumerator MoveToFruitBox()
    {
        Move(_targetZone.WorkerFruitBoxPos.position);
        while(_movement.IsMove == true)
        {
            // 이동 도중 FruitBox의 개수가 0이 되면 다시 처음부터
            if (_targetZone.FruitBox.CurrentCount <= 0)
            {
                StartCoroutine(Cor_Ready());
                yield break;
            }
            yield return null;
        }

        StartCoroutine(GetFruits());
    }

    private IEnumerator GetFruits()
    {
        yield return StartCoroutine(_targetZone.FruitBox.PopItem(this.gameObject));
        yield return null;

        StartCoroutine(MoveToJuiceMaker());
    }

    private IEnumerator MoveToJuiceMaker()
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

        var juiceMaker = CraftManager.Instance.GetJuiceMaker((CRAFT_NUMBER)id);
        var component = juiceMaker.GetComponent<JuiceMaker>();
        var destination = component.TransportWokrerPosition;

        Move(destination.position);
        yield return new WaitUntil(() => _movement.IsMove == false);

        yield return null;
        StartCoroutine(PushFruitToJuiceMaker());
    }

    private IEnumerator PushFruitToJuiceMaker()
    {
        yield return new WaitUntil(() => _carrier.CurrentItemCount <= 0);
        yield return null;

        if (_targetZone.FruitBox.UnassignWorker(this) == false)
        {
            Debug.LogError($":::: 잘못된 Unassign.");
            yield break;
        }
        StartCoroutine(Cor_Ready());
    }

    // 3. 과일상자로 이동이 완료되면, 과일 상자에 담긴 과일을 획득합니다.
    // 4. 과일을 획득하면 해당 과일의 주스제작대로 이동합니다.
    // 5. 주스 제작대에 도착했으면, 주스제작대에 과일을 내려놓습니다.
    // 6. 다시 1부터 진행합니다.

    // 조건. 과일 상자
}
