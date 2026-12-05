# Firebase 서버 쪽 (규칙·함수)

Firebase 프로젝트: `rolling-snow-c6ee7`. **2026-12-04 주간 랭킹 함수 3개와 전환기 보안 규칙을 운영에 배포했습니다.** 배포 및 운영 검증 결과는 [주간 랭킹 기록](../Rolling%20Snow/Docs/WeeklyRanking.md)에 정리했습니다. 아래의 단계별 전환 절차는 기존 앱과의 호환을 위한 참고입니다.

## 들어 있는 것

| 파일 | 내용 | 검증 |
|---|---|---|
| 주간 랭킹 함수 | `submitScore`, `WeeklyRankReward`, `settleWeeklyRank` — Node.js 22, us-central1 | 임시 계정 2개로 운영 호출 확인 및 테스트 데이터 정리 완료 |
| `firestore.rules` | 전환기 규칙. 지금 출시된 앱과 호환되면서 남의 항목 쓰기, 점수 하락, 이상값, 추가 필드, 날짜 위조, 삭제를 막음 | 에뮬레이터 테스트 9/9 통과 |
| `firestore.strict.rules` | 최종 규칙. 랭킹·점수 쓰기는 함수만 가능 | 에뮬레이터 테스트 8/8 통과 |
| `functions/` | `submitScore` 함수 (검증, 역대 최고점 유지, 3초 연속 제출 제한, App Check 옵션). 기존 `DailyRankReward`와 codebase를 분리 | 검증 로직 단위 테스트 6/6, 모듈 로드 확인. 실제 호출은 미검증 |
| `rules-test/` | 규칙 테스트 | – |

## 테스트 실행

```bash
cd firebase/functions && npm install && npm test          # 함수 검증 로직
cd firebase/rules-test && npm install                     # 규칙 테스트 준비
cd firebase
export JAVA_HOME="C:/Program Files/Unity/Hub/Editor/6000.3.10f1/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK"
RULES_FILE=firestore.rules        rules-test/node_modules/.bin/firebase emulators:exec --only firestore --project rollsnow-rules-test "node --test rules-test/rules.test.js"
RULES_FILE=firestore.strict.rules rules-test/node_modules/.bin/firebase emulators:exec --only firestore --project rollsnow-rules-test "node --test rules-test/rules.test.js"
```

## 배포 순서 (중요)

순서를 바꾸면 출시된 앱의 랭킹 등록이 깨집니다.

1. **지금 규칙 백업:** Firebase 콘솔 → Firestore → 규칙 탭의 내용을 `firestore.rules.backup`으로 저장합니다. 지금 규칙 내용을 모르는 상태에서 만든 규칙이라, 기존 규칙에 다른 컬렉션 허용(예: 보상 관련)이 있다면 여기에 옮겨야 합니다.
2. **로그인:** `rules-test/node_modules/.bin/firebase login` (브라우저 인증, 감독관 계정)
3. **전환기 규칙 배포:** `firebase deploy --only firestore:rules`. 배포 후 앱에서 로그인, 닉네임 변경, 랭킹 등록, 랭킹 보기가 되는지 확인합니다.
4. **함수 배포:** `firebase deploy --only functions:rollsnow-ai-ops` (Blaze 요금제 필요). 기존 `DailyRankReward`는 삭제되지 않습니다.
5. **앱 업데이트:** `BackendRank.UseSubmitScoreFunction = true`로 바꾼 버전을 출시합니다.
6. **최종 규칙 배포:** 새 버전이 대부분의 유저에게 퍼지면 `firebase.json`의 `rules`를 `firestore.strict.rules`로 바꿔 배포합니다.
7. **App Check:** 콘솔에서 Play Integrity(Android)와 App Attest(iOS)를 등록하고, 앱에 App Check SDK를 추가한 뒤 `functions/.env`에 `ENFORCE_APP_CHECK=true`를 넣고 함수를 다시 배포합니다.

## 앱 쪽에서 함께 바뀐 것

- 신규 유저는 익명 로그인을 사용합니다. 기존 게스트 계정은 그대로입니다. **콘솔 → Authentication → 로그인 방법에서 "익명"을 켜야** 동작하고, 꺼져 있으면 기존 이메일 게스트 방식으로 자동 대체됩니다.
- 사용자 문서는 세션당 한 번만 읽습니다. 랭킹 쓰기와 사용자 문서 쓰기는 하나로 묶었고, 같은 날 같거나 낮은 점수는 다시 쓰지 않습니다. 랭킹 목록은 60초 동안 캐시합니다.

## 확인하지 못한 것

- 지금 콘솔에 배포된 보안 규칙과 `DailyRankReward` 소스 (이 PC와 GitHub 저장소에서 찾지 못함)
- 익명 로그인이 콘솔에서 켜져 있는지
- 실제 기기에서의 로그인·랭킹 동작 (에디터 컴파일과 단위 테스트까지만 확인)
