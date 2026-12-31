#!/usr/bin/env python3
"""A UDP relay on the loopback that delays, jitters and drops packets both ways (M1.5 lossy run, Tools/net-test.sh).

Netcode's own network simulator needs the Multiplayer Tools package (not in the project), so the bad network sits
between the processes instead: clients dial --listen, the relay forwards to --target, each client through its own
upstream socket. It binds 127.0.0.1 only and never talks to anything else. Seeded, so a run can be repeated.

    Tools/net-proxy.py --listen 47791 --target 47790 --delay-ms 80 --jitter-ms 20 --loss 0.05 --stats out.txt
Ends on SIGTERM/SIGINT and writes what it forwarded and dropped to --stats.
"""
import argparse, heapq, random, select, signal, socket, sys, time

LOOPBACK = "127.0.0.1"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--listen", type=int, required=True)
    ap.add_argument("--target", type=int, required=True)
    ap.add_argument("--delay-ms", type=float, default=80.0, help="one-way delay, each direction")
    ap.add_argument("--jitter-ms", type=float, default=20.0, help="uniform +- around the delay")
    ap.add_argument("--loss", type=float, default=0.05, help="fraction of packets dropped, each direction")
    ap.add_argument("--fifo", action="store_true", help="never reorder: a packet leaves no earlier than the one before it "
                    "(same client, same direction), so jitter only varies the delay")
    ap.add_argument("--reorder", type=float, default=0.0, help="fraction of packets held back by --reorder-ms, so later "
                    "ones overtake them (reordering without jitter)")
    ap.add_argument("--reorder-ms", type=float, default=30.0)
    ap.add_argument("--seed", type=int, default=1507)
    ap.add_argument("--drop-first", default="", help="drop the first host-to-client packet whose bytes contain this text "
                    "(a test of one lost reliable message, e.g. the version refusal), whatever the loss setting")
    ap.add_argument("--stats", default="")
    ap.add_argument("--trace", default="", help="write every Unity Transport control packet (connection request and "
                    "accept, disconnect, MTU) with its direction, client port, token and fate; data and heartbeats are counted only")
    a = ap.parse_args()
    rng = random.Random(a.seed)

    front = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    front.bind((LOOPBACK, a.listen))
    front.setblocking(False)
    upstream = {}       # client address -> socket towards the target
    owner = {}          # upstream socket -> client address
    queue = []          # (due, n, socket, payload, address)
    n = 0
    stats = {"up_in": 0, "up_drop": 0, "down_in": 0, "down_drop": 0, "clients": 0, "held": 0}
    last_due = {}       # (socket, address) -> when the previous packet on that path leaves (--fifo)
    running = [True]
    t_start = time.monotonic()
    trace = open(a.trace, "w") if a.trace else None
    if trace:
        trace.write(f"# relay started {time.strftime('%H:%M:%S', time.gmtime())} UTC; times below are seconds since then\n")
    HS = {1: "ConnectionRequest", 2: "ConnectionAccept"}
    MT = {1: "Data", 2: "Disconnect", 3: "Heartbeat", 4: "MtuCheck", 5: "MtuAck"}

    def describe(data):
        """Unity Transport 2.x simple-connection framing: handshake = 'UTP' + version byte, type byte, 8-byte token;
        any other packet = type byte, 8-byte token, payload."""
        if len(data) >= 13 and data[0:3] == b"UTP":
            return HS.get(data[4], f"handshake?{data[4]}"), data[5:13].hex()
        if len(data) >= 9:
            return MT.get(data[0], f"type?{data[0]}"), data[1:9].hex()
        return "short", ""

    def note(key, data, client, fate):
        if not trace:
            return
        kind, token = describe(data)
        if kind in ("Data", "Heartbeat"):
            return
        trace.write(f"{time.monotonic() - t_start:9.3f} {'c->h' if key == 'up' else 'h->c'} client {client[1]} {kind} {token} {fate}\n")
        trace.flush()

    def stop(*_):
        running[0] = False
    signal.signal(signal.SIGTERM, stop)
    signal.signal(signal.SIGINT, stop)

    dropped_first = [False]
    def schedule(sock, data, addr, key, client):
        nonlocal n
        stats[key + "_in"] += 1
        # Netcode writes strings as UTF-16 unless told otherwise: match either encoding.
        if a.drop_first and key != "up" and not dropped_first[0] and \
                (a.drop_first.encode() in data or a.drop_first.encode("utf-16-le") in data):
            dropped_first[0] = True
            stats[key + "_drop"] += 1
            if trace:
                trace.write(f"{time.monotonic() - t_start:9.3f} h->c client {client[1]} MATCHED '{a.drop_first}' DROPPED-FIRST\n")
                trace.flush()
            return
        if rng.random() < a.loss:
            stats[key + "_drop"] += 1
            note(key, data, client, "DROPPED")
            return
        note(key, data, client, "sent")
        due = time.monotonic() + max(0.0, a.delay_ms + rng.uniform(-a.jitter_ms, a.jitter_ms)) / 1000.0
        if a.reorder > 0 and rng.random() < a.reorder:
            due += a.reorder_ms / 1000.0
            stats["held"] += 1
        if a.fifo:
            due = max(due, last_due.get((sock, addr), 0.0))
            last_due[(sock, addr)] = due
        n += 1
        heapq.heappush(queue, (due, n, sock, data, addr))

    print(f"net-proxy: 127.0.0.1:{a.listen} -> 127.0.0.1:{a.target}, {a.delay_ms:g} +- {a.jitter_ms:g} ms, "
          f"{a.loss * 100:g}% loss each way, fifo {a.fifo}, reorder {a.reorder:g} x {a.reorder_ms:g} ms, seed {a.seed}", flush=True)
    while running[0]:
        timeout = 0.05
        if queue:
            timeout = max(0.0, min(timeout, queue[0][0] - time.monotonic()))
        try:
            ready, _, _ = select.select([front] + list(owner), [], [], timeout)
        except InterruptedError:
            continue
        for s in ready:
            try:
                data, addr = s.recvfrom(65536)
            except (BlockingIOError, ConnectionRefusedError, OSError):
                continue
            if s is front:
                up = upstream.get(addr)
                if up is None:
                    up = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
                    up.bind((LOOPBACK, 0))
                    up.setblocking(False)
                    upstream[addr] = up
                    owner[up] = addr
                    stats["clients"] += 1
                    if trace:
                        trace.write(f"{time.monotonic() - t_start:9.3f} new client {addr[1]} -> upstream {up.getsockname()[1]}\n")
                schedule(up, data, (LOOPBACK, a.target), "up", addr)
            else:
                schedule(front, data, owner[s], "down", owner[s])
        now = time.monotonic()
        while queue and queue[0][0] <= now:
            _, _, sock, data, addr = heapq.heappop(queue)
            try:
                sock.sendto(data, addr)
            except OSError:
                pass

    line = (f"clients {stats['clients']}; client->host {stats['up_in']} packets, {stats['up_drop']} dropped "
            f"({100.0 * stats['up_drop'] / max(1, stats['up_in']):.1f}%); host->client {stats['down_in']} packets, "
            f"{stats['down_drop']} dropped ({100.0 * stats['down_drop'] / max(1, stats['down_in']):.1f}%); "
            f"delay {a.delay_ms:g} +- {a.jitter_ms:g} ms each way; fifo {a.fifo}; reordered on purpose {stats['held']}; "
            f"seed {a.seed}")
    print("net-proxy: " + line, flush=True)
    if a.stats:
        with open(a.stats, "w") as f:
            f.write(line + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
