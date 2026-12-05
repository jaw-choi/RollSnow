// Rolling Snow Cloud Functions (codebase: rollsnow-ai-ops)
// 기존 DailyRankReward 함수는 이 저장소에 소스가 없어 건드리지 않는다. codebase를 분리해 두었으므로
// `firebase deploy --only functions:rollsnow-ai-ops`로 배포하면 기존 함수는 삭제되지 않는다.

const { onCall, HttpsError } = require("firebase-functions/v2/https");
const { initializeApp } = require("firebase-admin/app");
const { getFirestore, FieldValue } = require("firebase-admin/firestore");
const { validateSubmit, mergeEntry } = require("./validate");
const weekly = require("./weekly");
const { onSchedule } = require("firebase-functions/v2/scheduler");

initializeApp();
const db = getFirestore();

// App Check(Play Integrity / App Attest)를 앱에 붙인 뒤 functions/.env에 ENFORCE_APP_CHECK=true를 넣고 다시 배포한다.
const ENFORCE_APP_CHECK = process.env.ENFORCE_APP_CHECK === "true";
// 리전은 기본값(us-central1). 앱이 FirebaseFunctions.DefaultInstance로 호출하므로 리전을 바꾸면 앱도 같이 바꿔야 한다.
const MIN_INTERVAL_MS = 3000; // 같은 유저의 연속 제출 최소 간격

exports.submitScore = onCall(
  { enforceAppCheck: ENFORCE_APP_CHECK, maxInstances: 10 },
  async (request) => {
    const uid = request.auth && request.auth.uid;
    if (!uid) throw new HttpsError("unauthenticated", "login required");

    const weeklyValue = request.data && request.data.weekKey ? weekly.validateWeekly(request.data) : null;
    const check = request.data && request.data.weekKey
      ? { ok: !!weeklyValue, value: weeklyValue, reason: "invalid-weekly-score" } : validateSubmit(request.data);
    if (!check.ok) throw new HttpsError("invalid-argument", check.reason);
    const { leaderboardId, dateKey, score, nickname } = check.value;

    const periodKey = weeklyValue ? weeklyValue.weekKey : dateKey;
    const entryRef = db.doc(`leaderboards/${leaderboardId}/${weeklyValue ? "weekly" : "daily"}/${periodKey}/entries/${uid}`);
    const userRef = db.doc(`users/${uid}`);

    return db.runTransaction(async (tx) => {
      const [entrySnap, userSnap] = await Promise.all([tx.get(entryRef), tx.get(userRef)]);
      if (weeklyValue && weeklyValue.weekKey !== weekly.weekKey())
        throw new HttpsError("failed-precondition", "week has ended; retry for current week");
      const existing = entrySnap.exists ? entrySnap.data() : null;

      const last = existing && existing.updatedAt ? existing.updatedAt.toMillis() : 0;
      if (Date.now() - last < MIN_INTERVAL_MS) throw new HttpsError("resource-exhausted", "too frequent");

      const merged = mergeEntry(existing, check.value);
      tx.set(entryRef, {
        uid, nickname, score: merged.score,
        ...(weeklyValue ? { weekKey: periodKey } : { dateKey }), updatedAt: FieldValue.serverTimestamp(),
      }, { merge: true });

      const userBest = userSnap.exists && Number.isInteger(userSnap.get("score")) ? userSnap.get("score") : 0;
      if (merged.score > userBest)
        tx.set(userRef, { score: merged.score, updatedAt: FieldValue.serverTimestamp() }, { merge: true });

      return { score: merged.score, improved: merged.improved };
    });
  }
);

exports.settleWeeklyRank = onSchedule({ schedule: "0 0 * * 1", timeZone: "Asia/Seoul", maxInstances: 1 },
  () => weekly.settleWeek(db, weekly.previousWeek()));

exports.WeeklyRankReward = onCall({ enforceAppCheck: ENFORCE_APP_CHECK, maxInstances: 10 }, async request => {
  const uid = request.auth && request.auth.uid;
  if (!uid) throw new HttpsError("unauthenticated", "login required");
  const data = request.data || {};
  if (data.leaderboardId !== weekly.BOARD || !["status", "claim"].includes(data.action))
    throw new HttpsError("invalid-argument", "invalid reward request");
  const now = new Date();
  const key = weekly.previousWeek(now);
  await weekly.settleWeek(db, key);
  const history = await db.collection(`leaderboards/${weekly.BOARD}/winners`)
    .where("weekKey", ">=", weekly.weekKey(new Date(weekly.weekStart(now) - 4 * weekly.WEEK_MS)))
    .orderBy("weekKey", "desc").limit(4).get();
  const winners = history.docs.map(doc => doc.data());
  const eligible = winners.find(w => w.uid === uid && (!w.claimed || data.weekKey === w.weekKey));
  if (data.action === "claim") {
    const selected = winners.find(w => w.weekKey === data.weekKey && w.uid === uid);
    if (!selected) throw new HttpsError("failed-precondition", "no reward for this player");
    const receipt = await weekly.claimWeek(db, selected.weekKey, uid, data.preferGold === true);
    if (!receipt) throw new HttpsError("failed-precondition", "not the winner");
    return { success: true, ...receipt };
  }
  return { success: true, claimable: !!eligible && !eligible.claimed, claimed: !!eligible && eligible.claimed,
    weekKey: eligible ? eligible.weekKey : "", prizeSkin: eligible ? eligible.prizeSkin : "",
    remainingSeconds: Math.ceil((weekly.weekStart(now) + weekly.WEEK_MS - now.getTime()) / 1000), winners };
});
