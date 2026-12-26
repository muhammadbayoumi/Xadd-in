import asyncio
import json
import subprocess
import sys
import unittest
from pathlib import Path
from unittest.mock import AsyncMock, Mock, patch

if __package__:
    from . import throttle_proxy as proxy
else:
    import throttle_proxy as proxy


class ThrottleTests(unittest.IsolatedAsyncioTestCase):
    async def test_two_full_slices_at_1000_bytes_per_second(self):
        now = 0.0

        async def advance(seconds):
            nonlocal now
            self.assertGreater(seconds, 0)
            now += seconds
            self.assertLess(now, 2.1, "Bucket never released a full slice")

        # Replace only the proxy's modules, leaving the event loop's clock alone.
        with patch.dict(proxy.STATE, rate=1000, stall=0), \
             patch.object(proxy, "time", monotonic=lambda: now), \
             patch.object(proxy, "asyncio", sleep=advance):
            bucket = proxy.Bucket()
            await bucket.take(1024)
            self.assertAlmostEqual(now, 1.024)
            await bucket.take(1024)
            self.assertAlmostEqual(now, 2.048)

    async def test_disabling_throttle_releases_a_waiting_download(self):
        data = b"x" * 1024
        reader = AsyncMock()
        reader.read.side_effect = [data, b""]
        writer = Mock(drain=AsyncMock())
        control = AsyncMock()
        control.readuntil.return_value = b"GET /mode?rate=0 HTTP/1.1\r\n\r\n"
        response = Mock(drain=AsyncMock())

        with patch.dict(proxy.STATE, rate=1, stall=0), patch.dict(proxy.STATS), \
             patch.object(proxy, "BUCKET", proxy.Bucket()), patch.object(proxy, "log"):
            download = asyncio.create_task(proxy.pipe(reader, writer, "down", "docs.google.com"))
            try:
                await asyncio.sleep(0)  # Let pipe enter the 1 B/s bucket wait.
                reader.read.assert_awaited_once()
                writer.write.assert_not_called()
                await proxy.handle(control, response, 8899)
                self.assertEqual(proxy.STATE["rate"], 0)
                self.assertEqual(await asyncio.wait_for(download, timeout=2), len(data))
                writer.write.assert_called_once_with(data)
            finally:
                download.cancel()
                await asyncio.gather(download, return_exceptions=True)

    async def test_pac_accepts_snapshot_id(self):
        target = b"/proxy.pac?state=" + b"A" * 64
        reader = AsyncMock()
        reader.readuntil.return_value = b"GET " + target + b" HTTP/1.1\r\n\r\n"
        writer = Mock(drain=AsyncMock())
        await proxy.handle(reader, writer, 8899)
        header, body = writer.write.call_args.args[0].split(b"\r\n\r\n", 1)
        self.assertTrue(header.startswith(b"HTTP/1.1 200 OK"))
        self.assertEqual(body, proxy.pac(8899).encode())

    def test_other_entry_point(self):
        # Run a single leaf test so this check cannot invoke itself recursively.
        script = Path(__file__).resolve()
        leaf = "ThrottleTests.test_two_full_slices_at_1000_bytes_per_second"
        if __package__:
            args = [str(script), leaf]
        else:
            args = ["-m", "unittest", "tools.throttle.test_throttle_proxy." + leaf]
        result = subprocess.run(
            [sys.executable, "-B", *args], cwd=script.parents[2],
            capture_output=True, text=True, timeout=10
        )
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

    def test_pac_respects_hostname_boundaries(self):
        via = "PROXY 127.0.0.1:8899"
        cases = {
            "raw.githubusercontent.com": via,
            "docs.google.com": via,
            "DOCS.GOOGLE.COM": via,
            "script.google.com": via,
            "muhammadbayoumi.github.io": via,
            "script.googleusercontent.com": via,
            "googleusercontent.com": via,
            "a.b.googleusercontent.com": via,
            "otherdocs.google.com": "DIRECT",
            "sub.docs.google.com": "DIRECT",
            "notgoogleusercontent.com": "DIRECT",
            "googleusercontent.com.example.org": "DIRECT",
            "othermuhammadbayoumi.github.io": "DIRECT",
        }
        program = proxy.pac(8899) + """
function dnsDomainIs(host, suffix) { return host.endsWith(suffix); }
const hosts = process.argv.slice(1);
console.log(JSON.stringify(hosts.map(h => FindProxyForURL("https://" + h + "/", h))));
"""
        routes = json.loads(subprocess.check_output(
            ["node", "-e", program, *cases], text=True, timeout=10
        ))
        self.assertEqual(len(routes), len(cases))
        for host, route in zip(cases, routes):
            with self.subTest(host=host):
                self.assertEqual(route, cases[host])


if __name__ == "__main__":
    unittest.main()
