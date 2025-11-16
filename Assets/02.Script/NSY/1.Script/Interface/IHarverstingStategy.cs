// IHarvestingStrategy.cs
using System.Collections;
using UnityEngine;

// 이제 인터페이스입니다. MonoBehaviour나 ScriptableObject를 상속받지 않습니다.
public interface IHarvestingStrategy
{
    // 규칙은 동일합니다: Harvest 코루틴을 반드시 구현해야 합니다.
    IEnumerator Harvest(FruitTree ownerTree, GameObject actor);
}