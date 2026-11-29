using CatMergeTown.Editor;
using NUnit.Framework;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// CatMergeTown EditMode 테스트 전체가 시작되기 전에 한 번 돈다 (T-051).
    /// 새로 받은 복사본에서 -runTests 만 실행해도 한글 TMP 폰트(TMP Essentials·폰트 에셋·기본 폰트 설정)가 준비되게 한다.
    /// 이미 준비되어 있으면 아무것도 바꾸지 않는다.
    /// </summary>
    [SetUpFixture]
    public class CatMergeTownTestSetup
    {
        [OneTimeSetUp]
        public void PrepareKoreanFont()
        {
            CatMergeTownFontSetup.EnsureReady();
        }
    }
}
