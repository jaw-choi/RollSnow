# 02. 자동 개선 아키텍처

피드백이 들어오면 사람이 승인만 하면 되도록 자동으로 고치고, 기록하고, 보고하는 구조입니다.

## 1. 전체 그림

```mermaid
flowchart LR
  subgraph 입력
    A1[인게임 피드백 버튼] --> API
    A2[스토어 리뷰 수집] --> API
    A3[AWS 지표 이상 감지] --> API
    A4[직접 작성<br/>feedback/inbox/*.md]
  end
  API[API Gateway + Lambda] --> Q[(SQS / S3)]
  Q --> INBOX[feedback/inbox]
  A4 --> INBOX
  INBOX --> G[LangGraph 파이프라인<br/>automation/feedback_graph.py]
  G -->|승인 요청| H{{감독관}}
  H -->|승인| G
  G --> PR[GitHub PR<br/>+ DEVLOG]
  PR -->|리뷰·머지| MAIN[main]
  G --> R[reports/날짜.md]
  R --> MAIL[매일 09:30 Gmail 보고]
```

## 2. LangGraph 파이프라인

`automation/feedback_graph.py`에 구현되어 있고 `--dry-run`으로 동작을 확인했습니다. 다이어그램은 `--mermaid`로 언제든 다시 뽑을 수 있습니다.

```mermaid
graph TD;
  __start__([start]) --> ingest;
  ingest -.피드백 있음.-> classify;
  ingest -.없음.-> report;
  classify --> retrieve;
  retrieve --> plan;
  plan --> human_approval;
  human_approval -.승인.-> implement;
  human_approval -.거절.-> report;
  implement --> verify;
  verify -.성공.-> document;
  verify -.실패, 2회 이하.-> implement;
  verify -.실패, 3회째.-> escalate;
  escalate --> report;
  document --> report;
  report --> __end__([end]);
```

| 노드 | 하는 일 | 지금 구현 | 다음 단계 |
|---|---|---|---|
| `ingest` | `feedback/inbox/*.md`에서 하나 꺼냄 | 파일 | SQS 폴링 |
| `classify` | 종류(bug/balance/ui/perf/content)·심각도 분류 | Claude Code headless (`claude -p`), dry-run은 키워드 | 중복 묶기(임베딩) |
| `retrieve` | 관련 스크립트 찾기 (RAG) | 키워드 점수 상위 5개 | 임베딩 + 벡터 DB, DEVLOG도 검색 |
| `plan` | 최소 수정 계획 작성 | Claude | 비슷한 과거 PR 참고 |
| `human_approval` | **사람 승인 대기** (LangGraph `interrupt`) | CLI `--approve <thread>` | 메일/웹 버튼 승인 |
| `implement` | 새 브랜치에서 코드 수정 | Claude Code (`acceptEdits`) | Git worktree 격리 |
| `verify` | 컴파일·테스트 | `unity recompile`, Editor 없으면 `unity test` | PlayMode 스모크 테스트, 스크린샷 비교 |
| `document` | DEVLOG 기록 → 커밋 → 푸시 → PR | `automation/ship.py` | PR에 스크린샷 첨부 |
| `escalate` | 3번 실패하면 사람에게 넘김 | 보고서에 기록 | 메일 즉시 발송 |
| `report` | `reports/YYYY-MM-DD.md`에 한 줄 기록 | 파일 | 대시보드 |

상태는 `automation/.graph_state.sqlite`에 저장되므로, 승인 대기 중에 PC를 꺼도 `--approve`로 이어서 진행할 수 있습니다.

### 사용법

```bash
pip install -r automation/requirements.txt
# 피드백 한 건 넣기
echo "하트가 앱 재시작 후 초기화돼요" > feedback/inbox/2026-12-04-heart.md
python automation/feedback_graph.py            # 계획까지 만들고 승인 대기
python automation/feedback_graph.py --approve run-20261204-093000
```

## 3. AWS 연동: 유저 데이터 수집과 분석

> 계정 정보를 받으면 구축합니다. 지금은 설계만 있습니다.

```mermaid
flowchart LR
  C[Unity 클라이언트<br/>AnalyticsClient.cs] -->|배치 전송 HTTPS| AG[API Gateway]
  AG --> L1[Lambda: 검증·익명화]
  L1 --> FH[Kinesis Data Firehose]
  FH --> S3[(S3 원본<br/>Parquet, 날짜 파티션)]
  S3 --> GL[Glue 크롤러] --> ATH[Athena SQL]
  ATH --> QS[QuickSight 대시보드]
  EB[EventBridge 매일 09:00] --> L2[Lambda: 일일 지표 집계]
  L2 --> ATH
  L2 -->|이상 감지| INBOX[feedback/inbox 항목 생성]
  L2 --> BR[Bedrock LLM: 지표 요약]
```

**수집할 이벤트 (최소 세트):**

| 이벤트 | 필드 | 답할 수 있는 질문 |
|---|---|---|
| `session_start` | 앱 버전, 기기, 국가 | DAU, 기기 분포 |
| `run_start` / `run_end` | 점수, 시간, 사망 원인, **사망 위치(세그먼트 ID)** | 어디서 가장 많이 죽나, 평균 플레이 시간 |
| `currency_change` | 골드/하트 증감, 사유 | 재화 인플레이션, 이상 획득(치트 탐지) |
| `gacha_pull` | 결과 스킨, 등급 | 확률이 설계대로인가 |
| `ui_click` | 화면, 버튼 | 메뉴 이탈 지점 |
| `feedback_submit` | 텍스트, 화면 | → 바로 파이프라인 입력 |

**개선 루프 예시:** 사망 위치가 특정 세그먼트에 몰림 → `L2`가 "세그먼트 S12에서 사망률 3배" 피드백 생성 → LangGraph가 장애물 간격 조정 PR을 만듦 → 감독관 승인 → Remote Config로 일부 유저에게만 A/B 적용 → 다음 날 지표 비교.

**비용 감각:** DAU 1만 명 이하라면 API Gateway + Lambda + Firehose + S3 + Athena 조합은 월 수십 달러 수준입니다. QuickSight는 사용자당 요금이 붙으니 초반엔 Athena 결과를 일일 메일에 넣는 것으로 대신할 수 있습니다.

**개인정보:** 기기 ID는 해시로만 저장하고, 닉네임·피드백 텍스트는 별도 버킷에 보관 기간(예: 90일)을 둡니다. 개인정보 처리방침에 수집 항목을 명시해야 합니다.

## 4. 에이전트 UI 개선점

지금은 CLI(`--approve`)로 승인합니다. 개선 순서를 제안합니다.

1. **GitHub를 UI로 쓰기 (가장 먼저, 비용 0):** 피드백을 GitHub Issue로 받고 라벨(`bug`, `balance`…)로 분류합니다. 승인은 PR 리뷰의 *Approve*로 대신합니다. 모바일 GitHub 앱으로도 승인할 수 있습니다.
2. **메일에서 바로 승인:** 일일 보고 메일의 각 PR 옆에 링크를 둡니다. T3 Code 웹훅 예약 작업으로 "승인" 링크를 받으면 `--approve`가 실행되게 할 수 있습니다.
3. **LangGraph Studio:** 그래프 실행을 노드 단위로 보고, 상태를 고쳐 다시 돌릴 수 있습니다. 디버깅용으로 좋습니다.
4. **작은 대시보드:** 대기 중인 피드백, 승인 대기, 실패 건, 오늘 지표를 한 화면에. Claude 아티팩트나 Streamlit으로 하루면 만듭니다.
5. **보이는 것 개선:** 각 PR에 "변경 전/후 스크린샷"(Unity `unity command`로 Game View 캡처)과 "왜 이렇게 고쳤는지" 요약을 자동으로 붙입니다. 사람이 코드를 안 읽고도 판단할 수 있어야 승인이 빨라집니다.

## 5. Git 자동화와 문서화 규칙

- **절대 main에 직접 푸시하지 않습니다.** `ship.py`는 main에서 실행되면 새 브랜치를 만듭니다.
- **커밋 하나 = DEVLOG 항목 하나:** 무엇을 / 왜 / 어떻게 / 배운 점 / 변경 파일. 커밋 메시지 본문에도 같은 내용이 들어갑니다.
- **PR 본문 = DEVLOG 요약**, 머지는 사람이 합니다.
- 사람이 직접 작업할 때도 같은 명령을 씁니다:

```bash
python automation/ship.py --title "..." --what "..." --why "..." --how "..." --learned "..."
```

## 6. 매일 보고

- **언제:** 매일 09:30 (T3 Code 예약 작업, 이 PC가 켜져 있어야 함)
- **무엇을:** `python automation/daily_report.py` 출력 = 지난 24시간 커밋, 열린 PR, DEVLOG 새 항목, 피드백 처리 현황, 파이프라인 결과
- **어떻게:** 예약 작업이 위 스크립트를 실행하고 Gmail로 감독관에게 발송
- PC가 꺼져 있으면 그날 보고는 빠집니다. 항상 보내려면 AWS 구축 후 EventBridge + Lambda + SES로 옮깁니다.
