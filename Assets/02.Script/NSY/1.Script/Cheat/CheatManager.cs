//using UnityEngine;
//using UnityEngine.UI;

//public class CheatManager : MonoBehaviour
//{
//    [SerializeField] private GameObject _cheatPannel;
//    [SerializeField] private Button _reportBtn;

//    private Reporter reporterComponent;
//    private ReporterGUI reportergui;

//    private void Awake()
//    {
//        GameObject reporterComponentObj = GameObject.Find("Reporter");
//        if (reporterComponentObj.TryGetComponent(out reporterComponent))
//        {
//            reporterComponent.enabled = false;
//        }
//        if (reporterComponentObj.TryGetComponent(out reportergui))
//        {
//            reportergui.enabled = false;
//        }
    
//    }

//    public void CheatTurnOn()
//    {
//        //_cheatPannel.SetActive(!_cheatPannel.activeSelf);
//    }

//    public void MoneyCheat()
//    {
//        //CurrencyManager.Instance.AddCurrency(Utill_Eum.CurrencyType.Money, new LargeNumber(1000000000000000000));
//    }

//    public void ReportBTN()
//    {
//        //if (reporterComponent.enabled)
//        //{
//        //    _reportBtn.image.color = Color.white;
//        //    reporterComponent.enabled = false;

//        //    if (reportergui != null)
//        //    {
//        //        reportergui.enabled = false;
//        //    }
//        //    else if (reporterComponent.TryGetComponent(out reportergui))
//        //    {
//        //        reportergui.enabled = false;
//        //    }

//        //}
//        //else
//        //{
//        //    _reportBtn.image.color = Color.cyan;
//        //    reporterComponent.enabled = true;

//        //    if (reportergui != null)
//        //    {
//        //        reportergui.enabled = true;
//        //    }
//        //    else if (reporterComponent.TryGetComponent(out reportergui))
//        //    {
//        //        reportergui.enabled = true;
//        //    }
//        //}
//    }

//    [Header("배속 치트")]
//    [SerializeField] Button TimeCheatBtn;
//    [SerializeField] private float speedMultiplier = 5f;
//    private readonly float originSpeed = 1f;
//    private bool timeCheat = false;

//    public void TimeMultiplierCheat()
//    {
//        //if (timeCheat)
//        //{
//        //    timeCheat = false;
//        //    Time.timeScale = originSpeed;
//        //    TimeCheatBtn.image.color = Color.white;
//        //}
//        //else
//        //{
//        //    timeCheat = true;
//        //    Time.timeScale = speedMultiplier;
//        //    TimeCheatBtn.image.color = Color.cyan;
//        //}
//    }

//    private void OnDisable()
//    {
        
//    }

//    public void AllTriggerOpen()
//    {
//        //TriggerManager.Instance.AllTriggerOpen();
//    }
//}
