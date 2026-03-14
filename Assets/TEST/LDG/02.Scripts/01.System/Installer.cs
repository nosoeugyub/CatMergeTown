
// 전투 핵심 시스템 인스톨러
using FMODUnity;

public class CoreBattleInstaller : IInstaller
{
    public void Install()
    {
        var time = new BattleProgress();
        ServiceLocator.Instance.Register(time);

        var level = new LevelSystem();
        ServiceLocator.Instance.Register(level);

        var exp = new ExperienceGiver();
        exp.Init(ServiceLocator.Instance);
        ServiceLocator.Instance.Register(exp);
    }
}

// 사운드 및 이펙트 인스톨러
public class MediaInstaller : IInstaller
{
    private FMODSoundStorage _sfx;
    private EventReference _bgm;

    public MediaInstaller(FMODSoundStorage sfx, EventReference bgm)
    {
        _sfx = sfx;
        _bgm = bgm;
    }

    public void Install()
    {
        var sound = new FMODSoundManager();
        sound.Init(_sfx);
        sound.PlayBGM(_bgm);
        ServiceLocator.Instance.Register(sound);
    }
}