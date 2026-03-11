
using UnityEngine;
using TMPro;

public class ResultUI : MonoBehaviour
{
    [SerializeField] private GameObject statTextPrefab; // 텍스트 프리팹
    [SerializeField] private Transform contentParent;   // 스크롤뷰나 패널의 부모

    private StageClearInvoker stageClearInvoker;

    private void Awake()
    {
        stageClearInvoker = ServiceLocator.Instance.Get<StageClearInvoker>();
    }

    private void OnEnable()
    {
        stageClearInvoker.OnStageCleared += OpenResultPopup;
    }

    private void OnDisable()
    {
        stageClearInvoker.OnStageCleared -= OpenResultPopup;
    }

    private void OpenResultPopup(ClearData snapshot)
    {
        // 기존에 떠있던 텍스트들 정리
        foreach (Transform child in contentParent) Destroy(child.gameObject);

        // 가방에 들어있는 모든 데이터를 꺼내서 UI 생성
        foreach (var pair in snapshot.Data)
        {
            string keyName = pair.Key;
            object value = pair.Value;

            // 프리팹 생성 및 텍스트 설정
            GameObject newItem = Instantiate(statTextPrefab, contentParent);

            // 예: "TotalKills : 150" 형태로 출력
            newItem.GetComponent<TMP_Text>().text = $"{keyName} : {value}";
        }

        gameObject.SetActive(true);
    }
}