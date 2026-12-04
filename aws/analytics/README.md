# AWS 유저 데이터 수집·분석

**아직 배포하지 않았습니다.** AWS 계정 정보를 받으면 아래 순서로 배포합니다. 코드는 `terraform validate`와 Lambda 단위 테스트(9개)까지 확인했습니다.

## 구조

```
Unity AnalyticsClient ──POST /events──▶ API Gateway(HTTP, 초당 50·순간 100 제한)
                                          │
                                          ▼
                                   Lambda ingest (키 확인, 허용 이벤트·필드만 통과)
                                          │
                                          ▼
                                   Firehose (5MB 또는 5분마다 gzip)
                                          │
                                          ▼
                              S3 events/dt=YYYY-MM-DD/  (90일 후 IA, 365일 후 삭제)
                                          │
                     Glue 테이블(파티션 자동 인식) ── Athena (쿼리당 1GB 스캔 상한)
                                          ▲
EventBridge 매일 09:00 KST ──▶ Lambda daily_metrics ──▶ S3 metrics/daily/YYYY-MM-DD.json
                                                              │
                                     automation/daily_report.py ──▶ 09:30 일일 보고 메일
```

## 수집하는 이벤트

| 이벤트 | 보내는 곳 | 주요 값 |
|---|---|---|
| `session_start` | 앱 시작 | 시스템 언어 |
| `run_start` | `GameManager.StartNewSession` | 시작 골드 |
| `run_end` | `GameManager.GameOver` / `LevelClear` | 결과, 점수, 플레이 시간, 거리, 획득 아이템 수 |
| `currency_change` | `GoldSystem.SetGold` / `TrySpendGold` | 변화량, 잔액 |
| `gacha_pull` | `RandomRewardButton.ApplyReward` | 보상 종류, 스킨 ID |

모든 이벤트에 시각, 세션 ID, 기기 ID 해시(원문 아님), 앱 버전, 플랫폼이 붙습니다. `ui_click`, `feedback_submit`은 서버에서 받을 준비만 돼 있고 앱에서는 아직 보내지 않습니다.

## 일일 지표

DAU, 세션 수, 판 수, 평균 플레이 시간, 평균 점수, 거리 중앙값, 골드 획득·소비, 뽑기 횟수, 사망이 몰린 거리 구간 상위 5개.
전날 대비 DAU 30% 이상 감소, 평균 플레이 시간 30% 이상 감소, 골드 소비가 획득의 3배 초과일 때 경고를 남깁니다.

## 배포 순서

```bash
aws login                              # 또는 aws configure / SSO
cd aws/analytics
terraform init
terraform plan                         # 생성될 리소스 확인
terraform apply
terraform output api_endpoint          # Unity에 넣을 주소
terraform output -raw client_api_key   # Unity에 넣을 키
terraform output bucket                # 일일 보고에 넣을 버킷
```

1. Unity에서 `Assets/Resources/AnalyticsConfig.asset`을 만들고(Create → RollingSnow → Analytics Config) `endpoint`, `apiKey`를 넣습니다. **이 에셋이 없거나 endpoint가 비어 있으면 앱은 아무것도 보내지 않습니다**(지금 상태).
2. 일일 보고 예약 작업이 도는 PC에 `ROLLSNOW_METRICS_BUCKET=<bucket>` 환경변수를 설정하고 AWS 로그인을 유지합니다.
3. 개인정보 처리방침에 "기기 식별자 해시, 플레이 기록, 재화 변동"을 수집 항목으로 추가합니다.

## 비용 감각 (서울 리전, DAU 1만 명 이하)

API Gateway·Lambda·Firehose·S3·Athena 모두 사용량 과금이라 월 수 달러~수십 달러 수준입니다. 고정비가 드는 리소스는 없습니다. Athena는 쿼리당 1GB 스캔 상한을 걸어 두었습니다.

## 알려진 한계

- Firehose 파티션(`dt`)은 UTC 날짜라, "어제(KST)" 집계가 9시간 어긋납니다. 정확히 맞추려면 쿼리에서 `ts`로 KST 하루를 다시 거르면 됩니다.
- API 키는 앱 안에 들어가므로 비밀이 아닙니다. 막는 것은 무작위 요청 정도이고, 조작된 이벤트는 서버 검증과 이상치 분석으로 걸러야 합니다.
- 앱에서 보내지 못한 이벤트는 메모리에만 있어서, 앱이 강제 종료되면 그 사이 이벤트는 사라집니다.
