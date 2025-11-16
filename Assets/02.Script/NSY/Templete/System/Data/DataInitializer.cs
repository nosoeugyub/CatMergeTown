using UnityEngine;

namespace DB
{
    /// <summary>
    /// 게임의 데이터 초기화를 담당하는 정적 클래스.
    /// 주로 User, Tutorial 등 기본 데이터를 새로 생성하고
    /// 초기 상태로 설정할 때 사용된다.
    /// </summary>
    public static class DataInitializer
    {
        /// <summary>
        /// 유저 데이터를 초기화한다.
        /// 새 User 인스턴스를 생성하고 기본 스테이지를 설정한다.
        /// </summary>
        /// <param name="user">초기화할 User 객체 (현재 구조상 내부에서 새로 생성됨)</param>
        public static void InitUserData(User user)
        {
            user.SelectedStage = Stage.Test_blue02;
            user.SetMoney(160, 0);
            user.TutorialCount = 0;
        }

        /// <summary>
        /// 튜토리얼 데이터를 초기화한다.
        /// 새 Tutorial 인스턴스를 생성하고 카운트를 초기화한다.
        /// </summary>
        /// <param name="tutorial">초기화할 Tutorial 객체 (현재 구조상 내부에서 새로 생성됨)</param>
        public static void InitTutorialData(Tutorial tutorial)
        {
            tutorial.TutorialCount = 0;
        }

        public static void InitStageMissionData(StageMission stageMission)
        {
            stageMission.CurrentMissionGroupID = 1;
            stageMission.ActiveMissionElementID = 1;
            stageMission.Mission_Dic = new();
            stageMission.CompletedTriggers = new();
            stageMission.UpgradeLevel = new();
        }
    }
}
