using FMOD.Studio;
using FMODUnity;
using System;
using static UnityEngine.Rendering.DebugUI;

public class FMODSoundManager
{
    private EventInstance bgmInstance;
    private EventReference bgmReference;

    private FMODSoundStorage sfxSoundStorage;

    private const float NormalVolume = 0f;
    private const float SmallVolume= 1f;
    



    public void Init(FMODSoundStorage sfxSoundStorage)
    {
        this.sfxSoundStorage = sfxSoundStorage;
        BattleEventBus.Instance.Subscribe<SFXSoundInvokeEvent>(PlayOneShot_Parameter);
        BattleEventBus.Instance.Subscribe<RewardSelectStartEvent>(OnRewardSelectStart);
        BattleEventBus.Instance.Subscribe<RewardSelectEndEvent>(OnRewardSelectEnd);

    }
    public void OnDisable()
    {
        BattleEventBus.Instance.Unsubscribe<SFXSoundInvokeEvent>(PlayOneShot_Parameter);
        BattleEventBus.Instance.Unsubscribe<RewardSelectStartEvent>(OnRewardSelectStart);
        BattleEventBus.Instance.Unsubscribe<RewardSelectEndEvent>(OnRewardSelectEnd);
    }

    //FMOD 내 이벤트들에 대한 사운드를 호출해줍니다.(일반 효과음만 처리)
    public void PlayOneShot_Parameter(SFXSoundInvokeEvent soundEvent)
    {
        EventInstance instance;
        if (soundEvent.soundType == SoundType.None)
        {
            instance = RuntimeManager.CreateInstance(soundEvent.eventReference);

            //FMOD 상에서 사용하는 위치값이 유니티에서 사용하는 방식과 달리 해당 코드를 통해 변환한 위치값을 오디오 인스턴스에 전달
            instance.set3DAttributes(RuntimeUtils.To3DAttributes(soundEvent.position));

            // 3. 파라미터 설정 (파라미터 이름이 있을 때만)
            if (!string.IsNullOrEmpty(soundEvent.parameterName))
            {
                // 라벨(문자열)이 있으면 라벨로 설정, 없으면 float 값으로 설정
                if (!string.IsNullOrEmpty(soundEvent.parameterLabel))
                {
                    instance.setParameterByNameWithLabel(soundEvent.parameterName, soundEvent.parameterLabel);
                }
                else
                {
                    instance.setParameterByName(soundEvent.parameterName, soundEvent.parameterValue);
                }
            }
        }
        else
        {
            instance = RuntimeManager.CreateInstance(sfxSoundStorage.GetEvent(soundEvent.soundType));
        }



        //사운드 재생
        instance.start();

        //사운드 종료 예약
        instance.release();

    }

    public void PlayBGM(EventReference bgmEvent)
    {
        bgmInstance = RuntimeManager.CreateInstance(bgmEvent);
        bgmReference = bgmEvent;

        // 5. 재생
        bgmInstance.start();
    }

    public void StopBGM()
    {
        if (bgmInstance.isValid())
        {
            // ALLOWFADEOUT: FMOD 이벤트의 AHDSR 설정에 따라 부드럽게 꺼짐
            bgmInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            bgmInstance.release(); // 메모리 해제 예약
        }
    }

    private void OnRewardSelectStart(RewardSelectStartEvent e)
    {
        bgmInstance.setParameterByName("IsPaused", SmallVolume);
    }

    private void OnRewardSelectEnd(RewardSelectEndEvent e)
    {
        bgmInstance.setParameterByName("IsPaused", NormalVolume);
    }


}


public enum SoundState
{
    None = 0,

    //수확 관련 사운드
    //Crop, Seed, Water

    //전투 관련 사운드
    
        //공격
        Sword_Slash = 30,
        Fire_Ball = 31,
        Damaging_Field = 32,
        //asdf

        //피격
        Hit = 40,
        

        Heal = 50,
        Death = 51,
        Boss_Appear = 100,
        Boss_Attack = 110,

        //기타 사운드(UI)
        Btn_Clicked = 200,
        
        Stage_Clear = 300,
        Stage_Fail = 301,


}