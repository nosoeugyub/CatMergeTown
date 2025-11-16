using ALBUSDEV.Sound;
using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

// BGM 관리 클래스
public class BGMManager
{
    private readonly AudioSource _bgmSource;
    private AsyncOperationHandle<AudioClip> _currentHandle;
    public bool _isMuted { get; private set; }

    public BGMManager()
    {
        GameObject bgmPlayer = new GameObject("BGM Player");
        _bgmSource = bgmPlayer.AddComponent<AudioSource>();
        _bgmSource.loop = true;
        _bgmSource.volume = Utill_String.ProjectSetting.BGM_VOLUME;
        MonoBehaviour.DontDestroyOnLoad(bgmPlayer);
    }

    public async Task PlayBGM(BGM bgm)
    {
        // 이전 BGM 정리
        if (_currentHandle.IsValid())
        {
            _bgmSource.Stop();
            Addressables.Release(_currentHandle);
        }

        // 새 BGM 로드 및 재생
        string path = $"{Utill_String.ProjectSetting.BGM_PATH}{bgm}{Utill_String.Extension.Ogg}";
        _currentHandle = Addressables.LoadAssetAsync<AudioClip>(path);

        try
        {
            await _currentHandle.Task;
            _bgmSource.clip = _currentHandle.Result;
            _bgmSource.mute = _isMuted;
            _bgmSource.Play();
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to load BGM: {ex.Message}");
        }
    }

    public void SetMute(bool isMuted)
    {
        _isMuted = isMuted;
        _bgmSource.mute = isMuted;
    }
}
