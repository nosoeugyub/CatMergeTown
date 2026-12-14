using System;
using System.Threading.Tasks;
using CatMergeTown.Save;
using UnityEngine;

namespace CatMergeTown.Cloud
{
    /// <summary>서버 (유니티 클라우드). SDK 코드는 CatMergeTown.Services 에 있다.</summary>
    public interface ICloudBackend
    {
        /// <summary>창 없이 로그인한다. 구글 플레이 게임즈가 되면 그 계정, 안 되면 이 기기 전용 익명 계정.</summary>
        Task SignInAsync();

        /// <summary>다른 폰에서도 이어지는 계정(플레이 게임즈)인가. 익명이면 앱을 지울 때 계정도 잃는다.</summary>
        bool IsRecoverable { get; }

        /// <summary>저장본. 없으면 null.</summary>
        Task<string> LoadAsync();
        Task SaveAsync(string json);

        /// <summary>서버 저장과 계정을 지운다.</summary>
        Task DeleteAccountAsync();
    }

    public enum SyncChoice
    {
        /// <summary>이 폰 것을 올린다.</summary>
        Upload,

        /// <summary>서버 것을 받는다.</summary>
        Download,

        /// <summary>둘 다 진행이 있다 → 유저가 고른다.</summary>
        Ask,
    }

    /// <summary>
    /// 서버 저장 순서 (화면·SDK 없는 규칙).
    /// 시작: 로그인 → 서버 저장본 확인 → 올리기/받기/묻기. 정해지기 전에는 절대 올리지 않는다 (서버 기록을 덮어쓰지 않게).
    /// 그 뒤: 바뀐 것이 있으면 MinUploadGapSec 간격으로, 결제·앱 내리기 때는 바로 올린다.
    /// </summary>
    public sealed class CloudSync
    {
        public const string RevisionKey = "cmt.cloud.revision";
        public const double MinUploadGapSec = 180;

        private readonly ICloudBackend _backend;
        private readonly Func<SaveData> _save;
        private readonly Func<long> _now;
        private readonly Func<string> _loadRevision;
        private readonly Action<string> _saveRevision;
        private double _lastUpload = double.NegativeInfinity;
        private bool _dirty, _uploading;

        public bool Resolved { get; private set; }

        /// <summary>서버 쪽 저장본 (고르기 전까지).</summary>
        public CloudSnapshot Remote { get; private set; }

        public CloudSync(ICloudBackend backend, Func<SaveData> save, Func<long> now,
            Func<string> loadRevision = null, Action<string> saveRevision = null)
        {
            _backend = backend;
            _save = save;
            _now = now;
            _loadRevision = loadRevision ?? (() => PlayerPrefs.GetString(RevisionKey, ""));
            _saveRevision = saveRevision ?? (v => { PlayerPrefs.SetString(RevisionKey, v); PlayerPrefs.Save(); });
        }

        /// <summary>이 폰에 지킬 만한 진행이 있는가 (튜토리얼을 끝냈거나 마을을 끝냈다).</summary>
        public static bool HasProgress(SaveData d) =>
            d != null && ((d.progress?.completedIds?.Count ?? 0) > 0 || d.tutorialStep >= 100);

        public static SyncChoice Decide(CloudSnapshot remote, string lastRevision, SaveData local)
        {
            if (remote == null) return SyncChoice.Upload;
            if (Array.IndexOf((lastRevision ?? "").Split('|'), remote.revision) >= 0) return SyncChoice.Upload; // 마지막으로 올린 것이 이 폰
            return HasProgress(local) ? SyncChoice.Ask : SyncChoice.Download;
        }

        public async Task<SyncChoice> StartAsync()
        {
            Resolved = false;
            await _backend.SignInAsync();
            string json = await _backend.LoadAsync();
            if (string.IsNullOrEmpty(json)) Remote = null;
            else if (CloudSnapshot.TryParse(json, out var remote)) Remote = remote;
            else throw new FormatException("서버 저장본을 읽지 못했다 (앱이 옛 버전일 수 있다)"); // 덮어쓰지 않는다
            var choice = Decide(Remote, _loadRevision(), _save());
            if (choice == SyncChoice.Upload) KeepLocal();
            return choice;
        }

        /// <summary>이 폰 기록을 쓰기로 했다. 다음 올리기부터 서버 것을 바꾼다.</summary>
        public void KeepLocal()
        {
            Resolved = true;
            _dirty = true;
        }

        /// <summary>서버 기록을 쓰기로 했다. 저장본을 바꾼 뒤(Apply) 부른다.</summary>
        public void MarkDownloaded(CloudSnapshot applied) => _saveRevision(applied.revision);

        public void MarkDirty() => _dirty = true;

        /// <summary>때가 됐으면 올린다. now 명령이면 간격을 기다리지 않는다. 올렸으면 true.</summary>
        public async Task<bool> UploadIfNeededAsync(double realtimeSec, bool immediately = false)
        {
            if (!Resolved || !_dirty || _uploading) return false;
            if (!immediately && realtimeSec - _lastUpload < MinUploadGapSec) return false;
            _uploading = true;
            _dirty = false;
            _lastUpload = realtimeSec; // 실패해도 간격은 지킨다 (연결이 없을 때 계속 부르지 않게)
            try
            {
                var snapshot = CloudSnapshot.Capture(_save(), _now());
                // 올리기 전에 새 번호도 적어 둔다: 서버에는 올라갔는데 답을 못 받아도 "다른 기기"로 오해하지 않게.
                _saveRevision(_loadRevision().Split('|')[0] + "|" + snapshot.revision);
                await _backend.SaveAsync(snapshot.ToJson());
                _saveRevision(snapshot.revision);
                return true;
            }
            catch
            {
                _dirty = true;
                throw;
            }
            finally { _uploading = false; }
        }

        public async Task DeleteAsync()
        {
            Resolved = false;
            await _backend.DeleteAccountAsync();
            _saveRevision("");
        }
    }
}
