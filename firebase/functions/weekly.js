// All boundaries use Korea time; closed weeks never accept score submissions.
const WEEK_MS = 7 * 86400000;
const OFFSET = 9 * 3600000;
const BOARD = "019beecc-63cc-7bc4-84c8-bdb15f588a51";
function weekStart(now = new Date()) {
  const d = new Date(now.getTime() + OFFSET);
  d.setUTCHours(0, 0, 0, 0);
  d.setUTCDate(d.getUTCDate() - (d.getUTCDay() + 6) % 7);
  return d.getTime() - OFFSET;
}
function weekKey(now = new Date()) {
  return new Date(weekStart(now) + OFFSET).toISOString().slice(0, 10).replaceAll("-", "");
}
function previousWeek(now = new Date()) { return weekKey(new Date(weekStart(now) - WEEK_MS)); }
function prizeSkin(key) {
  const monday = Date.UTC(+key.slice(0, 4), +key.slice(4, 6) - 1, +key.slice(6, 8));
  const index = Math.round((monday - Date.UTC(2026, 0, 5)) / WEEK_MS);
  return ["honey", "mintchocolate"][((index % 2) + 2) % 2];
}
function validateWeekly(data, now = new Date()) {
  if (!data || data.leaderboardId !== BOARD || data.weekKey !== weekKey(now)) return null;
  if (!Number.isInteger(data.score) || data.score <= 0 || data.score > 10000000) return null;
  if (typeof data.nickname !== "string" || data.nickname.length > 12) return null;
  return { leaderboardId: BOARD, weekKey: data.weekKey, score: data.score, nickname: data.nickname };
}

// A single immutable settlement per week. Descending score also uses descending document-id ties.
async function settleWeek(db, key) {
  const root = db.doc(`leaderboards/${BOARD}`);
  const winnerRef = root.collection("winners").doc(key);
  return db.runTransaction(async tx => {
    const existing = await tx.get(winnerRef);
    if (existing.exists) return existing.data();
    const top = await tx.get(root.collection("weekly").doc(key).collection("entries").orderBy("score", "desc").limit(1));
    const doc = top.docs[0];
    if (!doc) return null;
    const data = doc.data();
    const result = { weekKey: key, uid: doc.id, nickname: data.nickname, score: data.score,
      prizeSkin: prizeSkin(key), claimed: false, rewardSkin: "", rewardGold: 0 };
    tx.create(winnerRef, result);
    return result;
  });
}

async function claimWeek(db, key, uid, preferGold) {
  const winnerRef = db.doc(`leaderboards/${BOARD}/winners/${key}`);
  return db.runTransaction(async tx => {
    const snap = await tx.get(winnerRef);
    if (!snap.exists || snap.get("uid") !== uid) return null;
    const winner = snap.data();
    if (winner.claimed) return winner; // Recover the same receipt after a lost response.
    const receipt = { ...winner, claimed: true,
      rewardSkin: preferGold ? "" : winner.prizeSkin, rewardGold: preferGold ? 500 : 0 };
    tx.set(winnerRef, receipt);
    return receipt;
  });
}
module.exports = { BOARD, WEEK_MS, weekStart, weekKey, previousWeek, prizeSkin, validateWeekly, settleWeek, claimWeek };
