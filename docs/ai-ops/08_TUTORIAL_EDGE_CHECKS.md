# 첫 실행 튜토리얼, 배경 가장자리, 점검 결과 (2026-12-04)

## 1. 첫 실행 튜토리얼

![튜토리얼](img/tutorial_phone.png)

- `04_GameScene`에 처음 들어가면(`PlayerPrefs` "Tutorial.TapToTurn.Done"이 1이 아니면) 화면 위에 안내를 띄우고 시간을 멈춥니다(`Time.timeScale = 0`).
- 그림 두 장(`Resources/Tutorial/tap_frame_1/2.png`)을 0.55초마다 바꿔 보여 주고, 살짝 커졌다 작아지게 합니다. 문구는 한국어/영어로 나옵니다.
- 화면을 탭하면 효과음과 함께 안내가 사라지고 시간이 다시 흐릅니다. 다음 판부터는 나오지 않습니다.
- 파일: `Scripts/UI/FirstRunTutorial.cs`, `Scripts/UI/TutorialConfig.cs`, `Resources/Tutorial/TutorialConfig.asset`
- 그림은 코드로 그린 임시 그림입니다. 디자이너가 오면 PNG 두 장만 바꾸면 됩니다.

## 2. 배경 가장자리 채우기

![가장자리](img/game_edge_after.jpg)

(왼쪽부터 폰, 폴드, 태블릿)

- 폴드·태블릿처럼 넓은 화면에서 배경 그림 끝이 보이던 문제를 고쳤습니다.
- 배경 그림 양쪽 끝의 색을 위에서 아래까지 뽑아 바깥쪽을 같은 색으로 채우고, 경계는 부드럽게 흐려지도록 이었습니다. 카메라 배경색도 끝 색의 평균으로 맞췄습니다.
- 맵 경계선(`background obstacle_left/right`)은 게임 판정이라 그대로 둡니다.
- 파일: `Scripts/BackgroundEdgeFill.cs` (씬 수정 없이 실행 중에 붙음)

## 3. 점검 결과

| 항목 | 결과 |
|---|---|
| 스크롤 | 업적(내용 2410 / 화면 1896), 상점(2140 / 2125) 모두 끝까지 스크롤됨. PlayMode 테스트로 확인 |
| 보상 광고 버튼 | 버튼 → 확인창(상단 바는 생략) → AdMob 보상형 광고 → 하트 1개 또는 골드(상단 바 50, 기본 20) → 60초 대기. 광고가 아직 안 불러졌으면 아무 반응이 없던 것을 "안 됨" 효과음 + 다시 불러오기로 바꿈 |
| 소리 | 설정 슬라이더 → `GameMixer`의 MusicVolume/SFXVolume → AudioManager 연결 정상. 효과음 10개 파일 모두 있음 |
| 진동 | 지금까지 Android에서만 울렸음. iOS에서도 울리게 바꿈(`Haptics.cs`). iOS는 `Handheld.Vibrate`가 강한 진동 하나뿐 |
| 언어 | 랭킹 창, 닉네임 오류, 광고 확인 문구를 한국어/영어로 바꿈 |

남은 미번역 문구: "TAP TO START!", 업적 보상 팝업 일부, 무적 보너스 "BONUS +{0}", 닉네임 변경 버튼 메시지, 상점 "AD"/"Rarity", 입력칸 안내 문구.

## 4. 랭킹 동작

- 저장 위치: Firestore `leaderboards/{RankUuid}/daily/{yyyyMMdd, 한국 시간}/entries/{uid}`
- 기기에 저장된 최고 점수가 오르면 그날 표에 올립니다. 화면에는 상위 50명을 보여 주고 5분 동안 캐시합니다.
- **문제:** Cloud Functions가 하나도 배포되어 있지 않습니다(API 꺼짐). 그래서 일일 순위 보상(`DailyRankReward`)의 상태 확인과 받기가 항상 실패합니다.
- **문제:** 배포된 보안 규칙은 정수 점수면 무엇이든 받아서, 조작한 점수를 막지 못합니다. 지금 규칙은 `firebase/firestore.deployed.rules`에 백업했습니다.
- 선택지: (가) 서버 없이 기기에서 처리(어제 표를 읽어 내 순위를 확인하고, 날짜별로 한 번만 골드 지급) — 비용 0, 조작 가능. (나) Functions 배포 — 조작 방지 가능, 호출량에 따라 비용 발생.

## 5. 테스트

- EditMode 27개, PlayMode 5개 모두 통과
- PlayMode 테스트 추가(`Assets/Tests/PlayMode`): 스크롤 끝까지, 튜토리얼 정지·재개, 튜토리얼 재표시 안 함, 배경 가장자리 캡처
