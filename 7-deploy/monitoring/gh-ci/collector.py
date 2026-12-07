# -*- coding: utf-8 -*-
# gh-ci-collector.py — GH Actions -> Prometheus (для дашборда «CI/CD Тестирование»)
import json
import os
import threading
import time
import urllib.request
from datetime import datetime, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

OWNER = os.environ.get("GH_OWNER", "Ekstrem")
REPO = os.environ.get("GH_REPO", "XDiary")
TOKEN = os.environ.get("GH_TOKEN", "")
API = f"https://api.github.com/repos/{OWNER}/{REPO}"
LAST_RUNS = {}
METRICS = []

def api_get(path):
    req = urllib.request.Request(API + path, headers={
        "Authorization": f"Bearer {TOKEN}",
        "Accept": "application/vnd.github+json",
        "User-Agent": "xdiary-ci-collector",
    })
    try:
        with urllib.request.urlopen(req, timeout=20) as r:
            return json.loads(r.read().decode("utf-8"))
    except Exception:
        return None

def kind_of(name):
    n = name.lower()
    if "front" in n or "e2e" in n or "pages" in n:
        return "front"
    if "deploy" in n or "smoke" in n:
        return "deploy"
    if "release" in n:
        return "release"
    if "guard" in n or "chat" in n or "sweep" in n or "check" in n or "lint" in n or "stats" in n or "status" in n:
        return "guards"
    if "ci-" in n or "build" in n or "test" in n:
        return "build-test"
    return "other"

def seconds_between(a, b):
    try:
        ta = datetime.fromisoformat(a.replace("Z", "+00:00"))
        tb = datetime.fromisoformat(b.replace("Z", "+00:00"))
        return max(0.0, (tb - ta).total_seconds())
    except Exception:
        return 0.0

def refresh():
    global METRICS
    runs = api_get("/actions/runs?per_page=100")
    if not runs:
        return
    lines = []
    for r in runs.get("workflow_runs", []):
        wf_path = r["path"].replace(".github/workflows/", "")
        rn = r["run_number"]
        concl = r.get("conclusion") or r.get("status", "unknown")
        branch = r.get("head_branch", "")
        kind = kind_of(wf_path)
        lines.append(f'gh_run_info{{workflow="{wf_path}",name="{r["name"]}",run_number="{rn}",conclusion="{concl}",branch="{branch}",kind="{kind}"}} 1')
        dur = seconds_between(r.get("created_at", ""), r.get("updated_at", ""))
        if dur > 0:
            lines.append(f'gh_run_duration_seconds{{workflow="{wf_path}",run_number="{rn}",conclusion="{concl}",kind="{kind}"}} {dur:.1f}')
        if concl in ("success", "failure", "cancelled"):
            prev = LAST_RUNS.setdefault(wf_path, {})
            if rn not in prev:
                prev[rn] = True
                lines.append(f'gh_run_total{{workflow="{wf_path}",result="{concl}",kind="{kind}"}} 1')
    for r in runs.get("workflow_runs", [])[:25]:
        c = r.get("conclusion")
        if not c:
            continue
        jobs = api_get(f"/actions/runs/{r['id']}/jobs?per_page=100")
        if not jobs:
            continue
        wf_path = r["path"].replace(".github/workflows/", "")
        for j in jobs.get("jobs", []):
            jc = j.get("conclusion") or "in_progress"
            jname = j.get("name", "?").replace('"', "'")
            lines.append(f'gh_job_info{{workflow="{wf_path}",job="{jname}",conclusion="{jc}",run_number="{r["run_number"]}",kind="{kind_of(wf_path)}"}} 1')
    METRICS = lines

class H(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path == "/metrics":
            body = "\n".join([
                "# TYPE gh_run_info gauge",
                "# TYPE gh_run_duration_seconds gauge",
                "# TYPE gh_run_total counter",
                "# TYPE gh_job_info gauge",
            ] + METRICS).encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/plain; version=0.0.4")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
        else:
            self.send_response(404)
            self.end_headers()

    def log_message(self, *a):
        pass

def loop():
    while True:
        time.sleep(45)
        try:
            refresh()
        except Exception as e:
            print("refresh err:", e, flush=True)

if __name__ == "__main__":
    refresh()
    threading.Thread(target=loop, daemon=True).start()
    srv = ThreadingHTTPServer(("0.0.0.0", 9117), H)
    print("gh-ci-collector :9117", flush=True)
    srv.serve_forever()