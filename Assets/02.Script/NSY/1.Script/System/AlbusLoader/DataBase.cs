using System.Collections.Generic;
using UnityEngine;

namespace CSVParse
{
    /// <summary>
    /// csv 파일 데이터를 입력받아 행렬 형태로 데이터를 저장하고, 요청에 따라 특정 행/열의 데이터를 반환하는 클래스
    /// </summary>
    public class DataBase
    {
        public Dictionary<int, Dictionary<string, string>> _dataList = new Dictionary<int, Dictionary<string, string>>();

        /// <summary>
        /// 전달받은 파일 데이터를 string 리스트로 변환하여 _dataList에 저장하는 메서드
        /// </summary>
        /// <param name="data">파일 데이터(텍스트)</param>
        public void Load(string data)
        {
            string[] stringArr = data.Split('\n');
            List<string> dataStr = new List<string>();
            for (int i = 0; i < stringArr.Length - 1; ++i)
            {
                string subdata = stringArr[i].Replace('\r', ' ');
                subdata = subdata.Trim();

                dataStr.Add(subdata);
            }

            string[] subject = dataStr[0].Split(',');
            for (int i = 1; i < dataStr.Count; ++i)
            {
                string[] dataArr = dataStr[i].Split(',');
                int index;
                try
                {
                    index = int.Parse(dataArr[0]);
                    if (!_dataList.ContainsKey(index))
                        _dataList.Add(index, new Dictionary<string, string>());
                    for (int j = 1; j < dataArr.Length; ++j)
                        _dataList[index].Add(subject[j], dataArr[j]);
                }
                catch (System.Exception )
                {
                    Debug.LogError($" 파싱 에러: {data}");
                    throw;
                }
            }
        }

        /// <summary>
        /// 지정된 행의 지정된 열 데이터를 반환하는 메서드
        /// </summary>
        /// <param name="uniqueID">행 번호</param>
        /// <param name="data">열 이름</param>
        /// <returns>검색된 데이터</returns>
        public string Get(int uniqueID, string data)
        {
            if (_dataList.ContainsKey(uniqueID))
                return _dataList[uniqueID][data];

            return null;
        }

        public int Count()
        {
            return _dataList.Count;
        }
    }
}

