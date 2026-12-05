# AI 운영 문서 (Rolling Snow)

감독관 요청(2026-12-04)으로 만든 분석·자동화 문서 모음입니다.

## 요구사항과 결과 위치

| # | 요구사항 | 결과 |
|---|---|---|
| 1 | 프로젝트 설명, 한계·고칠 점, 나아갈 방향 | [01_PROJECT_ANALYSIS.md](01_PROJECT_ANALYSIS.md) 1~3, 6절 |
| 2 | 최적화, 쓰지 않는 파일 (보고만) | 01 문서 4~5절, [unused_assets.txt](unused_assets.txt) |
| 3 | 발전 가능한 점, LLM·RAG 적용처 | 01 문서 7~8절 |
| 4 | 피드백 자동 개선 아키텍처, LangGraph | [02_ARCHITECTURE.md](02_ARCHITECTURE.md) 1~2절, `automation/feedback_graph.py` |
| 5 | 에이전트 UI 개선점 | 02 문서 4절 |
| 6 | AWS 연동 유저 데이터 분석 (계정은 추후) | 02 문서 3절 (설계만) |
| 7 | Git 커밋·푸시 자동화 (PR 방식), 커밋마다 문서화 | `automation/ship.py`, [../DEVLOG.md](../DEVLOG.md), 02 문서 5절 |
| 8 | 필요한 포지션, 작업 순서 | [03_ROADMAP_AND_ROLES.md](03_ROADMAP_AND_ROLES.md) |
| 9 | 매일 09:30 Gmail 자동 보고 | `automation/daily_report.py` + T3 Code 예약 작업, 02 문서 6절 |
| 10 | StarDesk, T3 Code 활용법 | [04_TOOLS_STARDESK_T3.md](04_TOOLS_STARDESK_T3.md) |
| 11 | Firebase 최적화 계획 | [05_FIREBASE_PLAN.md](05_FIREBASE_PLAN.md) |
| – | Google Play 출시 절차 | [20_PLAY_RELEASE.md](20_PLAY_RELEASE.md) |

## 감독관 결정 사항 (2026-12-04)

- 푸시는 **PR 방식** (main 직접 푸시 금지)
- 쓰지 않는 파일은 **보고만**, 삭제는 승인 후
- 일일 보고는 **매일 09:30 바로 발송**
- AWS 계정은 추후 전달 → 그전까지 설계만

## 작업 기록 (2026-12-04, Claude)

1. Unity 6.3(6000.3.10f1)으로 Rolling Snow 프로젝트를 열었습니다.
2. 게임 코드 65개 파일(13,847줄), 씬, 패키지, SDK, Git 추적 파일을 분석했습니다. 게임 코드는 수정하지 않았습니다.
3. GUID 참조 스캔으로 쓰지 않는 파일 후보 83개를 찾아 보고했습니다(이후 검사기 오탐 1건을 고쳐 82개). 삭제는 하지 않았습니다.
4. 문서 5개와 자동화 스크립트 4개를 작성했습니다. LangGraph 파이프라인은 `--dry-run`으로, 일일 보고 스크립트는 실제 실행으로 확인했습니다.
5. `ship.py`로 브랜치 `ai-ops/foundation`에 커밋하고 푸시해 PR #1을 만들었습니다.
6. 첫 일일 보고를 Gmail로 발송했습니다.
7. T3 Code 예약 작업 "Rolling Snow 일일 보고 메일 (09:30)"을 등록했습니다(매일 09:30, 이 PC가 켜져 있어야 함). 끄거나 시간을 바꾸려면 T3 Code 설정의 예약 작업에서 고칩니다.
8. 첫 커밋 기록에서 `ship.py`가 변경 파일 이름 첫 글자를 자르는 버그(`.gitignore` → `gitignore`)를 발견해 고쳤습니다.

**건드리지 않은 것:** Unity가 프로젝트를 열면서 자동으로 바꾼 `ProjectSettings/GvhProjectSettings.xml`은 제 변경이 아니어서 커밋에서 뺐습니다.

## 자동화 파일

| 파일 | 역할 |
|---|---|
| `automation/feedback_graph.py` | LangGraph 피드백 → 수정 → 검증 → PR 파이프라인 |
| `automation/ship.py` | DEVLOG 기록 + 커밋 + 푸시 + PR |
| `automation/daily_report.py` | 일일 보고 본문 생성 |
| `automation/find_unused_assets.py` | 미사용 에셋 검사 |
| `feedback/inbox/` | 처리할 피드백 (`.md` 한 건당 한 파일) |
| `reports/` | 파이프라인 실행 기록 |
