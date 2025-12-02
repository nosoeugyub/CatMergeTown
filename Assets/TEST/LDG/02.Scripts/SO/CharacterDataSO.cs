using UnityEngine;

[CreateAssetMenu(fileName = "NewCharacterData", menuName = "BattleData/Character Data")]
public class CharacterDataSO : ScriptableObject
{
    //캐릭터 기본 정보
    [SerializeField] private CharacterStats characterStatus;
    public CharacterStats GetStat()
    {
       return characterStatus;
    }

}