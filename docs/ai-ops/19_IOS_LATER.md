# iOS 출시 준비물 (보류, 2026-12-05)

이번 1.3.0은 **Android만 출시**합니다. iOS를 낼 때 필요한 것을 정리합니다.

## 지금 상태

| 항목 | 상태 |
|---|---|
| 번들 ID | 비어 있음(Unity 기본값). Android는 `com.BeoMeoStudio.RollingSnow` |
| Firebase iOS 앱 | 등록 안 됨, `GoogleService-Info.plist` 없음 |
| AdMob iOS 앱 ID | 확인 필요(광고 설정의 iOS 앱 ID) |
| App Check | 코드는 iOS에서 DeviceCheck를 쓰게 되어 있음(`BackendManager.SetUpAppCheck`) |
| iOS 빌드 | Windows에서는 불가, **Mac + Xcode** 필요 |

## 순서

1. **Apple 개발자 계정**(연 99달러) 가입, App Store Connect에 앱 등록.
2. Unity Player Settings → iOS → Bundle Identifier를 정합니다(Android와 같게 `com.BeoMeoStudio.RollingSnow` 권장).
3. **Firebase 콘솔 → 앱 추가 → iOS**, 같은 번들 ID로 등록 후 `GoogleService-Info.plist`를 `Assets/`에 넣습니다.
4. **AdMob 콘솔**에서 iOS 앱을 만들고, 앱 ID와 보상형 광고 단위 ID를 광고 설정에 넣습니다. 개인정보 동의 메시지(`13_AD_CONSENT.md`)에도 iOS 앱을 연결합니다.
5. **App Check**: Apple 개발자 계정에서 DeviceCheck 키(.p8)를 만들어 Firebase App Check의 iOS 앱에 등록합니다(`16_APP_CHECK.md`).
6. iOS 광고 추적 허용 창(ATT) 문구를 넣을지 결정합니다(맞춤 광고를 쓰려면 필요).
7. Mac에서 Unity로 iOS 빌드 → Xcode에서 서명·업로드 → TestFlight로 확인.
