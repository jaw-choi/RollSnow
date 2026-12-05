# App Check 준비 (2026-12-05)

## 무엇을 했나

- Firebase **App Check SDK 13.7.0**을 기존 Firebase(13.7.0)와 같은 방식(Assets/Firebase 폴더)으로 추가했습니다.
  - Android 의존성 4개가 `mainTemplate.gradle`에 들어갔습니다(App Check, Play Integrity, 디버그, Unity 연결).
- 앱 시작 시 Firebase보다 먼저 App Check을 켭니다(`BackendManager.SetUpAppCheck`).
  - Android: **Play Integrity**. iOS: **DeviceCheck**(Xcode 권한 설정이 따로 필요 없는 방식). 에디터: 디버그 방식.
- 이제 앱의 Firebase 요청(로그인 제외 Firestore·Functions)에 "정품 앱" 토큰이 붙습니다.
- **서버에서 차단은 아직 하지 않습니다.** 구버전(1.2.1)은 토큰이 없어서, 지금 차단하면 구버전 사용자의 랭킹이 막힙니다.

## 콘솔에서 해야 할 일

1. **Play Console → 앱 무결성 → 앱 서명 키 인증서의 SHA-256**을 복사합니다.
2. **Firebase 콘솔 → App Check → 앱 → Android 앱 → Play Integrity 등록**, 위 SHA-256을 넣습니다. (Play Console에서 Google Cloud 프로젝트 연결을 요구하면 `rolling-snow-c6ee7`과 연결)
3. iOS를 출시한다면: Apple 개발자 계정에서 DeviceCheck 키(.p8)를 만들어 App Check → iOS 앱에 등록합니다. (아직 확인 못 함)
4. 1.3.0 출시 후 **App Check 화면의 "확인된 요청 / 확인되지 않은 요청" 비율**을 1~2주 봅니다.

## 차단 켜기 (1.3.0이 대부분에게 퍼진 뒤)

확인된 요청이 대부분(예: 95% 이상)이 되면 한꺼번에 진행합니다.

1. Firestore: App Check 화면에서 Cloud Firestore **적용(Enforce)**.
2. Functions: `firebase/functions/.env`에 `ENFORCE_APP_CHECK=true` 넣고 `firebase deploy --only functions:rollsnow-ai-ops`.
3. 보안 규칙: `firebase.json`의 `rules`를 `firestore.strict.rules`로 바꿔 배포(랭킹 쓰기는 서버 함수만).

차단 후에는 구버전과, 스토어 밖에서 설치한 테스트 APK가 랭킹·출석 보상 서버 요청을 못 합니다.

## 테스트 빌드·에디터에서 쓰려면

- 에디터는 디버그 방식이라 디버그 토큰이 필요합니다. 지금은 "Missing debug token" 경고가 나지만 차단 전이라 동작에는 문제가 없습니다(로그인·랭킹 정상 확인).
- 차단을 켠 뒤 에디터에서 테스트하려면: App Check 콘솔 → 앱 메뉴 → **디버그 토큰 관리**에서 토큰을 만들고, `DebugAppCheckProviderFactory.Instance.SetDebugToken("토큰")`을 에디터에서만 호출합니다. 토큰은 저장소에 올리지 않습니다.

## 확인

- 에디터 플레이: Firebase 초기화·로그인 정상, App Check 토큰은 디버그 토큰 없음(예상대로).
- 테스트: EditMode 38/38, PlayMode 12/12.
- 실제 폰에서 Play Integrity 토큰 발급은 콘솔 등록 후 확인해야 합니다(아직 못 함).
