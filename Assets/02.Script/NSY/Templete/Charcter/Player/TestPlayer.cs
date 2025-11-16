using UnityEngine;
using static Utill_Eum;

public class TestPlayer : MonoBehaviour
{
    public static TestPlayer Instance;

    public LargeNumber Money;

    public void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
       
        GamePlayData.Player = this.gameObject;
    }
}
