// submitScore 입력 검증. Firebase에 의존하지 않아 `node --test`로 바로 테스트한다.

const MAX_SCORE = 10_000_000;
const MAX_NICKNAME = 12;

// 한국은 서머타임이 없어 UTC+9 고정. 앱(RankSubmitPolicy.GetKoreaDateKey)과 같은 규칙.
function koreaDateKey(date) {
  const kst = new Date(date.getTime() + 9 * 60 * 60 * 1000);
  return kst.toISOString().slice(0, 10).replace(/-/g, "");
}

// 자정 직후 제출이 하루 밀리는 것을 허용하기 위해 오늘·어제 날짜만 받는다.
function allowedDateKeys(now) {
  return [koreaDateKey(now), koreaDateKey(new Date(now.getTime() - 24 * 60 * 60 * 1000))];
}

function validateSubmit(data, now = new Date()) {
  if (!data || typeof data !== "object") return { ok: false, reason: "invalid-argument" };
  const { leaderboardId, dateKey, score, nickname } = data;
  if (typeof leaderboardId !== "string" || !/^[0-9a-f-]{8,64}$/.test(leaderboardId))
    return { ok: false, reason: "bad-leaderboard" };
  if (!allowedDateKeys(now).includes(dateKey)) return { ok: false, reason: "bad-date" };
  if (!Number.isInteger(score) || score < 0 || score > MAX_SCORE) return { ok: false, reason: "bad-score" };
  if (typeof nickname !== "string" || nickname.length > MAX_NICKNAME) return { ok: false, reason: "bad-nickname" };
  return { ok: true, value: { leaderboardId, dateKey, score, nickname } };
}

// 역대 최고점 방식: 기존보다 낮으면 점수는 그대로 두고 닉네임만 갱신.
function mergeEntry(existing, incoming) {
  const prev = existing && Number.isInteger(existing.score) ? existing.score : -1;
  return { score: Math.max(prev, incoming.score), improved: incoming.score > prev };
}

module.exports = { MAX_SCORE, koreaDateKey, allowedDateKeys, validateSubmit, mergeEntry };
