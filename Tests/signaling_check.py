"""Holds a signaling file to its rules, Online/signaling/citycel.php or its stand-in Tests/signaling.py: python3 Tests/signaling_check.py URL [--fast N]
URL: of citycel.php, as uploaded. It plays hosts and joiners there with made-up rooms, closes them again, and prints no secret.
Afterwards joins from this computer are refused for a minute, because it has tried the limit of wrong codes.
--fast N: the file's clock runs N times faster (php -S with CITYCEL_SIGNAL_TEST=N, see .github/workflows/signaling.yml). Then it also checks what runs out and the limits that need a new minute.
--standin: starts Tests/signaling.py itself, checks that, and stops it. About 40 s."""
import hashlib, json, os, re, secrets, subprocess, sys, threading, time, urllib.error, urllib.parse, urllib.request
sys.dont_write_bytecode = True

HostLife, SdpLife, Window = 15., 60., 60.
Waiting, PerRoom, Sdp, Body = 3, 10, 4096, 16384
PerAddress = dict(all=600, host=30, join=40, wrong=5)
Net = 14
Offer = "v=0\r\no=rtc 1 0 IN IP4 127.0.0.1\r\ns=-\r\nt=0 0\r\na=ice-ufrag:Vo//\r\na=ice-pwd:E6BcUI++FUGrDk5sBTCrBp\r\na=candidate:1 1 UDP 2114977791 192.0.2.1 63442 typ host\r\n"
Answer = Offer.replace("63442", "63443")

args = sys.argv[1:]
standin = None
if args[:1] == ["--standin"]:
    standin = subprocess.Popen([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "signaling.py"), "0", "10"], stdout=subprocess.PIPE, text=True)
    args = [f"http://127.0.0.1:{int(standin.stdout.readline())}/citycel.php", "--fast", "10"]
if not args or not re.match(r"https?://", args[0]): sys.exit(__doc__)
url = args[0]
fast = float(args[args.index("--fast") + 1]) if "--fast" in args else 0
clock = fast or 1
opened, counts, failed, done = {}, dict(all=0, host=0, join=0, wrong=0), [], 0
tally = threading.Lock()
opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))       # straight there: asking Windows for a proxy takes longer than the request

Page = "https://vchelaru.github.io"

def allowed(headers):
    """What an answer allows pages of other origins, by the names of its headers."""
    return {h.lower()[len("access-control-"):]: v for h, v in headers.items() if h.lower().startswith("access-control-")}

def fetch(method="GET", body=None, to=None, more={}):
    request = urllib.request.Request(to or url, data=body, method=method, headers={"User-Agent": "CityCelTest-check", **({"Content-Type": "application/json"} if body is not None else {}), **more})
    try:
        with opener.open(request, timeout=20) as answer: return answer.status, answer.headers, answer.read()
    except urllib.error.HTTPError as e: return e.code, e.headers, e.read()

def post(says):
    """The answer to a request as a dict. says: a dict, or the bytes of a body."""
    status, headers, body = fetch("POST", says if isinstance(says, bytes) else json.dumps(says).encode())
    try: r = json.loads(body)
    except ValueError: r = None
    if status != 200 or not isinstance(r, dict) or not isinstance(r.get("ok"), bool): return dict(ok=False, error=f"no answer of the file: HTTP {status}")
    if r.get("error") != "bad":
        with tally:
            counts["all"] += 1
            if isinstance(says, dict) and says.get("do") in counts: counts[says["do"]] += 1
            if isinstance(says, dict) and says.get("do") == "join" and r.get("error") == "none": counts["wrong"] += 1
    if headers.get("Set-Cookie") or any(h.lower().startswith("access-control") for h in headers.keys()) or "no-store" not in (headers.get("Cache-Control") or ""): r["headers"] = "wrong"
    return r

def shown(r):
    """Without what only one side may know."""
    if not isinstance(r, dict): return repr(r)
    return json.dumps({k: "..." if k in ("secret", "ticket", "offers", "answer") and v else v for k, v in r.items()})

def check(what, fine, got=None):
    global done
    done += 1
    if not fine:
        failed.append(what)
        print(f"WRONG  {what}" + (f": it answered {shown(got)}" if got is not None else ""), flush=True)

def good(what, r, *keys):
    """ok, with these fields and no others: nothing else leaves the file, above all no address."""
    check(what, r.get("ok") is True and sorted(r) == sorted(["ok", *keys]), r)
    return r

def refused(what, r, error):
    check(f"{what} is refused with '{error}'", r == dict(ok=False, error=error), r)

def room(): return hashlib.sha256(secrets.token_bytes(16)).hexdigest()

def host(name, net=Net):
    r = post(dict(do="host", room=name, net=net))
    if r.get("ok"): opened[name] = r.get("secret")
    return r

def join(name, net=Net, offer=Offer): return post(dict(do="join", room=name, net=net, offer=offer))
def poll(name): return post(dict(do="poll", room=name, secret=opened[name]))
def wait(name, ticket): return post(dict(do="wait", room=name, ticket=ticket))

def fresh():
    """A new minute for every count of this computer."""
    time.sleep(Window / clock + .3)
    for k in counts: counts[k] = 0

def together(calls):
    """All at the same moment. Their answers."""
    answers, gate = [None] * len(calls), threading.Barrier(len(calls))
    def run(i):
        gate.wait()
        answers[i] = calls[i]()
    threads = [threading.Thread(target=run, args=(i,)) for i in range(len(calls))]
    for t in threads: t.start()
    for t in threads: t.join()
    return answers

def run():
    junk, began = secrets.token_hex(16), time.monotonic()

    # it is there, and says so to a browser
    status, headers, body = fetch()
    check("GET answers one line that names the protocol", status == 200 and re.fullmatch(rb"citycel signaling \d+\n?", body) is not None)
    check("GET: no-store, no cookie, no CORS", "no-store" in (headers.get("Cache-Control") or "") and not headers.get("Set-Cookie") and not any(h.lower().startswith("access-control") for h in headers.keys()))
    check("PUT is not allowed", fetch("PUT", b"{}")[0] == 405)

    # the game's own page may ask from a browser, and no other
    asks = {"Access-Control-Request-Method": "POST", "Access-Control-Request-Headers": "content-type"}
    status, headers, body = fetch("OPTIONS", more=dict(asks, Origin=Page))
    may = allowed(headers)
    check("the game's page may POST JSON, for two hours, and nothing else is allowed", status == 204 and body == b"" and {k: v.lower() for k, v in may.items()} == {"allow-origin": Page, "allow-methods": "post", "allow-headers": "content-type", "max-age": "7200"}, may)
    nothing = json.dumps(dict(do="list")).encode()
    status, headers, body = fetch("POST", nothing, more=dict(Origin=Page))
    check("and read the answer, without cookies", status == 200 and json.loads(body) == dict(ok=False, error="bad") and allowed(headers) == {"allow-origin": Page} and "origin" in (headers.get("Vary") or "").lower(), allowed(headers))
    for other in ("https://example.com", Page + ".example.com", "http" + Page[5:], Page + ":8443", "null"):
        check(f"a page of {other} is allowed nothing", not allowed(fetch("OPTIONS", more=dict(asks, Origin=other))[1]) and not allowed(fetch("POST", nothing, more=dict(Origin=other))[1]))
    status, headers, _ = fetch("OPTIONS")
    check("OPTIONS without an origin allows nothing", status == 204 and not allowed(headers))

    # the way of a game
    a = room()
    secret = good("host", host(a), "secret").get("secret")
    check("the secret is 32 hex digits", isinstance(secret, str) and re.fullmatch("[0-9a-f]{32}", secret) is not None)
    check("poll: no offers yet", good("poll", poll(a), "offers").get("offers") == [])
    ticket = good("join", join(a), "ticket").get("ticket")
    check("the ticket is 32 hex digits, and not the secret", isinstance(ticket, str) and re.fullmatch("[0-9a-f]{32}", ticket) is not None and ticket != secret)
    check("wait: no answer yet", good("wait", wait(a, ticket), "answer").get("answer", 0) is None)
    check("poll gives the offer with its ticket, and again the next time", all(poll(a).get("offers") == [dict(ticket=ticket, offer=Offer)] for _ in range(2)))
    good("answer", post(dict(do="answer", room=a, secret=secret, ticket=ticket, answer=Answer)))
    check("wait gives the answer, also a second time", all(wait(a, ticket).get("answer") == Answer for _ in range(2)))
    check("an answered offer is not given again", poll(a).get("offers") == [])
    check("no answer has a cookie or a CORS header, each says no-store", "headers" not in poll(a))

    # what is wrong
    refused("a join with a code that nobody hosts", join(room()), "none")
    refused("a join with another version", join(a, Net + 1), "version")
    refused("a poll with a wrong secret", post(dict(do="poll", room=a, secret=junk)), "none")
    refused("an answer with a wrong secret", post(dict(do="answer", room=a, secret=junk, ticket=ticket, answer=Answer)), "none")
    refused("a leave with a wrong secret", post(dict(do="leave", room=a, secret=junk)), "none")
    refused("a wait with a wrong ticket", wait(a, junk), "silent")
    refused("an answer to a ticket that is not there", post(dict(do="answer", room=a, secret=secret, ticket=junk, answer=Answer)), "silent")
    refused("a wait in a room that is not there", wait(room(), ticket), "silent")
    bad = {
        "no JSON": b"do=host", "a list": b"[1]", "a text": b'"host"', "nothing": b"", "too deep": b'{"do":"host","room":{"a":{"b":{"c":1}}},"net":1}',
        "an unknown request": dict(do="list"), "no request": dict(room=a, net=Net), "a request that is no text": dict(do=1, room=a, net=Net),
        "a room too short": dict(do="host", room=a[:-1], net=Net), "a room too long": dict(do="host", room=a + "0", net=Net), "a room in capitals": dict(do="host", room=a.upper()[:63] + "A", net=Net),
        "a room with a path": dict(do="host", room="../" + a[3:], net=Net), "a room that is a number": dict(do="host", room=1, net=Net), "a room that is a list": dict(do="host", room=[a], net=Net),
        "a version as text": dict(do="host", room=a, net="14"), "a version below 0": dict(do="host", room=a, net=-1), "a version above 65535": dict(do="host", room=a, net=65536),
        "a version with a point": b'{"do":"host","room":"' + a.encode() + b'","net":14.5}', "a field too many": dict(do="host", room=a, net=Net, list=True), "a field too few": dict(do="host", room=a),
        "a secret too short": dict(do="poll", room=a, secret=junk[:-1]), "a ticket with other letters": dict(do="wait", room=a, ticket="g" * 32),
        "an offer that is too long": dict(do="join", room=a, net=Net, offer=Offer + "a=x\r\n" * 800), "an offer with a zero byte": dict(do="join", room=a, net=Net, offer=Offer + "\0"),
        "an offer with other than ASCII": dict(do="join", room=a, net=Net, offer=Offer + "a=\u00e9\r\n"), "an offer that is no SDP": dict(do="join", room=a, net=Net, offer="hello"),
        "an empty offer": dict(do="join", room=a, net=Net, offer=""), "an answer that is a number": dict(do="answer", room=a, secret=secret, ticket=ticket, answer=5),
        "a body above 16 KB": b'{"do":"host","room":"' + a.encode() + b'","net":14' + b" " * Body + b"}",
    }
    for what, says in bad.items(): refused(what, post(says), "bad")
    longest = Offer + "a=" + "x" * (Sdp - len(Offer) - 4) + "\r\n"
    b = room()
    host(b)
    check(f"an offer of {Sdp} bytes is taken, and comes back whole", join(b, offer=longest).get("ok") is True and [o.get("offer") for o in poll(b).get("offers", [])] == [longest])

    # a room is taken over, and closed
    old = opened[a]
    check("a second host of the same code gets another secret", good("host again", host(a), "secret").get("secret") not in (None, old))
    refused("the secret of before", post(dict(do="poll", room=a, secret=old)), "none")
    good("leave", post(dict(do="leave", room=a, secret=opened[a])))
    refused("a poll after the leave", post(dict(do="poll", room=a, secret=opened.pop(a))), "none")
    refused("a join after the leave", join(a), "none")

    # no more than three wait for one host
    c = room()
    host(c)
    tickets = [join(c).get("ticket") for _ in range(Waiting)]
    check(f"{Waiting} joiners wait for one host", all(tickets) and len(set(tickets)) == Waiting)
    refused("one more", join(c), "full")
    post(dict(do="answer", room=c, secret=opened[c], ticket=tickets[0], answer=Answer))
    good("a join after one of them was answered", join(c), "ticket")

    # two at once lose nothing
    rooms = [room() for _ in range(8)]
    check("8 hosts at the same moment all get a secret", all(r.get("ok") for r in together([lambda n=n: host(n) for n in rooms])))
    check("and each of their rooms is there", all(poll(n).get("ok") for n in rooms))
    d = rooms[0]
    joined = together([lambda: join(d)] * Waiting)
    check(f"{Waiting} joins at the same moment all arrive at the host", all(r.get("ok") for r in joined) and sorted(o["ticket"] for o in poll(d).get("offers", [])) == sorted(r.get("ticket") for r in joined))
    mixed = together([lambda n=n: poll(n) for n in rooms[1:5]] + [lambda n=n: join(n) for n in rooms[5:]])
    check("polls and joins at the same moment", all(r.get("ok") for r in mixed) and all(len(poll(n).get("offers", [])) == 1 for n in rooms[5:]))

    # what the file keeps can't be read
    status, _, body = fetch(to=urllib.parse.urljoin(url, "citycel-state.php"))
    check("citycel-state.php shows nothing", status in (403, 404) or status == 200 and body.strip() == b"")

    if fast:
        e = room()
        host(e)
        time.sleep(HostLife / clock * .6)
        check("a room is there while its host polls", poll(e).get("ok") is True)
        time.sleep(HostLife / clock * .6)
        check("also longer than 15 s after it was opened", poll(e).get("ok") is True)
        ticket = join(e).get("ticket")
        until = time.monotonic() + SdpLife / clock * .5
        while time.monotonic() < until: poll(e), time.sleep(HostLife / clock * .3)
        check("an offer is there after half a minute", wait(e, ticket).get("ok") is True and len(poll(e).get("offers", [])) == 1)
        until = time.monotonic() + SdpLife / clock * .65
        while time.monotonic() < until: poll(e), time.sleep(HostLife / clock * .3)
        refused("a wait after more than 60 s", wait(e, ticket), "silent")
        check("and the host no longer gets that offer", poll(e).get("offers") == [])
        time.sleep(HostLife / clock * 1.3)
        refused("a poll after more than 15 s of silence", poll(e), "none")
        opened.pop(e)

    else:
        e = room()
        host(e)
        time.sleep(2)
        check("the clock is the real one: a room is there after 2 s without a poll", poll(e).get("ok") is True)

    # limits. From here on this computer is refused more and more
    f = room()
    host(f)
    answers = [join(f).get("error") for _ in range(PerRoom + 1)]
    check(f"{PerRoom} joins a minute to one code, then 'slow'", answers == [None] * Waiting + ["full"] * (PerRoom - Waiting) + ["slow"], answers)
    if fast: fresh()
    left = PerAddress["wrong"] - counts["wrong"]                    # without --fast the wrong codes from above are of the same minute
    answers = [join(room()).get("error") for _ in range(left + 1)]
    check(f"{PerAddress['wrong']} wrong codes a minute from one address, then 'slow'", (fast or time.monotonic() - began < Window) and answers == ["none"] * left + ["slow"], answers)
    refused("the right code after too many wrong ones", join(b), "slow")
    if not fast: return

    fresh()
    g = room()
    host(g)
    good("a join a minute after too many wrong codes", join(g), "ticket")
    answers = [join(g, Net + 1).get("error") for _ in range(PerAddress["join"] - counts["join"] + 1)]
    check(f"{PerAddress['join']} joins a minute from one address, then 'slow'", answers == ["version"] * (len(answers) - 1) + ["slow"], answers)
    fresh()
    answers = [host(g).get("error") for _ in range(PerAddress["host"] + 1)]
    check(f"{PerAddress['host']} hosts a minute from one address, then 'slow'", answers == [None] * PerAddress["host"] + ["slow"], answers)
    fresh()
    began, eights = time.monotonic(), PerAddress["all"] // 8 - 1
    answers = [x.get("error") for _ in range(eights) for x in together([lambda: wait(g, junk)] * 8)] + [wait(g, junk).get("error") for _ in range(PerAddress["all"] + 1 - eights * 8)]
    if time.monotonic() - began > Window / clock * .9: check(f"this computer is too slow to try {PerAddress["all"]} requests in {Window / clock:.0f} s: it took {time.monotonic() - began:.1f}", False)
    else: check(f"{PerAddress['all']} requests a minute from one address, then 'slow'", answers == ["silent"] * PerAddress["all"] + ["slow"], [x for x in answers if x != "silent"])

try:
    run()
finally:
    try:
        for name, secret in list(opened.items()): post(dict(do="leave", room=name, secret=secret))
    finally:
        if standin: standin.kill()
print(f"{done - len(failed)} of {done} checks are fine at {urllib.parse.urlsplit(url).netloc}" + ("" if fast else ". Not tried without --fast: what runs out after 15 and 60 s, and the limits of hosts, joins and requests per address. Joins from here are refused for the next minute"))
sys.exit(1 if failed else 0)
