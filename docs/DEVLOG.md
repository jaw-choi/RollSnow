# DEVLOG

커밋마다 무엇을·왜·어떻게 고쳤고 무엇을 배웠는지 기록합니다. `automation/ship.py`가 자동으로 추가합니다.

## 2026-12-04 01:55 — AI 운영 기반: 프로젝트 분석 문서, LangGraph 피드백 파이프라인, 커밋·보고 자동화
- **브랜치:** `ai-ops/foundation`
- **무엇을:** docs/ai-ops 분석·아키텍처·로드맵·도구 문서 5종, 미사용 에셋 보고서, automation/ 스크립트 4종(feedback_graph, ship, daily_report, find_unused_assets), feedback/ 입력 폴더 추가
- **왜:** 감독관 요청: 프로젝트 현황 파악, 피드백 자동 개선 구조, 커밋마다 문서화, 매일 보고 자동화
- **어떻게:** 코드·에셋 정적 분석(GUID 참조 스캔, 패턴 grep), LangGraph StateGraph + interrupt로 사람 승인 단계 구성, Claude Code headless로 분류·계획·수정, unity recompile/test로 검증. 게임 코드는 수정하지 않음
- **배운 점:** 광고 제거 커밋 후에도 AdMob 코드·실제 광고 ID가 남아 있었고, TMP 폰트 에셋 하나가 38MB였음. 미사용 검사는 Resources.Load 같은 문자열 참조를 못 잡으므로 삭제 전 수동 확인이 필요
- **변경 파일:** `gitignore`, `automation/`, `docs/`, `feedback/`

## 2026-12-04 01:56 — ship.py 변경 파일 목록 버그 수정, 작업 기록 추가
- **브랜치:** `ai-ops/foundation`
- **무엇을:** ship.py가 git status 출력을 strip해 첫 파일명 첫 글자가 잘리던 버그 수정, docs/ai-ops/README.md에 오늘 작업 기록 추가
- **왜:** 첫 DEVLOG 항목에 .gitignore가 'gitignore'로 기록됨. 감독관이 수행 내역 문서화를 요청함
- **어떻게:** git status --porcelain 결과는 strip하지 않도록 git() 헬퍼에 strip 옵션 추가
- **배운 점:** porcelain 형식은 앞 두 글자가 상태 열이라 첫 줄 앞 공백이 의미를 가짐. 출력 전체를 strip하면 첫 줄만 깨짐
- **변경 파일:** `automation/ship.py`, `docs/ai-ops/README.md`

## 2026-12-04 09:31 — 골드·하트 EditMode 테스트 14개 추가
- **브랜치:** `ai-ops/stage1`
- **무엇을:** Assets/Tests/Editor/EconomyTests.cs: GoldSystem 7개(초기값, 저장, 음수 무시, 잔액 부족, 차감, 상한, 로드), HeartSystem 7개(초기 최대, 소모, 0개 소모 실패, 재시작 후 회복, 회복 상한, 미래 타임스탬프, 최대 초과 지급)
- **왜:** 자동 테스트가 하나도 없어 자동 개선 파이프라인의 검증 단계가 컴파일 확인밖에 못 했음. 재화는 버그가 나면 유저 피해가 큰 영역
- **어떻게:** asmdef 없이 Editor 폴더에 두어 Assembly-CSharp-Editor에서 게임 클래스를 바로 참조. 실제 PlayerPrefs 키를 쓰므로 SetUp에서 백업, TearDown에서 복원. 시간은 저장된 타임스탬프를 과거로 돌려 재현. unity test 배치 실행으로 14/14 통과
- **배운 점:** EditMode에서 AddComponent는 Awake를 부르지 않아 싱글턴·DontDestroyOnLoad 부작용 없이 테스트할 수 있음. 게임 코드에 asmdef가 없으면 테스트 asmdef가 Assembly-CSharp를 참조할 수 없으므로 Editor 폴더 방식이 가장 간단함
- **변경 파일:** `Rolling Snow/Assets/Tests.meta`, `Rolling Snow/Assets/Tests/`

## 2026-12-04 09:31 — GameManager 매 프레임 작업 줄이기 (점수 갱신, 업적 검사, 라벨 검색)
- **브랜치:** `ai-ops/stage1`
- **무엇을:** 점수 텍스트는 표시 점수가 바뀔 때만 갱신, 업적 검사는 0.25초 간격, 점수 라벨을 못 찾으면 전체 검색 재시도를 1초 간격으로 제한
- **왜:** 매 프레임 int.ToString() 문자열 할당(GC)과 업적마다 PlayerPrefs 조회(Android에서는 JNI 호출)가 일어남. 라벨이 없으면 FindObjectsOfType를 매 프레임 반복할 수 있었음
- **어떻게:** lastShownScore 캐시, Time.unscaledTime 기반 타이머 2개. 라벨 검색 실패 시에만 다음 검색 시각을 미루고, 씬 전환 시 초기화. 아이템 획득 시의 업적 검사(RegisterScoreItemPickup 등)는 그대로 즉시 실행
- **배운 점:** 업적 달성 판정이 최대 0.25초 늦어질 수 있지만 체감 차이는 없음. 플레이 중 Profiler로 GC Alloc 전후 비교를 다음에 기록할 것
- **변경 파일:** `Rolling Snow/Assets/Scripts/GameManager.cs`

## 2026-12-04 09:31 — com.unity.pipeline 패키지 추가 (CLI로 에디터 제어·검증)
- **브랜치:** `ai-ops/stage1`
- **무엇을:** Unity Pipeline 패키지 1.0.1 추가
- **왜:** 자동 개선 파이프라인의 verify 단계(unity recompile)와 unity command로 실행 중인 에디터를 제어하려면 필요
- **어떻게:** unity pipeline install로 manifest에 추가
- **배운 점:** 에디터가 이미 열려 있으면 창에 포커스가 가야 패키지를 불러옴. PC가 잠금 상태면 포커스를 줄 수 없어 배치 모드 테스트로 대신 검증함
- **변경 파일:** `Rolling Snow/Packages/manifest.json`, `Rolling Snow/Packages/packages-lock.json`

## 2026-12-04 09:32 — README 현행화, Firebase 분석 추가, 미사용 검사 오탐 수정, ship.py 부분 커밋 지원
- **브랜치:** `ai-ops/stage1`
- **무엇을:** README를 실제 구조(Unity 6.3, 씬, 조작, 폴더, 테스트·커밋 방법)로 수정. 분석 문서에 Firebase 사용 범위와 보안 문제 2건(클라 직접 점수 기록, 게스트 비밀번호 평문) 추가. find_unused_assets가 파일명과 다른 클래스명을 놓치던 오탐 수정(UserData.cs, 83→82개). ship.py에 --paths, --base 옵션 추가
- **왜:** README가 Unity 2022·Main.unity 등 실제와 달랐음. 감독관 질문(Firebase 용도)에 답하며 보안 위험을 발견. 미사용 목록에 실제 사용 중인 파일이 있었음. 커밋을 목적별로 나누려면 부분 커밋이 필요
- **어떻게:** README는 바뀐 섹션만 수정. 검사기는 파일 안의 class/struct/enum/interface 선언 이름까지 참조 검색. ship.py는 지정 경로와 DEVLOG만 add
- **배운 점:** Unity는 MonoBehaviour만 파일명=클래스명을 요구하고 일반 클래스는 아니므로, 파일명만으로 사용 여부를 판단하면 안 됨
- **변경 파일:** `README.md`, `automation/find_unused_assets.py`, `automation/ship.py`, `docs/ai-ops/01_PROJECT_ANALYSIS.md`, `docs/ai-ops/README.md`, `docs/ai-ops/unused_assets.txt`

## 2026-12-04 09:38 — Firebase 최적화 계획 문서 추가
- **브랜치:** `ai-ops/stage1`
- **무엇을:** docs/ai-ops/05_FIREBASE_PLAN.md: 현재 사용 범위·용량·요청 흐름 분석과 0~4단계 계획(확인, SDK 정리, 요청 줄이기, 보안, 활용)
- **왜:** 감독관 요청: Firebase 부분 최적화 계획 제시
- **어떻게:** Firebase 폴더별 용량 측정, 백엔드 스크립트의 읽기/쓰기 호출 흐름 추적
- **배운 점:** Firebase 용량의 대부분(약 350MB)이 에디터·데스크톱용 네이티브 라이브러리라 APK에는 안 들어감. 로그인 때 역대 최고점을 오늘 랭킹에 넣어 일일 랭킹이 사실상 역대 랭킹으로 동작함. 사용하지 않는 Storage 모듈이 설치돼 있음
- **변경 파일:** `docs/ai-ops/README.md`, `docs/ai-ops/05_FIREBASE_PLAN.md`

## 2026-12-04 09:47 — Firebase SDK 정리: 미사용 Storage 모듈, tvOS·Linux 네이티브 라이브러리 제거
- **브랜치:** `ai-ops/firebase`
- **무엇을:** Firebase Storage(dll, 네이티브 라이브러리, 의존성 XML, m2repository, 에디터 아이콘) 제거, Assets/Plugins/tvOS 제거, x86_64 Linux용 .so 제거, mainTemplate.gradle과 AndroidResolverDependencies.xml에서 firebase-storage 의존성 삭제
- **왜:** Storage는 코드에서 사용 0곳. tvOS·Linux는 빌드 대상이 아님. 저장소 약 210MB 감소, Android/iOS 빌드에서 Storage 라이브러리 제외
- **어떻게:** git rm으로 추적 파일 삭제, EDM4U가 생성한 gradle 템플릿의 storage 줄을 직접 삭제(다음 Resolve 때도 Storage 의존성 XML이 없으므로 다시 생기지 않음). iOS가 출시돼 있어 iOS용 파일과 Mac 에디터용 .bundle은 유지
- **배운 점:** iOS를 빌드하려면 Mac이 필요하므로 iOS 출시 = Mac 에디터용 Firebase .bundle이 필요하다는 뜻. Firebase 용량 대부분은 에디터·데스크톱용이라 APK 크기와는 무관함
- **변경 파일:** `Rolling Snow/Assets/Editor Default Resources/Firebase/fb_storage.png`, `Rolling Snow/Assets/Editor Default Resources/Firebase/fb_storage.png.meta`, `Rolling Snow/Assets/Editor Default Resources/Firebase/fb_storage_dark.png`, `Rolling Snow/Assets/Editor Default Resources/Firebase/fb_storage_dark.png.meta`, `Rolling Snow/Assets/Firebase/Editor/FirebaseStorage_version-13.7.0_manifest.txt`, `Rolling Snow/Assets/Firebase/Editor/FirebaseStorage_version-13.7.0_manifest.txt.meta`, `Rolling Snow/Assets/Firebase/Editor/StorageDependencies.xml`, `Rolling Snow/Assets/Firebase/Editor/StorageDependencies.xml.meta`, `Rolling Snow/Assets/Firebase/Plugins/Firebase.Storage.dll`, `Rolling Snow/Assets/Firebase/Plugins/Firebase.Storage.dll.meta`, `Rolling Snow/Assets/Firebase/Plugins/iOS/Firebase.Storage.dll`, `Rolling Snow/Assets/Firebase/Plugins/iOS/Firebase.Storage.dll.meta`, `Rolling Snow/Assets/Firebase/Plugins/x86_64/FirebaseCppApp-13_7_0.so`, `Rolling Snow/Assets/Firebase/Plugins/x86_64/FirebaseCppApp-13_7_0.so.meta`, `Rolling Snow/Assets/Firebase/Plugins/x86_64/FirebaseCppAuth.so` 외 41개

## 2026-12-04 10:03 — Firebase 요청 줄이기 + 신규 유저 익명 로그인 + submitScore 전환 스위치
- **브랜치:** `ai-ops/firebase`
- **무엇을:** 사용자 문서 세션 캐시(로그인 시 읽기 3→1), 랭킹·사용자 문서 쓰기를 WriteBatch 하나로, 같은 날 같거나 낮은 점수 재기록 생략, 랭킹 목록 60초 캐시, 닉네임 변경 시 중복 쓰기 제거, BackendManager 정보 로그를 에디터·개발 빌드에서만, 시간대 조회를 UTC+9 고정으로, 신규 유저 익명 로그인(실패 시 기존 이메일 게스트), BackendRank.UseSubmitScoreFunction 스위치(기본 꺼짐). 판단 로직은 RankSubmitPolicy로 분리하고 테스트 8개 추가
- **왜:** Firebase 최적화 계획 2·3단계. 같은 문서를 반복해서 읽고 쓰던 요청을 줄이고, 비밀번호를 기기에 평문 저장하지 않게 하며, 서버 검증 함수로 옮길 준비
- **어떻게:** TryGetNickname이 읽은 스냅샷을 BackendGameData에 넘겨 재사용, ensuredUid 플래그. 마지막 제출을 'uid|날짜|점수' 한 줄로 PlayerPrefs에 저장. 익명 로그인은 저장된 게스트 자격 증명이 없을 때만 시도해 기존 유저의 uid가 바뀌지 않게 함. 로그는 [Conditional] 래퍼로 릴리스에서 호출 자체를 제거. Unity 배치 테스트 24/24 통과
- **배운 점:** FindSystemTimeZoneById('Korea Standard Time')는 Windows 전용 ID라 Android/iOS에서 매번 예외 후 대체값을 썼음. 사용자 문서 생성 시 TheBackend 예제 데이터(Starter Sword 등)가 그대로 저장되고 있음 — 보상 함수가 이 필드를 쓰는지 몰라 이번엔 건드리지 않음
- **변경 파일:** `Rolling Snow/Assets/Scripts/Backend/BackendLogin.cs`, `Rolling Snow/Assets/Scripts/Backend/BackendRank.cs`, `Rolling Snow/Assets/Scripts/Backend/UserData.cs`, `Rolling Snow/Assets/Scripts/Managers/BackendManager.cs`, `Rolling Snow/Assets/Scripts/Backend/RankSubmitPolicy.cs`, `Rolling Snow/Assets/Scripts/Backend/RankSubmitPolicy.cs.meta`, `Rolling Snow/Assets/Tests/Editor/RankSubmitPolicyTests.cs`, `Rolling Snow/Assets/Tests/Editor/RankSubmitPolicyTests.cs.meta`

## 2026-12-04 10:04 — Firebase 서버 코드: 보안 규칙 2종, submitScore 함수, 규칙 테스트
- **브랜치:** `ai-ops/firebase`
- **무엇을:** firebase/firestore.rules(전환기), firestore.strict.rules(최종), functions/submitScore(입력 검증, 역대 최고점 유지, 3초 연속 제출 제한, App Check 옵션), 규칙 에뮬레이터 테스트, 함수 검증 단위 테스트, 배포 순서 README
- **왜:** 클라이언트가 랭킹 점수를 직접 써서 조작이 가능. 출시된 앱을 깨지 않고 단계적으로 막기 위해 규칙을 두 단계로 나눔
- **어떻게:** 전환기 규칙은 지금 앱의 쓰기 형태(필드 5개, 점수 증가만)를 허용하고 나머지를 거부. 함수는 기존 DailyRankReward와 codebase를 분리해 배포해도 기존 함수가 지워지지 않게 함. Unity Android 모듈에 들어 있는 OpenJDK로 Firestore 에뮬레이터를 돌려 규칙 테스트 9/9, 8/8 통과, 함수 검증 6/6 통과. 배포는 하지 않음
- **배운 점:** 앱은 FirebaseFunctions.DefaultInstance(us-central1)로 호출하므로 함수 리전을 서울로 두면 호출이 실패함 — 처음에 서울로 썼다가 기본 리전으로 수정. 기존 보안 규칙을 모르므로 배포 전에 콘솔의 현재 규칙을 백업하고 비교해야 함
- **변경 파일:** `firebase/`

## 2026-12-04 10:04 — AWS 유저 데이터 수집·일일 지표 (Terraform, Lambda, Unity 클라이언트)
- **브랜치:** `ai-ops/firebase`
- **무엇을:** aws/analytics: API Gateway → Lambda(검증) → Firehose → S3 → Glue/Athena, EventBridge 매일 09:00 KST 일일 지표 Lambda. Unity AnalyticsClient(설정 에셋 없으면 꺼짐)와 이벤트 5종(session_start, run_start, run_end, currency_change, gacha_pull). 일일 보고 메일에 AWS 지표 섹션 추가
- **왜:** 감독관 결정: 유저 행동 분석은 AWS로. 사망 지점·플레이 시간·재화 흐름을 보고 난이도와 밸런스를 조정하기 위함
- **어떻게:** Terraform으로 전부 코드화(고정비 리소스 없음, Athena 쿼리당 1GB 상한, 원본 365일 보관). 기기 ID는 SHA-256 해시만 전송. terraform validate 통과, Lambda 단위 테스트 9/9, Unity 테스트 포함 24/24 통과. AWS 세션이 만료돼 배포는 하지 않음
- **배운 점:** HTTP API에는 CloudFront 국가 헤더가 없어 국가 필드는 뺌. Firehose 파티션은 UTC 날짜라 KST 일 집계와 9시간 어긋남(README에 한계로 기록)
- **변경 파일:** `Rolling Snow/Assets/Scripts/GameManager.cs`, `Rolling Snow/Assets/Scripts/Managers/GoldSystem.cs`, `Rolling Snow/Assets/Scripts/UI/RandomRewardButton.cs`, `automation/daily_report.py`, `Rolling Snow/Assets/Scripts/Analytics.meta`, `Rolling Snow/Assets/Scripts/Analytics/`, `Rolling Snow/Assets/Tests/Editor/AnalyticsClientTests.cs`, `Rolling Snow/Assets/Tests/Editor/AnalyticsClientTests.cs.meta`, `aws/`

## 2026-12-04 10:04 — Firebase 계획 진행 상황 기록, 서명 키 관련 분석 정정
- **브랜치:** `ai-ops/firebase`
- **무엇을:** 05_FIREBASE_PLAN.md에 단계별 진행 상황 표 추가, 01·05 문서의 'functionSignatureKey가 앱 안에 있다'는 내용 정정
- **왜:** 작업 결과를 문서에 남기고, 틀린 분석을 바로잡기 위해
- **어떻게:** BackendRankReward.FunctionKey를 설정하는 코드가 없음을 확인(빈 값이면 전송하지 않음)
- **배운 점:** 보안 판단은 필드 존재만 보지 말고 값이 실제로 채워지는지까지 추적해야 함
- **변경 파일:** `docs/ai-ops/01_PROJECT_ANALYSIS.md`, `docs/ai-ops/05_FIREBASE_PLAN.md`

## 2026-12-04 10:21 — Android 내보내기 빌드 진입점(CIBuild)
- **브랜치:** `ai-ops/firebase`
- **무엇을:** unity build --execute-method CIBuild.ExportAndroidProject 로 Android Gradle 프로젝트를 내보내는 에디터 스크립트 추가
- **왜:** Unity CLI는 Android 기본 빌드가 없어 진입점이 필요. Firebase Storage 제거 후 Android 빌드가 깨지지 않았는지 서명 키 없이 확인하기 위함
- **어떻게:** exportAsGoogleAndroidProject=true로 활성 씬을 빌드하고 실패 시 종료 코드 1. 출력 경로는 CLI가 넘기는 -buildOutput 사용. 검증 결과: errors=0, warnings=27, 내보낸 gradle에 firebase-storage 없음
- **배운 점:** EDM4U가 빌드 중 settingsTemplate.gradle에 절대 경로를 써 넣고 AndroidResolverDependencies.xml을 바꾸므로 빌드 후 되돌려야 다른 PC에서 깨지지 않는다
- **변경 파일:** `Rolling Snow/Assets/Editor/CIBuild.cs`, `Rolling Snow/Assets/Editor/CIBuild.cs.meta`

## 2026-12-04 10:29 — 미사용 에셋 79개 삭제
- **브랜치:** `ai-ops/remove-unused`
- **무엇을:** 어디에서도 참조되지 않는 머티리얼·프리팹·SVG·오디오·Figma 페이지·스크립트 7개 등 79개 파일과 빈 폴더 메타 4개 삭제 (약 4.5MB)
- **왜:** 프로젝트 정리와 에디터 임포트 시간 단축. 감독관 승인(권한 위임) 후 진행
- **어떻게:** find_unused_assets.py 후보 82개 중 다른 파일이 참조하는 원본 폰트(강원교육튼튼.ttf: SDF 에셋의 원본), Figma 브리지 설정 2개, UI Toolkit 테마는 제외. 스크립트는 클래스 이름이 다른 코드에 없는지, 자동 실행 속성이 없는지 확인. 삭제 후 EditMode 테스트 24/24 통과, Android 내보내기 빌드 errors=0
- **배운 점:** 한글 파일명은 NFC/NFD 두 형태로 같은 이름이 두 개 존재할 수 있어 비교 전에 정규화해야 한다. 참조를 지우면 2차 미사용 후보(SVG 5개)가 새로 생긴다
- **변경 파일:** `Rolling Snow/Assets/Audio/curve`, `Rolling Snow/Assets/Audio/curve.meta`, `Rolling Snow/Assets/Audio/curve.wav`, `Rolling Snow/Assets/Audio/curve.wav.meta`, `Rolling Snow/Assets/Audio/deathSound.wav`, `Rolling Snow/Assets/Audio/deathSound.wav.meta`, `Rolling Snow/Assets/Figma/Pages.meta`, `Rolling Snow/Assets/Figma/Pages/Page 1.prefab`, `Rolling Snow/Assets/Figma/Pages/Page 1.prefab.meta`, `Rolling Snow/Assets/Figma/Pages/asset.prefab`, `Rolling Snow/Assets/Figma/Pages/asset.prefab.meta`, `Rolling Snow/Assets/Figma/Pages/ui page.prefab`, `Rolling Snow/Assets/Figma/Pages/ui page.prefab.meta`, `Rolling Snow/Assets/Fonts/NanumSquareEB.ttf`, `Rolling Snow/Assets/Fonts/NanumSquareEB.ttf.meta` 외 148개

## 2026-12-04 10:37 — 더 이상 권장되지 않는 FindObjectOfType 교체 (15곳)
- **브랜치:** `ai-ops/find-api`
- **무엇을:** FindObjectOfType/FindObjectsOfType 호출 15곳을 Unity 6 API(FindAnyObjectByType, FindObjectsByType)로 교체
- **왜:** Unity 6에서 사용 중단(obsolete) 예정 API이고, 새 API는 정렬을 하지 않아 더 빠름
- **어떻게:** (true) 인자는 FindObjectsInactive.Include로, 배열 검색은 FindObjectsSortMode.None으로. 모두 싱글톤·이름 검색 용도라 순서에 의존하지 않음을 확인. EditMode 테스트 24/24 통과, 컴파일 경고 CS0618 0건
- **배운 점:** FindObjectOfType은 내부적으로 인스턴스 ID 정렬을 해서 느리다. 하나만 필요하면 FindAnyObjectByType이 가장 싸다
- **변경 파일:** `Rolling Snow/Assets/Scripts/GameManager.cs`, `Rolling Snow/Assets/Scripts/ItemPickup.cs`, `Rolling Snow/Assets/Scripts/Managers/BackendManager.cs`, `Rolling Snow/Assets/Scripts/Managers/GoldSystem.cs`, `Rolling Snow/Assets/Scripts/Managers/HeartSystem.cs`, `Rolling Snow/Assets/Scripts/ScoreBasedCameraFollow.cs`, `Rolling Snow/Assets/Scripts/UI/AchievementClaimButton.cs`, `Rolling Snow/Assets/Scripts/UI/HeartRewardSample.cs`, `Rolling Snow/Assets/Scripts/UI/RankingPanelUI.cs`

## 2026-12-04 10:42 — 한글 폰트 에셋 동적 모드 전환 (38MB → 8KB)
- **브랜치:** `ai-ops/font-dynamic`
- **무엇을:** 강원교육튼튼 SDF 폰트 에셋을 정적(4096 아틀라스, 한글 1.1만 자 미리 생성)에서 동적(2048 아틀라스, 다중 아틀라스, 빌드 시 데이터 비움)으로 변경
- **왜:** 저장소·임포트가 무겁고 빌드에 16MB 이상 아틀라스가 들어감. 실제 화면에 쓰는 글자는 수백 자 수준
- **어떻게:** 일회성 에디터 스크립트로 atlasPopulationMode=Dynamic, ClearFontAssetData 실행 후 스크립트 삭제. 원본 ttf(includeFontData=1, 916KB)가 빌드에 포함되는 것을 Android 내보내기 빌드 리포트로 확인(errors=0)
- **배운 점:** 동적 폰트는 처음 나오는 글자를 실행 중에 그리므로 첫 표시 때 아주 짧은 지연이 있을 수 있다. 빌드 리포트를 보니 전체 1.2GB 중 텍스처가 97%(압축 안 된 12MB급 PNG 다수)라 다음 최적화 대상은 텍스처 압축
- **변경 파일:** `Rolling Snow/Assets/Fonts/\352\260\225\354\233\220\352\265\220\354\234\241\355\212\274\355\212\274 SDF.asset`, `docs/ai-ops/unused_assets.txt`

## 2026-12-04 10:44 — 게임플레이 개선 계획 (맵·생동감·히트박스·조작 안내)
- **브랜치:** `ai-ops/gameplay-plan`
- **무엇을:** 맵 반복, 주인공 생동감, 히트박스, 조작 안내 문제의 원인 분석과 4단계 계획 문서 추가
- **왜:** 감독관이 플레이 중 혼란 요소 4가지를 지적. 구현 전에 원인과 순서, 결정 사항을 합의하기 위함
- **어떻게:** WorldScroller(구간 18개 재사용), PlayerController(탭·길게 누르기 두 동작), 장애물 프리팹(그림 외곽 다각형 판정)을 직접 확인해 원인을 적고, 비용 대비 효과 순으로 단계를 정함
- **배운 점:** 탑다운 시점 게임에서는 장애물 판정을 그림 전체가 아니라 바닥에 닿는 부분에 둬야 보이는 것과 맞는다
- **변경 파일:** `docs/ai-ops/06_GAMEPLAY_PLAN.md`

## 2026-12-04 10:58 — 조작 통일: 탭 한 번에 즉시 방향 전환
- **브랜치:** `gameplay/tap-controls`
- **무엇을:** 짧은 탭(손을 뗄 때 전환)과 길게 누르기(0.18초 뒤 전환)로 나뉘어 있던 입력을 '손가락이 닿는 순간 한 번 전환'으로 통일
- **왜:** 처음 하는 사람이 스와이프인지 탭인지, 왜 반응이 늦는지 헷갈려 함(감독관 결정: 탭 전환 하나로 통일)
- **어떻게:** PlayerController.Update의 누름 시간 추적(isPressing, pressStartTime, flipTriggeredThisPress, tapThreshold)을 제거하고 pressedDown 때 StartFlip 호출. 벽에 붙어 미끄러질 때 탭은 기존처럼 벽에서 떼는 동작만 함. EditMode 테스트 24/24 통과
- **배운 점:** 기존 방식은 짧은 탭조차 손을 뗄 때까지 반응이 없어 입력 지연처럼 느껴졌다. 누르는 순간 반응하는 것이 체감 조작감에 가장 크다
- **변경 파일:** `Rolling Snow/Assets/Scripts/PlayerController.cs`

## 2026-12-04 11:08 — AWS 분석 배포 (비용 최소화, Firehose 제거, 로컬 우선 전송)
- **브랜치:** `aws/no-firehose`
- **무엇을:** aws/analytics를 ap-southeast-2에 실제 배포. Firehose를 빼고 Lambda가 S3에 직접 저장. 앱은 이벤트를 기기에 모아 백그라운드 전환 시에만 전송하고 못 보낸 것은 파일로 보관
- **왜:** 감독관 지시: 비용 최소화, 장애 복구는 1주일 안이면 충분, 최대한 로컬 정보를 쓰고 서버 역할 축소. 또 이 계정 SCP가 Firehose 태그를 명시적으로 금지
- **어떻게:** Terraform에서 Firehose·IAM 제거, Lambda 128MB, 로그 보관 7일, S3 IA 전환 제거, API 제한 초당 5. ingest는 요청마다 gzip JSON 파일 1개를 events/dt=날짜/ 에 저장. daily_metrics에 수동 날짜 지정 추가. 실제 요청으로 수집→S3→Athena→지표까지 확인 후 테스트 데이터 삭제. 수집 키가 든 AnalyticsConfig 에셋은 공개 저장소라 gitignore. Lambda 테스트 9/9, Unity EditMode 24/24
- **배운 점:** 새 'aws login' 세션은 Terraform provider가 못 읽어 export-credentials로 넘겨야 한다. CLI가 덮어쓰기 확인을 물으면 비대화형 셸에서 EOF로 죽으므로 새 프로필로 로그인했다. 작은 객체는 S3 IA가 오히려 비싸다
- **변경 파일:** `.gitignore`, `Rolling Snow/Assets/Scripts/Analytics/AnalyticsClient.cs`, `automation/daily_report.py`, `aws/analytics/README.md`, `aws/analytics/lambda/daily_metrics.py`, `aws/analytics/lambda/ingest.py`, `aws/analytics/main.tf`, `aws/analytics/tests/test_lambdas.py`, `aws/analytics/variables.tf`

## 2026-12-04 11:10 — Firebase 호출 줄이기: 보상 상태 기기 저장, 랭킹 목록 5분 캐시
- **브랜치:** `firebase/local-cache`
- **무엇을:** 랭킹 화면을 열 때마다 부르던 DailyRankReward 상태 조회를 다음 초기화 시각까지 기기(PlayerPrefs)에 저장해 재사용. 랭킹 목록(문서 50개 읽기) 캐시를 60초에서 5분으로
- **왜:** 감독관 지시: 비용 최소화, 최대한 로컬 정보를 쓰고 서버 역할 축소
- **어떻게:** 받을 수 있는 상태가 아닐 때만 uid·날짜·만료시각과 함께 저장. 받기에 성공하면 저장본 삭제. 서버가 초기화 시각을 안 주면 10분만 저장. 남은 시간 표시는 저장된 만료 시각으로 다시 계산. 내 점수를 올리면 랭킹 캐시는 기존처럼 바로 무효화. 테스트 3개 추가, 27/27 통과
- **배운 점:** 서버 상태 중 '다음 초기화까지 바뀌지 않는 값'은 클라이언트 캐시로 호출을 거의 없앨 수 있다. 반대로 받을 수 있는 상태는 캐시하면 중복 수령 위험이 있어 항상 서버에 묻는다
- **변경 파일:** `Rolling Snow/Assets/Scripts/Backend/BackendRankReward.cs`, `Rolling Snow/Assets/Scripts/Backend/RankSubmitPolicy.cs`, `Rolling Snow/Assets/Tests/Editor/RankSubmitPolicyTests.cs`, `Rolling Snow/Assets/Tests/Editor/RankRewardCacheTests.cs`, `Rolling Snow/Assets/Tests/Editor/RankRewardCacheTests.cs.meta`

## 2026-12-04 11:23 — 기기별 UI 맞춤: 화면 비율·노치·배경 (앵커 정리)
- **브랜치:** `auto/20261204-112354`
- **무엇을:** 모든 씬 UI가 폰·폴드·태블릿에서 잘리지 않고 노치를 피하도록 런타임 맞춤(ScreenFit), 배경 덮기(CoverScreen), 앵커 정리 도구와 기기 5종 캡처 도구 추가. 메인 메뉴·업적·인벤토리 씬 앵커 정리
- **왜:** 감독관 요청: 스마트폰마다 조금씩 다른 화면에서 앵커링을 잘 활용해 모두 적절하게 보이게
- **어떻게:** 9:16보다 넓으면 높이 맞춤, 길쭉하면 너비 맞춤으로 자동 전환. 위·아래에 붙은 UI는 Screen.safeArea만큼 이동. Figma 1080x1920 틀은 화면 전체로 늘리고 안쪽 요소를 위·가운데·아래 구역별로 다시 고정(기준 해상도 위치는 유지, 크기 배율 반영). 원래 화면 밖에 잘려 있던 스킨착용 버튼은 안으로. 기기 5종 캡처로 전후 비교, EditMode 27/27
- **배운 점:** 캡처 도구에서 Overlay 캔버스는 렌더 텍스처에 안 그려져 ScreenSpaceCamera로 바꿔야 하고, 캔버스 크기가 정해진 뒤에 맞춤을 적용해야 한다. 화면 크기에 가까운 결과창을 배경으로 오인하지 않도록 배경 판정은 '그림 없는 틀 안의 맨 뒤 요소'로 좁혔다
- **변경 파일:** `Rolling Snow/Assets/Scenes/01_MainMenu.unity`, `Rolling Snow/Assets/Scenes/02_Achievement.unity`, `Rolling Snow/Assets/Scenes/05_Inventory.unity`, `Rolling Snow/Assets/Editor/UIAnchorFixer.cs`, `Rolling Snow/Assets/Editor/UIAnchorFixer.cs.meta`, `Rolling Snow/Assets/Editor/UIScreenshotTool.cs`, `Rolling Snow/Assets/Editor/UIScreenshotTool.cs.meta`, `Rolling Snow/Assets/Scripts/UI/CoverScreen.cs`, `Rolling Snow/Assets/Scripts/UI/CoverScreen.cs.meta`, `Rolling Snow/Assets/Scripts/UI/ScreenFit.cs`, `Rolling Snow/Assets/Scripts/UI/ScreenFit.cs.meta`, `docs/ai-ops/07_UI_SCREEN_FIT.md`, `docs/ai-ops/img/`

## 2026-12-04 11:24 — 게임플레이 계획에 결정 사항 기록
- **브랜치:** `docs/gameplay-decisions`
- **무엇을:** 조작 통일(완료), 디자이너는 추후, 일일 랭킹은 날짜 시드 결정을 계획 문서에 기록
- **왜:** 감독관 결정을 문서에 남겨 다음 작업의 기준으로 삼기 위함
- **어떻게:** 06_GAMEPLAY_PLAN.md의 '정해 주셔야 할 것' 절을 '결정 사항'으로 교체
- **배운 점:** 결정은 바로 문서로 남겨야 이후 작업자가 같은 질문을 반복하지 않는다
- **변경 파일:** `docs/ai-ops/06_GAMEPLAY_PLAN.md`

## 2026-12-04 12:38 — 첫 실행 튜토리얼, 배경 가장자리 채우기, 언어·진동·광고 피드백
- **브랜치:** `game/tutorial-edge-lang`
- **무엇을:** 첫 판에 시간을 멈추고 탭 안내 그림 두 장을 번갈아 보여 주는 튜토리얼, 넓은 화면에서 배경 끝을 비슷한 색으로 채우는 BackgroundEdgeFill, 랭킹·닉네임·광고 문구 지역화, iOS 진동, 광고가 준비 안 됐을 때 효과음, PlayMode 테스트
- **왜:** 처음 하는 사람이 조작을 모르고, 폴드·태블릿에서 배경 끝이 보이고, 일부 문구가 한국어로만 나오고, iOS에서 진동이 없었음
- **어떻게:** 런타임 부트스트랩으로 씬 수정 없이 적용. 튜토리얼은 PlayerPrefs로 한 번만. 배경 끝 색은 GPU로 줄여 읽어 그러데이션 스프라이트 생성. 문서 docs/ai-ops/08_TUTORIAL_EDGE_CHECKS.md
- **배운 점:** Cloud Functions가 배포되지 않아 일일 순위 보상이 동작하지 않음. Overlay 캔버스는 카메라 캡처에 안 찍혀 테스트에서 잠깐 카메라 캔버스로 바꿔 찍음
- **변경 파일:** `Rolling Snow/Assets/Scripts/UI/HeartRewardSample.cs`, `Rolling Snow/Assets/Scripts/UI/NicknamePanelUI.cs`, `Rolling Snow/Assets/Scripts/UI/RankingPanelUI.cs`, `Rolling Snow/Assets/Scripts/Utils/Haptics.cs`, `Rolling Snow/Assets/Resources/Tutorial.meta`, `Rolling Snow/Assets/Resources/Tutorial/`, `Rolling Snow/Assets/Scripts/BackgroundEdgeFill.cs`, `Rolling Snow/Assets/Scripts/BackgroundEdgeFill.cs.meta`, `Rolling Snow/Assets/Scripts/UI/FirstRunTutorial.cs`, `Rolling Snow/Assets/Scripts/UI/FirstRunTutorial.cs.meta`, `Rolling Snow/Assets/Scripts/UI/TutorialConfig.cs`, `Rolling Snow/Assets/Scripts/UI/TutorialConfig.cs.meta`, `Rolling Snow/Assets/Tests/PlayMode.meta`, `Rolling Snow/Assets/Tests/PlayMode/`, `docs/ai-ops/08_TUTORIAL_EDGE_CHECKS.md` 외 3개

## 2026-12-05 14:47 — 주간 랭킹: 월요일 정산, 1위 스킨·골드 보상, 지난 당첨 기록
- **브랜치:** `feature/weekly-ranking`
- **무엇을:** 랭킹을 주간(한국 시간 월요일 00:00 정산)으로 바꾸고 이번 주 최고점으로 순위를 매김. 1위에게 꿀/민트초코 스킨을 번갈아 주고 이미 있으면 500골드. 랭킹 창에 다음 정산 시각·남은 시간, 이번 주 상품, 최근 4주 당첨자와 받은 상품 표시. 서버 함수 submitScore·WeeklyRankReward·settleWeeklyRank와 규칙
- **왜:** 랭킹이 언제 갱신되는지 헷갈리고, 일일 보상 함수가 배포되지 않아 보상이 동작하지 않았음. 사용자가 주간 정산·로컬 우선·이번 주 최고점 방식을 선택
- **어떻게:** WeeklyRankPolicy(순수 로직)와 테스트, BackendRank 주간 경로, 보상 영수증으로 중복 지급 방지(GoldSystem.ApplyRankPrizeOnce), 랭킹 그림 제목을 Weekly Ranking으로 다시 그림. 문서 Rolling Snow/Docs/WeeklyRanking.md
- **배운 점:** Firebase Unity 13.7의 callable 응답은 Dictionary<object,object>라 문자열 키 사전으로 받으면 비어 보임. 서버 배포는 2026-12-04에 완료(세 함수 ACTIVE, 예약 정산 0 0 * * 1 Asia/Seoul)
- **변경 파일:** `Rolling Snow/Assets/Materials/RankingAsset/DailyRanking.png`, `Rolling Snow/Assets/Materials/RankingAsset/rankSystemInfo_en.png`, `Rolling Snow/Assets/Materials/RankingAsset/rankSystemInfo_ko.png`, `Rolling Snow/Assets/Scripts/Backend/BackendRank.cs`, `Rolling Snow/Assets/Scripts/Backend/BackendRankReward.cs`, `Rolling Snow/Assets/Scripts/GameManager.cs`, `Rolling Snow/Assets/Scripts/Managers/BackendManager.cs`, `Rolling Snow/Assets/Scripts/Managers/GoldSystem.cs`, `Rolling Snow/Assets/Scripts/UI/RankingEntryUI.cs`, `Rolling Snow/Assets/Scripts/UI/RankingPanelUI.cs`, `firebase/README.md`, `firebase/firebase.json`, `firebase/firestore.rules`, `firebase/firestore.strict.rules`, `firebase/functions/index.js` 외 19개

## 2026-12-05 14:48 — 게임 흐름 수정: 튜토리얼 표시, 충돌 즉시 정지, 결과창 표시
- **브랜치:** `fix/game-flow`
- **무엇을:** 게임 씬을 바로 실행해도 GameManager가 생기게 함. 충돌하면 즉시 시간을 멈추고 터지는 애니메이션은 실제 시간으로 재생한 뒤 결과창 표시. 결과창이 처음 열릴 때 다시 숨겨지던 문제 수정. 튜토리얼 이벤트 중복 등록 방지. 결과창에 실패 원인 안내
- **왜:** 사용자 보고: 튜토리얼이 안 나오고, 충돌 후 애니메이션이 끝날 때까지 계속 움직이고, 결과 화면이 열리지 않음
- **어떻게:** GameManager 부트스트랩·BeginGameOver에서 timeScale=0, Player가 죽음 애니메이터를 UnscaledTime으로 바꿨다가 재시작 때 복원, ResultPanelUI 초기화와 표시 요청 분리. GameFlowRegressionTests 2개 추가. 문서 Rolling Snow/Docs/GameFlowFixes.md
- **배운 점:** 튜토리얼이 안 보인 직접 원인은 이 PC의 완료 기록이 1로 저장돼 있던 것. 테스트가 PlayerPrefs를 바꾸면 반드시 저장·복원해야 함
- **변경 파일:** `Rolling Snow/Assets/Scripts/GameManager.cs`, `Rolling Snow/Assets/Scripts/Player.cs`, `Rolling Snow/Assets/Scripts/UI/FirstRunTutorial.cs`, `Rolling Snow/Assets/Scripts/UI/ResultPanelUI.cs`, `Rolling Snow/Assets/Tests/PlayMode/ScrollAndTutorialTests.cs`, `Rolling Snow/Assets/Tests/PlayMode/GameFlowRegressionTests.cs`, `Rolling Snow/Assets/Tests/PlayMode/GameFlowRegressionTests.cs.meta`, `Rolling Snow/Docs/GameFlowFixes.md`

## 2026-12-05 14:48 — 보상형 광고: 상태별 안내, 대기 시간 저장, 중복 보상 방지
- **브랜치:** `feature/rewarded-ads`
- **무엇을:** 광고 준비 중·실패·진행 중·중도 종료·보상 받음을 문구로 안내, 하트/골드 버튼별 대기 시간을 기기에 저장, 중복 완료·중도 닫기·실패·화면 이동에도 보상이 한 번만 들어가게 함, AdMob 호출을 인터페이스로 분리
- **왜:** 광고가 준비되지 않았을 때 반응이 없거나 대기 시간이 화면 이동으로 초기화되는 등 사용자가 헷갈렸음
- **어떻게:** RewardedAdProvider(AdMob 래퍼), AdFeedback(안내 문구), AdRewardCooldown(PlayerPrefs 대기 시간), RewardedAdManager 상태 정리, HeartRewardSample·NicknameChangeButton 연결. 문서 docs/ai-ops/10_REWARDED_ADS.md
- **배운 점:** AdMob 콜백은 메인 스레드가 아니어서 MobileAdsEventExecutor로 넘겨야 UI를 안전하게 바꿀 수 있음
- **변경 파일:** `Rolling Snow/Assets/Scripts/RewardedAdManager.cs`, `Rolling Snow/Assets/Scripts/UI/HeartRewardSample.cs`, `Rolling Snow/Assets/Scripts/UI/NicknameChangeButton.cs`, `Rolling Snow/Assets/Scripts/RewardedAdProvider.cs`, `Rolling Snow/Assets/Scripts/RewardedAdProvider.cs.meta`, `Rolling Snow/Assets/Scripts/UI/AdFeedback.cs`, `Rolling Snow/Assets/Scripts/UI/AdFeedback.cs.meta`, `Rolling Snow/Assets/Scripts/UI/AdRewardCooldown.cs`, `Rolling Snow/Assets/Scripts/UI/AdRewardCooldown.cs.meta`, `docs/ai-ops/10_REWARDED_ADS.md`

## 2026-12-05 14:49 — UI 개선: 사용자 평가 반영, 둥근 박스, 30일 출석, 글자 겹침 수정
- **브랜치:** `feature/ui-feedback`
- **무엇을:** 첫 사용자 평가에 따라 장착 버튼 가림·상점 스크롤·골드 부족 안내·하단 메뉴 이름·튜토리얼 대비·조작 도움말·랭킹 빈 상태·결과 하트 안내 수정, 새 박스를 둥근 모양으로 통일, 스킨 설명을 한영 텍스트로 분리, 출석을 30일 주기로 변경(30일차 흑임자 스킨), 글자와 배경 장식 겹침 수정
- **왜:** 처음 하는 사용자가 버튼이 가리거나 글자가 안 읽히고 무엇을 눌러야 할지 헷갈려 했음
- **어떻게:** 씬·메뉴 프리팹 배치 수정, UI Readable Body 글자 재질, AchievementSummaryUI·PlayerReadability 추가, AttendanceService 30일 보상표, FeedbackUIRegressionTests 4개. 문서 Rolling Snow/Docs/FeedbackUIFixes.md
- **배운 점:** 글자 겹침은 화면 전환이 끝난 뒤에 검사해야 오탐이 없음. 이미지에 박힌 글자는 언어별로 바꾸기 어려워 TMP 텍스트로 분리하는 편이 낫다
- **변경 파일:** `Rolling Snow/Assets/Data/SkinCatalog.asset`, `Rolling Snow/Assets/Prefabs/1ShopMenu.prefab`, `Rolling Snow/Assets/Prefabs/2InventoryMenu.prefab`, `Rolling Snow/Assets/Prefabs/3HomeMenu.prefab`, `Rolling Snow/Assets/Prefabs/4AchieveMenu.prefab`, `Rolling Snow/Assets/Prefabs/5SettingMenu.prefab`, `Rolling Snow/Assets/Prefabs/Top bar.prefab`, `Rolling Snow/Assets/Scenes/01_MainMenu.unity`, `Rolling Snow/Assets/Scenes/02_Achievement.unity`, `Rolling Snow/Assets/Scenes/03_Shop.unity`, `Rolling Snow/Assets/Scenes/04_GameScene.unity`, `Rolling Snow/Assets/Scenes/05_Inventory.unity`, `Rolling Snow/Assets/Scenes/06_Settings.unity`, `Rolling Snow/Assets/Scripts/Attendance/AttendanceService.cs`, `Rolling Snow/Assets/Scripts/Attendance/AttendanceUI.cs` 외 14개

## 2026-12-05 14:50 — 기획 문서: 성장·업그레이드·스킨 능력 (미적용)
- **브랜치:** `docs/growth-plan`
- **무엇을:** 한 판 안에서 빨라지고 커지는 성장, 시작 속도·보너스 점수 업그레이드, 스킨별 특수 능력 기획안
- **왜:** 사용자가 방향을 정했지만 지금 게임에는 적용하지 말고 기획만 남기라고 함
- **어떻게:** docs/ai-ops/09_GROWTH_UPGRADES_SKINS_PLAN.md. 수치와 능력은 제안이며 확정값이 아님
- **배운 점:** 속도 업그레이드는 난이도와 점수 효율을 함께 올리므로 상한과 랭킹 공정성을 같이 정해야 함
- **변경 파일:** `docs/ai-ops/09_GROWTH_UPGRADES_SKINS_PLAN.md`

## 2026-12-05 16:53 — 장애물 판정: 나무 밑동·작은 바위 판정, 판정 그림자, 나무 2도 장애물
- **브랜치:** `gameplay/hitbox`
- **무엇을:** 나무는 줄기 밑동의 작은 타원, 바위는 몸통보다 20% 작은 타원으로 판정을 바꾸고 판정 위치에 부드러운 그림자를 깔았다. 나무 1과 똑같이 생겼는데 판정이 없던 나무 2(19그루)를 장애물로 바꿨다
- **왜:** 어디에 닿으면 실패하는지 알 수 없고, 같은 모양의 나무가 어떤 것은 통과되고 어떤 것은 실패해서 플레이가 헷갈렸음
- **어떻게:** Editor/ObstacleHitboxTool.cs로 04_GameScene의 나무·바위 66개에 일괄 적용, hit_shadow.png, ObstacleHitboxTests 추가. 문서 docs/ai-ops/11_HITBOX.md, 계획 문서 06 정정
- **배운 점:** 이전 판정은 이미 작은 사다리꼴이었고 혼란의 원인은 판정이 안 보이는 것과 같은 그림의 판정 차이였음. Unity 객체는 ?? 로 null을 판단하면 안 됨
- **변경 파일:** `Rolling Snow/Assets/Scenes/04_GameScene.unity`, `docs/ai-ops/06_GAMEPLAY_PLAN.md`, `Rolling Snow/Assets/Editor/ObstacleHitboxTool.cs`, `Rolling Snow/Assets/Editor/ObstacleHitboxTool.cs.meta`, `Rolling Snow/Assets/Materials/InGameAsset/hit_shadow.png`, `Rolling Snow/Assets/Materials/InGameAsset/hit_shadow.png.meta`, `Rolling Snow/Assets/Tests/Editor/ObstacleHitboxTests.cs`, `Rolling Snow/Assets/Tests/Editor/ObstacleHitboxTests.cs.meta`, `docs/ai-ops/11_HITBOX.md`, `docs/ai-ops/img/hitbox_after.jpg`, `docs/ai-ops/img/hitbox_before.png`

## 2026-12-05 17:29 — 그림 압축: Android ASTC 4x4로 실행 메모리 절반
- **브랜치:** `perf/astc-textures`
- **무엇을:** 게임 그림 148장의 Android 형식을 ASTC 4x4로 지정. 실행 시 풀리는 그림·씬 데이터가 318MB에서 155MB로 감소
- **왜:** ETC2는 4의 배수 크기가 아니면 압축되지 않아 그림 130장이 RGBA32로 들어가 메모리를 많이 썼음. 사용자가 화질 우선(4x4) 선택
- **어떻게:** Editor/AndroidTextureCompression.cs로 그림 설정(.meta) 일괄 변경, 테스트 APK를 만들어 전후 비교. 문서 docs/ai-ops/12_TEXTURE_COMPRESSION.md
- **배운 점:** APK 용량의 대부분은 엔진·코드라 그림 압축은 용량보다 메모리에 효과가 큼. 에디터는 ASTC를 풀어 표시해 메모리 측정이 틀리게 나오므로 APK로 확인해야 함. Unity 6에는 PlayerSettings.SetDefaultTextureCompressionFormat가 없음
- **변경 파일:** `Rolling Snow/Assets/Figma/ImageFills/0156bb5ade57278cc416da82bbe14c34fa4656da.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/28dcb67dff6eba9f69673de9c54c5633999ffaad.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/475977472c94d50bbc262a4a28976edf408d4279.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/52aa1a16b7326d71be55dcba4edfae6f48b7d13b.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/573c4522c1a8afcafd833ce373ed3a660ef27ed3.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/6020ee870cc80e14586dca667a8b3b7e45debdd6.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/670412de3fcdcd99ac656a592ce70ea59874d220.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/91c116aafc46cd6144e1e209da9c538aeea100aa.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/9b5456e9de194dfb2393c9ae3d49e9aa7da0233f.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/b1d0e7189b1f7669a98d1b666b2c8d370ace467a.png.meta`, `Rolling Snow/Assets/Figma/ImageFills/db9e6edbe55801cc57abf9727614eec39814e56d.png.meta`, `Rolling Snow/Assets/Figma/ServerRenderedImages/2153_295.png.meta`, `Rolling Snow/Assets/Figma/ServerRenderedImages/2153_311.png.meta`, `Rolling Snow/Assets/Figma/ServerRenderedImages/2154_335.png.meta`, `Rolling Snow/Assets/Materials/Achievement/1000m icon.png.meta` 외 136개

## 2026-12-05 17:30 — 번역: 남은 영어 문구 한/영 처리
- **브랜치:** `i18n/remaining-strings`
- **무엇을:** 무적 보너스 점수, 업적 보상 팝업(골드·하트·스킨), 광고 버튼 대기 시간을 한국어/영어로. 스킨 보상은 ID 대신 이름으로 표시
- **왜:** 한국어 설정에서도 일부 문구가 영어로, 스킨 보상은 내부 ID로 나왔음
- **어떻게:** 기존 방식대로 LocalizedString 필드를 추가하고 LocalizationUtility.Resolve로 표시. 문서 Rolling Snow/Docs/FeedbackUIFixes.md
- **배운 점:** TMP 기본 글꼴이 강원교육튼튼이라 새로 만드는 월드 텍스트도 한글이 깨지지 않음
- **변경 파일:** `Rolling Snow/Assets/Scripts/PlayerInvincibility.cs`, `Rolling Snow/Assets/Scripts/UI/AchievementClaimPopupUI.cs`, `Rolling Snow/Assets/Scripts/UI/HeartRewardSample.cs`, `Rolling Snow/Docs/FeedbackUIFixes.md`

## 2026-12-05 17:43 — 광고 개인정보 동의(Google UMP)와 설정의 개인정보 옵션 버튼
- **브랜치:** `feature/ad-consent`
- **무엇을:** 유럽 등 동의가 필요한 지역에서 광고 전에 동의 창을 띄우고, 설정 화면에 개인정보 옵션 버튼을 추가
- **왜:** 맞춤 광고 동의는 법·AdMob 정책상 필수인데 동의 확인 없이 광고 SDK를 바로 시작하고 있었음
- **어떻게:** AdConsent.cs(UMP 동의 확인 후 MobileAds.Initialize), RewardedAdProvider 초기화 순서 변경, 설정 화면에서 조작 안내 버튼을 복제해 나란히 배치, LocalizedText.SetText로 문구 한/영 전환. 문서 docs/ai-ops/13_AD_CONSENT.md
- **배운 점:** UMP는 광고 SDK에 포함돼 추가 패키지가 필요 없지만, 실제 동의 창은 AdMob 콘솔에서 메시지를 게시해야 뜬다. 설정 화면은 빈자리가 없어 버튼 줄을 반으로 나눴다
- **변경 파일:** `Rolling Snow/Assets/Scripts/Localization/LocalizedText.cs`, `Rolling Snow/Assets/Scripts/RewardedAdProvider.cs`, `Rolling Snow/Assets/Scripts/AdConsent.cs`, `Rolling Snow/Assets/Scripts/AdConsent.cs.meta`, `docs/ai-ops/13_AD_CONSENT.md`, `docs/ai-ops/img/privacy_button.jpg`

## 2026-12-05 17:56 — 버전 1.3.0 (빌드 22)과 출시 노트
- **브랜치:** `release/1.3.0`
- **무엇을:** 버전을 1.2.1(21)에서 1.3.0(22)으로 올리고 스토어 새 기능 문구 초안과 출시 절차를 문서로 남김
- **왜:** 1.2.1 이후 튜토리얼·랭킹·판정·광고 동의 등 기능 변화가 많아 출시 버전을 정리
- **어떻게:** PlayerSettings로 bundleVersion·bundleVersionCode 변경, docs/ai-ops/14_RELEASE_1_3_0.md 작성. 출시 빌드(AAB)는 사용자 결정으로 보류
- **배운 점:** 서명 키 비밀번호는 저장소에 남기지 않고 빌드할 때만 입력한다
- **변경 파일:** `Rolling Snow/ProjectSettings/ProjectSettings.asset`, `docs/ai-ops/14_RELEASE_1_3_0.md`

## 2026-12-05 18:02 — 출석 시간 조작 방지: 인터넷 시간 + 시계 되돌리기 감지
- **브랜치:** `feature/attendance-clock`
- **무엇을:** 출석 날짜를 인터넷 시간으로 정하고, 오프라인에서 폰 시계를 되돌리면 출석을 막음
- **왜:** 폰 날짜를 앞으로 돌리면 30일 출석 보상(스킨 포함)을 바로 다 받을 수 있었음
- **어떻게:** TrustedClock.cs(구글 generate_204 응답 Date 헤더 + 기기 가동 시간, 마지막으로 본 시각 기록), AttendanceService·AttendanceUI 연결, TrustedClockTests 4개. 문서 docs/ai-ops/15_ATTENDANCE_CLOCK.md
- **배운 점:** 서버 시각을 받은 뒤 기기 가동 시간으로 흘려 쓰면 폰 시계 변경과 무관해진다. 추가 비용 없이 무료 HTTP 응답 헤더로 충분
- **변경 파일:** `Rolling Snow/Assets/Scripts/Attendance/AttendanceService.cs`, `Rolling Snow/Assets/Scripts/Attendance/AttendanceUI.cs`, `Rolling Snow/Assets/Scripts/TrustedClock.cs`, `Rolling Snow/Assets/Scripts/TrustedClock.cs.meta`, `Rolling Snow/Assets/Tests/Editor/TrustedClockTests.cs`, `Rolling Snow/Assets/Tests/Editor/TrustedClockTests.cs.meta`, `docs/ai-ops/15_ATTENDANCE_CLOCK.md`

## 2026-12-05 18:30 — App Check 준비: SDK 추가와 정품 앱 토큰 (차단은 나중에)
- **브랜치:** `feature/app-check`
- **무엇을:** Firebase App Check SDK 13.7.0을 넣고 Android는 Play Integrity, iOS는 DeviceCheck로 토큰을 붙임. 서버 차단은 아직 끔
- **왜:** 조작된 앱이나 스크립트가 랭킹·보상 서버 요청을 보내지 못하게 하려는 준비. 구버전(1.2.1)이 토큰이 없어 지금 차단하면 랭킹이 깨지므로 단계적으로 진행
- **어떻게:** Google 공식 패키지에서 App Check 파일만 Assets/Firebase 구조로 복사(tvOS·Linux 제외), EDM으로 gradle 의존성 갱신, BackendManager.SetUpAppCheck. 문서 docs/ai-ops/16_APP_CHECK.md, firebase/README.md 7단계 갱신
- **배운 점:** App Check 설정은 다른 Firebase 기능보다 먼저 해야 한다. 차단은 콘솔에서 확인된 요청 비율을 본 뒤 Firestore·Functions·엄격 규칙을 함께 켠다
- **변경 파일:** `Rolling Snow/Assets/Plugins/Android/mainTemplate.gradle`, `Rolling Snow/Assets/Scripts/Managers/BackendManager.cs`, `Rolling Snow/ProjectSettings/AndroidResolverDependencies.xml`, `firebase/README.md`, `Rolling Snow/Assets/Firebase/Editor/AppCheckDependencies.xml`, `Rolling Snow/Assets/Firebase/Editor/AppCheckDependencies.xml.meta`, `Rolling Snow/Assets/Firebase/Editor/FirebaseAppCheck_version-13.7.0_manifest.txt`, `Rolling Snow/Assets/Firebase/Editor/FirebaseAppCheck_version-13.7.0_manifest.txt.meta`, `Rolling Snow/Assets/Firebase/Plugins/Firebase.AppCheck.dll`, `Rolling Snow/Assets/Firebase/Plugins/Firebase.AppCheck.dll.meta`, `Rolling Snow/Assets/Firebase/Plugins/iOS/Firebase.AppCheck.dll`, `Rolling Snow/Assets/Firebase/Plugins/iOS/Firebase.AppCheck.dll.meta`, `Rolling Snow/Assets/Firebase/Plugins/x86_64/FirebaseCppAppCheck.bundle`, `Rolling Snow/Assets/Firebase/Plugins/x86_64/FirebaseCppAppCheck.bundle.meta`, `Rolling Snow/Assets/Firebase/Plugins/x86_64/FirebaseCppAppCheck.dll` 외 6개

## 2026-12-05 19:10 — 눈덩이 손맛: 통통 튀기, 꺾을 때 눌림, 충돌 흔들림·눈 조각
- **브랜치:** `feature/snowball-juice`
- **무엇을:** 그림 추가 없이 코드로 눈덩이 생동감 효과 3가지를 넣음
- **왜:** 계획 3단계(주인공 생동감). 굴러가고 부딪히는 느낌이 약했음
- **어떻게:** SnowballJuice.cs(본체 그림은 숨기고 복사본만 움직임), PlayerController.Turned 이벤트, ScoreBasedCameraFollow.Shake, Player 충돌 시 PlayCrash. 회전은 그림에 바닥 그림자가 포함돼 있어 바닥 고정 통통 튀기로 대체. PlayMode 테스트 1개. 문서 docs/ai-ops/17_SNOWBALL_JUICE.md
- **배운 점:** 그림자가 함께 그려진 스프라이트는 회전하면 그림자도 돈다. 바닥을 기준으로 늘였다 줄이면 그림자를 지키면서 움직임을 줄 수 있다
- **변경 파일:** `Rolling Snow/Assets/Scripts/Player.cs`, `Rolling Snow/Assets/Scripts/PlayerController.cs`, `Rolling Snow/Assets/Scripts/ScoreBasedCameraFollow.cs`, `Rolling Snow/Assets/Tests/PlayMode/GameFlowRegressionTests.cs`, `docs/ai-ops/06_GAMEPLAY_PLAN.md`, `Rolling Snow/Assets/Scripts/SnowballJuice.cs`, `Rolling Snow/Assets/Scripts/SnowballJuice.cs.meta`, `docs/ai-ops/17_SNOWBALL_JUICE.md`, `docs/ai-ops/img/crash_chunks.jpg`

## 2026-12-05 19:37 — 날짜 시드 맵: 그날은 모두 같은 맵, 바퀴마다 섞기, 쉬운 구간부터
- **브랜치:** `feature/daily-map`
- **무엇을:** 맵 구간 순서를 한국 날짜 시드로 정하고, 바퀴마다 다시 섞고, 장애물 수로 난이도를 계산해 첫 바퀴는 쉬운 구간부터, 이후 어려운 구간이 붙지 않게 함
- **왜:** 사람마다 맵이 달라 랭킹이 불공정했고, 4개 구간이 같은 순서로 끝까지 반복됐음
- **어떻게:** MapPlanner.cs(순수 로직), WorldScroller는 화면을 채울 만큼만 구간을 깔고 나머지는 끔, 구간 놓을 때 난수 상태 고정으로 아이템도 동일, MapPlannerTests 8개(시드 1,000개). 문서 docs/ai-ops/18_MAP_PLANNER.md
- **배운 점:** 모두 같은 맵을 보장하려면 순서뿐 아니라 '몇 개를 깔지'도 카메라 위치와 무관해야 한다. 실제 반복 구간은 4개였다
- **변경 파일:** `Rolling Snow/Assets/Scripts/WorldScroller.cs`, `docs/ai-ops/06_GAMEPLAY_PLAN.md`, `Rolling Snow/Assets/Scripts/MapPlanner.cs`, `Rolling Snow/Assets/Scripts/MapPlanner.cs.meta`, `Rolling Snow/Assets/Tests/Editor/MapPlannerTests.cs`, `Rolling Snow/Assets/Tests/Editor/MapPlannerTests.cs.meta`, `docs/ai-ops/18_MAP_PLANNER.md`

## 2026-12-05 20:35 — 출시 범위: Android만, iOS 준비물 정리
- **브랜치:** `docs/ios-later`
- **무엇을:** 1.3.0은 Android만 출시하기로 하고, iOS 출시에 필요한 준비물과 순서를 문서로 남김
- **왜:** iOS 번들 ID가 비어 있고 Firebase iOS 설정 파일이 없으며 빌드에 Mac이 필요함
- **어떻게:** docs/ai-ops/19_IOS_LATER.md 작성, 14_RELEASE_1_3_0.md에 출시 범위와 App Check 등록 확인 항목 추가
- **배운 점:** iOS는 번들 ID, Firebase plist, AdMob iOS 앱, DeviceCheck 키, ATT 문구, Mac 빌드가 한꺼번에 필요하다
- **변경 파일:** `docs/ai-ops/14_RELEASE_1_3_0.md`, `docs/ai-ops/19_IOS_LATER.md`

## 2026-12-06 02:30 — 설정 저장: 효과음 크기가 재시작 때 초기화되던 문제
- **브랜치:** `fix/settings-persist`
- **무엇을:** AudioManager가 예전 키로 효과음 믹서를 덮어쓰지 않게 하고, 설정 변경을 디스크에 바로 저장
- **왜:** 설정 화면은 줄인 값을 보여주는데 실제 효과음은 다시 켤 때마다 기본값으로 돌아옴
- **어떻게:** 효과음 크기는 SettingsManager(vol_sfx) 하나만 사용. 진동 변경 즉시 저장, 설정 화면 닫을 때·백그라운드 전환 때 저장. 문서 docs/ai-ops/20_UI_FIXES_1206.md
- **배운 점:** 같은 값을 두 매니저가 다른 키로 저장하면 적용 순서에 따라 한쪽이 조용히 이긴다. 저장 위치는 하나로
- **변경 파일:** `Rolling Snow/Assets/Scripts/Managers/AudioManager.cs`, `Rolling Snow/Assets/Scripts/Managers/SettingsManager.cs`, `Rolling Snow/Assets/Scripts/UI/SettingsUI.cs`, `docs/ai-ops/20_UI_FIXES_1206.md`

## 2026-12-06 02:38 — 나무 바탕 복구: 잘못 지운 상점·스킨·업적·설정 배경 그림
- **브랜치:** `fix/wood-background`
- **무엇을:** 미사용 정리 때 지운 나무결 배경 그림(ui 배경 2.png)을 GUID 그대로 복구
- **왜:** 스토어 버전의 갈색 나무 바탕이 흰 바탕으로 바뀜. 네 씬이 아직 이 그림을 참조하고 있었음
- **어떻게:** ce17987^에서 png와 meta 복원. 지운 79개 GUID를 현재 에셋에서 다시 검색해 남은 참조가 이것뿐임을 확인. 문서 20_UI_FIXES_1206.md 2절
- **배운 점:** FigmaImage 같은 커스텀 Image 참조는 미사용 탐지에서 빠질 수 있다. 삭제 후엔 지운 GUID를 전체 검색해 남은 참조를 확인할 것
- **변경 파일:** `docs/ai-ops/20_UI_FIXES_1206.md`, `Rolling Snow/Assets/Materials/mainMenuAsset/ui \353\260\260\352\262\275 2.png`, `Rolling Snow/Assets/Materials/mainMenuAsset/ui \353\260\260\352\262\275 2.png.meta`, `docs/ai-ops/img/wood_background.jpg`

## 2026-12-06 02:40 — 상점·업적 스크롤: 내용이 눈 지붕 밑으로, 안내 문구는 목록과 함께
- **브랜치:** `fix/menu-scroll-header`
- **무엇을:** 스크롤 영역을 제목 밑까지 넓히고 제목을 위에 그림. 상점·업적 안내를 목록 맨 위 둥근 판으로 옮김. 업적 한/영 이름 추가
- **왜:** 스크롤하면 위가 직선으로 잘려 어색하고, 고정된 업적 요약이 목록을 가리며, 갈색 글자가 나무 바탕에서 안 읽힘
- **어떻게:** 씬 편집(03_Shop, 02_Achievement): Scroll View 위 220 확장+상단 여백, 제목·상단바 순서 변경(업적은 프리팹이라 제목 복사본), HintChip. AchievementCatalog 이름. PlayMode 테스트 추가. 문서 20_UI_FIXES_1206.md 3절
- **배운 점:** 프리팹 인스턴스의 자식은 다른 부모로 옮길 수 없다(조용히 실패). FigmaImage는 일반 Image로 복사하면 그림이 달라지므로 오브젝트째 복제
- **변경 파일:** `Rolling Snow/Assets/Data/AchievementCatalog.asset`, `Rolling Snow/Assets/Scenes/02_Achievement.unity`, `Rolling Snow/Assets/Scenes/03_Shop.unity`, `Rolling Snow/Assets/Tests/PlayMode/ScrollAndTutorialTests.cs`, `docs/ai-ops/20_UI_FIXES_1206.md`, `docs/ai-ops/img/scroll_under_snow.jpg`

## 2026-12-06 02:47 — 노치 대응: 제목 위 빈 띠 채우기, 스크롤 목록도 노치만큼 줄이기
- **브랜치:** `fix/notch-header`
- **무엇을:** 노치로 제목 그림이 내려갈 때 위를 흰 판으로 채우고, 위아래로 늘어난 스크롤 목록을 안전 영역에 맞춤
- **왜:** 노치 있는 폰에서 상점·스킨·업적·설정 맨 위에 갈색 띠가 생기고 목록 첫 줄이 제목에 가려짐
- **어떻게:** ScreenFit: 넓은 위쪽 장식 그림 뒤에 _SafeFill 판, ScrollRect 세로 늘림 오프셋을 노치·홈바만큼 조정(원래 값 기억). 노치 흉내 캡처로 확인. 문서 20_UI_FIXES_1206.md 4절
- **배운 점:** 에디터는 safeArea가 전체 화면이라 노치 문제가 안 보인다. ScreenFit.ApplyAll에 가짜 safeArea를 넣어 캡처하면 재현된다
- **변경 파일:** `Rolling Snow/Assets/Scripts/UI/ScreenFit.cs`, `docs/ai-ops/20_UI_FIXES_1206.md`, `docs/ai-ops/img/notch_fill.jpg`

## 2026-12-06 02:49 — 홈: 원래 TAP TO START 효과 복구, 닉네임 창 가림 해결
- **브랜치:** `fix/home-tap-to-start`
- **무엇을:** 꺼 두었던 원래 TAP TO START! 글자(숨쉬기 효과)를 다시 켜고, 닉네임 창을 덮던 StartPrompt 띠를 제거
- **왜:** 첫 실행 때 닉네임 입력칸이 '탭해서 시작' 띠에 가려 안 보이고, 원래 시작 효과가 사라짐
- **어떻게:** 01_MainMenu 씬 수정. 원래 글자는 홈 배경 묶음 안이라 팝업 뒤에 그려짐. 1080x1920·1080x2400·1170x2532·1440x2560 캡처로 확인. 문서 20_UI_FIXES_1206.md 5절
- **배운 점:** 새 안내를 덧붙일 땐 그리는 순서(형제 순서)가 팝업보다 앞인지 확인할 것
- **변경 파일:** `Rolling Snow/Assets/Scenes/01_MainMenu.unity`, `docs/ai-ops/20_UI_FIXES_1206.md`, `docs/ai-ops/img/home_tap_to_start.jpg`

## 2026-12-06 02:55 — 결과 화면 정돈: 삐져나온 이름표·겹친 안내 정리, 나타나는 효과
- **브랜치:** `fix/result-panel`
- **무엇을:** 버튼 이름표 제거, 실패 힌트·남은 하트를 나무판 아래 한 판으로, 결과 중 상단 점수 표시 숨김, 0.3초 팝인
- **왜:** 결과창 요소가 나무판 밖으로 삐져나오고 글자가 배경·제목과 겹쳐 안 보였음
- **어떻게:** 04_GameScene 결과창 씬 수정, ResultPanelUI에 PlayPopIn·SetHudHidden 추가, GameFlowRegressionTests 검사 추가. 문서 20_UI_FIXES_1206.md 6절
- **배운 점:** 덧붙이는 안내는 기존 그림의 빈 공간을 먼저 재고 배치. 공간이 없으면 판 밖에 별도 판으로
- **변경 파일:** `Rolling Snow/Assets/Scenes/04_GameScene.unity`, `Rolling Snow/Assets/Scripts/UI/ResultPanelUI.cs`, `Rolling Snow/Assets/Tests/PlayMode/GameFlowRegressionTests.cs`, `docs/ai-ops/20_UI_FIXES_1206.md`, `docs/ai-ops/img/result_panel.jpg`

## 2026-12-06 11:01 — 아래로 내릴 때 목록이 하단 메뉴 뒤로 자연스럽게 들어가게
- **브랜치:** `fix/scroll-behind-bottom-menu`
- **무엇을:** 상점·업적 스크롤 영역을 화면 맨 아래까지 늘리고 끝 여백을 맞춤
- **왜:** 하단 메뉴 위에서 항목이 직선으로 잘려 보이고 끝에 빈 공간이 크게 남았음
- **어떻게:** Scroll View 아래 offset 0, 상점의 투명 빈칸 끄기, 끝 공간 400으로 통일, Elastic 스크롤, RectMask2D softness, 회귀 테스트 추가
- **배운 점:** Figma 셰이더는 RectMask2D softness를 지원하지 않아 흐림 대신 메뉴 뒤로 들어가는 방식이 확실함
- **변경 파일:** `Rolling Snow/Assets/Scenes/02_Achievement.unity`, `Rolling Snow/Assets/Scenes/03_Shop.unity`, `Rolling Snow/Assets/Tests/PlayMode/ScrollAndTutorialTests.cs`, `docs/ai-ops/20_UI_FIXES_1206.md`, `docs/ai-ops/img/scroll_behind_menu.jpg`

## 2026-12-06 12:37 — Play 게임즈 플러그인 추가 (구글 로그인 준비)
- **브랜치:** `feat/play-games-plugin`
- **무엇을:** Google Play Games plugin 2.3.0과 안드로이드 의존성, 설정 전 안드로이드 빌드를 막는 검사
- **왜:** 구글 계정 연결로 기록을 클라우드에 보관하기 위한 준비
- **어떻게:** 플러그인 폴더만 넣고 EDM은 기존 버전 유지, games-v2·nearby 의존성 해결, 앱 ID가 비면 빌드 실패(PlayGamesInitProvider가 켜질 때 초기화)
- **배운 점:** games-v2 AAR 매니페스트에 PlayGamesInitProvider가 있어 앱 ID 없이 배포하면 시작 시 꺼질 수 있음
- **변경 파일:** `Rolling Snow/Assets/Plugins/Android/mainTemplate.gradle`, `Rolling Snow/ProjectSettings/AndroidResolverDependencies.xml`, `Rolling Snow/Assets/Editor/PlayGamesBuildCheck.cs`, `Rolling Snow/Assets/Editor/PlayGamesBuildCheck.cs.meta`, `Rolling Snow/Assets/GooglePlayGames.meta`, `Rolling Snow/Assets/GooglePlayGames/`, `Rolling Snow/Assets/Plugins/Android/GooglePlayGamesManifest.androidlib.meta`, `Rolling Snow/Assets/Plugins/Android/GooglePlayGamesManifest.androidlib/`, `Rolling Snow/ProjectSettings/GooglePlayGameSettings.txt`, `docs/ai-ops/21_GOOGLE_LOGIN.md`

## 2026-12-06 12:38 — 구글 계정 연결과 진행 상황 클라우드 저장
- **브랜치:** `feat/google-cloud-save`
- **무엇을:** Play 게임즈 로그인을 Firebase 계정에 연결하고 진행 상황을 saves/{uid}에 자동 저장, 기존 기록이 있으면 기기/클라우드 중 고르기
- **왜:** 앱을 지우거나 폰을 바꾸면 기록이 모두 사라졌고 로그인 기능·UI가 없었음
- **어떻게:** SaveSnapshot(PlayerPrefs 키 묶음 JSON), GoogleAccount(LinkWithCredential, 이미 쓰는 계정이면 SignInWithCredential 후 고르기), SaveChoicePopup, 설정·닉네임 창 버튼(설정 전엔 숨김), Firestore 규칙과 테스트
- **배운 점:** 주간 보상 영수증 키는 날짜마다 달라 목록으로 모아야 클라우드로 옮길 수 있음
- **변경 파일:** `Rolling Snow/Assets/Scenes/00_Logo.unity`, `Rolling Snow/Assets/Scenes/01_MainMenu.unity`, `Rolling Snow/Assets/Scenes/06_Settings.unity`, `Rolling Snow/Assets/Scripts/Managers/BackendManager.cs`, `Rolling Snow/Assets/Scripts/Managers/GoldSystem.cs`, `Rolling Snow/Assets/Scripts/Managers/HeartSystem.cs`, `Rolling Snow/Assets/Tests/PlayMode/ScrollAndTutorialTests.cs`, `docs/ai-ops/21_GOOGLE_LOGIN.md`, `firebase/firestore.rules`, `firebase/firestore.strict.rules`, `firebase/rules-test/rules.test.js`, `Rolling Snow/Assets/Scripts/Backend/GoogleAccount.cs`, `Rolling Snow/Assets/Scripts/Backend/GoogleAccount.cs.meta`, `Rolling Snow/Assets/Scripts/Backend/SaveSnapshot.cs`, `Rolling Snow/Assets/Scripts/Backend/SaveSnapshot.cs.meta` 외 7개

## 2026-12-06 13:22 — 클라우드 기록 고를 때 최고 점수는 높은 쪽 자동 유지
- **브랜치:** `feat/best-score-auto`
- **무엇을:** 기기/클라우드 고르기에서 최고 점수는 선택 대상에서 빼고 두 기록 중 높은 값을 남김
- **왜:** 점수는 고르게 하지 말고 높은 걸로 자동으로 해 달라는 요청
- **어떻게:** SaveSnapshot.KeepBestHighScore, 기기 선택 시 클라우드 점수가 높으면 기기에 반영 후 업로드, 고르기 창에서 점수 줄 빼고 안내 문구
- **배운 점:** 선택형 병합에서도 단조 증가 값(최고 점수)은 max로 합치는 게 자연스러움
- **변경 파일:** `Rolling Snow/Assets/Scripts/Backend/GoogleAccount.cs`, `Rolling Snow/Assets/Scripts/Backend/SaveSnapshot.cs`, `Rolling Snow/Assets/Scripts/UI/SaveChoicePopup.cs`, `Rolling Snow/Assets/Tests/Editor/SaveSnapshotTests.cs`, `docs/ai-ops/21_GOOGLE_LOGIN.md`
