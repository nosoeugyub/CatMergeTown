using UnityEngine;
using UnityEngine.UI;

public class TutorialGuild : MonoBehaviour
{
    public GameObject Icon_obj; // 손가락 가이드 오브젝트
    public Button GuildBtn; // 해당 버튼을 누르면 가이드가 끝남

    private void OnEnable()
    {
        TutorialManager.OnShowFirstTimeGuide += ShowOperationGuideAnimation;
    }
    private void OnDisable()
    {
        TutorialManager.OnShowFirstTimeGuide -= ShowOperationGuideAnimation;
    }

    // ⭐️ [추가] Start 함수에서 버튼 리스너를 등록합니다.
    private void Start()
    {
        if (GuildBtn != null)
        {
            GuildBtn.onClick.AddListener(OnGuideCompleteClicked);
        }
        else
        {
            Debug.LogError("[TutorialGuild] GuildBtn이 인스펙터에 연결되지 않았습니다!");
        }

        // ⭐️ 시작할 때는 가이드 오브젝트를 꺼둡니다.
        Icon_obj.gameObject.SetActive(false);
    }

    private void ShowOperationGuideAnimation()
    {
        // ⭐️ 가이드를 켭니다.
        Icon_obj.gameObject.SetActive(true);
    }

    /// <summary>
    /// ⭐️ [신규] GuildBtn을 클릭했을 때 호출될 함수입니다.
    /// </summary>
    private void OnGuideCompleteClicked()
    {
        Debug.Log("[TutorialGuild] 가이드 완료 버튼 클릭됨!");

        // 1. ⭐️ TutorialManager에게 "가이드 끝났음!"이라고 알립니다. (가장 중요!)
        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.NotifyFirstGuideActionComplete();
        }

        // 2. ⭐️ 이제 가이드 UI는 끕니다.
        Icon_obj.gameObject.SetActive(false);

        // (선택) 버튼도 비활성화해서 중복 클릭을 막습니다.
        GuildBtn.interactable = false;

        gameObject.SetActive(false);
    }
}