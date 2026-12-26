"""
A local throttling HTTPS proxy for the #30 first-run test. Test tooling only — never shipped.

    python throttle_proxy.py --port 8899 --rate 20000 --log proxy.log

  * Serves a PAC file at http://127.0.0.1:<port>/proxy.pac that sends ONLY the add-in's hosts here;
    everything else on the machine stays DIRECT.
  * Tunnels CONNECT requests and throttles the server->client direction with one shared token bucket,
    so all of the add-in's parallel downloads share one weak link.
  * Control while running:  http://127.0.0.1:<port>/mode?rate=20000&stall=0&refuse=0
      rate   = bytes per second for the whole link (0 = unthrottled)
      stall  = 1 holds every server->client byte (connections stay open, nothing arrives)
      refuse = 1 closes every new connection at once (behaves like no network)
"""
import argparse
import asyncio
import json
import time
import urllib.parse

ADDIN_HOSTS = [
    'raw.githubusercontent.com', 'docs.google.com', 'script.google.com',
    'script.googleusercontent.com', 'googleusercontent.com', 'muhammadbayoumi.github.io',
]

SLICE_SIZE = 1024
MODE_POLL_SECONDS = 0.2
STATE = {'rate': 0, 'stall': 0, 'refuse': 0}
STATS = {'down': 0, 'up': 0, 'tunnels': 0}
LOG = None
T0 = time.monotonic()


def log(msg):
    line = f'[{time.strftime("%H:%M:%S")}] +{time.monotonic() - T0:7.1f}s {msg}'
    print(line, flush=True)
    if LOG:
        with open(LOG, 'a', encoding='utf-8') as f:
            f.write(line + '\n')


class Bucket:
    """One token bucket for the whole link."""
    def __init__(self):
        self.tokens = 0.0
        self.last = time.monotonic()

    async def take(self, n):
        while True:
            if STATE['stall']:
                await asyncio.sleep(MODE_POLL_SECONDS)
                continue
            rate = STATE['rate']
            if rate <= 0:
                return
            now = time.monotonic()
            capacity = max(rate, SLICE_SIZE)
            self.tokens = min(capacity, self.tokens + (now - self.last) * rate)
            self.last = now
            if self.tokens >= n:
                self.tokens -= n
                return
            # Recheck /mode even when one slice would take minutes at the old rate.
            delay = max(0.01, (n - self.tokens) / rate)
            await asyncio.sleep(min(delay, MODE_POLL_SECONDS))


BUCKET = Bucket()


def pac(port):
    conds = ' || '.join(f'host === "{h}"' for h in ADDIN_HOSTS)
    conds += ' || dnsDomainIs(host, ".googleusercontent.com")'
    return ('function FindProxyForURL(url, host) {\n'
            '  host = host.toLowerCase();\n'
            f'  if ({conds}) return "PROXY 127.0.0.1:{port}";\n'
            '  return "DIRECT";\n}\n')


async def pipe(reader, writer, direction, host):
    total = 0
    try:
        while True:
            data = await reader.read(8192 if direction == 'down' else 65536)
            if not data:
                break
            if direction == 'down':
                # Throttle in small slices so the bucket shapes the stream evenly.
                for i in range(0, len(data), SLICE_SIZE):
                    piece = data[i:i + SLICE_SIZE]
                    await BUCKET.take(len(piece))
                    writer.write(piece)
                    await writer.drain()
            else:
                writer.write(data)
                await writer.drain()
            total += len(data)
            STATS[direction] += len(data)
    except (ConnectionError, asyncio.IncompleteReadError, OSError):
        pass
    finally:
        try:
            writer.close()
        except Exception:
            pass
    return total


async def handle(reader, writer, port):
    try:
        head = await asyncio.wait_for(reader.readuntil(b'\r\n\r\n'), timeout=30)
    except Exception:
        writer.close()
        return
    first = head.split(b'\r\n', 1)[0].decode('latin-1')
    method, target, _ = (first.split(' ') + ['', '', ''])[:3]

    if method == 'GET' and target.startswith('/proxy.pac'):
        body = pac(port).encode()
        writer.write(b'HTTP/1.1 200 OK\r\nContent-Type: application/x-ns-proxy-autoconfig\r\n'
                     b'Content-Length: ' + str(len(body)).encode() + b'\r\nConnection: close\r\n\r\n' + body)
        await writer.drain()
        writer.close()
        return

    if method == 'GET' and target.startswith('/mode'):
        q = urllib.parse.parse_qs(urllib.parse.urlparse(target).query)
        for k in ('rate', 'stall', 'refuse'):
            if k in q:
                STATE[k] = int(q[k][0])
        log(f'MODE {STATE}  (down so far {STATS["down"] // 1024} KB)')
        body = json.dumps({'state': STATE, 'stats': STATS}).encode()
        writer.write(b'HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: '
                     + str(len(body)).encode() + b'\r\nConnection: close\r\n\r\n' + body)
        await writer.drain()
        writer.close()
        return

    if method != 'CONNECT':
        writer.write(b'HTTP/1.1 405 Method Not Allowed\r\nConnection: close\r\n\r\n')
        await writer.drain()
        writer.close()
        return

    host, _, p = target.partition(':')
    if STATE['refuse']:
        log(f'REFUSE {host}')
        writer.close()
        return

    try:
        up_r, up_w = await asyncio.wait_for(asyncio.open_connection(host, int(p or 443)), timeout=15)
    except Exception as ex:
        log(f'UPSTREAM FAIL {host}: {ex}')
        writer.write(b'HTTP/1.1 502 Bad Gateway\r\nConnection: close\r\n\r\n')
        await writer.drain()
        writer.close()
        return

    STATS['tunnels'] += 1
    writer.write(b'HTTP/1.1 200 Connection Established\r\n\r\n')
    await writer.drain()
    start = time.monotonic()
    down, up = await asyncio.gather(
        pipe(up_r, writer, 'down', host),
        pipe(reader, up_w, 'up', host))
    log(f'TUNNEL {host}: {down // 1024} KB down, {up // 1024} KB up, {time.monotonic() - start:.1f}s')


async def main():
    global LOG
    ap = argparse.ArgumentParser()
    ap.add_argument('--port', type=int, default=8899)
    ap.add_argument('--rate', type=int, default=0)
    ap.add_argument('--log', default=None)
    a = ap.parse_args()
    LOG = a.log
    STATE['rate'] = a.rate
    server = await asyncio.start_server(lambda r, w: handle(r, w, a.port), '127.0.0.1', a.port)
    log(f'LISTEN 127.0.0.1:{a.port} {STATE}')
    async with server:
        await server.serve_forever()


if __name__ == '__main__':
    asyncio.run(main())
