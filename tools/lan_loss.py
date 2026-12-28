"""Run one localhost UDP forwarder per -oplooTestProxy guest for LAN checks."""
import argparse
import random
import socket
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("port", type=int)
    parser.add_argument("--loss", type=float, default=5, help="percent dropped in either direction")
    parser.add_argument("--seconds", type=int, default=150)
    args = parser.parse_args()
    if not 0 <= args.loss <= 100 or args.port == 28964:
        parser.error("Use a percentage from 0 to 100 and a port other than the game port 28964.")

    host = ("127.0.0.1", 28964)
    guest = None
    rng = random.Random(args.port)
    total = dropped = 0
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as proxy:
        proxy.bind(("127.0.0.1", args.port))
        proxy.settimeout(0.5)
        end = time.monotonic() + args.seconds
        try:
            while time.monotonic() < end:
                try:
                    data, sender = proxy.recvfrom(65535)
                except (socket.timeout, ConnectionResetError):
                    # Windows reports an unreachable port while the host is down.
                    continue
                if sender != host:
                    guest = sender  # A reconnect can change the client's source port.
                if guest is None:
                    continue
                total += 1
                if rng.random() * 100 < args.loss:
                    dropped += 1
                else:
                    proxy.sendto(data, guest if sender == host else host)
        except KeyboardInterrupt:
            pass
    print(f"Port {args.port}: dropped {dropped} of {total} datagrams")


if __name__ == "__main__":
    main()
