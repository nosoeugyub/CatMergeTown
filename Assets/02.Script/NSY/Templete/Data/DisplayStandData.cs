using UnityEngine;
using System.Collections.Generic;
using static Utill_Eum;

[CreateAssetMenu(fileName = "New DisplayStand Data", menuName = "Stands/Display Stand Data")]
public class DisplayStandData : itemdataaaaaaaaaaaaaaaaaaaaaaaaaa
{
    [Header("진열대 정보")]
    public string standName = "기본 진열대";

    [Header("진열 규칙")]
    [Tooltip("이 리스트에 특정 주스들을 지정하면, 오직 그 주스들만 진열할 수 있습니다. 비워두면(Size 0) 모든 가공품(ProcessedGood)을 진열할 수 있습니다.")]
    public List<itemdataaaaaaaaaaaaaaaaaaaaaaaaaa> acceptedJuices;

    [Header("진열 연출 방식")]
    [Tooltip("주스가 슬롯으로 날아갈 때의 연출 방식을 지정합니다.")]
    public DisplayMethodType displayStrategy;
}