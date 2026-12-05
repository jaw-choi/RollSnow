# 주간 랭킹 적용 기록 (2026-12-04)

Unity 6000.3.10f1을 유지한다. 랭킹 UI에 목록 갱신까지 남은 시간(5분 주기), 다음 정산 날짜와 시각, 이번 주 1위 보상을 표시한다.

## 규칙

- 한국 시간 월요일 00:00에 주간 경계가 바뀐다. `weekKey`는 해당 월요일의 `yyyyMMdd`다.
- 이번 주에 완료한 판 중 최고 점수를 사용한다. 역대 최고점은 별도로 유지한다. 로그인·닉네임 변경 때 과거 최고점을 이번 주 점수로 올리지 않는다.
- 점수가 같으면 Firestore의 점수 내림차순 인덱스와 동일하게 계정 문서 ID 내림차순으로 순위를 정한다.
- 1위에게 꿀/민트초코 스킨을 주마다 번갈아 제공한다. 기기에 이미 보유한 스킨이면 500골드를 선택해 받는다.
- 서버가 주별 당첨자와 수령 영수증을 기록한다. 재시도는 같은 영수증을 반환하고, 앱은 계정·랭킹판·주차별 영수증을 한 번만 로컬 재화에 반영한다.
- 최근 4주 이내의 당첨 보상을 수령할 수 있다. 이력은 실제 받은 스킨/골드와 수령 대기를 구분한다.
- 정산 예약 실행이 늦어져도 보상 조회 시 지난주를 정산한다. 스킨 및 골드 지갑은 기존 앱의 로컬 저장 방식을 사용한다. 서버 영수증을 도입했다고 전체 지갑이 클라우드 동기화되는 것은 아니다.

## 운영 서버 적용 완료 (2026-12-04)

조회 실패 원인은 Cloud Functions API 비활성화였다. Firebase 로그인과 프로젝트 접근·결제 연결은 정상임을 확인했고, 필요한 배포 API를 활성화했다.

- 프로젝트: `rolling-snow-c6ee7`, 리전: `us-central1`, 런타임: Node.js 22.
- `submitScore`, `WeeklyRankReward`, `settleWeeklyRank`를 배포했으며 세 함수 모두 `ACTIVE` 상태를 확인했다.
- 전환기 `firestore.rules`를 운영에 배포했다. 주간 점수·수령 영수증은 클라이언트가 직접 쓸 수 없다.
- 정산 작업은 `0 0 * * 1`, `Asia/Seoul`, `ENABLED`로 확인했다.
- 임시 Firebase 이메일 계정 두 개와 익명 계정 두 개로 각각 운영 서버 호출 검증을 수행했다. 점수 제출, 다른 계정에서 조회, 낮은 점수의 최고점 유지, 지난주 제출 거부, 보상 상태 조회, 비당첨자 수령 거부와 미인증 접근 차단을 확인했다. 실제 보상을 테스트용으로 지급하지 않았다.
- 각 검증의 테스트 계정과 해당 사용자/랭킹 문서는 검증 후 삭제했다.
- 운영 보안 규칙 원본은 `D:/RollSnow/reports/weekly-cloud-backup-20261204/`에 백업했다.
- 검증 결과: `D:/RollSnow/reports/weekly-cloud-smoke-20261204.json`, `D:/RollSnow/reports/weekly-cloud-smoke-20261204-anonymous.json`.
- 배포 이미지 정리 경고에 대응해 Artifact Registry의 빌드 이미지에 7일 보관 후 자동 삭제 정책을 설정했다. 현재 실행 함수가 보관 중인 이미지 사본과는 별개다. 근거: Firebase 공식 **Manage functions — Clean up deployment artifacts** 문서.

연결된 Android 실기기는 없어 두 기기에서 앱을 실행하는 검증과 실제 다음 월요일 정산 후 보상 수령은 아직 수행하지 않았다. 서버 호출 검증과 실기기 검증을 구분한다.

## 로컬 검증

### 최종 Android 빌드 완료

2026-12-04 재개 후 Gradle 캐시를 `D:/BuildCaches/Gradle`로 설정하고 사용자 환경변수 및 Unity Android External Tools 설정을 반영했다. 실제 빌드의 daemon/cache도 D 경로에 생성됨을 확인했다. C드라이브 여유는 약 12.8GB로 유지됐다.

`D:/RollSnow/builds/RollingSnow-weekly-test.apk` 빌드 성공(오류 0, 경고 24). 실제 APK는 62,163,980바이트이고, ARM64 / `com.BeoMeoStudio.RollingSnow` / 버전 1.2.1(21)이다. Android Debug 테스트 서명을 검증했고, 빌드 후 원래 `useCustomKeystore=true` 설정으로 복원했다. 상세 결과는 `D:/RollSnow/reports/weekly-build-result.json`, `D:/RollSnow/reports/weekly-apk-verification.json`에 저장했다.

실기기 연결이 없어 설치·터치 검증과 실제 주간 정산 후 수령은 남아 있다. 스토어 출시는 수행하지 않았다. 성장/업그레이드/스킨 능력 기획은 이번 APK에도 적용하지 않았다.

### 코드·서버 검증

- Unity 컴파일 오류 없음.
- Unity EditMode: `WeeklyRankPolicyTests` 4/4, 기존 `RankSubmitPolicyTests` 8/8, 기존 `RankRewardCacheTests` 3/3 통과.
- Functions 단위 테스트 11/11 통과.
- Firestore 에뮬레이터: 전환기 규칙 10개 및 실제 동시 정산/수령 트랜잭션 1개 통과.
- 최종 보안 규칙 에뮬레이터 테스트 9/9 통과.
- 세로 Game View에서 테스트용 목록·수령 내역으로 배치를 확인했다. 테스트 데이터는 실행 중 메모리에만 넣었고 운영 데이터에 쓰지 않았다.
- Firebase Unity 13.7.0의 실제 응답이 `Dictionary<object, object>`인 것을 SDK 소스에서 확인했고, 보상 응답과 중첩 당첨 내역을 읽는 변환을 보완했다. 해당 SDK 계약을 확인하는 `RankRewardResponseTests`를 추가했다.
- 재개 후 Unity 컴파일 오류 0 및 `RankRewardResponseTests` 2/2 통과를 확인했다.
- 작업 시작 전 추적 파일의 복구 지점: Git `refs/restore/weekly-rank-20261204`.

검증 명령은 `firebase/README.md`의 에뮬레이터 실행 방식에 따르되 Windows에서는 `JAVA_HOME/bin`도 `PATH`에 추가한다. 트랜잭션 테스트와 규칙 테스트를 함께 실행할 때는 서로의 데이터 초기화가 겹치지 않도록 `node --test --test-concurrency=1 rules-test/rules.test.js functions/test/weekly.integration.js`를 사용한다.

## 확인한 문서

- 설치된 Unity uGUI의 **TextMesh Pro Documentation**.
- 설치된 Unity Pipeline의 **Script commands**, **Capture commands**, **Tests architecture**.
- Firebase 공식 [Transactions and batched writes](https://firebase.google.com/docs/firestore/manage-data/transactions), [Call functions from your app](https://firebase.google.com/docs/functions/callable), [Control access to specific fields](https://firebase.google.com/docs/firestore/security/rules-fields).
- Firebase Unity 13.7.0 [HttpsCallableReference](https://github.com/firebase/firebase-unity-sdk/blob/v13.7.0/functions/src/HttpsCallableReference.cs), [VariantExtension](https://github.com/firebase/firebase-unity-sdk/blob/v13.7.0/app/src/VariantExtension.cs)의 응답 변환 구현.
