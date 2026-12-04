const test = require("node:test");
const assert = require("node:assert");
const { koreaDateKey, validateSubmit, mergeEntry, MAX_SCORE } = require("../validate");

const now = new Date(Date.UTC(2026, 11, 4, 3, 0, 0)); // KST 2026-12-04 12:00
const base = { leaderboardId: "019beecc-63cc-7bc4-84c8-bdb15f588a51", dateKey: "20261204", score: 120, nickname: "눈덩이" };

test("KST 날짜는 UTC 15시에 바뀐다", () => {
  assert.strictEqual(koreaDateKey(new Date(Date.UTC(2026, 11, 4, 14, 59))), "20261204");
  assert.strictEqual(koreaDateKey(new Date(Date.UTC(2026, 11, 4, 15, 0))), "20261205");
});

test("정상 입력 통과", () => {
  assert.ok(validateSubmit(base, now).ok);
});

test("어제 날짜는 허용, 그 외 날짜는 거부", () => {
  assert.ok(validateSubmit({ ...base, dateKey: "20261203" }, now).ok);
  assert.strictEqual(validateSubmit({ ...base, dateKey: "20261205" }, now).reason, "bad-date");
  assert.strictEqual(validateSubmit({ ...base, dateKey: "20261201" }, now).reason, "bad-date");
});

test("점수 범위·타입 검사", () => {
  for (const score of [-1, 1.5, "100", MAX_SCORE + 1, null])
    assert.strictEqual(validateSubmit({ ...base, score }, now).reason, "bad-score", String(score));
  assert.ok(validateSubmit({ ...base, score: MAX_SCORE }, now).ok);
});

test("닉네임·랭킹 ID 검사", () => {
  assert.strictEqual(validateSubmit({ ...base, nickname: "x".repeat(13) }, now).reason, "bad-nickname");
  assert.strictEqual(validateSubmit({ ...base, leaderboardId: "../users" }, now).reason, "bad-leaderboard");
  assert.strictEqual(validateSubmit(null, now).reason, "invalid-argument");
});

test("역대 최고점: 낮은 점수는 기존 점수 유지", () => {
  assert.deepStrictEqual(mergeEntry({ score: 300 }, { score: 200 }), { score: 300, improved: false });
  assert.deepStrictEqual(mergeEntry({ score: 300 }, { score: 400 }), { score: 400, improved: true });
  assert.deepStrictEqual(mergeEntry(null, { score: 0 }), { score: 0, improved: true });
});
