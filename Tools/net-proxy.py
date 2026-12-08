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
    ap.add_argument("--seed", type=int, default=1507)
    ap.add_argument("--stats", default="")
    a = ap.parse_args()
    rng = random.Random(a.seed)

    front = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    front.bind((LOOPBACK, a.listen))
    front.setblocking(False)
    upstream = {}       # client address -> socket towards the target
    owner = {}          # upstream socket -> client address
    queue = []          # (due, n, socket, payload, address)
    n = 0
    stats = {"up_in": 0, "up_drop": 0, "down_in": 0, "down_drop": 0, "clients": 0}
    running = [True]

    def stop(*_):
        running[0] = False
    signal.signal(signal.SIGTERM, stop)
    signal.signal(signal.SIGINT, stop)

    def schedule(sock, data, addr, key):
        nonlocal n
        stats[key + "_in"] += 1
        if rng.random() < a.loss:
            stats[key + "_drop"] += 1
            return
        due = time.monotonic() + max(0.0, a.delay_ms + rng.uniform(-a.jitter_ms, a.jitter_ms)) / 1000.0
        n += 1
        heapq.heappush(queue, (due, n, sock, data, addr))

    print(f"net-proxy: 127.0.0.1:{a.listen} -> 127.0.0.1:{a.target}, {a.delay_ms:g} +- {a.jitter_ms:g} ms, "
          f"{a.loss * 100:g}% loss each way", flush=True)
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
                schedule(up, data, (LOOPBACK, a.target), "up")
            else:
                schedule(front, data, owner[s], "down")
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
            f"delay {a.delay_ms:g} +- {a.jitter_ms:g} ms each way")
    print("net-proxy: " + line, flush=True)
    if a.stats:
        with open(a.stats, "w") as f:
            f.write(line + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
