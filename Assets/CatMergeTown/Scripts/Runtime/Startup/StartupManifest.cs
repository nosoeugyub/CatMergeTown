using System;
using UnityEngine;

namespace CatMergeTown.Startup
{
    /// <summary>
    /// 시작 검증 기준값 (T-065, 성엽님 결정 11-29).
    /// 로컬 manifest 는 앱에 넣은 JSON (Resources/CatMergeTown/StartupManifest.json).
    /// remoteManifestUrl 이 있으면 같은 형식의 정적 JSON(Firebase Hosting 예정)을 받아 비어 있지 않은 값으로 덮어쓴다.
    /// 비어 있으면 원격 조회는 건너뛴다.
    /// </summary>
    [Serializable]
    public sealed class StartupManifest
    {
        public const string ResourcePath = "CatMergeTown/StartupManifest";

        [Tooltip("최소 요구 앱 버전 (예: 0.1). 현재 앱 버전(Application.version)이 이보다 낮으면 '업데이트 필요'")]
        public string minAppVersion = "";

        [Tooltip("데이터 테이블 버전. 로드한 테이블 버전(GameDataSource.tableVersion)과 같아야 한다")]
        public string tableVersion = "";

        [Tooltip("원격 manifest 정적 JSON URL. 비어 있으면 원격 조회를 건너뛴다")]
        public string remoteManifestUrl = "";

        [Tooltip("원격 조회 제한 시간(초)")]
        public int remoteTimeoutSec = 5;

        public static StartupManifest FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonUtility.FromJson<StartupManifest>(json);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Resources 의 로컬 manifest 를 읽는다. 없거나 깨졌으면 null.</summary>
        public static StartupManifest LoadLocal()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            return asset != null ? FromJson(asset.text) : null;
        }

        /// <summary>원격 manifest 의 비어 있지 않은 값으로 덮어쓴다 (URL·제한 시간은 로컬 값을 유지).</summary>
        public void OverrideWith(StartupManifest remote)
        {
            if (remote == null) return;
            if (!string.IsNullOrWhiteSpace(remote.minAppVersion)) minAppVersion = remote.minAppVersion.Trim();
            if (!string.IsNullOrWhiteSpace(remote.tableVersion)) tableVersion = remote.tableVersion.Trim();
        }
    }
}
