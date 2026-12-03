"""Diagnose horizontal overflow at a phone-sized viewport via CDP."""

from __future__ import annotations

import json
import subprocess
import tempfile
import time
import urllib.request
from pathlib import Path

import websocket

CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
URL = "http://localhost:5171/"
PORT = 9333

profile = tempfile.mkdtemp(prefix="cdp-")
proc = subprocess.Popen([
    CHROME,
    "--headless=new",
    "--disable-gpu",
    "--no-first-run",
    "--hide-scrollbars",
    f"--remote-debugging-port={PORT}",
    f"--user-data-dir={profile}",
    "--window-size=390,844",
    "about:blank",
], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

try:
    for _ in range(60):
        try:
            with urllib.request.urlopen(f"http://127.0.0.1:{PORT}/json/list", timeout=1) as resp:
                targets = json.load(resp)
            page = next(t for t in targets if t["type"] == "page")
            break
        except Exception:
            time.sleep(0.25)
    else:
        raise SystemExit("no CDP target")

    ws = websocket.create_connection(page["webSocketDebuggerUrl"], timeout=10)
    counter = 0

    def call(method, params=None):
        global counter
        counter += 1
        ws.send(json.dumps({"id": counter, "method": method, "params": params or {}}))
        while True:
            message = json.loads(ws.recv())
            if message.get("id") == counter:
                return message.get("result", {})

    call("Page.enable")
    call("Runtime.enable")
    call("Emulation.setDeviceMetricsOverride", {
        "width": 390,
        "height": 844,
        "deviceScaleFactor": 1,
        "mobile": True,
    })
    call("Page.navigate", {"url": URL})
    time.sleep(2.5)

    expression = """
    (() => {
      const vw = document.documentElement.clientWidth;
      const all = [...document.querySelectorAll('body *')].map(e => {
        const r = e.getBoundingClientRect();
        return { tag: e.tagName, cls: String(e.className).slice(0, 60), left: Math.round(r.left), right: Math.round(r.right), width: Math.round(r.width) };
      }).filter(x => x.right > vw + 1 || x.left < -1).sort((a, b) => b.right - a.right).slice(0, 20);
      return { innerWidth: window.innerWidth, clientWidth: vw, scrollWidth: document.documentElement.scrollWidth, bodyScroll: document.body.scrollWidth, offenders: all };
    })()
    """
    result = call("Runtime.evaluate", {"expression": expression, "returnByValue": True})
    print(json.dumps(result["result"]["value"], ensure_ascii=False, indent=2))
finally:
    proc.terminate()
    try:
        proc.wait(5)
    except Exception:
        proc.kill()
    import shutil
    shutil.rmtree(profile, ignore_errors=True)
