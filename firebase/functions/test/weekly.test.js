const { test } = require("node:test");
const assert = require("node:assert/strict");
const w = require("../weekly");

test("Monday midnight KST switches week and rejects closed scores", () => {
  const before = new Date("2026-12-06T14:59:59.999Z");
  const after = new Date("2026-12-06T15:00:00.000Z");
  assert.equal(w.weekKey(before), "20261130");
  assert.equal(w.weekKey(after), "20261207");
  assert.equal(w.previousWeek(after), "20261130");
  const data = { leaderboardId: w.BOARD, weekKey: "20261130", nickname: "눈", score: 10 };
  assert.ok(w.validateWeekly(data, before));
  assert.equal(w.validateWeekly(data, after), null);
  assert.equal(w.weekStart(after) + w.WEEK_MS, Date.parse("2026-12-13T15:00:00Z"));
});
test("weekly prize rotation matches client, including dates before epoch", () => {
  assert.equal(w.prizeSkin("20260105"), "honey");
  assert.equal(w.prizeSkin("20260112"), "mintchocolate");
  assert.equal(w.prizeSkin("20251229"), "mintchocolate");
});
test("invalid scores and unknown leaderboard are rejected", () => {
  const now = new Date("2026-12-04T00:00Z");
  const d = { leaderboardId: w.BOARD, weekKey: w.weekKey(now), nickname: "눈", score: 10 };
  for (const score of [-1, 0, 0.1, NaN, 10000001]) assert.equal(w.validateWeekly({ ...d, score }, now), null);
  assert.equal(w.validateWeekly({ ...d, leaderboardId: "unknown" }, now), null);
});

// Transaction test double exercises lost-response retries and claimant authorization.
function database(winner) {
  const state = { value: winner, writes: 0 };
  return { state, doc: path => ({ path }), runTransaction: fn => fn({
    get: async () => ({ exists: !!state.value, get: k => state.value[k], data: () => state.value }),
    set: (_, value) => { state.value = value; state.writes++; }
  }) };
}
test("claim retries return the original receipt, without a second award", async () => {
  const db = database({ weekKey: "20261130", uid: "winner", prizeSkin: "honey", claimed: false });
  const first = await w.claimWeek(db, "20261130", "winner", true);
  const retry = await w.claimWeek(db, "20261130", "winner", false);
  assert.deepEqual(retry, first);
  assert.equal(first.rewardGold, 500);
  assert.equal(first.rewardSkin, "");
  assert.equal(db.state.writes, 1);
  assert.equal(await w.claimWeek(db, "20261130", "other", false), null);
});
test("new skin claim records the actual skin instead of gold", async () => {
  const db = database({ weekKey: "20261130", uid: "winner", prizeSkin: "honey", claimed: false });
  const receipt = await w.claimWeek(db, "20261130", "winner", false);
  assert.equal(receipt.rewardSkin, "honey");
  assert.equal(receipt.rewardGold, 0);
});
