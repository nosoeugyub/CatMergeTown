using ALBUSDEV;
using ALBUSDEV.Sound;

/**
 * @brief **스테이지별 BGM을 틀어주는 클래스입니다**
 * @details 
 * SoundManager Instance 생성의 진입점이며, @n
 * DataManager.user.SelectedStage 데이터를 BGM 열거형으로 변환하여 스테이지에 맞는 BGM을 실행시킵니다
 */
public class BGMPlayer : Singleton<BGMPlayer>
{
    private void Start()
    {
        SetBGM();
    }

    /**
     * @brief SoundManager의 instance를 초기화하고 스테이지에 맞는 BGM을 플레이해줍니다.
     * @details 최초 실행 시 SoundManager는 BGM을 담당하는 `BGM Player` 오브젝트를 생성하고 Addressables을 이용해 BGM파일을 가져와 Play해줍니다.
     */
    public void SetBGM(float time = 0)
    {
        _ = SoundManager.Instance;
        _ = SoundManager.Instance.PlayBGM(BGM.BGM_01);
    }
}