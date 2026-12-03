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

## 감독관 결정 사항 (2026-12-04)

- 푸시는 **PR 방식** (main 직접 푸시 금지)
- 쓰지 않는 파일은 **보고만**, 삭제는 승인 후
- 일일 보고는 **매일 09:30 바로 발송**
- AWS 계정은 추후 전달 → 그전까지 설계만

## 자동화 파일

| 파일 | 역할 |
|---|---|
| `automation/feedback_graph.py` | LangGraph 피드백 → 수정 → 검증 → PR 파이프라인 |
| `automation/ship.py` | DEVLOG 기록 + 커밋 + 푸시 + PR |
| `automation/daily_report.py` | 일일 보고 본문 생성 |
| `automation/find_unused_assets.py` | 미사용 에셋 검사 |
| `feedback/inbox/` | 처리할 피드백 (`.md` 한 건당 한 파일) |
| `reports/` | 파이프라인 실행 기록 |
