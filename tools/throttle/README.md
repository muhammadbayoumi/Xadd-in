# Throttling tools for the first-run check (#195)

Test tooling only, never shipped. These tools slow, stall or refuse the add-in's own connections, so that a first run can be watched on a weak network. That is what decision 3 on #30 asks for, and what #195's scenarios run.

They were written for the "before" run of 2026-12-01 on #33, and they are here so that any machine can run #195.

## What is here

| file | what it is |
|---|---|
| `throttle_proxy.py` | A local CONNECT proxy, and the PAC that sends only the add-in's hosts to it. Python 3, standard library only. |
| `run_env.ps1` | Moves the add-in's data folders aside, switches the PAC on and off, starts and closes Excel, and finds the newest log. |
| `excel_ui.ps1` | Selects a ribbon tab, clicks a button by its name, lists the names under the RateX tab, and captures the Excel window. |
| `blank.xlsx` | The workbook that `run_env.ps1 -Excel` opens. |

The tools write these git-ignored files and folders:
- `restore-state.json`, written by `run_env.ps1 -ProxyOn`;
- `restore-state.json.retry.tmp`, a temporary fingerprint used to retry a restore after a manual proxy policy change;
- `shots\`, written by `excel_ui.ps1 -Shot`.

## Running it

1. Start the proxy, and keep its window open:
   ```
   python tools\throttle\throttle_proxy.py --port 8899 --log throttle.log
   ```
   `run_env.ps1 -ProxyOn` points the PAC at port 8899, so keep that port. `*.log` is git-ignored.
2. Close Excel, then move the data folders aside:
   - the first time, `run_env.ps1 -Fresh bak`, for the machine's own folders;
   - after each scenario, `-Fresh s0`, `-Fresh s1` and so on.

   These are #195's names.
3. Run `run_env.ps1 -ProxyOn` before Excel starts. The add-in reads the proxy once per Excel process.
4. Run `run_env.ps1 -Excel`, then select the RateX tab with `excel_ui.ps1 -Select RateX`.
5. Change the network while setup runs, from a browser or `curl`:
   ```
   http://127.0.0.1:8899/mode?rate=20000                 20 KB/s for the whole link
   http://127.0.0.1:8899/mode?stall=1                    hold every byte; the connections stay open
   http://127.0.0.1:8899/mode?refuse=1                   close every new connection
   http://127.0.0.1:8899/mode?rate=0&stall=0&refuse=0    back to normal
   ```
   Each answer shows the mode and the bytes so far. Active downloads recheck
   the mode at least every 200 ms while waiting for bandwidth.
6. At the end, run `run_env.ps1 -ProxyOff`. Then restore the folders as #195's "Restore the machine" says.

Use the same Windows account and checkout for both proxy commands. The PAC URL
includes an identifier for that user, path and recovery file. Keep the checkout
in place and leave `restore-state.json` unchanged until restoration finishes.
If policy changes the manual proxy server during the test, `-ProxyOff` keeps
the new server and its current enable flag when restoring the original PAC.
If refresh or cleanup fails, keep both recovery files in place and retry
`-ProxyOff` in the same checkout. A further policy change invalidates the retry.

If a previous version installed the plain `/proxy.pac` URL, first verify that
this checkout's backup contains your original settings. Only then use
`run_env.ps1 -ProxyOff -RestoreLegacy` to restore that older backup.

**Run `run_env.ps1` in a real terminal:**
```
powershell.exe -ExecutionPolicy Bypass -File tools\throttle\run_env.ps1 -ProxyOn
```
Where a Claude session's shell is sandboxed, its writes to the registry and under `%LOCALAPPDATA%` never reach Windows. The proxy is a system setting, so the owner says yes before it changes (#195).

## Regression tests

From the repository root, run the PowerShell script in a fresh process on
Windows. It simulates the registry, WinINet and file operations. The Python
tests need Python 3.8 or newer and Node.js on PATH to evaluate the PAC.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\throttle\test_run_env.ps1
python -B -m unittest -v tools.throttle.test_throttle_proxy
```

## What it can do, against #195's needs

| #195 needs | the tool | scenarios |
|---|---|---|
| per-host rates that keep bytes flowing | **No.** One rate for the whole link. | 1 and 2 run on the shared link. 5 cannot. |
| holding connections open at zero bytes | **Yes.** `stall=1`, for every host at once. | 2 |
| delaying a new connection's first answer by about 11 s | **No.** | 4 |
| a log of the hosts it tunnels | **Yes.** A `TUNNEL` line for each closed tunnel, also written to `--log`. | 0 |
| passing every other host straight through | **Yes.** The PAC. | all |

#206 holds the two abilities it lacks.

The PAC sends these hosts to the proxy, and every other host DIRECT:
- raw.githubusercontent.com;
- docs.google.com;
- script.google.com;
- script.googleusercontent.com;
- googleusercontent.com and its subdomains;
- muhammadbayoumi.github.io.

A first run on 2026-12-06 reached only hosts on that list (#195). If scenario 0 finds a host that is not on it, add the host to `ADDIN_HOSTS`.

## Cautions

- Never build the add-in with `/t:Rebuild` or Clean: VSTO's Clean unregisters it. An Excel run needs `/t:Build` (#195).
- Closing Excel can raise Document Recovery with "No, remove the files" selected. Cancel it, and never press OK. `-CloseExcel` only asks Excel to close; it answers no dialog.
- `excel_ui.ps1 -Shot` captures the whole window, including recovered file names, account initials and the Windows user name. Crop each capture to the ribbon before posting it.
