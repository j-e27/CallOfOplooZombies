"""Make one guest's connection bad for LAN checks: run one localhost UDP forwarder per -oplooTestProxy guest."""
import argparse
import heapq
import random
import socket
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("port", type=int)
    parser.add_argument("--host-port", type=int, default=28964, help="port of the game: 28964, plus 2 for every -oplooLane")
    parser.add_argument("--loss", type=float, default=5, help="percent dropped in either direction")
    parser.add_argument("--delay", type=float, default=0, help="milliseconds added in either direction")
    parser.add_argument("--jitter", type=float, default=0, help="up to this many more milliseconds, different for every datagram")
    parser.add_argument("--burst", type=float, nargs=2, default=(0, 0), metavar=("EVERY", "LENGTH"),
                        help="drop everything for LENGTH milliseconds, every EVERY seconds")
    parser.add_argument("--cut", type=float, nargs=2, default=(0, 0), metavar=("AT", "LENGTH"),
                        help="drop everything for LENGTH seconds, AT seconds after the guest first connects")
    parser.add_argument("--seconds", type=int, default=150)
    args = parser.parse_args()
    if not 0 <= args.loss <= 100 or args.port == args.host_port:
        parser.error("Use a percentage from 0 to 100 and a port other than the game port.")

    host = ("127.0.0.1", args.host_port)
    guest = None
    rng = random.Random(args.port)
    total = dropped = 0
    first = None
    waiting = []
    last = {True: 0.0, False: 0.0}
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as proxy:
        proxy.bind(("127.0.0.1", args.port))
        end = time.monotonic() + args.seconds
        try:
            while time.monotonic() < end:
                now = time.monotonic()
                while waiting and waiting[0][0] <= now:
                    _, _, data, inbound = heapq.heappop(waiting)
                    proxy.sendto(data, guest if inbound else host)
                proxy.settimeout(min(0.5, max(0.0005, waiting[0][0] - now)) if waiting else 0.5)
                try:
                    data, sender = proxy.recvfrom(65535)
                except (socket.timeout, BlockingIOError, ConnectionResetError):
                    # Windows reports an unreachable port while the host is down.
                    continue
                inbound = sender == host
                if not inbound:
                    guest = sender  # A reconnect can change the client's source port.
                if guest is None:
                    continue
                now = time.monotonic()
                first = first or now
                total += 1
                age = now - first
                every, length = args.burst
                at, gap = args.cut
                silent = every > 0 and age % every > every - length / 1000 or gap > 0 and at <= age < at + gap
                if silent or rng.random() * 100 < args.loss:
                    dropped += 1
                    continue
                # Late datagrams hold up the ones behind them, as in the queue of a busy router.
                due = max(last[inbound], now + (args.delay + args.jitter * rng.random()) / 1000)
                last[inbound] = due
                heapq.heappush(waiting, (due, total, data, inbound))
        except KeyboardInterrupt:
            pass
    print(f"Port {args.port}: dropped {dropped} of {total} datagrams")


if __name__ == "__main__":
    main()
