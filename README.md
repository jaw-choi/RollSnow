# RollSnow(working title)

미니멀 엔드리스 러너 게임입니다. 눈 덮인 슬로프를 내려가며 장애물을 피하고 최대한 멀리, 높은 점수를 달성하는 것이 목표입니다.

- 플랫폼: Android
- 엔진: Unity 6.3 LTS (6000.3.10f1), URP 2D
- 장르: Endless Runner / Arcade
- 플레이 시간: 짧게 반복 플레이에 최적화

## 핵심 게임 루프
1. 시작
2. 슬로프 자동 진행
3. 좌우 이동으로 장애물 회피
4. 거리 기반 점수 증가
5. 충돌 시 게임 오버
6. 최고점 갱신 및 재시작

## 조작
- 화면 아무 곳이나 탭: 진행 방향을 좌↔우로 전환
- 길게 누르기: 방향이 서서히 전환

## 주요 기능
- 엔드리스 진행 맵(세그먼트 재활용, `WorldScroller`)
- 장애물 충돌, 눈덩이 성장, 아이템·파워업, 무적
- 점수(거리) 및 최고점, 골드·하트(시간 회복)
- 스킨 뽑기·인벤토리, 업적, 출석 보상
- Firebase 로그인(게스트)·닉네임·일일 랭킹·랭킹 보상
- 한/영 로컬라이징, 설정(사운드·햅틱)

## 스크린샷 / 데모
- Gameplay GIF: docs/media/gameplay.gif
- Screenshots: docs/media/

## 개발 환경
- Unity: 6000.3.10f1 (6.3 LTS)
- Build Target: Android (`com.BeoMeoStudio.RollingSnow`)
- Scripting Backend: IL2CPP 권장
- Target API: 35 이상 권장

## 프로젝트 열기
1. Unity Hub 실행
2. Add project from disk 선택
3. 이 레포의 `Rolling Snow` 폴더 선택
4. Open

## 씬 (빌드 순서)
- `Assets/Scenes/00_Logo.unity` → `01_MainMenu` → `02_Achievement` / `03_Shop` / `04_GameScene` / `05_Inventory` / `06_Settings`

## 폴더 구조
- `Rolling Snow/` (Unity 프로젝트)
  - `Assets/Scenes/`
  - `Assets/Scripts/` — 게임플레이(루트), `Managers/`, `Backend/`, `UI/`, `Skins/`, `Achievements/`, `Attendance/`, `Localization/`, `Core/`, `Utils/`
  - `Assets/Tests/Editor/` — EditMode 테스트
  - `Assets/Prefabs/`, `Assets/Materials/`, `Assets/Audio/`, `Assets/Fonts/`, `Assets/Figma/`
- `automation/` — 피드백 자동 개선 파이프라인, 커밋·보고 자동화
- `docs/` — `DEVLOG.md`(커밋별 기록), `ai-ops/`(분석·아키텍처·로드맵)
- `feedback/` — 처리할 유저 피드백

## 실행 방법
- Unity 에디터에서 `00_Logo` 씬을 열고 Play 버튼 실행

## 테스트
- Unity: Window > General > Test Runner > EditMode > Run All
- CLI: `unity test "Rolling Snow" --mode EditMode`

## 커밋 방법
- `python automation/ship.py --title ... --what ... --why ... --how ... --learned ...`
- `docs/DEVLOG.md` 기록, 커밋, 푸시, PR 생성을 한 번에 합니다. main에 직접 푸시하지 않습니다.

## Android 빌드
1. File > Build Settings
2. Android 선택 후 Switch Platform
3. Player Settings에서 Package Name 설정
4. Build App Bundle (Google Play) 체크
5. Build 버튼으로 AAB 생성

릴리즈 키스토어와 서명은 팀 내 보안 정책에 따라 관리하세요.

## Git 협업 규칙
- main: 항상 실행 가능한 상태
- develop: 통합 브랜치
- feature/xxx: 기능 단위 개발 브랜치

권장 흐름
- feature 브랜치 생성
- 작업 후 PR 생성
- 리뷰 후 develop 병합
- 릴리즈 시 main 병합 및 태그

## 코드 스타일
- public API는 간결하게
- Update는 최소화, 필요 시 FixedUpdate 또는 이벤트 기반 사용
- 오브젝트 풀링을 기본으로 사용
- 로그는 English 권장

## 이슈 등록 가이드
버그 리포트에 포함할 항목
- 재현 단계
- 기대 결과
- 실제 결과
- 기기 정보, OS 버전
- 스크린샷 또는 영상

개선 제안에 포함할 항목
- 문제 설명
- 제안 내용
- 기대 효과
- 우선순위

## 로드맵
- v0.1 MVP
  - 이동, 장애물, 점수, 게임 오버
- v0.2 폴리시 및 UX
  - 튜토리얼, 설정, 난이도 튜닝
- v1.0 출시
  - 스토어 자산, 최종 빌드, 안정화

## 크레딧
- 기획: hdbanana4
- 개발: jaw-choi
- 아트: hdbanana4
- 사운드: jaw-choi, "qubodup", "Eleven labs"

## 라이선스
- 추후 결정
