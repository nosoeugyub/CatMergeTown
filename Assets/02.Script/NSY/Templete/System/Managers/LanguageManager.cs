using System.Collections.Generic;
using System;
using UnityEngine;

public enum Language
{
    _KOR,
    _ENG
}

/**
 * @date 2024-08-13
 * @brief 다국어 지원 기능을 가진 클래스입니다.
 * @detials
 *   Localization.csv 시트에서 현재 지정된 메인 언어의 데이터를 가져옵니다.
 */
public static class LanguageManager
{
    private static int _languageCount = Enum.GetValues(typeof(Language)).Length;
    public static int LanguageCount => _languageCount;

    public static readonly Dictionary<Language, string> LanguageNames = new Dictionary<Language, string>
    {
        { Language._KOR, "한국어" },
        { Language._ENG, "English" }
    };

    /** @brief 현재 선택된 메인 언어 */
    public static Language Lang { get; set; }

    /** @brief 메인 언어 설정 전 임시로 사용하는 string 변수입니다. */
    public static string LanguageType { get; set; }

    /** @brief 메인 언어가 없다면 SystemLanguage를 받아와 언어를 설정합니다. */
    public static void SetAppLanguage()
    {
        if (!LanguageLoad())
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Korean:
                    Lang = Language._KOR;
                    break;
                default:
                    Lang = Language._ENG;
                    break;
            }
        }
        //임시
        //lang = Language._ENG;

        LanguageType = Lang.ToString();
        LanguageSave();
    }

    /** @brief 특정 번호의 다국어 데이터를 조회하여 메인 언어로 반환합니다. */
    public static string GetLanguageData(int _num)
    {
        return GameInfo.localizationDatas[_num].localization[(int)Lang];
    }

    /** @brief LayoutRebuilder를 사용하여 글자 수정할 TMP의 레이아웃을 재조절합니다. */
    public static void ResizeTextContent(TMPro.TextMeshProUGUI _text)
    {
        RectTransform rectTransform = _text.transform as RectTransform;
        // LayoutRebuilder를 사용하여 레이아웃을 다시 조절
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    /** 
     * @brief 문자열에서 색상 코드와 특정 문자를 처리하는 함수
     * 
     * @param _str 처리할 문자열
     * @return 색상 코드와 줄바꿈 문자가 처리된 문자열
     */
    public static string ColorAndCommaReplace(string _str)
    {
        // 줄바꿈 문자열("\\n")을 실제 줄바꿈 문자("\n")로 교체합니다.
        if (_str.Contains("\\n"))
            _str = _str.Replace("\\n", "\n");

        string _color = "<color=#";

        // "<color=#"로 시작하는 색상 코드를 포함하는 부분이 있는 경우, 색상 코드의 구분 문자인 '#'을 ','로 교체합니다.
        if (_str.Contains(_color))
        {
            // _color 변수를 기준으로 split을 진행합니다.
            string[] _split;
            List<string> _slplitList = new List<string>();
            string _refine = "";
            _split = _str.Split(new string[] { _color }, StringSplitOptions.None);
            foreach (var item in _split)
            {
                _slplitList.Add(item);
            }
            int _int = _slplitList.Count;
            int _count = 0;
            // split된 모든 문자열 배열은 _splitList에 insert 해줍니다.
            while (_count != _int)
            {
                _count++;
                if (_count % 2 == 1 && _count != _int)
                {
                    _slplitList.Insert(_count, _color);
                    _int++;
                }
            }
            // _splitList의 j번째 에 _color가 들어있고, # 글자가 포함되어있다면 #을 ,로 바꿉니다.
            for (int j = 0; j < _slplitList.Count; j++)
            {
                if (!_slplitList[j].Contains(_color) && _slplitList[j].Contains("#"))
                    _slplitList[j] = _slplitList[j].Replace("#", ",");
                _refine = _refine + _slplitList[j];
            }
            _str = _refine;
        }
        // 색상 코드가 포함되지 않은 경우에도 '#'을 ','로 교체합니다.
        else if (_str.Contains("#")) _str = _str.Replace("#", ",");

        return _str;
    }

    /** @brief 메인 Language를 변경합니다. */
    public static void ChangeLanguageValue(int languageNumber)
    {
        Lang = (Language)languageNumber;
        LanguageType = Lang.ToString();

        LanguageSave();
    }


    /** @brief PlayerPrefs에 다음 키값페어를 저장합니다. Language(key), lang(value) */
    public static void LanguageSave()//, string _language, int _langInt) //base64
    {
        PlayerPrefs.SetInt(Utill_String.LANGUAGE, (int)Lang);
    }

    /** @brief PlayerPrefs의 Language Key를 lang 변수에 저장하고 true를 반환합니다. 메인 언어가 없으면 false를 반환합니다. */
    public static bool LanguageLoad()
    {
        bool _loadedLang = false;
        if (PlayerPrefs.HasKey(Utill_String.LANGUAGE))
        {
            _loadedLang = true;
            Lang = (Language)PlayerPrefs.GetInt(Utill_String.LANGUAGE);
        }
        return _loadedLang;
    }
}

