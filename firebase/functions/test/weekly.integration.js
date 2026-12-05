const { test, after } = require("node:test");
const assert = require("node:assert/strict");
const { initializeApp, deleteApp } = require("firebase-admin/app");
const { getFirestore } = require("firebase-admin/firestore");
const weekly = require("../weekly");
const app = initializeApp({ projectId: "rollsnow-rules-test" });
const db = getFirestore(app);
after(() => deleteApp(app));

test("settlement and competing claims remain idempotent in Firestore", async () => {
  assert.ok(process.env.FIRESTORE_EMULATOR_HOST, "Only run against the emulator");
  const key = "20261123";
  const root = db.doc(`leaderboards/${weekly.BOARD}`);
  const winner = root.collection("winners").doc(key);
  await winner.delete();
  const entries = root.collection("weekly").doc(key).collection("entries");
  await Promise.all([
    entries.doc("a").set({ uid: "a", nickname: "Winner", score: 100 }),
    entries.doc("b").set({ uid: "b", nickname: "Tie", score: 100 }),
    entries.doc("c").set({ uid: "c", nickname: "Lower", score: 90 })
  ]);
  const settlements = await Promise.all([weekly.settleWeek(db, key), weekly.settleWeek(db, key)]);
  assert.equal(settlements[0].uid, "b");
  assert.deepEqual(settlements[0], settlements[1]);
  assert.equal(await weekly.claimWeek(db, key, "a", true), null);
  const claims = await Promise.all([
    weekly.claimWeek(db, key, "b", false), weekly.claimWeek(db, key, "b", true)
  ]);
  assert.deepEqual(claims[0], claims[1]);
  assert.equal(claims[0].claimed, true);
  assert.equal((await winner.get()).get("claimed"), true);
  assert.deepEqual(await weekly.settleWeek(db, key), claims[0]);
});
