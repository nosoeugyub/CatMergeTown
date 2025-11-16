using System.Collections.Generic;
using UnityEngine;

public class ForcedComplete : MonoBehaviour
{
    [SerializeField] private ProgressTriggerZone _progressTriggerZone;
    void Start()
    {
        _progressTriggerZone.OnComplete(GamePlayData.Player);
    }
}
