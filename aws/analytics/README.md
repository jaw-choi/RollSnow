# AWS 유저 데이터 수집·분석

**2026-12-04 배포 완료** (계정 520168725212, `ap-southeast-2`, 프로필 `rollsnow`). 실제 요청 1건으로 수집 → S3 → Athena → 일일 지표까지 확인한 뒤 테스트 데이터는 지웠습니다.

운영 원칙은 **비용 최소화**입니다. 상시 과금 리소스가 없고, 장애가 나면 1주일 안에 `terraform apply`로 다시 만들면 됩니다(원본 이벤트는 S3에 남음).

## 구조

```
Unity AnalyticsClient ──POST /events──▶ API Gateway(HTTP, 초당 5·순간 10 제한)
                                          │
                                          ▼
                                   Lambda ingest (키 확인, 허용 이벤트·필드만 통과, 128MB)
                                          │
                                          ▼
                              S3 events/dt=YYYY-MM-DD/*.json.gz  (요청마다 파일 1개, 365일 후 삭제)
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
aws login --region ap-southeast-2 --profile rollsnow   # 이 계정은 ap-southeast-2만 허용
cd aws/analytics
# Terraform AWS provider는 'aws login' 세션을 직접 못 읽으므로 임시 키를 환경변수로 넘긴다
eval "$(aws configure export-credentials --profile rollsnow --format env)"
terraform init
terraform plan                         # 생성될 리소스 확인
terraform apply
terraform output api_endpoint          # Unity에 넣을 주소
terraform output -raw client_api_key   # Unity에 넣을 키
terraform output bucket                # 일일 보고에 넣을 버킷
```

1. Unity에서 `Assets/Resources/AnalyticsConfig.asset`을 만들고(Create → RollingSnow → Analytics Config) `endpoint`, `apiKey`를 넣습니다. **이 에셋이 없거나 endpoint가 비어 있으면 앱은 아무것도 보내지 않습니다.** 저장소가 공개라 이 에셋은 `.gitignore`에 넣었고, 빌드하는 PC에만 둡니다(현재 이 PC에 있음).
2. 일일 보고 예약 작업이 도는 PC에 `ROLLSNOW_METRICS_BUCKET=<bucket>`, `ROLLSNOW_AWS_PROFILE=rollsnow` 환경변수를 설정합니다(이 PC에 설정 완료). `aws login` 세션이 만료되면 보고서에 '지표를 읽지 못함'이 나오므로 다시 로그인합니다.
3. 개인정보 처리방침에 "기기 식별자 해시, 플레이 기록, 재화 변동"을 수집 항목으로 추가합니다.

## 비용 (ap-southeast-2, DAU 1만 명 이하)

| 항목 | 줄인 방법 | 예상 |
|---|---|---|
| API Gateway·Lambda | 앱이 세션당 한 번만 전송(백그라운드 전환 시), Lambda 128MB | 월 1달러 미만 |
| S3 | Firehose 없이 Lambda가 바로 저장. IA 전환 없음(작은 파일은 IA가 더 비쌈) | 월 1달러 미만 |
| Athena | 하루 1회 집계, 쿼리당 1GB 상한 | 월 몇 센트 |
| CloudWatch 로그 | 보관 7일 | 거의 0 |
| 남용 대비 | API 초당 5·순간 10 제한 → 키가 새도 하루 최대 약 43만 요청 | 최악 하루 2~3달러 |

AWS Budgets로 월 5달러 경고를 걸어 두는 것을 권장합니다(무료, 알림 이메일은 직접 지정).

## 알려진 한계

- 수집 파티션(`dt`)은 UTC 날짜라, "어제(KST)" 집계가 9시간 어긋납니다. 정확히 맞추려면 쿼리에서 `ts`로 KST 하루를 다시 거르면 됩니다.
- API 키는 앱 안에 들어가므로 비밀이 아닙니다. 막는 것은 무작위 요청 정도이고, 조작된 이벤트는 서버 검증과 이상치 분석으로 걸러야 합니다.
- 앱에서 보내지 못한 이벤트는 기기 파일(`analytics_queue.txt`)에 저장해 다음 실행 때 보냅니다. 전송 직후 앱이 꺼지면 드물게 중복될 수 있습니다.
