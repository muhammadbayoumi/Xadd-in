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


async def set_mode(query):
    control = AsyncMock()
    control.readuntil.return_value = f"GET /mode?{query} HTTP/1.1\r\n\r\n".encode()
    response = Mock(drain=AsyncMock())
    await proxy.handle(control, response, 8899)
    return json.loads(response.write.call_args.args[0].split(b"\r\n\r\n", 1)[1])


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

        with patch.dict(proxy.STATE, rate=1, stall=0), patch.dict(proxy.STATS), \
             patch.object(proxy, "BUCKET", proxy.Bucket()), patch.object(proxy, "log"):
            download = asyncio.create_task(proxy.pipe(reader, writer, "down", "docs.google.com"))
            try:
                await asyncio.sleep(0)  # Let pipe enter the 1 B/s bucket wait.
                reader.read.assert_awaited_once()
                writer.write.assert_not_called()
                await set_mode("rate=0")
                self.assertEqual(proxy.STATE["rate"], 0)
                self.assertEqual(await asyncio.wait_for(download, timeout=2), len(data))
                writer.write.assert_called_once_with(data)
            finally:
                download.cancel()
                await asyncio.gather(download, return_exceptions=True)

    async def test_stall_reports_drained_slice_and_resume_counts_only_the_rest(self):
        data = b"x" * (2 * proxy.SLICE_SIZE) + b"tail"
        reader = AsyncMock()
        reader.read.side_effect = [data, b""]
        drained = asyncio.Event()
        writer = Mock(drain=AsyncMock(side_effect=drained.set))
        bucket = proxy.Bucket()
        bucket.tokens = proxy.SLICE_SIZE  # Allow only the first slice through.

        with patch.dict(proxy.STATE, rate=1, stall=0), patch.dict(proxy.STATS, down=0), \
             patch.object(proxy, "BUCKET", bucket), patch.object(proxy, "log"):
            download = asyncio.create_task(proxy.pipe(reader, writer, "down", "docs.google.com"))
            try:
                await asyncio.wait_for(drained.wait(), timeout=2)
                status = await set_mode("stall=1")
                self.assertEqual(status["state"]["stall"], 1)
                self.assertEqual(status["stats"]["down"], proxy.SLICE_SIZE)
                writer.write.assert_called_once_with(data[:proxy.SLICE_SIZE])
                self.assertFalse(download.done())

                await set_mode("stall=0&rate=0")
                self.assertEqual(await asyncio.wait_for(download, timeout=2), len(data))
                self.assertEqual(proxy.STATS["down"], len(data))
            finally:
                download.cancel()
                await asyncio.gather(download, return_exceptions=True)

    async def test_reset_during_second_drain_counts_only_the_first_slice(self):
        reader = AsyncMock()
        reader.read.side_effect = [b"x" * 8192, b""]
        writer = Mock(drain=AsyncMock(side_effect=[None, ConnectionResetError()]))
        with patch.dict(proxy.STATE, rate=0, stall=0), patch.dict(proxy.STATS, down=17):
            total = await proxy.pipe(reader, writer, "down", "docs.google.com")
            self.assertEqual(writer.drain.await_count, 2)
            self.assertEqual(total, proxy.SLICE_SIZE)
            self.assertEqual(proxy.STATS["down"], 17 + proxy.SLICE_SIZE)
            writer.close.assert_called_once()

    async def test_upload_counts_a_whole_read_once(self):
        data = b"u" * (2 * proxy.SLICE_SIZE + 1)
        reader = AsyncMock()
        reader.read.side_effect = [data, b""]
        writer = Mock(drain=AsyncMock())
        with patch.dict(proxy.STATS, up=11, down=23):
            total = await proxy.pipe(reader, writer, "up", "docs.google.com")
            writer.write.assert_called_once_with(data)
            self.assertEqual(total, len(data))
            self.assertEqual(proxy.STATS["up"], 11 + len(data))
            self.assertEqual(proxy.STATS["down"], 23)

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
