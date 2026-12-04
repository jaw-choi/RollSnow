"""감독관에게 보낼 일일 보고 본문(Markdown)을 만든다.

지난 24시간의 커밋, 열린 PR, 새 DEVLOG 항목, 피드백 처리 현황, 파이프라인 보고를 모은다.
메일 발송은 T3 Code 예약 작업(매일 09:30)이 이 출력을 받아 Gmail로 보낸다.
  python automation/daily_report.py
"""
import json
import os
import subprocess
import sys
from datetime import datetime, timedelta
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.stdout.reconfigure(encoding="utf-8")


def sh(*cmd) -> str:
    p = subprocess.run(cmd, cwd=REPO, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return p.stdout.strip()


def main():
    now = datetime.now()
    since = now - timedelta(days=1)
    sh("git", "fetch", "--all", "--quiet")
    commits = sh("git", "log", "--all", f"--since={since:%Y-%m-%d %H:%M}", "--no-merges",
                 "--pretty=format:- %h %s (%an, %ad, %D)", "--date=format:%m-%d %H:%M")
    prs = sh("gh", "pr", "list", "--state", "open", "--json", "number,title,url,updatedAt")
    prs = json.loads(prs) if prs else []

    devlog = (REPO / "docs" / "DEVLOG.md")
    new_entries = []
    if devlog.exists():
        for block in devlog.read_text(encoding="utf-8").split("\n## ")[1:]:
            try:
                ts = datetime.strptime(block[:16], "%Y-%m-%d %H:%M")
            except ValueError:
                continue
            if ts >= since:
                new_entries.append("### " + block.strip())

    inbox = len(list((REPO / "feedback" / "inbox").glob("*.md")))
    done = len(list((REPO / "feedback" / "done").glob("*.md")))
    pipeline = ""
    for d in (since, now):
        f = REPO / "reports" / f"{d:%Y-%m-%d}.md"
        if f.exists():
            pipeline += f.read_text(encoding="utf-8")

    out = [f"# Rolling Snow 일일 보고 — {now:%Y-%m-%d}",
           f"\n## 요약\n- 커밋 {len(commits.splitlines()) if commits else 0}개, "
           f"열린 PR {len(prs)}개, 대기 피드백 {inbox}개(누적 처리 {done}개)",
           "\n## 지난 24시간 커밋\n" + (commits or "- 없음"),
           "\n## 열린 PR (검토 필요)\n" + ("\n".join(f"- #{p['number']} {p['title']} — {p['url']}" for p in prs) or "- 없음"),
           "\n## 작업 기록 (DEVLOG)\n" + ("\n\n".join(new_entries) or "- 새 항목 없음"),
           "\n## 피드백 파이프라인\n" + (pipeline.strip() or "- 실행 기록 없음"),
           "\n## 유저 지표 (AWS)\n" + game_metrics(since)]
    print("\n".join(out))


def game_metrics(since: datetime) -> str:
    """aws/analytics의 일일 지표 Lambda가 S3에 남긴 파일을 읽는다.
    환경변수 ROLLSNOW_METRICS_BUCKET이 없거나 AWS 로그인이 안 돼 있으면 그 사실만 적는다."""
    bucket = os.environ.get("ROLLSNOW_METRICS_BUCKET")
    if not bucket:
        return "- 아직 연결 안 됨 (AWS 배포 후 ROLLSNOW_METRICS_BUCKET 설정)"
    key = f"metrics/daily/{since:%Y-%m-%d}.json"
    profile = os.environ.get("ROLLSNOW_AWS_PROFILE")
    p = subprocess.run(["aws", "s3", "cp", f"s3://{bucket}/{key}", "-"] + (["--profile", profile] if profile else []),
                       capture_output=True, text=True,
                       encoding="utf-8", errors="replace")
    if p.returncode != 0:
        return f"- 지표를 읽지 못함: {p.stderr.strip().splitlines()[-1] if p.stderr.strip() else 'unknown'}"
    doc = json.loads(p.stdout)
    m = doc["metrics"]
    lines = [f"- 날짜 {doc['date']}: DAU {m['dau']}, 판 수 {m['runs']}, 평균 플레이 {m['avg_run_seconds']}초, "
             f"평균 점수 {m['avg_score']}",
             f"- 골드 획득 {m['gold_earned']} / 소비 {m['gold_spent']}, 뽑기 {m['gacha_pulls']}회",
             "- 사망이 많은 거리 구간: " + (", ".join(f"{d['bucket']}~ ({d['count']}회)" for d in m["death_distance_top"]) or "없음")]
    lines += [f"- ⚠ {a}" for a in doc.get("alerts", [])]
    return "\n".join(lines)


if __name__ == "__main__":
    main()
