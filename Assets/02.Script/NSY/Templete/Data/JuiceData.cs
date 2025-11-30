using UnityEngine;

[CreateAssetMenu(fileName = "New Juice Recipe", menuName = "Crafting/Juice Recipe")]
public class JuiceData : itemdataaaaaaaaaaaaaaaaaaaaaaaaaa
{
    //주스를 구성하는 데이터 목록
    [Header("레시피 정보")]
    [Tooltip("제작에 필요한 과일 아이템 데이터")]
    public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa requiredFruit;

    [Tooltip("주스 1개를 만드는 데 필요한 과일 개수")]
    public int fruitPerJuice = 3;

    [Tooltip("제작 결과물인 주스 아이템 데이터")]
    public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa resultingJuice;

    [Header("주스 1개 만드는 데 걸리는 과일 갯수")]
    public int elementcount ;
}
