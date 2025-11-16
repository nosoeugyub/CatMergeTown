// SFX 관리 클래스
using ALBUSDEV.Sound;
using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

public class SFXManager
{
    private readonly List<SoundPlayer> _activePlayers = new();
    private readonly List<SoundPlayer> _loopPlayers = new();
    public bool _isMuted { get; private set; }
    // 제어가 필요한 사운드를 이름표(handle)와 함께 기억하기 위한 딕셔너리
    private readonly Dictionary<long, (SoundPlayer player, AsyncOperationHandle<AudioClip> handle)> _trackedPlayers = new();


    public async Task PlaySFXOneShot(SFX sfx, Vector3? position = null, bool isException = false, int _delayMilisecondTime = -1, float soundVolume = 0)
    {
        // 딜레이 있을 시 딜레이연출
        if (_delayMilisecondTime > 0)
        {
            await Task.Delay(_delayMilisecondTime);
        }

        string path = $"{Utill_String.ProjectSetting.SFX_PATH}{sfx}{Utill_String.Extension.Wave}";
        SoundPlayer player = GetSoundPlayer(isException);
        player.source.volume = 1f;
        if (soundVolume != 0)
        {
            player.source.volume = soundVolume;
        }

        _activePlayers.Add(player);

        var handle = await LoadAudioClip(path);
        if (!handle.IsValid())
        {
            Debug.LogError("Failed to load SFX.");
            return;
        }

        try
        {
            AudioClip clip = handle.Result;
            player.Play(clip, position, _isMuted);
            await Task.Delay((int)(clip.length * 1000));
        }
        catch (OperationCanceledException)
        {
            Debug.Log("Loop sound cancelled");
        }
        finally
        {
            _activePlayers.Remove(player);
            ReturnSoundPlayer(player, handle);
        }
    }

    public async Task PlaySFXLoop(SFX sfx, CancellationTokenSource cts, Transform parent = null)
    {
        string path = $"{Utill_String.ProjectSetting.SFX_PATH}{sfx}{Utill_String.Extension.Wave}";
        var player = GetSoundPlayer(false);
        _loopPlayers.Add(player);

        var handle = await LoadAudioClip(path);
        if (!handle.IsValid())
        {
            Debug.LogError("Failed to load SFX.");
            return;
        }

        try
        {
            AudioClip clip = handle.Result;
            player.PlayLoop(clip, parent);
            await UniTask.WaitUntilCanceled(cancellationToken: cts.Token);
        }
        catch (OperationCanceledException)
        {
            Debug.Log("Loop sound cancelled");
        }
        finally
        {
            player.Stop();
            _loopPlayers.Remove(player);
            ReturnSoundPlayer(player, handle);
        }
    }

    public void SetMute(bool isMuted)
    {
        _isMuted = isMuted;
        foreach (var player in _activePlayers.Concat(_loopPlayers))
        {
            player.SetMute(isMuted);
        }
    }

    private SoundPlayer GetSoundPlayer(bool isException)
    {
        SoundPlayer playerSEInstance;

        GameObject playerObject = ObjectPool.Instance.GetObjectFromPool("SoundPlayer");
        AudioSource _source = playerObject.GetComponent<AudioSource>();
        _source.clip = null;
        _source.mute = isException ? false : _isMuted;
        playerSEInstance = playerObject.GetComponent<SoundPlayer>();
        playerSEInstance.source = _source;
        playerObject.SetActive(true);
        return playerSEInstance;
    }

    private void ReturnSoundPlayer(SoundPlayer player, AsyncOperationHandle<AudioClip> handle)
    {
        Addressables.Release(handle);
        ObjectPool.Instance.ReturnObjectToPool(player.gameObject);
    }

    private async Task<AsyncOperationHandle<AudioClip>> LoadAudioClip(string path)
    {
        var handle = Addressables.LoadAssetAsync<AudioClip>(path);
        await handle.Task;
        return handle;
    }

    public void Cancellation(CancellationTokenSource cts)
    {
        if (cts != null && !cts.IsCancellationRequested)
        {
            cts.Cancel();
            cts.Dispose();
            cts = null;
        }
    }




    /// <summary>
    /// [제어용] 이름표(handle)와 함께 SFX를 재생하고, _trackedPlayers에 기록합니다.
    /// </summary>
    public async void PlaySFXTracked(long handle, SFX sfx, Vector3? position = null, bool isException = false)
    {
        string path = $"{Utill_String.ProjectSetting.SFX_PATH}{sfx}{Utill_String.Extension.Wave}";
        SoundPlayer player = GetSoundPlayer(isException);

        var audioHandle = await LoadAudioClip(path);

        // StopTrackedSFX가 먼저 호출되어 중단 요청이 있었는지 확인
        if (_trackedPlayers.ContainsKey(handle) && _trackedPlayers[handle].player == null)
        {
            _trackedPlayers.Remove(handle);
            ReturnSoundPlayer(player, audioHandle);
            return;
        }

        _trackedPlayers[handle] = (player, audioHandle);

        if (!audioHandle.IsValid())
        {
            _trackedPlayers.Remove(handle);
            ReturnSoundPlayer(player, audioHandle);
            return;
        }

        AudioClip clip = audioHandle.Result;
        player.Play(clip, position, _isMuted);

        await Task.Delay((int)(clip.length * 1000));

        if (_trackedPlayers.ContainsKey(handle))
        {
            _trackedPlayers.Remove(handle);
            ReturnSoundPlayer(player, audioHandle);
        }
    }

    /// <summary>
    /// [제어용] 이름표(handle)에 해당하는 SoundPlayer를 찾아 즉시 중지하고 정리합니다.
    /// </summary>
    public void StopTrackedSFX(long handle)
    {
        if (_trackedPlayers.TryGetValue(handle, out var trackedData))
        {
            // SoundPlayer 클래스에 Stop()이 없다면 trackedData.player.source.Stop()으로 하세요.
            trackedData.player.Stop();
            _trackedPlayers.Remove(handle);
            ReturnSoundPlayer(trackedData.player, trackedData.handle);
        }
        // 아직 로딩 중이라 player가 등록 안된 경우, 중단하겠다는 표시만 남김
        else if (handle > 0)
        {
            _trackedPlayers[handle] = (null, default);
        }
    }
}