using System;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.EditorTools
{
    /// <summary>
    /// T-028 자동 플레이 자동 실행. Unity 가 이 프로젝트를 열 때(배치 모드 포함 — .meta 생성·검증 실행) 데이터 테이블·
    /// 런타임 코드·설정 에셋의 지문이 지난 실행 기록(QA/RunRecords/qa_T-028_latest.md)과 다르면
    /// 두 마을 자동 플레이를 한 번 돌려 실행 기록을 남기고 점검표의 "실행 결과" 칸을 채운다.
    /// - 배치 모드: -quit 로 바로 끝나도 기록이 남도록 로드 시점에 바로 실행한다.
    /// - 에디터: 로드가 끝난 뒤(delayCall) 실행한다.
    /// - 끄기: 명령줄 -catMergeTownNoQaAuto
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownQaAutoRun
    {
        private const string OptOutArg = "-catMergeTownNoQaAuto";

        static CatMergeTownQaAutoRun()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), OptOutArg) >= 0) return;
            if (Application.isBatchMode) TryRun("Unity 배치 실행 시 자동 실행");
            else EditorApplication.delayCall += () => TryRun("에디터 로드 시 자동 실행");
        }

        private static void TryRun(string trigger)
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (CatMergeTownQaMenu.RunIfInputsChanged(trigger) && !Application.isBatchMode) AssetDatabase.Refresh();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CatMergeTown] T-028 QA 자동 실행을 건너뛴다: " + e.Message);
            }
        }
    }
}
