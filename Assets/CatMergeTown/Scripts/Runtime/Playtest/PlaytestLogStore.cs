using System;
using System.IO;
using UnityEngine;

namespace CatMergeTown.Playtest
{
    /// <summary>테스트 로그 저장소.</summary>
    public interface IPlaytestLogStore
    {
        bool TryLoad(out PlaytestLogData data);
        void Save(PlaytestLogData data);
        void Clear();
    }

    /// <summary>테스트용 메모리 저장소 (JSON 왕복으로 저장·복원을 흉내 낸다).</summary>
    public sealed class MemoryPlaytestLogStore : IPlaytestLogStore
    {
        public string Json { get; private set; }
        public int SaveCount { get; private set; }

        public bool TryLoad(out PlaytestLogData data)
        {
            data = string.IsNullOrEmpty(Json) ? null : JsonUtility.FromJson<PlaytestLogData>(Json);
            return data != null;
        }

        public void Save(PlaytestLogData data)
        {
            Json = JsonUtility.ToJson(data);
            SaveCount++;
        }

        public void Clear() => Json = null;
    }

    /// <summary>기기 저장소: {persistentDataPath}/CatMergeTown/playtest_log.json</summary>
    public sealed class FilePlaytestLogStore : IPlaytestLogStore
    {
        public const string FileName = "playtest_log.json";

        public string FilePath { get; }

        public FilePlaytestLogStore(string filePath = null)
        {
            FilePath = filePath ?? Path.Combine(DefaultDirectory, FileName);
        }

        public static string DefaultDirectory => Path.Combine(Application.persistentDataPath, "CatMergeTown");

        public bool TryLoad(out PlaytestLogData data)
        {
            data = null;
            try
            {
                if (!File.Exists(FilePath)) return false;
                data = JsonUtility.FromJson<PlaytestLogData>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CatMergeTown] 테스트 로그를 읽지 못했다 ({FilePath}): {e.Message}");
                data = null;
            }
            return data != null;
        }

        public void Save(PlaytestLogData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CatMergeTown] 테스트 로그를 저장하지 못했다 ({FilePath}): {e.Message}");
            }
        }

        public void Clear()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CatMergeTown] 테스트 로그를 지우지 못했다 ({FilePath}): {e.Message}");
            }
        }
    }
}
