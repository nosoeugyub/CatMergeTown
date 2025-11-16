using UnityEngine;

public class BaseCraft : MonoBehaviour
{
    //각 건물형들마다 있는 고유 넘어 (중복불가)
    [SerializeField] private CRAFT_NUMBER craftNumber;
    public CRAFT_NUMBER CraftNumber
    {
        get
        {
            return craftNumber;
        }
        set
        {
            CraftNumber = value;
        }
    }



   [SerializeField] private  UpgradeData _upgradedata;
   public UpgradeData _Upgradedata
    {
        get
        {
            return _upgradedata;
        }
        set
        {
            _upgradedata = value;
        }
    }

    [Header("건물 연출용 애니메이션")]
    [SerializeField]  private Animator _carftanimator;
    public Animator CraftAnimator
    {
        get
        {
            return _carftanimator;
        }
        set
        {
            _carftanimator = value;
        }
    }
}
