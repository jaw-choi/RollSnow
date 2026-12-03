"""Rolling Snow 피드백 자동 개선 파이프라인 (LangGraph).

흐름: 피드백 수집 → 분류 → 관련 코드 검색(RAG) → 수정 계획 → 사람 승인
      → 코드 수정(Claude Code headless) → 검증(Unity) → DEVLOG 작성 → 커밋·푸시·PR → 보고

실행:
  python automation/feedback_graph.py --dry-run          # LLM/Unity/git 호출 없이 흐름만 확인
  python automation/feedback_graph.py                    # 실제 실행 (승인 단계에서 멈춤)
  python automation/feedback_graph.py --approve <thread> # 멈춘 실행을 승인하고 이어서 진행
  python automation/feedback_graph.py --mermaid          # 그래프 다이어그램 출력
"""
from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from datetime import datetime
from pathlib import Path
from typing import TypedDict

from langgraph.checkpoint.sqlite import SqliteSaver
from langgraph.graph import END, START, StateGraph
from langgraph.types import Command, interrupt

REPO = Path(__file__).resolve().parents[1]
UNITY = REPO / "Rolling Snow"
INBOX = REPO / "feedback" / "inbox"
DONE = REPO / "feedback" / "done"
REPORTS = REPO / "reports"
MAX_RETRIES = 2

sys.stdout.reconfigure(encoding="utf-8")


class State(TypedDict, total=False):
    dry_run: bool
    feedback_file: str
    feedback: str
    category: str          # bug | balance | ui | perf | content | other
    severity: str          # high | medium | low
    context: list[str]     # 관련 파일 경로
    plan: str
    approved: bool
    attempts: int
    verify_ok: bool
    verify_log: str
    branch: str
    pr_url: str
    report: str


# ---------- helpers ----------
def run(cmd: list[str], cwd: Path = REPO, timeout: int = 1800) -> tuple[int, str]:
    p = subprocess.run(cmd, cwd=cwd, capture_output=True, text=True, encoding="utf-8",
                       errors="replace", timeout=timeout)
    return p.returncode, (p.stdout + p.stderr).strip()


def ask_claude(prompt: str, edit: bool = False) -> str:
    """Claude Code headless 호출. edit=True면 파일 수정 허용."""
    cmd = ["claude", "-p", prompt, "--output-format", "text"]
    if edit:
        cmd += ["--permission-mode", "acceptEdits"]
    code, out = run(cmd)
    if code != 0:
        raise RuntimeError(out)
    return out


# ---------- nodes ----------
def ingest(state: State) -> State:
    files = sorted(INBOX.glob("*.md"))
    if not files:
        return {"feedback": "", "report": "처리할 피드백 없음"}
    f = files[0]
    return {"feedback_file": str(f), "feedback": f.read_text(encoding="utf-8"), "attempts": 0}


KEYWORDS = {
    "bug": ["버그", "튕", "크래시", "멈춤", "안 돼", "오류", "crash", "bug"],
    "perf": ["렉", "느려", "프레임", "발열", "배터리", "lag", "fps"],
    "balance": ["어려", "쉬워", "골드", "하트", "보상", "확률"],
    "ui": ["버튼", "글씨", "화면", "ui", "메뉴", "팝업"],
}


def classify(state: State) -> State:
    text = state["feedback"].lower()
    if state.get("dry_run"):
        cat = next((c for c, ks in KEYWORDS.items() if any(k in text for k in ks)), "other")
        sev = "high" if cat in ("bug", "perf") else "medium"
        return {"category": cat, "severity": sev}
    out = ask_claude(
        "다음 모바일 게임 유저 피드백을 분류해. JSON 한 줄로만 답해: "
        '{"category":"bug|balance|ui|perf|content|other","severity":"high|medium|low"}\n\n'
        + state["feedback"])
    data = json.loads(re.search(r"\{.*\}", out, re.S).group(0))
    return {"category": data["category"], "severity": data["severity"]}


def retrieve(state: State) -> State:
    """간단한 키워드 RAG: 피드백 단어가 많이 등장하는 스크립트 상위 5개.
    TODO(확장): 임베딩 + 벡터DB(OpenSearch/pgvector)로 교체."""
    words = {w for w in re.findall(r"[A-Za-z가-힣]{2,}", state["feedback"])}
    scored = []
    for cs in (UNITY / "Assets" / "Scripts").rglob("*.cs"):
        body = cs.read_text(encoding="utf-8", errors="ignore")
        score = sum(body.count(w) for w in words) + 5 * sum(w.lower() in cs.stem.lower() for w in words)
        scored.append((score, str(cs.relative_to(REPO))))
    scored.sort(reverse=True)
    return {"context": [p for s, p in scored[:5] if s > 0]}


def plan(state: State) -> State:
    if state.get("dry_run"):
        return {"plan": f"[dry-run] {state['category']} 이슈. 후보 파일: {state.get('context')}"}
    out = ask_claude(
        "너는 Unity 게임 Rolling Snow의 개발자야. 아래 피드백을 해결할 최소 수정 계획을 "
        "5줄 이내로 써. 수정할 파일과 이유를 포함해. 코드는 아직 고치지 마.\n\n"
        f"피드백:\n{state['feedback']}\n\n관련 파일 후보: {state.get('context')}")
    return {"plan": out}


def human_approval(state: State) -> State:
    """사람(감독관) 승인 지점. dry-run이 아니면 여기서 실행이 멈춘다."""
    if state.get("dry_run"):
        return {"approved": True}
    decision = interrupt({"plan": state["plan"], "category": state["category"],
                          "severity": state["severity"]})
    return {"approved": bool(decision)}


def implement(state: State) -> State:
    branch = state.get("branch") or f"feedback/{datetime.now():%Y%m%d-%H%M%S}"
    if state.get("dry_run"):
        return {"branch": branch, "attempts": state.get("attempts", 0) + 1}
    if not state.get("branch"):
        run(["git", "checkout", "-b", branch])
    extra = f"\n\n이전 검증 실패 로그:\n{state['verify_log'][-3000:]}" if state.get("verify_log") else ""
    ask_claude(f"다음 계획대로 'Rolling Snow' Unity 프로젝트 코드를 최소한으로 수정해.\n\n"
               f"계획:\n{state['plan']}{extra}", edit=True)
    return {"branch": branch, "attempts": state.get("attempts", 0) + 1}


def verify(state: State) -> State:
    """실행 중인 Editor가 있으면 재컴파일로, 없으면 EditMode 테스트로 검증."""
    if state.get("dry_run"):
        return {"verify_ok": True, "verify_log": ""}
    code, out = run(["unity", "recompile", "--project-path", str(UNITY), "--format", "json"], timeout=600)
    if code == 7:  # Editor 미연결 → 배치 테스트
        code, out = run(["unity", "test", str(UNITY), "--mode", "EditMode", "--timeout", "900"], timeout=1200)
    return {"verify_ok": code == 0, "verify_log": out}


def after_verify(state: State) -> str:
    if state["verify_ok"]:
        return "document"
    return "implement" if state["attempts"] <= MAX_RETRIES else "escalate"


def escalate(state: State) -> State:
    return {"report": f"자동 수정 실패({state['attempts']}회). 사람 확인 필요.\n{state['verify_log'][-1500:]}"}


def document_and_ship(state: State) -> State:
    """DEVLOG 기록 + 커밋 + 푸시 + PR (ship.py 재사용)."""
    title = state["feedback"].strip().splitlines()[0][:60]
    args = [sys.executable, str(REPO / "automation" / "ship.py"),
            "--title", f"[feedback] {title}",
            "--what", state["plan"],
            "--why", f"유저 피드백({state['category']}/{state['severity']}): {title}",
            "--how", "LangGraph 피드백 파이프라인 → Claude Code 수정 → Unity 검증",
            "--learned", "(리뷰 후 PR에서 보완)"]
    if state.get("dry_run"):
        return {"pr_url": "(dry-run) " + " ".join(args[2:4])}
    code, out = run(args)
    if code != 0:
        raise RuntimeError(out)
    Path(state["feedback_file"]).rename(DONE / Path(state["feedback_file"]).name)
    return {"pr_url": out.strip().splitlines()[-1]}


def report(state: State) -> State:
    REPORTS.mkdir(exist_ok=True)
    line = (f"- {datetime.now():%Y-%m-%d %H:%M} | {state.get('category', '-')}/{state.get('severity', '-')} | "
            f"{Path(state.get('feedback_file', '-')).name} | {state.get('pr_url') or state.get('report', '')}\n")
    if not state.get("dry_run"):
        with open(REPORTS / f"{datetime.now():%Y-%m-%d}.md", "a", encoding="utf-8") as fh:
            fh.write(line)
    return {"report": line.strip()}


def build(checkpointer=None):
    g = StateGraph(State)
    for name, fn in [("ingest", ingest), ("classify", classify), ("retrieve", retrieve),
                     ("plan", plan), ("human_approval", human_approval), ("implement", implement),
                     ("verify", verify), ("escalate", escalate), ("document", document_and_ship),
                     ("report", report)]:
        g.add_node(name, fn)
    g.add_edge(START, "ingest")
    g.add_conditional_edges("ingest", lambda s: "classify" if s.get("feedback") else "report",
                            ["classify", "report"])
    g.add_edge("classify", "retrieve")
    g.add_edge("retrieve", "plan")
    g.add_edge("plan", "human_approval")
    g.add_conditional_edges("human_approval", lambda s: "implement" if s["approved"] else "report",
                            ["implement", "report"])
    g.add_edge("implement", "verify")
    g.add_conditional_edges("verify", after_verify, ["document", "implement", "escalate"])
    g.add_edge("escalate", "report")
    g.add_edge("document", "report")
    g.add_edge("report", END)
    return g.compile(checkpointer=checkpointer)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--mermaid", action="store_true")
    ap.add_argument("--approve", metavar="THREAD_ID")
    ap.add_argument("--reject", metavar="THREAD_ID")
    a = ap.parse_args()

    if a.mermaid:
        print(build().get_graph().draw_mermaid())
        return
    for d in (INBOX, DONE):
        d.mkdir(parents=True, exist_ok=True)
    with SqliteSaver.from_conn_string(str(REPO / "automation" / ".graph_state.sqlite")) as cp:
        app = build(cp)
        if a.approve or a.reject:
            tid = a.approve or a.reject
            result = app.invoke(Command(resume=bool(a.approve)), {"configurable": {"thread_id": tid}})
        else:
            tid = f"run-{datetime.now():%Y%m%d-%H%M%S}"
            result = app.invoke({"dry_run": a.dry_run}, {"configurable": {"thread_id": tid}})
        if "__interrupt__" in result:
            print(f"[승인 대기] thread={tid}\n{result['__interrupt__'][0].value}")
            print(f"승인: python automation/feedback_graph.py --approve {tid}")
        else:
            print(result.get("report"))


if __name__ == "__main__":
    main()
