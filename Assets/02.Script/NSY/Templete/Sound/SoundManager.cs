using System.Threading;
using System.Threading.Tasks;
using UnityEngine;


namespace ALBUSDEV.Sound
{
    /**
     * @See WPB에서 사용하던 리소스가 그대로 들어있습니다. 정리가 필요합니다.
     * @brief  AwesomePark의 SFX 파일 이름을 모아둔 열거형입니다.
     */
    public enum SFX : int
    {
        SE_Blender,
        SE_Btn_01,
        SE_Btn_02,
        SE_Build,
        SE_CashRegister_v2,
        SE_CollectMoney_v3,
        SE_CollectTube,
        SE_Fruit_Drop,
        SE_Fruit_PickUp_01,
        SE_Fruit_PickUp_02,
        SE_Kick,
        SE_Sowing,
        SE_SpendMoney_v2,
        SE_Vacuum,
        SE_Watering,
    }

    /**
     * @See Stage 추가 시 수정되는 열거형입니다.
     * @brief AwesomePark의 BGM 파일 이름을 모아둔 열거형입니다.
     */
    public enum BGM : int
    {
        BGM_01,
    }

    /**
     * @see 현재 코드 파악 중입니다.(2024-08-14 Green)
     * @see SoundManager 내부적으로 싱글톤 처리가 되어있습니다. Singleton 상속 처리가 필요한지 확인해야 합니다.
     * @brief 게임에서 사운드를 담당하는 클래스입니다.
     * @details Addressable 시스템을 사용하여 사운드 파일을 관리하며, 일반 사운드, 입체공간 사운드, 일시정지 등 다양한 사운드 기능을 처리합니다.
     */
    public class SoundManager
    {
        private readonly BGMManager _bgmManager;
        private readonly SFXManager _sfxManager;

        private SoundManager()
        {
            _bgmManager = new BGMManager();
            _sfxManager = new SFXManager();
        }
        private static long _nextSoundHandle = 0;

        /// <summary>
        /// [제어용] SFX를 재생하고, 해당 사운드를 식별할 수 있는 이름표(핸들)를 반환합니다.
        /// </summary>
        public long PlaySFXAndGetHandle(SFX sfx, Vector3? position = null, bool isException = false)
        {
            long handle = ++_nextSoundHandle;
            _sfxManager.PlaySFXTracked(handle, sfx, position, isException);
            return handle;
        }

        /// <summary>
        /// 발급받은 이름표(핸들)에 해당하는 SFX를 즉시 중지시킵니다.
        /// </summary>
        public void StopSFX(long handle)
        {
            if (handle <= 0) return;
            _sfxManager.StopTrackedSFX(handle);
        }
        //---------------------------------------------------------------
        // singleton
        //---------------------------------------------------------------
        private static SoundManager instance;
        public static SoundManager Instance => instance ??= new SoundManager();

        //---------------------------------------------------------------
        // properties
        //---------------------------------------------------------------

        // sfx mute 담당 프로퍼티
        public bool IsSFXMute { get => _sfxManager._isMuted; set => _sfxManager.SetMute(value); }

        // bgm mute 담당 프로퍼티
        public bool IsBGMMute { get => _bgmManager._isMuted; set => _bgmManager.SetMute(value); }

        // UI 오픈으로 인한 임시 사운드 차단 담당 변수
        private bool isTempMute = false;
        //------------------------------------------------------------------
        // func
        //------------------------------------------------------------------

        // 1회성 SFX 출력, 공간음향, 예외, 딜레이 출력 옵션
        public async Task PlaySFXOneShot(SFX sfx, Vector3? position = null, bool isException = false, int _delayMilisecondTime = -1, float soundVolume = 0f) =>
            await _sfxManager.PlaySFXOneShot(sfx, position, isException, _delayMilisecondTime, soundVolume);

        // SFX 반복 출력, 공간음향 옵션, cts통해 반복 제거 가능
        public async Task PlaySFXLoop(SFX sfx, CancellationTokenSource cts, Transform parent = null) =>
            await _sfxManager.PlaySFXLoop(sfx, cts, parent);

        // 단순 BGM 플레이
        public async Task PlayBGM(BGM _bgm) => await _bgmManager.PlayBGM(_bgm);

        public void UIMuteOn()
        {
            isTempMute = IsSFXMute;
            IsSFXMute = true;
        }

        public void UIMuteOff()
        {
            IsSFXMute = isTempMute;
            isTempMute = false;
        }

        public void Cancellation(CancellationTokenSource cts) => _sfxManager.Cancellation(cts);

        public void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            //Debug.Log($":::: [SOUNDMANAGER.OnAudioConfigurationChanged] Changed Audio Config");
            //if (deviceWasChanged)
            //{
            //    Debug.Log($":::: [SOUNDMANAGER.OnAudioConfigurationChanged] Changed Audio Device");
            //    ResetAudios();
            //}
        }

        public void ResetAudios()
        {
            //Debug.Log($":::: [SOUNDMANAGER.ResetAudios] Begin");



            //Debug.Log($":::: [SOUNDMANAGER.ResetAudios] End");

        }

    }
}