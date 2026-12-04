# 01. Rolling Snow 프로젝트 분석

> 작성: 2026-12-04 · 기준 커밋 `1c08aa5 update without Ad` · Unity 6000.3.10f1 (6.3 LTS), URP 2D

## 1. 프로젝트 한 줄 설명

눈덩이가 언덕을 굴러 내려가며 장애물을 피하고, 커질수록 점수가 오르는 **모바일 2D 엔드리스 러너**입니다. 플랫폼은 Android가 주력이고 iOS 설정도 들어 있습니다.

## 2. 구성

| 영역 | 내용 | 주요 파일 |
|---|---|---|
| 씬 (빌드 7개) | 로고 → 메인 메뉴 → 업적 / 상점 / 게임 / 인벤토리 / 설정 | `Assets/Scenes/00_Logo` ~ `06_Settings` |
| 게임플레이 | 이동·하강(`PlayerController`), 성장·스킨·파워업(`Player`), 무적(`PlayerInvincibility`), 무한 맵 재배치(`WorldScroller`), 아이템(`ItemPickup`) | `Assets/Scripts/*.cs` |
| 진행 관리 | 점수·게임오버·결과창·업적 체크(`GameManager`, 785줄) | `GameManager.cs` |
| 재화·성장 | 골드, 하트(시간 회복), 스킨 뽑기(`RandomRewardButton`, 1353줄), 출석, 업적 보상 | `Managers/`, `Attendance/`, `Achievements/`, `Skins/` |
| 온라인 | Firebase Auth(익명 로그인 등), Firestore 일일 랭킹, Cloud Functions 랭킹 보상 | `Backend/`, `Managers/BackendManager.cs` |
| UI | uGUI + TextMeshPro, Figma 연동(UnityFigmaBridge)으로 UI 가져옴 | `UI/`, `Figma/`, `Editor/ConvertFigma*` |
| 기타 | 한/영 로컬라이징(자체 구현), 오디오 매니저, 햅틱 | `Localization/`, `AudioManager.cs` |

스크립트는 게임 코드 65개 파일, 약 1만 4천 줄(13,847줄)입니다. SDK는 Firebase, Google Mobile Ads, TheBackend(뒤끝), External Dependency Manager가 `Assets/` 아래에 들어 있습니다.

## 3. 한계와 고칠 점

중요도 순입니다. **[보안]**과 **[버그 위험]**이 우선입니다.

1. **[보안] 재화가 기기에만 저장됩니다.** 골드·하트·스킨 보유가 `PlayerPrefs`에 평문으로 저장됩니다(`GoldSystem.cs:132`, `HeartSystem.cs:275`, `SkinStorage.cs:47`). 루팅 기기나 에디터로 쉽게 조작할 수 있고, 하트 회복은 기기 시계 기준이라 시계만 바꾸면 하트가 찹니다. → 재화는 Firestore + Cloud Functions(서버 시간 기준)로 옮기는 것이 장기 해법입니다. 단기로는 해시 검증과 서버 시간 동기화를 넣습니다.
2. **[보안/정리] 광고를 뺐는데 광고 코드가 남아 있습니다.** 최근 커밋이 "Remove Ad"인데 `RewardedAdManager.cs`에 실제 AdMob 광고 단위 ID가 남아 있고, `HeartRewardSample.cs`, `NicknameChangeButton.cs`가 아직 참조합니다. Google Mobile Ads SDK(105개 파일)도 그대로입니다. 광고를 다시 넣을 계획이 없다면 SDK와 코드를 함께 제거해야 빌드 크기와 Play 정책(광고 ID 권한) 문제가 줄어듭니다.
3. **[구조] 거대 클래스가 있습니다.** `RandomRewardButton`(1353줄), `GameManager`(785줄), `RankingPanelUI`(766줄)가 UI·로직·연출을 한 클래스에서 처리합니다. 수정할 때마다 부작용 위험이 크고, 자동 수정 에이전트에게도 불리합니다(문맥이 큼). → 로직(뽑기 확률, 보상 지급)과 연출(UI 애니메이션)을 분리합니다.
4. **[테스트] 자동 테스트가 없습니다.** Test Framework 패키지는 있지만 테스트 어셈블리(asmdef)가 하나도 없습니다. 자동 개선 파이프라인의 "검증" 단계가 지금은 컴파일 성공 여부밖에 볼 수 없습니다. → 재화 계산, 하트 회복, 뽑기 확률부터 EditMode 테스트를 만듭니다.
5. **[성능] 매 프레임 할 필요 없는 일을 합니다.** `GameManager.Update`가 매 프레임 점수 문자열을 만들고 업적을 검사합니다(GC 할당 → 저사양 기기 끊김). 점수가 정수로 바뀔 때만 갱신하고, 업적은 0.5초 간격이나 이벤트로 검사하면 됩니다.
6. **[성능] Unity 6에서 사용 중단된 API를 씁니다.** `FindObjectOfType` 13곳, `GameObject.Find` 1곳, `FindObjectsOfType<TextMeshProUGUI>` 1곳. 느리고 경고가 납니다. → 직렬화 참조나 `FindFirstObjectByType`으로 바꿉니다.
7. **[품질] 로그가 많습니다.** 게임 스크립트에 `Debug.Log` 145개가 있습니다. 릴리스 빌드에서도 문자열 생성 비용이 듭니다. → `[Conditional("DEVELOPMENT_BUILD")]` 래퍼로 바꿉니다.
8. **[문서] README가 실제와 다릅니다.** README에는 Unity 2022.3, `Main.unity`, `Scripts/Gameplay/` 같은 폴더가 적혀 있지만 실제는 Unity 6.3, `00_Logo`~`06_Settings` 씬, 다른 폴더 구조입니다.
9. **[저장소] SDK가 저장소를 무겁게 합니다.** `Assets/Firebase` 391MB(Android용 m2repository 포함), `Plugins` 162MB, `GeneratedLocalRepo` 24MB가 Git에 들어 있습니다. → Firebase는 UPM 패키지(tgz 또는 레지스트리)로 바꾸면 Assets에서 빠집니다.
10. **[설정] `google-services.json`이 커밋되어 있습니다.** 비밀 키는 아니지만 공개 저장소가 된다면 Firebase API 키 제한(Android 패키지명·SHA 지문)과 Firestore 보안 규칙을 반드시 점검해야 합니다.
11. **[보안] 랭킹 점수를 클라이언트가 직접 씁니다.** `BackendRank`가 `leaderboards/.../entries/{uid}`에 점수를 바로 `SetAsync`합니다. Firestore 규칙에서 막지 않으면 조작된 점수로 1등을 하고 `DailyRankReward` 보상까지 받을 수 있습니다. (정정: 처음에 `functionSignatureKey`가 앱 안에 있다고 썼으나, 실제로는 값을 설정하는 코드가 없어 빈 값이라 보내지지 않습니다.) → 점수 제출을 Cloud Function으로 옮기고, 플레이 시간 대비 점수 상한 같은 서버 검증을 넣습니다.
12. **[보안] 게스트 계정 비밀번호가 평문입니다.** 자동 로그인용 `guest.local` 이메일·비밀번호를 `PlayerPrefs`에 평문 저장합니다(`BackendManager.SaveCredentials`). → Firebase 익명 로그인(`SignInAnonymouslyAsync`)으로 바꾸면 비밀번호 자체가 필요 없습니다.

### Firebase 사용 범위

| 기능 | 용도 | 위치 |
|---|---|---|
| Auth | 게스트 자동 가입·로그인 (랜덤 이메일/비밀번호) | `BackendManager`, `Backend/BackendLogin.cs` |
| Firestore `users/{uid}` | uid, 닉네임, 생성 시각, 최고 점수 | `Backend/UserData.cs` (클래스명 `BackendGameData`) |
| Firestore `leaderboards/{id}/daily/{yyyyMMdd}/entries/{uid}` | 일일 랭킹(KST 기준) | `Backend/BackendRank.cs` |
| Cloud Functions `DailyRankReward` | 어제 랭킹 보상 확인·지급 | `Backend/BackendRankReward.cs` |

골드·하트·스킨·업적·출석은 Firebase에 없고 기기에만 저장됩니다.

## 4. 최적화 후보

| 대상 | 현재 | 제안 | 기대 효과 |
|---|---|---|---|
| 폰트 에셋 `Fonts/강원교육튼튼` (TMP) | **38MB** | 쓰는 글자만 담은 정적 아틀라스(한글 2350자 + 영숫자)로 다시 굽거나 Dynamic + 작은 아틀라스 | 빌드 수십 MB 감소 |
| Firebase SDK | Assets에 391MB | UPM 패키지로 전환, 안 쓰는 모듈(Functions 외) 제거 | 저장소·임포트 시간 감소 |
| TheBackend SDK | 1.5MB, 게임 코드에서 사용 0곳 | 제거 | 정리 |
| Google Mobile Ads | 광고 제거 후에도 남음 | 제거(또는 재도입 결정) | 빌드 크기·권한 감소 |
| 패키지 | Visual Scripting, Multiplayer Center, Collab Proxy, Terrain/Cloth/Vehicles/VR/XR/Wind 모듈 | 사용 여부 확인 후 제거 | 컴파일·빌드 시간 감소 |
| `GameManager.Update` | 매 프레임 문자열·업적 검사 | 값 변경 시에만 갱신 | GC 감소 |
| `Debug.Log` 145개 | 릴리스에도 실행 | 개발 빌드에서만 실행 | CPU·로그 감소 |
| 오디오 16개(6.4MB) | 확인 필요 | BGM은 Streaming + Vorbis, 짧은 효과음은 Decompress On Load + Mono | 메모리 감소 |

## 5. 쓰지 않는 파일 (보고만, 삭제 안 함)

`automation/find_unused_assets.py`로 "어떤 씬·프리팹·에셋에서도 GUID로 참조되지 않는 파일"을 찾았습니다. 전체 목록은 [unused_assets.txt](unused_assets.txt)에 있습니다.

| 폴더 | 개수 | 크기 | 대표 예 |
|---|---|---|---|
| Materials | 34 | 2.09 MB | `settingsAsset/Exclude.png`, UIAsset 이미지들 |
| Fonts | 2 | 1.59 MB | `강원교육튼튼.ttf`, `NanumSquareEB.ttf` (TMP 에셋으로 이미 구워져 원본이 참조되지 않음. 다시 구울 때 필요하니 보관 권장) |
| Prefabs | 28 | 0.61 MB | `Particle System.prefab`, `SettingsPanel.prefab`, `SHOP Variant.prefab`, `death motion/*.svg` 중복본(`IMG_1862 1.svg` 등) |
| Audio | 3 | 0.36 MB | `deathSound.wav`, `curve.wav`, 확장자 없는 `curve` |
| Figma | 3 | 0.24 MB | `Figma/Pages/*.prefab` (Figma 임포트 산출물) |
| Scripts | 7 | 0.02 MB | `AchievementRewardPopup.cs`, `NoHeartsRestartMessage.cs`, `SettingsAudioUI.cs`, `MenuManager.cs`, `PlayButton.cs`, `LocalizedSpriteRenderer.cs`, `FinishLine.cs` |
| 기타 | 5 | – | `Textures/track_texture.asset`, `Data/FigmaPrefabMap.asset`, `InputActions/Restart.inputactions` |

그 밖에 확실히 정리할 것:
- `Assets/_Recovery/0.unity`, `0 (1).unity`: Unity 크래시 복구 씬
- `Assets/_UnusedTextures/`: 빈 폴더
- `Assets/Scenes/Figma.unity`: 빌드에 포함되지 않은 작업용 씬

> **주의:** 이 검사는 `Resources.Load`, Addressables, 문자열 경로, `AddComponent<T>()`로 쓰이는 파일은 잡지 못합니다. 지우기 전에 Unity에서 해당 파일을 우클릭 → *Find References In Scene*으로 확인하고, 브랜치에서 지운 뒤 모든 씬을 한 번씩 플레이해 보세요.

## 6. 나아가야 할 방향

1. **안정화 (지금 ~ 2주):** 광고 코드 정리, 재화 서버 이관 설계, 테스트 asmdef 추가, README 갱신.
2. **데이터 기반 운영 (1개월):** 플레이 이벤트(시작·사망 위치·점수·뽑기)를 AWS로 수집해 "어디서 이탈하는지"를 보고 난이도·보상을 조정합니다. ([02_ARCHITECTURE.md](02_ARCHITECTURE.md) 3절)
3. **자동 개선 루프 (1~2개월):** 유저 피드백 → LangGraph 파이프라인 → PR → 사람 승인 → 배포. 이미 골격은 `automation/feedback_graph.py`에 있습니다.
4. **콘텐츠 확장:** 코스(맵) 다양화, 시즌 스킨, 주간 이벤트, 친구 랭킹.
5. **수익 모델 재결정:** 광고를 뺀 상태라면 스킨 IAP, 광고 제거 패스, 시즌 패스 중 무엇을 할지 결정해야 합니다.

## 7. 발전 가능한 점

- **코스 생성 자동화:** 지금은 Figma에서 코스를 그려 프리팹으로 변환합니다(`ConvertFigmaCourseToPrefabs`). 세그먼트 단위로 난이도 태그를 달면 `WorldScroller`가 플레이 시간에 따라 난이도별 세그먼트를 섞어 무한하게 다양한 코스를 만들 수 있습니다.
- **원격 설정:** 하트 회복 시간, 골드 보상, 뽑기 확률을 Firebase Remote Config로 빼면 앱 업데이트 없이 밸런스를 조정하고 A/B 테스트할 수 있습니다.
- **라이브 이벤트:** 출석(`AttendanceService`)과 랭킹 보상 구조가 이미 있으므로 주간 토너먼트로 확장하기 쉽습니다.
- **소셜:** 결과 화면 공유 이미지, 친구 초대 보상.

## 8. LLM / RAG 적용 가능한 곳

| 적용처 | 방식 | 난이도 | 효과 |
|---|---|---|---|
| 유저 피드백·스토어 리뷰 분류와 중복 묶기 | LLM 분류 + 임베딩 군집 | 낮음 | 자동 개선 파이프라인 입구 (이미 `classify` 노드로 구현) |
| 코드 수정 에이전트의 문맥 검색 | 코드·DEVLOG·문서 RAG | 중간 | 수정 정확도 상승. 지금은 키워드 검색, 이후 임베딩으로 교체 |
| 패치 노트 자동 작성 | DEVLOG → 유저용 요약 | 낮음 | 스토어 업데이트 문구 자동화 |
| 다국어 번역 | `LocalizedString` 테이블을 LLM으로 번역 후 검수 | 낮음 | 일본어·중국어 등 출시 확장 |
| 닉네임·채팅 필터 | LLM 기반 욕설·사칭 판별 (`NicknamePanelUI`) | 낮음 | 운영 부담 감소 |
| 고객 문의 챗봇 | FAQ·정책 문서 RAG | 중간 | CS 자동 응대 |
| 데이터 분석 질의 | 자연어 → Athena SQL (Text-to-SQL) | 중간 | 기획자가 직접 지표 조회 |
| 밸런스 제안 | 사망 위치·이탈 데이터 요약 → 조정안 생성 | 중간 | 기획 의사결정 보조 |
