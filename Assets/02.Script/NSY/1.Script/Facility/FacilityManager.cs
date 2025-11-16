using ALBUSDEV;
using System.Collections.Generic;

public class FacilityManager : Singleton<FacilityManager>
{
    // 🔧 [수정 1] private static으로 변경 (직접 접근 방지)
    private Dictionary<string, FacilityData> _facilityDataDict;

    // 🔧 [추가] 안전한 접근 프로퍼티
    public Dictionary<string, FacilityData> FacilityData
    {
        get
        {
            if (_facilityDataDict == null)
            {
                _facilityDataDict = new Dictionary<string, FacilityData>();
            }
            return _facilityDataDict;
        }
    }
}
