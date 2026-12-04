"""Lambda 로직 단위 테스트 (AWS 없이 실행): python -m unittest discover -s aws/analytics/tests"""
import base64
import json
import os
import sys
import unittest
from unittest import mock

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lambda"))
import daily_metrics  # noqa: E402
import ingest  # noqa: E402

KEY = "test-key"


def req(body, key=KEY, b64=False):
    raw = json.dumps(body)
    return {"headers": {"X-Api-Key": key}, "body": base64.b64encode(raw.encode()).decode() if b64 else raw,
            "isBase64Encoded": b64}


class IngestTest(unittest.TestCase):
    def setUp(self):
        os.environ["CLIENT_API_KEY"] = KEY
        os.environ["STREAM_NAME"] = "s"
        self.fh = mock.Mock()
        self.fh.put_record_batch.return_value = {"FailedPutCount": 0}
        ingest._firehose = self.fh

    def test_rejects_wrong_key(self):
        self.assertEqual(ingest.handler(req({"events": []}, key="nope"), None)["statusCode"], 401)
        self.fh.put_record_batch.assert_not_called()

    def test_rejects_bad_json(self):
        e = req({})
        e["body"] = "{not json"
        self.assertEqual(ingest.handler(e, None)["statusCode"], 400)

    def test_accepts_known_events_and_drops_unknown(self):
        events = [
            {"name": "run_end", "ts": 1, "user": "u", "props": {"score": 120, "seconds": 35.2}},
            {"name": "drop_table", "ts": 1},
            {"name": "run_start", "ts": "bad"},
        ]
        r = ingest.handler(req({"events": events}, b64=True), None)
        self.assertEqual(r["statusCode"], 200)
        self.assertEqual(json.loads(r["body"]), {"accepted": 1, "dropped": 2})
        sent = json.loads(self.fh.put_record_batch.call_args.kwargs["Records"][0]["Data"])
        self.assertEqual(sent["props"], {"score": "120", "seconds": "35.2"})
        self.assertIn("received_at", sent)

    def test_limits_sizes(self):
        e = ingest.clean_event({"name": "ui_click", "ts": 5, "user": "x" * 500,
                                "props": {f"k{i}": "v" * 999 for i in range(50)}}, 1)
        self.assertEqual(len(e["user"]), 64)
        self.assertEqual(len(e["props"]), ingest.MAX_PROPS)
        self.assertTrue(all(len(v) == ingest.MAX_STR for v in e["props"].values()))

    def test_firehose_partial_failure_asks_retry(self):
        self.fh.put_record_batch.return_value = {"FailedPutCount": 1}
        r = ingest.handler(req({"events": [{"name": "run_start", "ts": 1}]}), None)
        self.assertEqual(r["statusCode"], 503)


class AlertTest(unittest.TestCase):
    def test_no_prev_no_alerts(self):
        self.assertEqual(daily_metrics.find_alerts({"dau": 1}, None), [])

    def test_dau_drop(self):
        alerts = daily_metrics.find_alerts({"dau": 60}, {"dau": 100})
        self.assertTrue(any("DAU" in a for a in alerts))

    def test_small_dau_ignored(self):
        self.assertEqual(daily_metrics.find_alerts({"dau": 1}, {"dau": 10}), [])

    def test_gold_imbalance(self):
        alerts = daily_metrics.find_alerts({"runs": 5, "gold_spent": 400, "gold_earned": 100}, {"dau": 0})
        self.assertTrue(any("골드" in a for a in alerts))


if __name__ == "__main__":
    unittest.main()
