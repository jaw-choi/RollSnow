"""일일 지표 집계 Lambda (EventBridge 매일 00:00 UTC = 09:00 KST).

어제(KST) 데이터를 Athena로 집계해 s3://BUCKET/metrics/daily/YYYY-MM-DD.json 에 저장한다.
전날 대비 DAU가 30% 넘게 줄거나 평균 플레이 시간이 크게 줄면 alerts에 기록한다.
일일 보고 메일(automation/daily_report.py)이 이 파일을 읽어 메일에 넣는다.
"""
import json
import os
import time
from datetime import datetime, timedelta, timezone

KST = timezone(timedelta(hours=9))

QUERIES = {
    "dau": "SELECT count(DISTINCT user) FROM events WHERE dt = '{dt}'",
    "sessions": "SELECT count(*) FROM events WHERE dt = '{dt}' AND name = 'session_start'",
    "runs": "SELECT count(*) FROM events WHERE dt = '{dt}' AND name = 'run_end'",
    "avg_run_seconds": "SELECT round(avg(try_cast(props['seconds'] AS double)), 1) FROM events WHERE dt = '{dt}' AND name = 'run_end'",
    "avg_score": "SELECT round(avg(try_cast(props['score'] AS double)), 1) FROM events WHERE dt = '{dt}' AND name = 'run_end'",
    "p50_distance": "SELECT round(approx_percentile(try_cast(props['distance'] AS double), 0.5), 1) FROM events WHERE dt = '{dt}' AND name = 'run_end'",
    "gold_earned": "SELECT coalesce(sum(try_cast(props['delta'] AS bigint)), 0) FROM events WHERE dt = '{dt}' AND name = 'currency_change' AND try_cast(props['delta'] AS bigint) > 0",
    "gold_spent": "SELECT coalesce(-sum(try_cast(props['delta'] AS bigint)), 0) FROM events WHERE dt = '{dt}' AND name = 'currency_change' AND try_cast(props['delta'] AS bigint) < 0",
    "gacha_pulls": "SELECT count(*) FROM events WHERE dt = '{dt}' AND name = 'gacha_pull'",
}

# 사망 거리 분포(10 단위 구간): 특정 구간에 몰리면 그 지점 난이도를 의심한다.
DEATH_BUCKETS = ("SELECT floor(try_cast(props['distance'] AS double) / 10) * 10 AS bucket, count(*) AS n "
                 "FROM events WHERE dt = '{dt}' AND name = 'run_end' AND props['result'] = 'game_over' "
                 "GROUP BY 1 ORDER BY n DESC LIMIT 5")


def _athena():
    import boto3
    return boto3.client("athena")


def run_query(sql):
    athena = _athena()
    qid = athena.start_query_execution(
        QueryString=sql,
        QueryExecutionContext={"Database": os.environ["DATABASE"]},
        WorkGroup=os.environ["WORKGROUP"],
    )["QueryExecutionId"]
    for _ in range(120):
        state = athena.get_query_execution(QueryExecutionId=qid)["QueryExecution"]["Status"]["State"]
        if state in ("SUCCEEDED", "FAILED", "CANCELLED"):
            break
        time.sleep(1)
    if state != "SUCCEEDED":
        raise RuntimeError(f"query {state}: {sql}")
    rows = athena.get_query_results(QueryExecutionId=qid)["ResultSet"]["Rows"][1:]
    return [[c.get("VarCharValue") for c in r["Data"]] for r in rows]


def _num(v):
    try:
        f = float(v)
        return int(f) if f.is_integer() else f
    except (TypeError, ValueError):
        return 0


def find_alerts(today, prev):
    """전날 대비 이상 징후. today/prev는 지표 dict (prev는 없을 수 있음)."""
    alerts = []
    if not prev:
        return alerts
    if prev.get("dau", 0) >= 20 and today.get("dau", 0) < prev["dau"] * 0.7:
        alerts.append(f"DAU 급감: {prev['dau']} → {today.get('dau', 0)}")
    if prev.get("avg_run_seconds", 0) > 0 and today.get("avg_run_seconds", 0) < prev["avg_run_seconds"] * 0.7:
        alerts.append(f"평균 플레이 시간 급감: {prev['avg_run_seconds']}초 → {today.get('avg_run_seconds', 0)}초")
    if today.get("runs", 0) and today.get("gold_spent", 0) > today.get("gold_earned", 0) * 3:
        alerts.append("골드 소비가 획득의 3배 초과: 경제 밸런스 확인 필요")
    return alerts


def handler(event, context):
    import boto3
    s3 = boto3.client("s3")
    bucket = os.environ["BUCKET"]
    day = (datetime.now(KST) - timedelta(days=1)).date()
    if isinstance(event, dict) and event.get("date"):  # 수동 재집계: {"date": "YYYY-MM-DD"}
        day = datetime.strptime(event["date"], "%Y-%m-%d").date()
    # 수집 파티션(dt)은 UTC 기준이므로 KST 하루는 UTC 이틀에 걸친다. 단순화를 위해 UTC 날짜 기준으로 집계한다.
    dt = day.isoformat()

    metrics = {k: _num(run_query(q.format(dt=dt))[0][0]) for k, q in QUERIES.items()}
    metrics["death_distance_top"] = [{"bucket": _num(b), "count": _num(n)} for b, n in run_query(DEATH_BUCKETS.format(dt=dt))]

    prev = None
    try:
        prev_key = f"metrics/daily/{(day - timedelta(days=1)).isoformat()}.json"
        prev = json.loads(s3.get_object(Bucket=bucket, Key=prev_key)["Body"].read())["metrics"]
    except Exception:
        pass

    doc = {"date": dt, "metrics": metrics, "alerts": find_alerts(metrics, prev)}
    s3.put_object(Bucket=bucket, Key=f"metrics/daily/{dt}.json",
                  Body=json.dumps(doc, ensure_ascii=False, indent=2).encode("utf-8"),
                  ContentType="application/json")
    return doc
