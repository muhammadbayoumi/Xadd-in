# Setting up another build machine

A standalone checklist for turning a second computer — a home PC, a laptop, a colleague's machine — into
one that can build and publish releases.

Follow it top to bottom. Every step says what to run and what you should see. Every warning is a mistake
that actually happened while setting up the first machine.

For the wider picture — the three repositories, what each workflow does, how the certificate works — see
[RELEASE-AUTOMATION.md](RELEASE-AUTOMATION.md). You do not need to read it first.

**Time:** about 45 minutes, most of it Visual Studio installing in the background.

---

## Before you install anything — you may not need this

The build machine is a **shared resource registered to the repository**, not to a person. Push a tag from
any computer, with nothing installed, and the build runs on whichever registered machine is online:

```bash
git clone https://github.com/muhammadbayoumi/Xadd-in.git
# edit, commit, push, then:
git tag v1.0.1.75
git push origin v1.0.1.75
```

So set this up only if you want to release **while the other machine is switched off**.

### What this machine will NOT need

| | why |
|---|---|
| The `.pfx` signing certificate | It comes from the repository secrets at build time |
| A new access token | `DELIVERY_REPO_TOKEN` is per-repository and already exists |
| Any GitHub configuration | Secrets are shared by every runner on the repo |

Everything project-level is already done. This checklist installs local tools only.

---

## 1. Visual Studio and Excel

Install **Visual Studio** with the **Office/SharePoint development** workload, and **Microsoft Excel**.

Both are required and neither can be worked around: the project reads Excel's type library from the Windows
registry during the build, and the Office workload provides the VSTO build targets.

> Start this first and let it run while you read ahead. It is by far the longest step.

**Verify:**

```powershell
& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe
```

**Success:** it prints a path to `MSBuild.exe`.

---

## 2. Clone the repository

```bash
git clone https://github.com/muhammadbayoumi/Xadd-in.git
```

---

## 3. NuGet — machine-wide

The project keeps its dependency list in `packages.config`, which MSBuild cannot restore on its own.

```powershell
mkdir C:\Tools -Force
Invoke-WebRequest -Uri https://dist.nuget.org/win-x86-commandline/latest/nuget.exe -OutFile C:\Tools\nuget.exe
```

Then in an **Administrator** PowerShell:

```powershell
$m = [Environment]::GetEnvironmentVariable('Path','Machine')
if ($m -notlike '*C:\Tools*') { [Environment]::SetEnvironmentVariable('Path', "$m;C:\Tools", 'Machine') }
```

> ### ⚠️ Two mistakes to avoid
>
> **Do not write `$env:Path`.** That variable is the machine and user paths *merged*. Writing it back into
> either scope copies every entry from the other one. Doing exactly this once turned a 10-entry user PATH
> into 34 entries.
>
> **Do not use the `'User'` scope.** The runner runs as a Windows service under a different account and
> never sees your personal PATH. `nuget` would work when *you* type it and fail inside the workflow —
> a confusing failure to debug.
>
> Read the same scope you write.

Close PowerShell, open a **new** window, and verify:

```powershell
nuget help
```

**Success:** several screens of help text.
**If "not recognized":** the new window did not pick up the change, or the file is not in `C:\Tools` —
check with `Get-ChildItem C:\Tools`.

---

## 4. PowerShell 7 — machine-wide

The workflows run `shell: pwsh`. GitHub's own runners ship PowerShell 7; a normal Windows machine has only
Windows PowerShell 5.1.

In an **Administrator** PowerShell:

```powershell
winget install --id Microsoft.PowerShell --source winget --scope machine --accept-package-agreements --accept-source-agreements
Test-Path 'C:\Program Files\PowerShell\7\pwsh.exe'
```

**That last line must print `True`.**

> ### ⚠️ If it prints `False`, or winget fails with `0x80070005 : Access is denied`
>
> This happened on the first machine. winget can silently install the **per-user** package, which lands
> under `C:\Users\<you>\AppData\Local\Microsoft\WindowsApps\` — invisible to the service account. It works
> when you type `pwsh`, and the workflow still fails with `pwsh: command not found`.
>
> Install the MSI directly instead. It always goes to `Program Files`, and it writes a log you can read if
> anything fails:
>
> ```powershell
> Invoke-WebRequest -Uri https://github.com/PowerShell/PowerShell/releases/download/v7.6.4/PowerShell-7.6.4-win-x64.msi -OutFile C:\Tools\ps7.msi
> msiexec /i C:\Tools\ps7.msi /qn /norestart /l*v C:\Tools\ps7-install.log
> Test-Path 'C:\Program Files\PowerShell\7\pwsh.exe'
> ```
>
> If it still fails, read the log:
> ```powershell
> Select-String -Path C:\Tools\ps7-install.log -Pattern 'Access|error|failed' | Select-Object -Last 15
> ```

---

## 5. Register the runner

1. Go to `Xadd-in` → **Settings** → **Actions** → **Runners** → **New self-hosted runner** → **Windows**

GitHub shows three blocks of commands — **Download**, **Configure**, **Run** — containing a registration
token that is unique to you and expires in about an hour.

2. Put the runner somewhere stable, rather than wherever your prompt happens to be:

```powershell
mkdir C:\actions-runner -Force
cd C:\actions-runner
```

3. Run **your page's** Download block — the `Invoke-WebRequest`, checksum and extract lines. The version
   number changes over time, so copy them from the page rather than from here.

> **Ignore the `$` at the start of each line on the web page.** It is a prompt marker, not part of the
> command. Typing it produces "not recognized".
>
> **Keep the checksum line** even though GitHub calls it optional. It verifies you downloaded what GitHub
> actually published — this is a program that will run on your machine with permissions.

4. Run the **Configure** line — `./config.cmd --url … --token …`

> The `./` goes at the **front**. `config.cmd/` is not a command.
>
> If you see `Invalid registration token`, it expired. Refresh the GitHub page for a new one.

5. Answer the prompts:

| prompt | what to type |
|---|---|
| Enter the name of the runner group | press **Enter** |
| Enter the name of this runner | `HOME-PC` — a name you will recognise |
| Enter any additional labels | press **Enter** |
| Enter name of work folder | press **Enter** |
| Would you like to run the runner as service? | **`Y`** |
| User account to use for the service | press **Enter** |

> ### ⚠️ The runner-group question is not asking for a name for your machine
> Runner groups are an organisation-level feature you do not use. Pressing Enter is the only correct
> answer. Typing a name aborts setup with:
> ```
> Could not find any self-hosted runner group named "…"
> ```
> If that happens, just run `./config.cmd` again.

> **Labels can be left empty.** The runner automatically gets `self-hosted`, `Windows` and `X64`, and
> `release.yml` asks for `[self-hosted, windows]`. Label matching is **not case-sensitive**, so `Windows`
> satisfies `windows`.

> **Answer `Y` to the service question.** Running `./run.cmd` in a console works, but stops the moment you
> close the window — and then a colleague's tag push waits in the queue forever with no error. A service
> starts automatically after a reboot and needs nobody logged in.

**Success:**

```
Service actions.runner.… started successfully
```

and under Settings → Actions → Runners your machine appears with a **green dot** and status **Idle**.

> Looking for the service later? In `services.msc` it sorts by **display name**, under **G**:
> *GitHub Actions Runner (muhammadbayoumi-Xadd-in.HOME-PC)*.

---

## 6. Prove it works before trusting it

`Xadd-in` → **Actions** → **Release** → **Run workflow** → leave **dry_run** ticked (`true`) →
**Run workflow**

This builds, signs and packages the add-in but **publishes nothing**, attaching the result as an artifact.

> ### With two runners registered, you cannot choose which one runs
> GitHub picks whichever is free. To be sure this new machine is exercised, stop the other machine's
> service first:
> ```powershell
> Stop-Service actions.runner.*
> ```
> and start it again afterwards:
> ```powershell
> Start-Service actions.runner.*
> ```

**Success:** a green tick, and an **Artifact** at the bottom of the run page — roughly 5.9 MB.

If it fails, open the failed step and read the log. The table below covers everything that has gone wrong
so far.

---

## 7. If something fails

| what you see | why | fix |
|---|---|---|
| `pwsh: command not found` | PowerShell 7 missing, or installed per-user | Step 4 — `C:\Program Files\PowerShell\7\pwsh.exe` must exist |
| winget fails `0x80070005` | It removed the per-user package then could not write machine-wide | Step 4 — use the MSI |
| `nuget` not recognised **in the workflow** | On the user PATH, not the machine PATH | Step 3, then `Restart-Service actions.runner.*` |
| `nuget` not recognised **when you type it** | Not downloaded, or the shell predates the PATH change | Check `C:\Tools\nuget.exe`; open a new window |
| `error MSB3323: Unable to find manifest signing certificate` | The certificate secrets are missing or wrong | This is project-level, not machine-level — see RELEASE-AUTOMATION.md §4 |
| `Could not find any self-hosted runner group named "…"` | A name was typed at the runner-group prompt | Re-run `./config.cmd`, press Enter there |
| `config.cmd/` not recognized | The slash goes at the front: `./config.cmd` | — |
| `Invalid registration token` | Registration tokens expire in about an hour | Refresh the GitHub runner page |
| Job queues forever with no error | No runner online, or none whose labels match | Settings → Actions → Runners; start the service |
| Service will not start: *"password is incorrect"* | The service account was changed to a user whose password is unknown | Revert: `sc.exe config <svc> obj= "NT AUTHORITY\NETWORK SERVICE"` then `Start-Service` |

### The pattern behind most failures

Three separate problems on the first machine had one root cause: **the runner service does not run as you.**
It runs under `NT AUTHORITY\NETWORK SERVICE`, which has its own PATH, its own certificate store, and no
access to anything installed only for your account.

**When something works in your terminal but fails in the workflow, check the account scope first.**

After any PATH or environment change:

```powershell
Restart-Service actions.runner.*
```

The service reads its environment once, when it starts.

---

## 8. You are done

From this machine, or any other:

```bash
git tag v1.0.1.75
git push origin v1.0.1.75
```

Before tagging, bump the version in **two** files — `Directory.Build.props` (`<addinVersion>`) and
`mbiXaddin/Properties/AssemblyInfo.cs` (both attributes) — and write the release notes at the top of
`RELEASE_NOTES.md`. If you forget one, the build fails and tells you which.

Full details in [RELEASE-AUTOMATION.md](RELEASE-AUTOMATION.md) §7.
