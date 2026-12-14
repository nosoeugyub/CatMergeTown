using System;
using System.Threading.Tasks;
using CatMergeTown.Ads;
using CatMergeTown.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Cloud
{
    /// <summary>서버를 만드는 자리. SDK 코드(CatMergeTown.Services)가 설정이 켜졌을 때만 채운다.</summary>
    public static class CloudBackends
    {
        public static Func<ICloudBackend> Factory { get; set; }
        public static bool Available => Factory != null;
    }

    /// <summary>
    /// 서버 저장 실행기. 게임이 저장을 연결하면(Attach) 뒤에서 로그인·확인하고, 바뀐 저장을 올린다.
    /// 서버가 안 되면 게임은 지금까지처럼 이 폰에만 저장하며 계속된다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CloudRunner : MonoBehaviour
    {
        /// <summary>유저가 서버 기록을 지웠다 → 다시 켤 때까지 새 계정을 만들지 않는다.</summary>
        public const string OffKey = "cmt.cloud.off";
        private const float RetrySec = 60f;

        private static CloudRunner _instance;
        private static CloudSnapshot _pendingRestore;

        private ICloudBackend _backend;
        private CloudSync _sync;
        private GameSaveService _save;
        private AdPopupController _skin;
        private bool _starting, _waitingChoice;
        private float _nextTry;

        public static bool TurnedOff => PlayerPrefs.GetInt(OffKey, 0) == 1;
        public static bool IsOn => _instance != null && _instance._sync != null && _instance._sync.Resolved;

        /// <summary>앱을 지워도 되찾을 수 있는 상태인가 (플레이 게임즈 계정 + 서버 저장).</summary>
        public static bool IsRecoverable => IsOn && _instance._backend.IsRecoverable;

        public static void Attach(GameSaveService save, AdPopupController skin)
        {
            if (!Application.isPlaying || !CloudBackends.Available || save == null) return;
            if (_instance == null)
            {
                var go = new GameObject("CloudRunner");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<CloudRunner>();
                _instance._backend = CloudBackends.Factory();
                SceneManager.sceneLoaded += _instance.OnSceneLoaded;
            }
            _instance.Begin(save, skin);
        }

        public static void UploadNow()
        {
            if (_instance != null) _instance.Upload(true);
        }

        /// <summary>서버 기록과 계정을 지우고 서버 저장을 끈다. 이 폰의 진행은 남는다.</summary>
        public static async Task<bool> DeleteAccountAsync()
        {
            if (!IsOn) return false;
            var sync = _instance._sync;
            try
            {
                await sync.DeleteAsync();
                PlayerPrefs.SetInt(OffKey, 1);
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CMT-CLOUD] 서버 기록 삭제 실패: " + e.Message);
                sync.KeepLocal();
                return false;
            }
        }

        public static void TurnOn()
        {
            PlayerPrefs.DeleteKey(OffKey);
            PlayerPrefs.Save();
            if (_instance != null) _instance.TryStart();
        }

        private void Begin(GameSaveService save, AdPopupController skin)
        {
            if (_save != null) _save.Saved -= OnSaved;
            _save = save;
            _skin = skin;
            _save.Saved += OnSaved;
            _sync = new CloudSync(_backend, () => _save.Data, () => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            _waitingChoice = false;
            TryStart();
        }

        private async void TryStart()
        {
            if (TurnedOff || _starting || _waitingChoice || _sync == null || _sync.Resolved) return;
            _starting = true;
            _nextTry = Time.unscaledTime + RetrySec;
            var sync = _sync;
            try
            {
                var choice = await sync.StartAsync();
                if (this == null || sync != _sync) return;
                Debug.Log($"[CMT-CLOUD] 연결됨 → {choice}");
                if (choice == SyncChoice.Download) Restore(sync.Remote);
                else if (choice == SyncChoice.Ask) Ask(sync);
            }
            catch (Exception e) // 인터넷 없음·서버 오류: 이 폰 저장으로 계속하고 다시 시도
            {
                Debug.LogWarning("[CMT-CLOUD] 연결 실패: " + e.Message);
            }
            finally { _starting = false; }
        }

        private void Ask(CloudSync sync)
        {
            var local = CloudSnapshot.Capture(_save.Data, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            _waitingChoice = CloudChoiceView.Open(sync.Remote, local, _skin,
                () => Restore(sync.Remote),
                () => { _waitingChoice = false; sync.KeepLocal(); Upload(true); }) != null;
        }

        /// <summary>
        /// 서버 기록으로 바꾼다. 게임 화면이 떠 있는 채로 바꾸면 옛 값이 다시 저장되므로, 로딩 화면으로 돌아가
        /// 게임 화면이 모두 사라진 다음(OnSceneLoaded) 저장본을 바꿔 끼운다.
        /// </summary>
        private void Restore(CloudSnapshot remote)
        {
            _pendingRestore = remote;
            _waitingChoice = true; // 바꾸는 동안 다시 묻지 않는다 (새 화면의 Begin 이 푼다)
            SceneManager.LoadScene(0);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_pendingRestore == null || scene.buildIndex != 0) return;
            var remote = _pendingRestore;
            _pendingRestore = null;
            try
            {
                remote.Apply(new AtomicFileSaveStorage(GameSaveService.DefaultPath));
                _sync.MarkDownloaded(remote);
                Timing.GameTime.SetService(null);
                Debug.Log($"[CMT-CLOUD] 서버 기록을 받았다 (끝낸 마을 {remote.completedVillages}개)");
            }
            catch (Exception e)
            {
                Debug.LogError("[CMT-CLOUD] 서버 기록을 이 폰에 쓰지 못했다: " + e.Message);
            }
        }

        private void OnSaved() => _sync?.MarkDirty();

        private async void Upload(bool immediately)
        {
            if (_sync == null) return;
            try { await _sync.UploadIfNeededAsync(Time.realtimeSinceStartupAsDouble, immediately); }
            catch (Exception e) { Debug.LogWarning("[CMT-CLOUD] 올리기 실패 (다음에 다시): " + e.Message); }
        }

        private void Update()
        {
            if (_sync == null) return;
            if (_sync.Resolved) Upload(false);
            else if (Time.unscaledTime >= _nextTry) TryStart();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || _sync == null) return;
            _sync.MarkDirty(); // 다이아처럼 저장 파일 밖에 있는 값도 올린다
            Upload(true);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_save != null) _save.Saved -= OnSaved;
            if (_instance == this) _instance = null;
        }
    }
}
