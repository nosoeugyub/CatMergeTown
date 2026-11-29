using UnityEngine;

namespace CatMergeTown.Tutorial
{
    /// <summary>튜토리얼 진행 단계 기록 (T-025). 마을 데이터와 달리 마을을 옮겨도 남는다. 0 = 시작 전.</summary>
    public interface ITutorialProgressStore
    {
        int LoadStep();
        void SaveStep(int step);
    }

    /// <summary>기기 저장 파일이 연결되지 않았을 때 (플레이 중) 쓰는 PlayerPrefs 저장소.</summary>
    public sealed class PlayerPrefsTutorialProgressStore : ITutorialProgressStore
    {
        public const string Key = "CatMergeTown.Tutorial.Step";

        public int LoadStep() => PlayerPrefs.GetInt(Key, 0);

        public void SaveStep(int step)
        {
            PlayerPrefs.SetInt(Key, step);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트·에디터용).</summary>
    public sealed class MemoryTutorialProgressStore : ITutorialProgressStore
    {
        public int Step;
        public int SaveCount;

        public int LoadStep() => Step;

        public void SaveStep(int step)
        {
            Step = step;
            SaveCount++;
        }
    }
}
