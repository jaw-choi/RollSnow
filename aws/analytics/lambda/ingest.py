"""앱 이벤트 수집 Lambda (API Gateway HTTP API → Firehose).

요청: POST /events, 헤더 x-api-key, 본문 {"events": [ {name, ts, session, user, ver, platform, props}, ... ]}
허용된 이벤트 이름과 필드만 통과시키고, 서버 수신 시각을 붙여 Firehose로 보낸다.
"""
import base64
import hmac
import json
import os
import time

ALLOWED_EVENTS = {"session_start", "run_start", "run_end", "currency_change", "gacha_pull", "ui_click", "feedback_submit"}
MAX_EVENTS = 100
MAX_PROPS = 20
MAX_STR = 200
MAX_BODY = 256 * 1024

_firehose = None


def _client():
    global _firehose
    if _firehose is None:
        import boto3
        _firehose = boto3.client("firehose")
    return _firehose


def _s(v, limit=MAX_STR):
    return str(v)[:limit] if v is not None else ""


def clean_event(e, received_at):
    """허용된 형태로 정리한 이벤트를 돌려준다. 버릴 이벤트면 None."""
    if not isinstance(e, dict) or e.get("name") not in ALLOWED_EVENTS:
        return None
    ts = e.get("ts")
    if not isinstance(ts, int) or ts <= 0:
        return None
    props = e.get("props") if isinstance(e.get("props"), dict) else {}
    # Athena 테이블이 map<string,string>이므로 값은 문자열로 저장한다.
    props = {_s(k, 40): _s(v) for k, v in list(props.items())[:MAX_PROPS]}
    return {
        "name": e["name"],
        "ts": ts,
        "received_at": received_at,
        "session": _s(e.get("session"), 64),
        "user": _s(e.get("user"), 64),
        "ver": _s(e.get("ver"), 20),
        "platform": _s(e.get("platform"), 30),
        "props": props,
    }


def _resp(code, body):
    return {"statusCode": code, "headers": {"content-type": "application/json"}, "body": json.dumps(body)}


def handler(event, context):
    headers = {k.lower(): v for k, v in (event.get("headers") or {}).items()}
    if not hmac.compare_digest(headers.get("x-api-key", ""), os.environ["CLIENT_API_KEY"]):
        return _resp(401, {"error": "unauthorized"})

    raw = event.get("body") or ""
    if event.get("isBase64Encoded"):
        raw = base64.b64decode(raw).decode("utf-8", "replace")
    if len(raw) > MAX_BODY:
        return _resp(413, {"error": "too large"})
    try:
        events = json.loads(raw).get("events", [])
    except (ValueError, AttributeError):
        return _resp(400, {"error": "bad json"})
    if not isinstance(events, list):
        return _resp(400, {"error": "events must be a list"})

    received_at = int(time.time() * 1000)
    cleaned = [c for c in (clean_event(e, received_at) for e in events[:MAX_EVENTS]) if c]
    if cleaned:
        out = _client().put_record_batch(
            DeliveryStreamName=os.environ["STREAM_NAME"],
            Records=[{"Data": (json.dumps(c, ensure_ascii=False) + "\n").encode("utf-8")} for c in cleaned],
        )
        if out.get("FailedPutCount"):
            return _resp(503, {"error": "retry", "failed": out["FailedPutCount"]})
    return _resp(200, {"accepted": len(cleaned), "dropped": len(events) - len(cleaned)})
