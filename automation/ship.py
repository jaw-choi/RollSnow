"""커밋 하나마다 DEVLOG 항목을 쓰고, 커밋·푸시·PR까지 한 번에 처리한다.

사용 예:
  python automation/ship.py --title "하트 회복 시간 버그 수정" \
      --what "HeartSystem 타임스탬프 저장 방식 변경" \
      --why "앱 재시작 시 하트가 회복되지 않음" \
      --how "UTC 초 단위로 저장, 로드 시 경과 시간 계산" \
      --learned "PlayerPrefs는 long을 못 담아 string으로 저장해야 함"

main 브랜치에서 실행하면 자동으로 새 브랜치를 만든다(main에 직접 푸시하지 않음).
마지막 줄에 PR URL을 출력한다.
"""
import argparse
import subprocess
import sys
from datetime import datetime
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
DEVLOG = REPO / "docs" / "DEVLOG.md"
sys.stdout.reconfigure(encoding="utf-8")


def git(*args, check=True, strip=True) -> str:
    p = subprocess.run(["git", *args], cwd=REPO, capture_output=True, text=True, encoding="utf-8")
    if check and p.returncode != 0:
        sys.exit(f"git {' '.join(args)} 실패:\n{p.stderr}")
    return p.stdout.strip() if strip else p.stdout


def main():
    ap = argparse.ArgumentParser()
    for k in ("title", "what", "why", "how", "learned"):
        ap.add_argument(f"--{k}", required=True)
    ap.add_argument("--no-pr", action="store_true")
    ap.add_argument("--paths", nargs="+", help="이 경로만 커밋 (기본: 변경 전체)")
    ap.add_argument("--base", default="main", help="PR 대상 브랜치 (스택 PR이면 앞 브랜치)")
    a = ap.parse_args()
    scope = ["--", *a.paths] if a.paths else []

    branch = git("branch", "--show-current")
    if branch in ("main", "master"):
        branch = f"auto/{datetime.now():%Y%m%d-%H%M%S}"
        git("checkout", "-b", branch)

    changed = git("status", "--porcelain", *scope, strip=False)  # 앞 공백이 상태 열이라 strip 금지
    files = [l[3:].strip('"') for l in changed.splitlines() if l[3:] and not l[3:].startswith("docs/DEVLOG.md")]
    if not files:
        sys.exit("커밋할 변경이 없습니다.")
    entry = (f"\n## {datetime.now():%Y-%m-%d %H:%M} — {a.title}\n"
             f"- **브랜치:** `{branch}`\n"
             f"- **무엇을:** {a.what}\n- **왜:** {a.why}\n- **어떻게:** {a.how}\n"
             f"- **배운 점:** {a.learned}\n"
             f"- **변경 파일:** {', '.join(f'`{f}`' for f in files[:15]) or '(없음)'}"
             f"{' 외 %d개' % (len(files) - 15) if len(files) > 15 else ''}\n")
    DEVLOG.parent.mkdir(exist_ok=True)
    if not DEVLOG.exists():
        DEVLOG.write_text("# DEVLOG\n\n커밋마다 무엇을·왜·어떻게 고쳤고 무엇을 배웠는지 기록합니다. "
                          "`automation/ship.py`가 자동으로 추가합니다.\n", encoding="utf-8")
    with open(DEVLOG, "a", encoding="utf-8") as fh:
        fh.write(entry)

    if a.paths:
        git("add", "-A", "--", *a.paths, str(DEVLOG.relative_to(REPO)))
    else:
        git("add", "-A")
    body = f"무엇을: {a.what}\n왜: {a.why}\n어떻게: {a.how}\n배운 점: {a.learned}"
    git("commit", "-m", a.title, "-m", body)
    git("push", "-u", "origin", branch)
    if a.no_pr:
        print(branch)
        return
    existing = subprocess.run(["gh", "pr", "view", branch, "--json", "url", "-q", ".url"], cwd=REPO,
                              capture_output=True, text=True).stdout.strip()
    if existing:
        print(existing)
        return
    pr = subprocess.run(["gh", "pr", "create", "--base", a.base, "--head", branch, "--title", a.title,
                         "--body", body.replace("\n", "\n\n") + "\n\n자세한 내용: docs/DEVLOG.md"],
                        cwd=REPO, capture_output=True, text=True, encoding="utf-8")
    if pr.returncode != 0:
        sys.exit(pr.stderr)
    print(pr.stdout.strip().splitlines()[-1])


if __name__ == "__main__":
    main()
