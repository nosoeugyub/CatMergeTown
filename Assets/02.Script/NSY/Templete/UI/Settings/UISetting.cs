using ALBUSDEV;
using ALBUSDEV.Sound;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UISetting : MonoBehaviour
{

    [SerializeField] private Button[] _exitButtons;

    [SerializeField] private Image _sfxBtnImage;
    [SerializeField] private Image _bgmBtnImage;

    [SerializeField] private TextMeshProUGUI _textVersion;

    private bool _isDirty = false;

    private void Awake()
    {
        foreach(var exitButton in _exitButtons)
        {
            exitButton.onClick.RemoveAllListeners();
            exitButton.onClick.AddListener(OnClickExit);
        }

        _textVersion.text = Application.version;


        //if (PlayerPrefs.HasKey("SFXMute"))
        //{
            SoundManager.Instance.IsSFXMute = PlayerPrefs.GetInt("SFXMute", 0) == 1;
            Sprite sfxSprite = ResourcesPoolingManager.Instance.GetSprite(SoundManager.Instance.IsSFXMute == true ? "Settings_Off" : "Settings_On");
            _sfxBtnImage.sprite = sfxSprite;
        //}

        //if (PlayerPrefs.HasKey("BGMMute"))
        //{
            SoundManager.Instance.IsBGMMute = PlayerPrefs.GetInt("BGMMute", 0) == 1;
            Sprite bgmSprite = ResourcesPoolingManager.Instance.GetSprite(SoundManager.Instance.IsBGMMute == true ? "Settings_Off" : "Settings_On");
            _bgmBtnImage.sprite = bgmSprite;
        //}
    }

    private void OnEnable()
    {
        _isDirty = false;
    }

    public void OnClickSFXButton()
    {
        SoundManager.Instance.IsSFXMute = !SoundManager.Instance.IsSFXMute;
        PushOnOffBtn(SoundManager.Instance.IsSFXMute, "SFXMute");
        Sprite sprite = ResourcesPoolingManager.Instance.GetSprite(SoundManager.Instance.IsSFXMute == true ? "Settings_Off" : "Settings_On");
        _sfxBtnImage.sprite = sprite;
    }

    public void OnClickBGMButton()
    {
        SoundManager.Instance.IsBGMMute = !SoundManager.Instance.IsBGMMute;
        PushOnOffBtn(SoundManager.Instance.IsBGMMute, "BGMMute");
        Sprite sprite = ResourcesPoolingManager.Instance.GetSprite(SoundManager.Instance.IsBGMMute == true ? "Settings_Off" : "Settings_On");
        _bgmBtnImage.sprite = sprite;
    }

    private void PushOnOffBtn(bool isMute, string prefKey)
    {
        PlayerPrefs.SetInt(prefKey, isMute ? 1 : 0);
        _isDirty = true;
    }

    public void OnClickExit()
    {
        if (_isDirty)
        {
            PlayerPrefs.Save();
        }
        _isDirty = false;
        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }
}
