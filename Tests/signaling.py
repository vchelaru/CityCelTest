"""A stand-in for Online/signaling/citycel.php, for tests on a computer without PHP: python3 Tests/signaling.py [PORT] [FAST|steps] [origin=URL]
It speaks the same JSON on 127.0.0.1 only and prints its port as the first line. PORT 0 or none: a free one. FAST: its clock runs that many times faster.
origin=URL: pages from there may ask too, beside the game's own, as a page that CityWeb/check.mjs serves on this computer.
steps: its clock stands still, and each line on its input is seconds that it goes on by, which it answers with a line. So no test depends on how fast the computer is.
Tests/signaling_check.py holds both to the same rules, so a change goes into both files. Not signal.py: that name would hide Python's own module from every script in this folder."""
import hashlib, json, re, secrets, sys, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
sys.dont_write_bytecode = True

Protocol = 1
Pages = ["https://vchelaru.github.io"]                  # origins of the game in a browser
Body, Sdp = 16384, 4096
HostLife, SdpLife, Window = 15., 60., 60.
Rooms, Waiting, PerRoom, Addresses = 100, 3, 10, 5000
PerAddress = dict(all=600, host=30, join=40, wrong=5)
Fields = dict(host=["room", "net"], poll=["room", "secret"], answer=["room", "secret", "ticket", "answer"], leave=["room", "secret"], join=["room", "net", "offer"], wait=["room", "ticket"])
fast = 1
clock = time.monotonic
state = dict(salt=secrets.token_hex(16), rooms={}, frm={})
lock = threading.Lock()

hex_ = lambda v, n: isinstance(v, str) and re.fullmatch("[0-9a-f]{%d}" % n, v) is not None
sdp = lambda v: isinstance(v, str) and 4 <= len(v.encode()) <= Sdp and v.startswith("v=0") and re.fullmatch(r"[\x20-\x7E\r\n]+", v) is not None
sha = lambda s: hashlib.sha256(s.encode()).hexdigest()

def asked(body):
    """The request if each of its fields is as it has to be, else None."""
    try: r = json.loads(body)
    except (ValueError, RecursionError): return None
    if not isinstance(r, dict) or not isinstance(r.get("do"), str) or r["do"] not in Fields or len(r) != len(Fields[r["do"]]) + 1: return None
    for name in Fields[r["do"]]:
        v = r.get(name)
        if not (hex_(v, 64) if name == "room" else hex_(v, 32) if name in ("secret", "ticket") else type(v) is int and 0 <= v <= 65535 if name == "net" else sdp(v)): return None
    return r

def counted(counts, kind, now, most):
    """One more of this kind in this minute. False: too many."""
    c = counts.get(kind)
    if c is None or now - c[0] >= Window / fast: c = counts[kind] = [now, 0]
    if c[1] >= most: return False
    c[1] += 1
    return True

def sweep(now):
    for name, room in list(state["rooms"].items()):
        if now - room["seen"] > HostLife / fast: del state["rooms"][name]; continue
        for key, w in list(room["waiting"].items()):
            if now - w["made"] > SdpLife / fast: del room["waiting"][key]
    for who, counts in list(state["frm"].items()):
        for kind, c in list(counts.items()):
            if now - c[0] >= Window / fast: del counts[kind]
        if not counts: del state["frm"][who]

def act(r, address, now):
    sweep(now)
    who = sha(state["salt"] + "|" + address)[:24]
    if who not in state["frm"] and len(state["frm"]) >= Addresses: return dict(error="slow")
    mine = state["frm"].setdefault(who, {})
    if not counted(mine, "all", now, PerAddress["all"]): return dict(error="slow")
    name, do = r["room"], r["do"]
    room = state["rooms"].get(name)
    hosts = room is not None and "secret" in r and secrets.compare_digest(room["secret"], sha(r["secret"]))
    if do == "host":
        if not counted(mine, "host", now, PerAddress["host"]): return dict(error="slow")
        if room is None and len(state["rooms"]) >= Rooms: return dict(error="slow")
        secret = secrets.token_hex(16)
        state["rooms"][name] = dict(net=r["net"], secret=sha(secret), seen=now, joins={}, waiting={})
        return dict(secret=secret)
    if do in ("poll", "answer", "leave"):
        if not hosts: return dict(error="none")
        room["seen"] = now
        if do == "poll": return dict(offers=[dict(ticket=w["ticket"], offer=w["offer"]) for w in room["waiting"].values() if w["answer"] is None])
        if do == "leave": del state["rooms"][name]; return {}
        w = room["waiting"].get(sha(r["ticket"]))
        if w is None: return dict(error="silent")
        w["answer"] = r["answer"]
        return {}
    if do == "join":
        if "wrong" in mine and mine["wrong"][1] >= PerAddress["wrong"]: return dict(error="slow")
        if not counted(mine, "join", now, PerAddress["join"]): return dict(error="slow")
        if room is None:
            counted(mine, "wrong", now, PerAddress["wrong"])
            return dict(error="none")
        if room["net"] != r["net"]: return dict(error="version")
        if not counted(room["joins"], "all", now, PerRoom): return dict(error="slow")
        if sum(w["answer"] is None for w in room["waiting"].values()) >= Waiting or len(room["waiting"]) >= Waiting * 4: return dict(error="full")
        ticket = secrets.token_hex(16)
        room["waiting"][sha(ticket)] = dict(ticket=ticket, made=now, offer=r["offer"], answer=None)
        return dict(ticket=ticket)
    w = room["waiting"].get(sha(r["ticket"])) if room else None
    return dict(error="silent") if w is None else dict(answer=w["answer"])

class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    wbufsize = 65536                                    # one packet for an answer. In two, the second waits 40 ms for the other end
    def log_message(self, *a): pass

    def send(self, status, kind, body):
        self.send_response(status)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Vary", "Origin")
        page = self.headers.get("Origin") in Pages
        if page: self.send_header("Access-Control-Allow-Origin", self.headers["Origin"])
        if page and self.command == "OPTIONS":
            self.send_header("Access-Control-Allow-Methods", "POST")
            self.send_header("Access-Control-Allow-Headers", "Content-Type")
            self.send_header("Access-Control-Max-Age", "7200")
        if status != 204:
            self.send_header("Content-Type", kind)
            self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path.split("?")[0].endswith("citycel.php"): self.send(200, "text/plain; charset=utf-8", b"citycel signaling %d\n" % Protocol)
        else: self.send(404, "text/plain", b"")

    def do_OPTIONS(self): self.send(204 if self.path.split("?")[0].endswith("citycel.php") else 404, "text/plain", b"")

    def do_PUT(self): self.send(405, "text/plain", b"")
    do_DELETE = do_PATCH = do_PUT

    def do_POST(self):
        try: length = int(self.headers.get("Content-Length", "0"))
        except ValueError: length = -1
        if not self.path.split("?")[0].endswith("citycel.php"): length = -1
        if length < 0:
            self.close_connection = True
            return self.send(404, "text/plain", b"")
        if length > Body:
            self.close_connection = True                    # what it sent is not read
            return self.send(200, "application/json", b'{"ok":false,"error":"bad"}')
        r = asked(self.rfile.read(length))
        if r is None: says = dict(error="bad")
        else:
            with lock: says = act(r, self.client_address[0], clock())
        self.send(200, "application/json", json.dumps(dict(ok=False, **says) if "error" in says else dict(ok=True, **says)).encode())

if __name__ == "__main__":
    Pages += [a[len("origin="):] for a in sys.argv if a.startswith("origin=")]
    sys.argv = [a for a in sys.argv if not a.startswith("origin=")]
    if sys.argv[2:] == ["steps"]:
        now = 0.
        clock = lambda: now
        def steps():
            global now
            for line in sys.stdin:
                now += float(line)
                print("now", now, flush=True)
        threading.Thread(target=steps, daemon=True).start()
    elif len(sys.argv) > 2: fast = float(sys.argv[2])
    ThreadingHTTPServer.request_queue_size = 64
    server = ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1]) if len(sys.argv) > 1 else 0), Handler)
    server.daemon_threads = True
    print(server.server_address[1], flush=True)
    try: server.serve_forever()
    except KeyboardInterrupt: pass
