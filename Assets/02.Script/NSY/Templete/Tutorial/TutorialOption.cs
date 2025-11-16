using System;
using System.Collections.Generic;
using static Utill_Eum;



/// <summary>
/// CSV의 한 행(Row)에 해당하는 단일 튜토리얼 데이터를 나타내는 클래스.
/// </summary>
[Serializable]
public class TutorialData
{
    public int TutorialNumber;           // 0: num
    public string TitleKR;               // 1: TitleKR
    public string TitleEN;               // 2: TitleEN

    // ⭐️추가/수정 필드: 튜토리얼 완료 조건 (CSV Col 3, 4)
    public TutorialCondition Condition;   // 3: TutorialCondition
    public TutorialAction Action;         // 4: TutorialAction
    public List<TutorialClearActionType> ClearActions; // 5: 튜토리얼 끝나고의 액션 (List로 변경)

    // 보상 정보 (CSV Col 6, 7)
    public RewardType RewardType;         // 6: ReawrdType
    public int RewardCount;               // 7: RewardCount


    //튜토리얼 시작할때의 옵션
    public List<StartOptionType> TutorialStartOptions; // 8: option (CSV 파싱 시 세미콜론(;)등으로 구분된 문자열을 파싱해야 함)

}
