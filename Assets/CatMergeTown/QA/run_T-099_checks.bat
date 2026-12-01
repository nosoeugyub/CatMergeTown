@echo off
chcp 65001 >nul
rem T-099 완료 기준 확인: (1) EditMode 전체 실행 (2) 점검표 §3-7 N-1~N-11 자동 에디터 플레이.
rem 이 프로젝트를 연 Unity 에디터가 있으면 먼저 닫는다. 결과는 점검표 §1·§3-7 과 QA\RunRecords 에 자동 기록된다.
setlocal
if "%UNITY%"=="" set UNITY=C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe
pushd "%~dp0..\..\.."
set REC=Assets\CatMergeTown\QA\RunRecords

echo [1/2] EditMode 전체 실행...
"%UNITY%" -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults %REC%\editmode_results.xml -logFile %REC%\editmode.log
set EDITMODE=%ERRORLEVEL%
echo EditMode 종료 코드 %EDITMODE% (0 = 모두 통과)

echo [2/2] 첫 실행 흐름 자동 에디터 플레이 (N-1~N-11)...
"%UNITY%" -batchmode -projectPath . -executeMethod CatMergeTown.Editor.CatMergeTownFirstFlowAutoPlay.RunBatch -logFile %REC%\first_flow_editor_play.log
set AUTOPLAY=%ERRORLEVEL%
echo 자동 에디터 플레이 종료 코드 %AUTOPLAY% (0 = 모두 통과)

popd
if not "%EDITMODE%"=="0" exit /b 1
if not "%AUTOPLAY%"=="0" exit /b 1
exit /b 0
