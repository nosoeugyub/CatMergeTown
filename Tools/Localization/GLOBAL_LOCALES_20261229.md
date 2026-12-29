# 12/29 글로벌 현지화 범위와 출시 체크
- 글로벌 작업 브랜치: work/dot-global-locales-20261229 (82783c77에서 분리). 국내 Alpha 및 main 수정 없음.
- 국가/언어: 프랑스 fr, 독일 de, 스페인 es, 튀르키예 tr, 대만 zh-TW(번체), 태국 th, 일본 ja, 북미 en(기기 언어가 프랑스어·스페인어라면 각각 fr/es), 필리핀 fil(기기 영어라면 en). 기존 한국어 ko 유지.
- 새 설치는 시스템 언어 자동 선택. Android java.util.Locale, 기타 Unity SystemLanguage / culture fallback. 지원하지 않는 언어는 영어. 지역·IP는 언어 결정에 쓰지 않는다. 설정에서 특정 언어나 System default를 저장하고 앱 재시작 시 적용.
- CSV 형식 ko,text,source; 기존 en.csv ko,en,source 호환. 한국어 키와 포맷 변수를 보존. 비영어에서는 영어 관사 자동 부착하지 않음. 번역 누락 시 QA에서 영어 fallback, 출시 전 모든 플레이어 문구 검수.
- CMT_GLOBAL_LOCALES 심볼은 다국어 QA 완료 전 정식 빌드에서 끈다. 개발/QA 환경은 사전 검증 가능. 출시용 심볼 추가 전 실제 번역 완성, 폰트, 모바일 UI, 동의/정책 안내, 스토어 언어 검토.
- Noto CJK JP/TC 및 Thai는 해당 언어에 우선 적용; 기존 한국어 글꼴은 fallback. 추가 글리프/태국어 모음·성조 위치/줄바꿈 검수 필요. 배포 전 실제 AAB 크기 측정 및 폰트 경량화 검토.
- 원본/Claude 작업본의 Unity 자동 변경을 복원하거나 가져오지 않는다.
- python Tools/Localization/audit_locales.py --strict 로 문자열 행/치환/태그 확인. 97개 기존 EN 공란은 별도 분류 필요.
- Unity 한영/각 locale TextOverflowTests, V01~V02 전체 플레이와 V01~V10 실제 기기 QA, Android 기기 언어 변경/사용자 언어 변경/재설치 검증. 네이티브 최초 안내 및 로고 이미지 현지화는 별도.

## 22:30 집 PC 복원
- 회사 준비 자료 StoreDrafts_20261229 추가. 스토어 미게시.
- 이전 EN 공란 97행 중 화면/시작 단계 14행 추가 번역; 나머지 개발 진단, 조사, 추출 조각 및 일부 동적 화면 문구는 별도 확인 필요. 글로벌 출시 심볼은 꺼둔다.
- Android 시스템 리소스 primary locale 우선, API 24 미만 기존 방식 fallback. 혼합 한글 문구는 깨끗한 영어 fallback이 가능할 때 적용.
