# 구글 로그인과 클라우드 저장 (2026-12-06)

지금까지 진행 상황(골드, 하트, 스킨, 업적, 최고 점수, 출석)은 기기에만 저장됐습니다. 그래서 앱을 지우거나 폰을 바꾸면 모두 사라졌습니다. 이 기능은 구글(Play 게임즈) 계정을 연결해 기록을 클라우드에 보관하고, 다른 기기에서 불러오게 합니다.

## 1. 플러그인 (Google Play Games plugin for Unity 2.3.0)

- `Assets/GooglePlayGames/`에 플러그인만 넣었습니다. 패키지에 함께 들어 있는 External Dependency Manager는 프로젝트에 이미 있는 1.2.187을 그대로 씁니다.
- 안드로이드 의존성이 추가됐습니다.
  - `play-services-games-v2:22.1.0`
  - `play-services-nearby:18.5.0`
  - 각각 `mainTemplate.gradle`과 `AndroidResolverDependencies.xml`에 반영됐습니다.
- **주의:** games-v2 라이브러리는 앱이 켜질 때 스스로 초기화합니다(`PlayGamesInitProvider`). 그래서 Play 게임즈 앱 ID가 비어 있으면 앱이 켜지자마자 꺼질 수 있습니다.
  - 이를 막으려고 `Assets/Editor/PlayGamesBuildCheck.cs`를 넣었습니다.
  - 앱 ID나 웹 클라이언트 ID가 비어 있으면 안드로이드 빌드를 실패시킵니다.
  - 아래 설정을 끝내기 전에는 안드로이드 빌드가 되지 않습니다.

## 2. 콘솔 설정 (사람이 해야 함)

1. **Play Console → 게임 서비스(Play 게임즈 서비스) → 설정 및 관리 → 설정**에서 이 앱(`com.BeoMeoStudio.RollingSnow`)으로 게임 서비스 프로젝트를 만듭니다. 화면에 나오는 **애플리케이션 ID**(숫자)를 적어 둡니다.
2. 같은 화면의 **사용자 인증 정보**에 Android 사용자 인증 정보를 추가합니다.
   - 패키지 이름: `com.BeoMeoStudio.RollingSnow`
   - SHA-1: **Play Console → 설정 → 앱 서명**의 "앱 서명 키 인증서" SHA-1. 직접 설치해 시험한다면 업로드 키의 SHA-1도 추가합니다.
3. 같은 곳에 **게임 서버** 사용자 인증 정보(웹 애플리케이션 OAuth 클라이언트)를 추가합니다. 이 **웹 클라이언트 ID**와 **클라이언트 보안 비밀번호**를 적어 둡니다.
4. **Firebase 콘솔 → Authentication → 로그인 방법 → Play 게임즈**를 켭니다. 3번의 웹 클라이언트 ID와 보안 비밀번호를 넣습니다.
5. **Play Console → 게임 서비스 → 테스터**에 시험할 구글 계정을 넣습니다. 게임 서비스를 게시하기 전에는 테스터만 로그인할 수 있습니다.
6. Unity에서 **Window → Google Play Games → Setup → Android setup**을 엽니다.
   - 1번 화면의 "리소스 정의" XML을 붙여 넣습니다.
   - 웹 클라이언트 ID(3번)를 넣고 Setup을 누릅니다.
   - 그러면 `GooglePlayGamesManifest.androidlib`의 앱 ID와 `Resources/PlayGamesSettings.asset`이 채워지고, 빌드 검사도 통과합니다.
7. Firestore 규칙 배포: `firebase/firestore.rules`에 `saves/{uid}` 규칙을 추가했습니다(아래 3절). 배포 전 확인할 것이 있습니다.
   - 지금 배포된 규칙(`firestore.deployed.rules`)은 저장소 버전보다 예전 것입니다. 그래서 배포하면 1차 전환기 규칙 변경도 함께 올라갑니다.
   - 확인한 뒤 `firebase deploy --only firestore:rules`로 배포합니다.
