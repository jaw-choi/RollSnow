// Firestore 보안 규칙 테스트. 실행: firebase/README.md 참고 (에뮬레이터 필요)
const test = require("node:test");
const fs = require("node:fs");
const path = require("node:path");
const { initializeTestEnvironment, assertSucceeds, assertFails } = require("@firebase/rules-unit-testing");
const { doc, getDoc, setDoc, deleteDoc, collection, query, where, getDocs, serverTimestamp } = require("firebase/firestore");

const RULES = process.env.RULES_FILE || "firestore.rules";
const BOARD = "019beecc-63cc-7bc4-84c8-bdb15f588a51";
const DAY = "20261204";
const entryPath = (uid) => `leaderboards/${BOARD}/daily/${DAY}/entries/${uid}`;
const entry = (uid, score, extra = {}) => ({ uid, nickname: "눈덩이", score, dateKey: DAY, updatedAt: serverTimestamp(), ...extra });

let env;
test.before(async () => {
  env = await initializeTestEnvironment({
    projectId: "rollsnow-rules-test",
    firestore: { rules: fs.readFileSync(path.join(__dirname, "..", RULES), "utf8") },
  });
});
test.after(async () => env && env.cleanup());
test.beforeEach(async () => env.clearFirestore());

const as = (uid) => env.authenticatedContext(uid).firestore();
const anon = () => env.unauthenticatedContext().firestore();
const seed = (p, data) => env.withSecurityRulesDisabled((ctx) => setDoc(doc(ctx.firestore(), p), data));

const strict = RULES.includes("strict");

test("로그인 안 하면 읽기·쓰기 모두 거부", async () => {
  await assertFails(getDoc(doc(anon(), entryPath("a"))));
  await assertFails(setDoc(doc(anon(), entryPath("a")), entry("a", 10)));
});

test("다른 유저의 랭킹 항목은 쓸 수 없음", async () => {
  await assertFails(setDoc(doc(as("a"), entryPath("b")), entry("b", 10)));
});

test("랭킹 읽기는 로그인 유저 누구나", async () => {
  await seed(entryPath("b"), { uid: "b", nickname: "b", score: 5, dateKey: DAY });
  await assertSucceeds(getDoc(doc(as("a"), entryPath("b"))));
});

test("본인 랭킹: 전환기 규칙은 허용, 최종 규칙은 거부", async () => {
  const write = setDoc(doc(as("a"), entryPath("a")), entry("a", 10));
  strict ? await assertFails(write) : await assertSucceeds(write);
});

if (!strict) {
  test("점수 하락·이상값·추가 필드·날짜 위조는 거부", async () => {
    await seed(entryPath("a"), { uid: "a", nickname: "a", score: 100, dateKey: DAY });
    const db = as("a");
    await assertFails(setDoc(doc(db, entryPath("a")), entry("a", 99)));
    await assertSucceeds(setDoc(doc(db, entryPath("a")), entry("a", 100))); // 같은 점수(닉네임 변경) 허용
    await assertFails(setDoc(doc(db, entryPath("a")), entry("a", -1)));
    await assertFails(setDoc(doc(db, entryPath("a")), entry("a", 1.5)));
    await assertFails(setDoc(doc(db, entryPath("a")), entry("a", 99999999)));
    await assertFails(setDoc(doc(db, entryPath("a")), entry("a", 200, { admin: true })));
    await assertFails(setDoc(doc(db, entryPath("a")), entry("a", 200, { dateKey: "20990101" })));
    await assertFails(setDoc(doc(db, entryPath("a")), entry("a", 200, { nickname: "x".repeat(13) })));
  });
}

test("랭킹 삭제는 거부", async () => {
  await seed(entryPath("a"), { uid: "a", nickname: "a", score: 1, dateKey: DAY });
  await assertFails(deleteDoc(doc(as("a"), entryPath("a"))));
});

test("사용자 문서: 본인만 쓰기, 닉네임 중복 조회는 가능", async () => {
  await seed("users/b", { uid: "b", nickname: "Snow", nicknameLower: "snow", score: 3 });
  const db = as("a");
  await assertSucceeds(setDoc(doc(db, "users/a"), { uid: "a", nickname: "눈", nicknameLower: "눈", createdAt: serverTimestamp() }));
  await assertFails(setDoc(doc(db, "users/b"), { nickname: "hack" }));
  await assertSucceeds(getDocs(query(collection(db, "users"), where("nicknameLower", "==", "snow"))));
  await assertFails(setDoc(doc(db, "users/a"), { nickname: "x".repeat(13) }, { merge: true }));
});

test("사용자 점수: 전환기 규칙은 본인 기록 허용, 최종 규칙은 거부", async () => {
  await seed("users/a", { uid: "a", nickname: "a", score: 1 });
  const write = setDoc(doc(as("a"), "users/a"), { score: 500 }, { merge: true });
  strict ? await assertFails(write) : await assertSucceeds(write);
});

test("규칙에 없는 경로는 거부", async () => {
  await assertFails(getDoc(doc(as("a"), "rewards/a")));
  await assertFails(setDoc(doc(as("a"), "rewards/a"), { gold: 999 }));
});

test("주간 점수와 보상 영수증은 로그인 조회만 허용", async () => {
  const weekly = `leaderboards/${BOARD}/weekly/20261130/entries/a`;
  const receipt = `leaderboards/${BOARD}/winners/20261130`;
  await seed(weekly, { uid: "a", weekKey: "20261130", nickname: "a", score: 100 });
  await seed(receipt, { uid: "a", weekKey: "20261130", claimed: false });
  await assertSucceeds(getDoc(doc(as("b"), weekly)));
  await assertSucceeds(getDoc(doc(as("b"), receipt)));
  await assertFails(getDoc(doc(anon(), receipt)));
  await assertFails(setDoc(doc(as("a"), weekly), { score: 999 }, { merge: true }));
  await assertFails(setDoc(doc(as("a"), receipt), { claimed: true }, { merge: true }));
});

// 클라우드 저장(2026-12-06): 본인 것만, 정해진 모양만
test("클라우드 저장은 본인 문서만 읽고 쓸 수 있음", async () => {
  const save = { v: 1, data: "{\"v\":1}", updatedAt: serverTimestamp() };
  await assertSucceeds(setDoc(doc(as("a"), "saves/a"), save));
  await assertSucceeds(getDoc(doc(as("a"), "saves/a")));
  await assertFails(getDoc(doc(as("b"), "saves/a")));
  await assertFails(setDoc(doc(as("b"), "saves/a"), save));
  await assertFails(setDoc(doc(anon(), "saves/a"), save));
  await assertFails(deleteDoc(doc(as("a"), "saves/a")));
});

test("클라우드 저장에 다른 필드나 너무 큰 데이터는 거부", async () => {
  await assertFails(setDoc(doc(as("a"), "saves/a"), { v: 1, data: "{}", gold: 999999 }));
  await assertFails(setDoc(doc(as("a"), "saves/a"), { v: 1, data: "x".repeat(200001) }));
  await assertFails(setDoc(doc(as("a"), "saves/a"), { v: "1", data: "{}" }));
});
