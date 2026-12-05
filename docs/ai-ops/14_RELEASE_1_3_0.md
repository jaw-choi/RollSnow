# 출시 버전 1.3.0 (빌드 22, 2026-12-05)

- 이전: 1.2.1 (빌드 21) → 이번: **1.3.0 (빌드 22)**. 기능 변화가 커서 중간 자리를 올렸습니다.
- 출시 빌드(AAB)는 **아직 만들지 않았습니다(보류)**. 서명 키(`user.keystore`) 비밀번호가 필요합니다.
- **Android만 출시**합니다. iOS 준비물은 `19_IOS_LATER.md`.

## 출시 빌드 만드는 법

1. Unity → Player Settings → Publishing Settings에서 `user.keystore`와 키 별칭 비밀번호 입력
2. Build Settings → Android → **Build App Bundle (Google Play)** 체크 → Build
3. Play Console 내부 테스트 트랙에 올려 실제 폰에서 확인 후 출시

## 스토어 "새로운 기능" 문구 (초안)

**한국어**
- 처음 실행하면 조작 안내가 나와요. 설정에서 다시 볼 수 있어요.
- 나무·바위 판정을 보이는 곳에 맞추고, 닿으면 실패하는 곳에 그림자를 넣었어요.
- 주간 랭킹: 매주 월요일 정산, 1위에게 스킨과 골드 보상
- 30일 출석 보상, 보상형 광고 안내 개선
- 여러 화면 비율·노치 기기에서 화면이 잘리지 않게 고쳤어요.
- 한국어/영어 번역 보완, 메모리 사용량 절감

**English**
- A short tutorial on first launch (replay it from Settings).
- Tree and rock hitboxes now match what you see, with a shadow where you'd crash.
- Weekly ranking: resets every Monday, top player wins a skin and gold.
- 30-day attendance rewards and clearer rewarded-ad messages.
- Fixed layout on different screen ratios and notched phones.
- Better Korean/English text and lower memory use.

## 1.2.1 이후 바뀐 것 (PR)

- #13 첫 실행 튜토리얼, 배경 가장자리, 언어·진동·광고 피드백
- #14 주간 랭킹 / #15 게임 흐름 수정 / #16 보상형 광고 / #17 UI 개선·30일 출석
- #19 장애물 판정 / #20 그림 압축 / #21 번역 / #22 광고 개인정보 동의
- 그 전: 탭 조작 통일, 기기별 UI 맞춤, Firebase 호출 줄이기, 폰트 용량 절감(38MB → 8KB), 미사용 에셋 정리

## 출시 전 남은 확인

- AdMob 콘솔에 GDPR 동의 메시지 게시 (`13_AD_CONSENT.md`)
- Firebase App Check에 Play Integrity 등록 (`16_APP_CHECK.md`, 차단은 출시 후)
- 실제 폰에서 화질·메모리·동의 창 확인
- 전체 순서: `20_PLAY_RELEASE.md`
