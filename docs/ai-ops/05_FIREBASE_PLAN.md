# 05. Firebase 최적화 계획

> 작성: 2026-12-04 · Firebase Unity SDK 13.7.0 (iOS 12.8.0) · 코드 기준 분석이며 Firebase 콘솔(보안 규칙, Functions 코드, 사용량)은 아직 확인하지 않았습니다.

## 1. 현재 상태

### 쓰는 기능

| 모듈 | 용도 | 상태 |
|---|---|---|
| Auth | 게스트 자동 가입·로그인 (`guest_xxx@guest.local` + 랜덤 비밀번호, PlayerPrefs 평문 저장) | 사용 |
| Firestore | `users/{uid}`, `leaderboards/{id}/daily/{yyyyMMdd}/entries/{uid}` | 사용 |
| Functions | `DailyRankReward` (어제 랭킹 보상 확인·지급) | 사용 |
| **Storage** | – | **설치만 되어 있고 코드에서 사용 0곳** |

### 용량 (Git에 들어 있는 것)

| 경로 | 크기 | 내용 | 필요한가 |
|---|---|---|---|
| `Assets/Firebase/Plugins/x86_64/*.bundle` | 약 194 MB | macOS 에디터·데스크톱용 | Mac에서 작업하는 사람이 없으면 불필요 |
| `Assets/Firebase/Plugins/x86_64/*.so` | 약 125 MB | Linux 에디터·데스크톱용 | 불필요 |
| `Assets/Firebase/Plugins/x86_64/*.dll` | 약 33 MB | Windows 에디터 Play 모드용 | **필요** |
| `Assets/Plugins/tvOS/Firebase` | 80 MB | Apple TV용 | 불필요 |
| `Assets/Plugins/iOS/Firebase` | 80 MB | iOS 빌드용 | iOS 출시 계획 있으면 필요 |
| `Assets/Firebase/m2repository` | 25 MB | Android 라이브러리 | 필요 (UPM 전환 시 Assets에서 빠짐) |
| `Assets/GeneratedLocalRepo/Firebase` | 25 MB | 위와 같은 내용의 EDM4U 사본 | 중복 |

→ 정리하면 저장소에서 **최대 약 450 MB**가 빠집니다. Android APK 크기에는 영향이 작습니다(데스크톱·Apple용 파일은 Android 빌드에 안 들어감). Storage 모듈을 빼는 만큼만 APK가 줄어듭니다.

### 요청 흐름 (로그인 1회 기준)

```
로그인 → EnsureUserDocument (users 읽기 1, 없으면 쓰기 1)
       → 닉네임 있으면 RankInsert(로컬 최고점)
            → EnsureUserDocument 또 실행 (users 읽기 1)   ← 중복
            → 랭킹 쓰기 1
            → GameDataUpdate (users 쓰기 1)
최고점 갱신 시 → RankInsert (읽기 1 + 쓰기 2)
랭킹 창 열 때마다 → 상위 N개 서버 조회 (Source.Server, 캐시 안 씀)
```

로그인 한 번에 **읽기 2 + 쓰기 2**, 최고점 갱신마다 **읽기 1 + 쓰기 2**, 랭킹 창을 열 때마다 **읽기 N**(N = 표시 인원)이 듭니다.

### 문제

1. **점수 조작:** 앱이 랭킹 점수를 Firestore에 직접 씁니다. 보안 규칙에서 막지 않으면 아무 점수나 넣을 수 있고, 그 점수로 `DailyRankReward` 보상까지 받습니다.
2. **일일 랭킹이 사실상 역대 최고점 랭킹:** 로그인할 때 **역대 최고점**(`GetLocalHighScore`)을 **오늘** 랭킹에 넣고, 이후에는 역대 최고점을 넘을 때만 다시 씁니다. 그래서 오늘 실력과 상관없이 예전 최고점이 오늘 랭킹에 올라갑니다. 의도한 동작인지 확인이 필요합니다.
3. ~~함수 서명 키가 앱 안에 있음~~ **(정정)** `BackendRankReward.FunctionKey`는 설정하는 코드가 없어 빈 값이고, 빈 값이면 보내지 않습니다. 앱 안에 키는 없습니다. 대신 보상 함수가 호출자를 어떻게 검증하는지는 소스가 없어 확인하지 못했습니다.
4. **게스트 비밀번호 평문 저장:** 익명 로그인이면 비밀번호 자체가 필요 없습니다.
5. **불필요한 요청:** 사용자 문서 중복 조회, 쓰기 2번을 1번으로 묶을 수 있음, 랭킹 캐시 없음.

## 2. 단계별 계획

위험이 낮고 효과가 확실한 것부터 합니다. 각 단계는 별도 PR입니다.

### 0단계 — 확인 (반나절, 감독관 도움 필요)

| 확인할 것 | 이유 |
|---|---|
| Firestore 보안 규칙 현재 내용 | 점수 조작이 실제로 가능한지 판단 |
| `DailyRankReward` 함수 소스 위치 | 3단계에서 수정해야 함 (이 저장소에는 없음) |
| Firebase 콘솔 사용량·요금제 (Spark/Blaze) | 요청 최적화의 실제 효과 판단 |
| 팀원 중 Mac 사용자 여부, iOS 출시 계획 | 1단계에서 지울 범위 결정 |
| 일일 랭킹이 "오늘 점수"인지 "역대 최고점"인지 | 2단계 수정 방향 결정 |

### 1단계 — SDK 정리 (1일, 게임 코드 변경 없음)

| 작업 | 효과 | 검증 |
|---|---|---|
| Firebase Storage 모듈 제거 (`Assets/Firebase/**/Storage*`, `StorageDependencies.xml`, `firebase-storage-unity`) | APK 소폭 감소, 의존성 감소 | 컴파일, Android Resolver 재실행, 로그인·랭킹 동작 |
| tvOS 폴더 제거 | 저장소 −80 MB | – |
| (Mac 사용자 없으면) x86_64 `.bundle`, `.so` 제거 | 저장소 −319 MB | Windows 에디터 Play 모드에서 로그인 |
| (권장) Firebase를 `.unitypackage` 대신 **UPM tgz 패키지**로 전환 | `Assets/Firebase`, `GeneratedLocalRepo`, `Plugins/*/Firebase`가 Assets에서 빠짐. 버전 업데이트가 `manifest.json` 한 줄로 끝남 | 위와 동일 + Android 빌드 성공 |

> 이미 Git 히스토리에 들어간 용량은 파일을 지워도 줄지 않습니다. 저장소 클론 크기까지 줄이려면 `git filter-repo`로 히스토리를 다시 써야 하는데, 팀원 전원이 새로 클론해야 하므로 따로 결정합니다.

### 2단계 — 요청 줄이기 (1~2일)

| 작업 | 지금 | 이후 |
|---|---|---|
| `EnsureUserDocument`를 세션당 한 번만 실행 (성공하면 플래그) | 로그인 시 2번 | 1번 |
| 랭킹 쓰기 + 사용자 문서 쓰기를 `WriteBatch` 하나로 | 쓰기 2번 (중간에 실패하면 둘이 어긋남) | 원자적 1번 |
| 서버의 오늘 점수보다 높을 때만 쓰기 | 로그인마다 쓰기 | 필요할 때만 |
| 랭킹 목록 60초 캐시 (그 사이 다시 열면 캐시 표시) | 열 때마다 서버 조회 | 60초에 최대 1번 |
| `WaitUntil(() => task.IsCompleted)` 11곳을 공통 헬퍼로 정리, 실패 시 재시도·타임아웃 통일 | 곳마다 다른 처리 | 일관된 오류 처리 |
| 일일 랭킹 의미 수정 (0단계 결정에 따름): 오늘 판의 점수를 기록 | 역대 최고점 기록 | 오늘 최고점 기록 |
| 백엔드 로그 정리 (`BackendManager`에만 `Debug.Log` 55개) | 릴리스에도 출력 | 개발 빌드만 |

예상 효과: 로그인당 Firestore 읽기·쓰기 약 50% 감소, 랭킹 조회 횟수 감소. DAU가 작을 때 금액 차이는 크지 않지만 무료 한도(Spark: 일 읽기 5만, 쓰기 2만) 안에 오래 머물 수 있습니다.

검증: EditMode 테스트로 "오늘 점수보다 낮으면 쓰지 않음" 같은 판단 로직을 확인하고, Firebase Emulator Suite(로컬 Firestore)로 실제 요청 횟수를 셉니다.

### 3단계 — 보안 (3~5일, 서버 코드 포함)

| 작업 | 내용 |
|---|---|
| 익명 로그인 전환 | 신규 유저는 `SignInAnonymouslyAsync`. 기존 게스트 계정은 저장된 이메일·비밀번호로 계속 로그인시키고, 비밀번호는 더 이상 새로 만들지 않음. (기존 uid를 바꾸면 랭킹·닉네임이 끊기므로 강제 이전은 하지 않음) |
| 점수 제출을 Cloud Function으로 | 새 callable 함수 `submitScore(score, runSeconds)`. 서버에서 "플레이 시간 대비 최대 점수" 같은 상한 검사 후 기록 |
| Firestore 보안 규칙 강화 | `leaderboards` 클라이언트 쓰기 금지(함수만 씀), `users/{uid}`는 본인만, 닉네임 길이·형식 검사 |
| App Check (Play Integrity) | 정품 앱에서 온 요청만 허용 |
| 보상 함수 점검 | `DailyRankReward`가 중복 지급을 막는지(트랜잭션) 확인 |

검증: Emulator에서 규칙 테스트(`@firebase/rules-unit-testing`), 조작된 점수 제출이 거부되는지 확인.

### 4단계 — 더 활용하기 (선택)

| 기능 | 쓰임 | 비고 |
|---|---|---|
| Remote Config | 하트 회복 시간, 골드 보상, 뽑기 확률을 앱 업데이트 없이 조정, A/B 테스트 | 효과 대비 작업량이 가장 작음 |
| Crashlytics | 크래시·ANR 수집 | 출시 전 필수에 가까움 |
| 재화 서버 이관 | 골드·하트·스킨을 Firestore + Functions로 | 작업량 큼. 3단계 이후 |
| Analytics + BigQuery 내보내기 | 유저 행동 분석 | **AWS 수집 파이프라인(02 문서 3절)과 역할이 겹칩니다.** 둘 중 하나로 정해야 합니다. Firebase 쪽은 구축이 빠르고, AWS 쪽은 분석 자유도가 높습니다. |

## 3. 일정 요약

| 단계 | 기간 | 감독관 결정 필요 |
|---|---|---|
| 0. 확인 | 반나절 | 보안 규칙·함수 소스·콘솔 접근, Mac/iOS 여부, 일일 랭킹 의미 |
| 1. SDK 정리 | 1일 | UPM 전환 여부 |
| 2. 요청 줄이기 | 1~2일 | – |
| 3. 보안 | 3~5일 | 함수 배포 권한 |
| 4. 활용 | 기능별 | Analytics를 Firebase로 할지 AWS로 할지 |

## 4. 진행 상황 (2026-12-04)

감독관 결정: iOS 출시 중(→ iOS·Mac 파일 유지), 일일 랭킹은 역대 최고점 방식 유지, 유저 분석은 AWS.

| 단계 | 상태 | 내용 |
|---|---|---|
| 0. 확인 | 일부 | 보안 규칙·`DailyRankReward` 소스는 이 PC와 GitHub 저장소 51개에서 찾지 못함. 콘솔 접근 필요 |
| 1. SDK 정리 | 완료 | Storage 모듈, tvOS, Linux `.so` 제거(저장소 약 210MB). **UPM 전환은 보류:** 지금 Android 빌드를 이 PC에서 검증할 수는 있게 됐지만, iOS 빌드는 Mac이 필요해 검증할 수 없음 |
| 2. 요청 줄이기 | 완료 | 로그인 시 사용자 문서 읽기 3번 → 1번, 랭킹 쓰기 2번 → 원자적 1번, 같은 날 같거나 낮은 점수 재기록 안 함, 랭킹 목록 60초 캐시, 닉네임 변경 시 중복 쓰기 제거, 백엔드 정보 로그를 개발 빌드에서만 출력, 모바일에서 매번 예외를 내던 시간대 조회 제거. **WaitUntil 공통 헬퍼는 하지 않음**(동작 차이 없이 변경 범위만 커짐) |
| 3. 보안 | 코드 완료, 미배포 | 신규 유저 익명 로그인(실패 시 기존 방식), `submitScore` 함수, 보안 규칙 2종(에뮬레이터 테스트 통과), 앱의 함수 전환 스위치(`UseSubmitScoreFunction`, 기본 꺼짐). 배포 순서는 `firebase/README.md` |
| 4. 활용 | AWS 분석만 진행 | AWS 수집·집계 코드 완료(`aws/analytics`, 미배포). Remote Config·Crashlytics는 Firebase SDK 모듈을 새로 들여와야 하고, iOS 빌드 검증이 안 되는 상태라 보류 |
