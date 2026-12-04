"""Unity 프로젝트에서 어떤 씬/프리팹/에셋에서도 GUID로 참조되지 않는 파일을 찾는다.
주의: Resources.Load, Addressables, 문자열 경로로 불리는 파일은 잡지 못하므로 삭제 전 반드시 확인.
  python automation/find_unused_assets.py "Rolling Snow" > docs/ai-ops/unused_assets.txt
"""
import sys
sys.stdout.reconfigure(encoding="utf-8")
import os, re, collections
root = sys.argv[1]; A = os.path.join(root, "Assets")
SKIP = ("Firebase","GoogleMobileAds","ExternalDependencyManager","GeneratedLocalRepo","Plugins","TextMesh Pro","TheBackend","Editor Default Resources","Resources","StreamingAssets","Editor","Settings")
YAML = {".unity",".prefab",".asset",".mat",".controller",".anim",".overrideController",".spriteatlas",".spriteatlasv2",".inputactions",".mixer",".playable",".physicsMaterial2D",".shadergraph",".uss",".uxml",".tss"}
guid_of = {}; refs = collections.Counter()
gre = re.compile(r"guid: ?([0-9a-f]{32})")
for dp, dn, fn in os.walk(A):
    for f in fn:
        p = os.path.join(dp, f)
        if f.endswith(".meta"):
            with open(p, encoding="utf-8", errors="ignore") as fh:
                m = re.search(r"^guid: ([0-9a-f]{32})", fh.read(), re.M)
            if m: guid_of[p[:-5]] = m.group(1)
        elif os.path.splitext(f)[1] in YAML:
            with open(p, encoding="utf-8", errors="ignore") as fh:
                for g in gre.findall(fh.read()): refs[g] += 1
for ps in ("ProjectSettings",):
    for dp, dn, fn in os.walk(os.path.join(root, ps)):
        for f in fn:
            with open(os.path.join(dp,f), encoding="utf-8", errors="ignore") as fh:
                for g in gre.findall(fh.read()): refs[g] += 1
# scripts: referenced by guid in yaml OR by type name in other .cs
cs_text = {}
for p in guid_of:
    if p.endswith(".cs"):
        with open(p, encoding="utf-8", errors="ignore") as fh: cs_text[p] = fh.read()
out = collections.defaultdict(list); total = collections.Counter()
for p, g in guid_of.items():
    if os.path.isdir(p): continue
    rel = os.path.relpath(p, A).replace("\\","/")
    if rel.split("/")[0] in SKIP or "/Editor/" in "/"+rel: continue
    ext = os.path.splitext(p)[1].lower()
    if ext in (".unity",): continue
    if refs[g]: continue
    if ext == ".cs":
        # 파일명과 클래스명이 다를 수 있으므로 파일 안에 선언된 타입 이름도 모두 확인
        names = {os.path.splitext(os.path.basename(p))[0]}
        names |= set(re.findall(r"\b(?:class|struct|enum|interface)\s+(\w+)", cs_text[p]))
        if any(re.search(r"\b%s\b" % re.escape(n), t) for n in names for q, t in cs_text.items() if q != p): continue
    sz = os.path.getsize(p)
    out[rel.split("/")[0]].append((sz, rel)); total[rel.split("/")[0]] += sz
for k in sorted(out, key=lambda k: -total[k]):
    print(f"## {k}: {len(out[k])} files, {total[k]/1048576:.2f} MB")
    for sz, rel in sorted(out[k], reverse=True): print(f"  {sz/1024:8.1f} KB  {rel}")
