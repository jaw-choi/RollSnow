# DEVLOG

커밋마다 무엇을·왜·어떻게 고쳤고 무엇을 배웠는지 기록합니다. `automation/ship.py`가 자동으로 추가합니다.

## 2026-12-04 01:55 — AI 운영 기반: 프로젝트 분석 문서, LangGraph 피드백 파이프라인, 커밋·보고 자동화
- **브랜치:** `ai-ops/foundation`
- **무엇을:** docs/ai-ops 분석·아키텍처·로드맵·도구 문서 5종, 미사용 에셋 보고서, automation/ 스크립트 4종(feedback_graph, ship, daily_report, find_unused_assets), feedback/ 입력 폴더 추가
- **왜:** 감독관 요청: 프로젝트 현황 파악, 피드백 자동 개선 구조, 커밋마다 문서화, 매일 보고 자동화
- **어떻게:** 코드·에셋 정적 분석(GUID 참조 스캔, 패턴 grep), LangGraph StateGraph + interrupt로 사람 승인 단계 구성, Claude Code headless로 분류·계획·수정, unity recompile/test로 검증. 게임 코드는 수정하지 않음
- **배운 점:** 광고 제거 커밋 후에도 AdMob 코드·실제 광고 ID가 남아 있었고, TMP 폰트 에셋 하나가 38MB였음. 미사용 검사는 Resources.Load 같은 문자열 참조를 못 잡으므로 삭제 전 수동 확인이 필요
- **변경 파일:** `gitignore`, `automation/`, `docs/`, `feedback/`

## 2026-12-04 01:56 — ship.py 변경 파일 목록 버그 수정, 작업 기록 추가
- **브랜치:** `ai-ops/foundation`
- **무엇을:** ship.py가 git status 출력을 strip해 첫 파일명 첫 글자가 잘리던 버그 수정, docs/ai-ops/README.md에 오늘 작업 기록 추가
- **왜:** 첫 DEVLOG 항목에 .gitignore가 'gitignore'로 기록됨. 감독관이 수행 내역 문서화를 요청함
- **어떻게:** git status --porcelain 결과는 strip하지 않도록 git() 헬퍼에 strip 옵션 추가
- **배운 점:** porcelain 형식은 앞 두 글자가 상태 열이라 첫 줄 앞 공백이 의미를 가짐. 출력 전체를 strip하면 첫 줄만 깨짐
- **변경 파일:** `automation/ship.py`, `docs/ai-ops/README.md`
