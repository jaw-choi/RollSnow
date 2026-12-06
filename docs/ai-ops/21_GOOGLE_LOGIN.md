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

## 3. 동작

**버튼**
- **설정 화면:** 진동 체크 오른쪽 빈자리에 "구글 계정 연결" 버튼을 두었습니다. 연결한 뒤에는 "구글 계정 연결됨"으로 바뀝니다.
- **처음 닉네임 창:** 입력칸 아래에 "구글로 기록 불러오기" 버튼을 두었습니다. 앱을 다시 깔았거나 새 폰일 때 바로 예전 기록을 찾게 하려는 것입니다. 연결된 뒤에는 숨겨집니다.
- 1~2절 설정이 끝나기 전에는 두 버튼 모두 보이지 않습니다. 누르면 실패만 하기 때문입니다. PlayMode 테스트 `GoogleAccountButton_HiddenUntilPlayGamesConfigured`로 확인합니다.

**연결 흐름** (`Scripts/Backend/GoogleAccount.cs`)
1. Play 게임즈 로그인 창을 띄우고 서버 인증 코드를 받습니다.
2. Firebase의 `PlayGamesAuthProvider`로 지금 로그인된 계정에 구글 로그인을 덧붙입니다(`LinkWithCredential`).
   - 계정(uid)은 그대로입니다. 닉네임, 랭킹, 진행 상황이 모두 유지되고, 바로 클라우드에 한 번 올립니다.
3. 그 구글 계정이 이미 다른 기록(다른 기기, 예전 설치)에 연결돼 있으면 그 계정으로 바꿔 로그인합니다.
   - 클라우드에 기록이 있으면 **고르기 창**을 띄웁니다. 이 기기 기록과 클라우드 기록의 골드, 스킨, 업적을 나란히 보여 주고, 고른 쪽만 남깁니다.
   - **최고 점수는 고르지 않습니다.** 어느 쪽을 골라도 두 기록 중 높은 점수가 남습니다(2026-12-06 요청). 창 아래에 "최고 점수는 더 높은 N점으로 맞춰요"라고 알려 줍니다.
   - 클라우드를 고르면 기기 값을 덮어쓰고, 골드와 하트를 다시 읽은 뒤 화면을 새로 그립니다.
   - 기기를 고르면 기기 값을 그 계정에 올립니다.
   - 바꾼 뒤에는 예전 게스트 로그인 정보를 지웁니다. 다음 실행부터 저장된 세션(구글 계정)으로 바로 들어옵니다. 닉네임과 랭킹도 새 계정 기준으로 다시 맞춥니다.

**자동 저장**
- 연결된 계정만 저장합니다.
- 앱을 내릴 때는 바로 올립니다.
- 한 판 끝나고 메뉴로 돌아올 때도 올리지만, 30초에 한 번까지만 올립니다.

**저장 내용** (`Scripts/Backend/SaveSnapshot.cs`)
- 저장하는 값은 골드, 하트와 회복 시각, 최고 점수, 스킨(해금·장착·보유 목록), 업적(달성·수령), 출석, 튜토리얼 완료, 보상 스킨 횟수, 주간 보상 영수증입니다.
- Firestore `saves/{uid}`에 `{v, data(JSON 문자열), updatedAt}`로 저장합니다.
- 주간 보상 영수증은 키 이름이 주마다 달라서, 받을 때마다 `Rank.PrizeApplied.List`에 모아 함께 옮깁니다. 다른 기기에서 같은 주 보상을 두 번 받지 않게 하려는 것입니다.

**보안 규칙** (`firebase/firestore.rules`, `firestore.strict.rules`)
- 본인 문서만 읽고 쓸 수 있습니다. 필드는 `v`, `data`, `updatedAt`만 허용합니다.
- `data`는 200KB 미만 문자열이어야 하고, 삭제는 금지입니다.

**확인**
- EditMode `SaveSnapshotTests`:
  - 담기 → JSON → 다른 기기에 풀기를 확인합니다. 고른 기록에 없는 값은 지워지고, 영수증도 옮겨집니다.
  - 망가진 JSON과 더 새 버전 저장은 거부합니다.
  - 영수증 목록에 같은 키가 두 번 들어가지 않습니다.
  - 최고 점수는 어느 쪽을 골라도 높은 값이 남고, 다른 값은 고른 쪽 그대로입니다(`KeepBestHighScore_...`, EditMode 50/50).
- EditMode 49/49, PlayMode 18/18 통과했습니다.
- 규칙 테스트(에뮬레이터): 기본 규칙 12/12, strict 규칙 11/11 통과했습니다. 다른 사람 문서 읽기·쓰기, 로그인 없는 쓰기, 삭제, 다른 필드, 큰 데이터를 거부하는지 봅니다.
  - Java가 없으면 Unity에 들어 있는 OpenJDK로 실행합니다(`JAVA_HOME=<Unity>/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK`).
- 플레이 모드 화면 확인(그림 왼쪽부터 설정 버튼, 닉네임 창 버튼, 고르기 창)을 1080×1920과 1080×2400에서 했습니다.
  - 고르기 창에서 "클라우드"를 누르면 창이 닫히고 선택값이 전달되는 것까지 확인했습니다.
- **기기에서 실제 구글 로그인은 아직 확인하지 못했습니다.** 2절 콘솔 설정(앱 ID, 웹 클라이언트 ID, Firebase Play 게임즈 로그인)이 있어야 시험할 수 있습니다. 설정 뒤 테스터 계정으로 다음을 확인해야 합니다.
  - 새 설치 → 연결 → 앱 삭제 → 재설치 → "구글로 기록 불러오기" → 클라우드 선택

![google login ui](img/google_login_ui.jpg)
