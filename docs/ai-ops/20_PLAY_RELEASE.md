# Google Play 출시 절차 (1.3.0 / 빌드 22, 2026-12-05)

`14_RELEASE_1_3_0.md`의 "남은 확인"을 실제 순서로 펼친 체크리스트입니다. Android만 출시합니다.

## 확인해 둔 것 (Claude)

| 항목 | 상태 |
|---|---|
| 버전 | 1.3.0, 빌드 번호 22 (이전 21) |
| 패키지 이름 | `com.BeoMeoStudio.RollingSnow` |
| 대상 API | 0 = 설치된 최고 버전 → **API 36** (Play 요구 35 이상 충족) |
| 최소 API | 25 (Android 7.1) |
| 빌드 방식 | IL2CPP, ARM64 |
| 서명 | `user.keystore`, 별칭 `rolling_snow` (비밀번호는 저장 안 됨) |
| 광고 ID | 출시 빌드는 실제 광고 단위, 에디터·개발 빌드는 Google 테스트 광고 |
| 권한 | `AD_ID` (광고 ID) 선언됨 |
| 빌드 스크립트 | `CIBuild.BuildReleaseAab` 추가 (아래). 컴파일 오류 0 확인 |

## 1. 출시 빌드(AAB) 만들기 — 둘 중 하나

**A. 명령줄 (Unity를 먼저 닫아야 함)**

```powershell
$env:RS_KEYSTORE_PASS = "키스토어 비밀번호"
$env:RS_KEY_PASS      = "키 별칭 비밀번호"   # 같으면 생략
& "C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe" -batchmode -quit `
  -projectPath "C:\RollSnow\Rolling Snow" -buildTarget Android `
  -executeMethod CIBuild.BuildReleaseAab -logFile "C:\RollSnow\Rolling Snow\Builds\release.log"
```

결과: `Rolling Snow/Builds/RollingSnow-1.3.0-22.aab`. 비밀번호는 빌드 후 프로젝트 설정에서 지워집니다.
처음에는 플랫폼이 Windows → Android로 바뀌면서 다시 가져오기가 있어 오래 걸립니다.

**B. 에디터에서**: `14_RELEASE_1_3_0.md`의 "출시 빌드 만드는 법". **Development Build는 꺼야** 실제 광고가 나옵니다.

## 2. 콘솔 준비 (출시 전에)

1. **Firebase CLI 다시 로그인**: `firebase login --reauth` (지금 토큰이 만료돼 배포 상태를 확인하지 못했습니다). 그 뒤 `firebase functions:list`에 `submitScore`, `WeeklyRankReward`, `settleWeeklyRank` 3개가 있는지 확인합니다. 없으면 `cd firebase; firebase deploy --only functions:rollsnow-ai-ops`.
2. **Firebase → Authentication → 로그인 방법 → 익명** 켜져 있는지 확인.
3. **AdMob → 개인정보 보호 및 메시지 → GDPR 메시지** 만들고 Rolling Snow 연결, 한국어·영어, **게시** (`13_AD_CONSENT.md`).
4. **Play Console → 테스트 및 출시 → 앱 무결성**에서 앱 서명 키 **SHA-256**(App Check용)과 **SHA-1**을 복사.
   - Firebase → App Check → Android 앱 → **Play Integrity** 등록에 SHA-256 입력. **차단(Enforce)은 켜지 않습니다.**
   - Firebase → 프로젝트 설정 → Android 앱의 SHA 인증서에 앱 서명 키 SHA-1·SHA-256이 있는지 확인(없으면 추가).

## 3. Play Console 정책 항목 다시 확인

1.3.0에서 새로 들어간 것: 광고 동의(UMP), App Check(Play Integrity), 주간 랭킹(닉네임·점수 서버 저장), 출석(인터넷 시간 조회).

- **데이터 보안(Data safety)**: 아래가 들어가 있는지 확인하고 빠진 것만 추가합니다.
  - 기기 또는 기타 ID: 광고 ID(AdMob), Firebase 설치 ID — 수집, 광고·분석·사기 방지 목적
  - 앱 활동/게임 정보: 닉네임, 점수 — 수집, 앱 기능(랭킹)
  - 앱 정보 및 성능: Firebase Analytics(`firebase-analytics`가 함께 들어감)
  - 전송 중 암호화: 예. 계정 삭제 요청 방법: 기존 답변 유지
- **광고 포함**: 예.
- **광고 ID 선언**: 사용함(광고).
- **타겟층**: 13세 미만이 포함되면 가족 정책·광고 설정이 달라지므로 기존 설정 그대로인지 확인.
- **개인정보처리방침 URL**: 여전히 열리는지 확인.

## 4. 올리기

1. **테스트 및 출시 → 내부 테스트 → 새 버전 만들기**, AAB 업로드.
2. 출시 노트: `14_RELEASE_1_3_0.md`의 "새로운 기능" 문구(ko-KR, en-US).
3. 내부 테스터로 실제 폰에 설치해서 확인:
   - 첫 실행 튜토리얼, 로그인, 랭킹 등록·보기, 주간 랭킹 화면
   - 보상형 광고 시청 → 보상 지급(실제 광고이므로 **본인 광고를 반복해서 누르지 않기**)
   - 30일 출석, 화면 비율·노치, 화질·메모리
   - Firebase App Check 화면에 "확인된 요청"이 생기는지
4. **사전 출시 보고서**(자동 기기 테스트)에서 비정상 종료가 없는지 확인.
5. **프로덕션으로 승격**, 단계적 출시 **20% → 50% → 100%** 권장. Android vitals의 비정상 종료·ANR을 보며 올립니다.
6. 검토는 보통 몇 시간~며칠.

## 5. 출시 후

- 1~2주 뒤 App Check "확인된 요청"이 95% 이상이면 차단 켜기(`16_APP_CHECK.md` "차단 켜기").
- 대부분이 1.3.0으로 바뀌면 `firestore.strict.rules` 배포(`firebase/README.md` 6단계).

## 참고

- `user.keystore`가 Git에 들어가 있습니다. 비밀번호가 없으면 쓸 수 없지만, 저장소를 공개하거나 외부에 공유한다면 빼는 것을 권합니다. 이 키를 잃어버리면 Play Console에서 업로드 키 재설정을 요청해야 합니다.
- Play Console의 "네이티브 디버그 기호 없음" 경고는 출시를 막지 않습니다.
