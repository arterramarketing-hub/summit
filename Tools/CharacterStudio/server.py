#!/usr/bin/env python3
"""Vertigo character studio: serves the page, the exported characters and (from their git-ignored folder) the photos,
and keeps what is asked for in feedback/. Only this computer can open it. usage: server.py [port] [photo folder]"""
import base64, json, os, re, sys, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))
DATA, FB = os.path.join(HERE, "data"), os.path.join(HERE, "feedback")
PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8765
PHOTOS = sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "..", "..", "References", "Characters")
WHO = {"val": "Valentino", "breanna": "Breanna", "paul": "Paul", "alyssa": "Alyssa", "nicholas": "Nicholas"}
TYPES = {".html": "text/html; charset=utf-8", ".js": "text/javascript", ".css": "text/css", ".json": "application/json", ".png": "image/png",
         ".jpeg": "image/jpeg", ".jpg": "image/jpeg", ".webp": "image/webp", ".bin": "application/octet-stream"}
HOSTS = {"localhost:%d" % PORT, "127.0.0.1:%d" % PORT}
os.makedirs(FB, exist_ok=True)


def photos(who):
    d = os.path.join(PHOTOS, WHO.get(who, "-"))
    return sorted(os.path.join(d, f) for f in os.listdir(d) if os.path.splitext(f)[1].lower() in TYPES) if os.path.isdir(d) else []


def load(name, default):
    try:
        with open(os.path.join(FB, name)) as f:
            return json.load(f)
    except (OSError, ValueError):
        return default


def write(path, data):
    with open(path + ".tmp", "wb") as f:
        f.write(data)
    os.replace(path + ".tmp", path)


class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass

    def out(self, code, body, kind="application/json"):
        if not isinstance(body, bytes): body = json.dumps(body).encode()
        self.send_response(code)
        for k, v in (("Content-Type", kind), ("Content-Length", str(len(body))), ("Cache-Control", "no-store"), ("X-Content-Type-Options", "nosniff")):
            self.send_header(k, v)
        self.end_headers(); self.wfile.write(body)

    def file(self, path):
        if not os.path.isfile(path): return self.out(404, {"error": "missing"})
        with open(path, "rb") as f: self.out(200, f.read(), TYPES.get(os.path.splitext(path)[1].lower(), "application/octet-stream"))

    def do_GET(self):
        if self.headers.get("Host") not in HOSTS: return self.out(403, {"error": "this computer only"})
        p = self.path.split("?")[0]
        if p == "/": return self.file(os.path.join(HERE, "studio.html"))
        if p in ("/studio.js", "/studio.css"): return self.file(HERE + p)
        if p == "/state": return self.out(200, load("current.json", {}))
        if p == "/status":
            v = {f[:-5]: int(os.path.getmtime(os.path.join(DATA, f))) for f in os.listdir(DATA) if f.endswith(".json")} if os.path.isdir(DATA) else {}
            return self.out(200, {"reply": load("reply.json", None), "models": v})
        m = re.match(r"^/data/([A-Za-z0-9]+\.(?:json|bin|png))$", p)
        if m: return self.file(os.path.join(DATA, m.group(1)))
        m = re.match(r"^/photos/([a-z]+)$", p)
        if m: return self.out(200, len(photos(m.group(1))))
        m = re.match(r"^/photos/([a-z]+)/(\d+)$", p)
        if m:
            ph = photos(m.group(1)); i = int(m.group(2))
            return self.file(ph[i]) if i < len(ph) else self.out(404, {})
        self.out(404, {"error": "missing"})

    def do_POST(self):
        o = self.headers.get("Origin", "")
        if self.headers.get("Host") not in HOSTS or o.replace("http://", "") not in HOSTS or "json" not in self.headers.get("Content-Type", ""):
            return self.out(403, {"error": "this computer only"})
        n = int(self.headers.get("Content-Length", 0))
        if n > 40_000_000: return self.out(413, {})
        try: d = json.loads(self.rfile.read(n))
        except ValueError: return self.out(400, {})
        if self.path == "/state":
            write(os.path.join(FB, "current.json"), json.dumps(d, indent=1).encode()); return self.out(200, {"ok": True})
        if self.path == "/send":
            t = time.strftime("%Y%m%d-%H%M%S"); dest = os.path.join(FB, t); os.makedirs(dest, exist_ok=True)
            for k, v in (d.pop("pictures", None) or {}).items():
                if re.match(r"^[a-z_]+$", k) and v.startswith("data:image/png;base64,"):
                    write(os.path.join(dest, k + ".png"), base64.b64decode(v.split(",", 1)[1]))
            write(os.path.join(dest, "feedback.json"), json.dumps(d, indent=1).encode())
            write(os.path.join(dest, "summary.txt"), "\n".join(d.get("summary", [])).encode())
            write(os.path.join(FB, "SENT"), t.encode()); return self.out(200, {"ok": True, "id": t})
        self.out(404, {})


if __name__ == "__main__":
    print("Character studio on http://localhost:%d" % PORT, flush=True)
    ThreadingHTTPServer(("127.0.0.1", PORT), H).serve_forever()
