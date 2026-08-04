# Release automation — setup and runbook

How this add-in is built, released and delivered to users, and what you have to do to take part.

**Written for someone who has never done any of this.** Every command says what it does and what you should
see afterwards. Follow it top to bottom the first time. Afterwards you only need
[§6 Everyday tasks](#6-everyday-tasks).

---

## 0. Before you start

**Time:** about 45 minutes, once per machine.

### Prerequisites for a machine that builds releases

| # | what | why |
|---|---|---|
| 1 | Visual Studio with the **Office/SharePoint development** workload | Builds the VSTO project |
| 2 | Microsoft **Excel** installed | The project reads Excel's type library from the registry |
| 3 | **PowerShell 7** — installed **machine-wide** | The workflows run `shell: pwsh` |
| 4 | **NuGet CLI** on the **machine** PATH | `packages.config` restore |
| 5 | **`mbiXaddin_Key.pfx`** in `mbiXaddin/` | Signs the deployment — see [§3](#3-the-signing-certificate-pfx) |
| 6 | Git, and access to the three repositories | — |

> **Items 3 and 4 must be machine-wide, not per-user.** The runner executes as a Windows service under
> `NT AUTHORITY\NETWORK SERVICE`, which cannot see anything installed only for your account. This is the
> single most common reason a first run fails — see [§9 Troubleshooting](#9-troubleshooting).

**If you only write code or change icons, you need none of the above.** Skip to
[§7 Working with more than one machine](#7-working-with-more-than-one-machine).

### Words used here

| term | what it means |
|---|---|
| **workflow** | An automated job GitHub runs for you, defined by a `.yml` file in `.github/workflows/`. |
| **runner** | The computer a workflow runs on. GitHub lends free Linux/Windows ones; a **self-hosted** runner is your own machine. |
| **PAT** | Personal Access Token — a password-like string that lets a workflow act on your behalf. |
| **secret** | A value stored encrypted in GitHub. Workflows can read it; people cannot. |
| **manifest** | `version.json` — the small file that tells an installed add-in an update exists. |
| **ClickOnce / VSTO** | Microsoft's deployment system for Office add-ins. It requires every deployment to be digitally signed. |

---

## 1. The three repositories

| repo | visibility | what it is |
|---|---|---|
| `muhammadbayoumi/Xadd-in` | **private** | Source of truth. Code, icons, workflows. *(renamed from `mbiXaddin`)* |
| `muhammadbayoumi/mbiX-hub` | **public** | Delivery endpoint. Four product folders: `Xsite`, `Xadd-in`, `ScrapeX`, `Console`. |
| `muhammadbayoumi/mbi-addin` | **public** | **Legacy** delivery endpoint. Still live. |

### Why three and not one

`raw.githubusercontent.com` refuses to serve files from a **private** repository. The source repo is
private, so it can never be what an installed add-in downloads from. A separate public repo is not
duplication — it is the only way this works.

### Why `mbi-addin` still exists

Each installed copy of the add-in asks a URL that is **compiled into it**. Version 1.0.1.71 and older ask
`mbi-addin`; 1.0.1.72 and newer ask `mbiX-hub`. You cannot tell an old copy about a new address — it only
learns about updates *from the old address*.

> ### ⚠️ Do not delete `mbi-addin`
> Retire it only when telemetry shows **zero** devices below 1.0.1.72 in the last 90 days (`app_version`
> is sent with every event). A laptop opened twice a year still reads it. Deleting early cuts those users
> off from updates permanently, with no way to reach them.

---

## 2. What is automated

| workflow | runs when | runs where | what it does |
|---|---|---|---|
| `ci.yml` | every push and PR to `main` | GitHub's runner | Runs the test suite |
| `publish-assets.yml` | a push touching `Icons/**` or `plans.json` | GitHub's runner | Publishes icons and plans to both delivery repos |
| `release.yml` | a `v*` tag, or you click Run | **your machine** | Builds the add-in, creates the releases, rewrites `version.json` |

### Why `release.yml` must run on your own machine

GitHub's runners **cannot** build this project:

- The project resolves Excel's type library from the Windows registry, so **Office must be installed**.
  GitHub's runners have no Office.
- Signing needs `mbiXaddin_Key.pfx`, which is deliberately not in the repository and must never be
  uploaded as a secret.

The other two workflows need neither, so they run on GitHub's free runners.

---

## 3. The signing certificate (`.pfx`)

If you have never dealt with code signing, read this section before touching anything.

### What it actually is

`mbiXaddin/mbiXaddin_Key.pfx` is a single file holding two things:

1. a **private key** — a secret number only you have;
2. a **certificate** — a public statement of who the key belongs to.

### What it does

ClickOnce (the system that installs Office add-ins) refuses to install anything unsigned. During the build,
MSBuild uses the private key to compute a **digital signature** over the deployment manifests
(`mbiXaddin.vsto` and `mbiXaddin.dll.manifest`).

When a user installs or updates, Windows recomputes that signature. If the files were altered after signing
— by a broken download, or by someone tampering — the numbers do not match and installation is refused.

**The certificate does not encrypt anything and does not protect your source code.** It answers one
question: *did this package come from the same publisher as the last one, unmodified?*

### Your certificate, specifically

Read out of the signed manifest of release 1.0.1.73:

| property | value |
|---|---|
| Subject | `CN=RUH-503126\User01` |
| Issuer | `CN=RUH-503126\User01` — **same as Subject, so it is self-signed** |
| Thumbprint | `28BB254EE25047B70BC4D082165AE9D8E965FEA3` |
| Valid from | 2026-03-12 |
| **Expires** | **2027-03-12** |

**Self-signed** means no public authority vouches for it — you vouched for yourself. It satisfies
ClickOnce's requirement that a package be signed, and it proves that update N came from whoever published
update N−1. It does **not** make Windows show your add-in as from a verified publisher; users may still see
an unknown-publisher warning on first install. Paying a certificate authority for a code-signing
certificate is what removes that, and it is a separate decision.

### Why it is not in Git

`.gitignore` excludes `*.pfx`. Committing a private key to a repository — even a private one — means
everyone who ever clones it can sign packages as you, permanently, and Git history makes that hard to undo.

It also must **never** become a GitHub secret. A workflow that can read the key is a workflow that can leak
it; that is precisely why releases build on your own machine instead.

### The thumbprint is pinned

`mbiXaddin.csproj` contains:

```xml
<ManifestCertificateThumbprint>28BB254EE25047B70BC4D082165AE9D8E965FEA3</ManifestCertificateThumbprint>
```

The build looks for *that exact certificate*. A different `.pfx` — even a new one you generate yourself —
will not build until you update this line. That is deliberate: it stops a build silently signing with the
wrong identity.

### Moving it to another machine

The `.pfx` file itself is all you need — copy it to `mbiXaddin/` in the clone on the second machine. Do not
email it, do not put it in a chat, do not commit it. Use a USB stick or an encrypted transfer, and delete
any intermediate copy afterwards.

> If Windows asks for a password when you double-click the file, that password protects the private key
> inside it. **You need it only if you import the certificate into the Windows certificate store.** MSBuild
> reads the file directly during the build and does not prompt.

### When it expires (2027-03-12)

Builds stop. Nothing already installed breaks — a signature stays valid for packages signed while the
certificate was live — but you cannot publish a new release until you have a new certificate:

1. Create one (Visual Studio: project properties → Signing → *Create Test Certificate*, or PowerShell's
   `New-SelfSignedCertificate`).
2. Put the new `.pfx` in `mbiXaddin/`.
3. Update `<ManifestCertificateThumbprint>` in `mbiXaddin.csproj` to the new thumbprint.
4. Copy it to every build machine.

> Changing the certificate changes the publisher identity. Existing installations may require a manual
> uninstall and reinstall rather than updating in place. Plan this before the expiry date, not after.

---

## 4. One-time setup — GitHub side

Do this **once for the project**, not once per machine.

### Step 1 — Create the delivery token

The publishing workflows write into **other** repositories. GitHub's built-in token cannot do that.

1. `github.com` → your avatar (top right) → **Settings**
2. Bottom of the left menu → **Developer settings**
3. **Personal access tokens** → **Fine-grained tokens** → **Generate new token**

| field | value |
|---|---|
| Token name | `mbiX delivery` |
| Expiration | 1 year — **write the date in your calendar** |
| Resource owner | `muhammadbayoumi` |
| Repository access | **Only select repositories** |
| Select repositories | `mbi-addin` **and** `mbiX-hub` |

4. **Repository permissions** → **Contents** → **Read and write**
5. **Generate token**

**What you should see:** a confirmation listing **2 permissions for 2 repositories** — `Contents: Read and
write` and `Metadata: Read-only`. Metadata is added automatically and is required.

6. Copy the token. **It is shown once and never again.**

> Do **not** grant access to the source repo. The token only needs to write to the two delivery repos.

### Step 2 — Store the token as a secret

`Xadd-in` → **Settings** → **Secrets and variables** → **Actions** → **New repository secret**

```
Name:   DELIVERY_REPO_TOKEN
Secret: <paste the token>
```

**What you should see:** `DELIVERY_REPO_TOKEN` listed under Repository secrets.

The name must match **exactly** — the workflows look it up by that name.

> Paste it straight into GitHub. Never put a token in a commit, a chat message, or a screenshot. If one
> leaks: **Developer settings → Fine-grained tokens → the token → Regenerate token**, then update the
> secret. The name stays the same, so nothing else changes.

---

## 5. Per-machine setup

Repeat this on **every** machine that should be able to build releases.

### Step 1 — Install NuGet, machine-wide

`release.yml` starts with `nuget restore`. This project stores its dependency list in `packages.config`,
which MSBuild cannot restore on its own.

```powershell
mkdir C:\Tools -Force
Invoke-WebRequest -Uri https://dist.nuget.org/win-x86-commandline/latest/nuget.exe -OutFile C:\Tools\nuget.exe
```

Add it to the **machine** PATH, in an **Administrator** PowerShell:

```powershell
$m = [Environment]::GetEnvironmentVariable('Path','Machine')
if ($m -notlike '*C:\Tools*') { [Environment]::SetEnvironmentVariable('Path', "$m;C:\Tools", 'Machine') }
```

> #### ⚠️ Two mistakes to avoid here
>
> **Do not use `$env:Path`.** It is the *combined* machine and user value. Writing it back into either
> scope duplicates every entry from the other one. On the first machine set up this way, that turned 10
> user PATH entries into 34.
>
> **Do not use the `'User'` scope.** The runner is a service running as `NT AUTHORITY\NETWORK SERVICE`. It
> never sees your personal PATH. `nuget` will work when *you* type it and fail inside the workflow.
>
> Always read the same scope you write.

Close and reopen PowerShell, then verify:

```powershell
nuget help
```

**Success:** several screens of help text.

### Step 2 — Install PowerShell 7, machine-wide

The workflows use `shell: pwsh`. GitHub's runners ship it; a normal Windows machine does not.

In an **Administrator** PowerShell:

```powershell
winget install --id Microsoft.PowerShell --source winget --scope machine --accept-package-agreements --accept-source-agreements
```

Verify it landed machine-wide:

```powershell
Test-Path 'C:\Program Files\PowerShell\7\pwsh.exe'
```

**This must print `True`.**

> #### ⚠️ If it prints `False`
> winget silently installed the per-user package instead — `pwsh` resolves under
> `C:\Users\<you>\AppData\Local\Microsoft\WindowsApps\`, which the service account cannot reach. It works
> when you type `pwsh`, and the workflow still fails with `pwsh: command not found`.
>
> Re-run the command elevated with `--force` added, then check the path again.

### Step 3 — Put the certificate in place

Copy `mbiXaddin_Key.pfx` into the `mbiXaddin/` folder of your clone. See [§3](#3-the-signing-certificate-pfx).

### Step 4 — Register the runner

1. `Xadd-in` → **Settings** → **Actions** → **Runners** → **New self-hosted runner** → **Windows**
2. GitHub shows three blocks: **Download**, **Configure**, **Run**.

Run the **Download** block as shown, but put the runner somewhere stable rather than wherever your prompt
happens to be:

```powershell
mkdir C:\actions-runner -Force
cd C:\actions-runner
```

then the `Invoke-WebRequest`, checksum and extract lines exactly as GitHub gives them — the version number
changes, so copy *your* page's commands.

> Ignore the `$` at the start of each line on the page. It is a prompt marker, not part of the command.
>
> Keep the checksum line even though GitHub calls it optional. It verifies you downloaded what GitHub
> published, and this is a program that will run on your machine with permissions.

3. Run the **Configure** line, then answer:

| prompt | what to type |
|---|---|
| Enter the name of the runner group | press **Enter** |
| Enter the name of this runner | a name, or **Enter** for the machine name |
| Enter any additional labels | press **Enter** |
| Enter name of work folder | press **Enter** |
| **Run the runner as service?** | **`Y`** |
| User account for the service | press **Enter** (`NT AUTHORITY\NETWORK SERVICE`) |

> The **runner group** question is *not* asking for a name for your machine. Groups are an
> organisation-level feature and you have none — pressing Enter is the only correct answer. Typing a name
> there aborts the setup with *"Could not find any self-hosted runner group named …"*.
>
> You can leave **labels** empty: the runner already gets `self-hosted`, `Windows` and `X64` automatically,
> and `release.yml` asks for `[self-hosted, windows]`. Label matching is **not case-sensitive**, so
> `Windows` satisfies `windows`.

**Success:** `Service actions.runner.… started successfully`, and under Settings → Actions → Runners the
runner appears with a green dot and status **Idle**.

### Step 5 — Restart the service after any PATH change

The service reads its environment once, when it starts.

```powershell
Restart-Service actions.runner.*
```

### Step 6 — Prove it works before trusting it

`Xadd-in` → **Actions** → **Release** → **Run workflow** → leave **dry_run** = `true` → **Run workflow**

This builds and verifies but **publishes nothing**, and attaches the package as an artifact.

**Success:** green tick, plus an **Artifact** at the bottom of the run page. Download it and compare its
size against the last known good release — 1.0.1.73 was **5,853,725 bytes**.

---

## 6. Everyday tasks

### Change or add an icon

1. Put the image in `Icons/<ControlName>/` — one folder per ribbon control — or in `Icons/_library/` if no
   control uses it yet.
2. Edit `Icons/icons_map.json` to point at it.
3. **Make clients actually fetch it.** Pick one:
   - **one or two icons changed:** add `"ForceRefresh": true` to those entries — only they re-download;
   - **many changes:** bump the top-level `"Version"` — every client re-downloads all assets, about 4 MB.
4. Commit and push.

`publish-assets.yml` publishes to both delivery repos automatically, on GitHub's runner, with **nothing
installed on your machine**.

> #### Why step 3 is not optional
> The add-in skips the whole icon sync when the manifest `Version` is unchanged and nothing is flagged
> `ForceRefresh`. Publish without step 3 and the files land correctly but **no client ever looks at them**.
> The workflow therefore **fails on purpose** in that situation. A silent no-op is worse than a red build.

Remove the `ForceRefresh` flags once the change has gone out, or those icons re-download on every sync
forever.

### Cut a release

1. Bump the version in **two files** — they must match:

   | file | what to change |
   |---|---|
   | `Directory.Build.props` | `<addinVersion>` |
   | `mbiXaddin/Properties/AssemblyInfo.cs` | `AssemblyVersion` **and** `AssemblyFileVersion` |

2. Write the notes at the **top** of `RELEASE_NOTES.md`, under a `## <version>` heading. **This text is
   shown to end users word for word.** No file paths, no commit hashes, no internal names.
3. Commit and push.
4. Tag and push the tag:

   ```bash
   git tag v1.0.1.74
   git push origin v1.0.1.74
   ```

> Forgetting one of the two version files cannot ship: `VersionConsistencyTests` fails the build and prints
> both numbers, and `release.yml` compares the **built DLL's** version against the tag before publishing.

#### Why two files instead of one

An old-style (non-SDK) project cannot generate assembly attributes from a build property without a custom
build step, and adding one to a VSTO publishing pipeline is riskier than a test that cannot be ignored.

---

## 7. Working with more than one machine

The common case: a work machine and a home machine.

### What every machine can do with no setup at all

- Write code, run `dotnet test`, open pull requests. `ci.yml` runs on every push.
- **Change icons.** `publish-assets.yml` runs on GitHub's runners, so a push from any machine publishes
  assets with nothing installed locally.

### Releasing from a machine that is not set up

**You do not need a runner on every machine.** The runner belongs to the **repository**, not to a person or
a computer. Push a tag from your laptop in a café, and the build happens on whichever registered runner is
online.

```bash
# from ANY machine, with nothing installed
git tag v1.0.1.74
git push origin v1.0.1.74
```

The one condition: **at least one runner machine must be switched on**, with the service running. That is
why Step 4 installs it as a service rather than using `run.cmd` — it survives reboots and needs nobody
logged in.

### Adding a second full build machine

Worth doing if you want to release when the other machine is off.

1. Clone the repo:
   ```bash
   git clone https://github.com/muhammadbayoumi/Xadd-in.git
   ```
2. Install Visual Studio with the **Office/SharePoint development** workload, and Excel.
3. Do [§5 Per-machine setup](#5-per-machine-setup) — NuGet, PowerShell 7, certificate, runner.
   All of it, machine-wide.
4. Register the runner exactly the same way. **Give it a distinct name** (e.g. `HOME-PC`) so you can tell
   them apart in the Runners list.

**No extra GitHub configuration is needed.** The token and the secret are per-repository and already exist.

### How GitHub chooses between runners

Any runner whose labels satisfy `runs-on` can take the job. With two identical Windows runners:

- both online → GitHub picks either one; you cannot predict which;
- one online → that one takes it;
- none online → the job **queues silently** until one appears. It does not fail and does not warn.

### Things that must be identical on both machines

| | why |
|---|---|
| `mbiXaddin_Key.pfx` — the **same file** | The csproj pins the thumbprint; a different certificate will not build |
| PowerShell 7, machine-wide | The workflows run `shell: pwsh` |
| NuGet on the **machine** PATH | The service account cannot see your user PATH |
| Visual Studio with the Office workload | Provides the VSTO build targets |
| Excel | The build reads its type library from the registry |

### Things that do **not** need to match

Windows version, Visual Studio edition, folder layout, your Git identity. The build output is determined by
the repository, not the machine.

### Before you travel

If you are about to work from the other location and want to release from there, either leave the first
machine powered on, or finish setting up the second one first. Otherwise the tag pushes, the workflow
starts, and the job waits in the queue with no error.

---

## 8. Maintenance calendar

| date | what expires | what breaks | how long you get |
|---|---|---|---|
| **2027-03-12** | Signing certificate `mbiXaddin_Key.pfx` | Releases stop building. Installed copies keep working. | see [§3](#3-the-signing-certificate-pfx) |
| **2027-07-30** | `DELIVERY_REPO_TOKEN` | Publishing fails with an authentication error | Regenerate + update the secret, 2 minutes |
| when telemetry allows | — | Retire `mbi-addin` | — |

**The certificate expires first — about 4½ months before the token.** Renewing it changes the publisher
identity, which may force users to reinstall rather than update, so plan it well before the date rather
than discovering it on a failed build.

Set two calendar reminders now: **2027-02-01** (certificate) and **2027-07-01** (token).

---

## 9. Troubleshooting

Every row below is a failure that actually happened while setting this up.

| what you see | why | fix |
|---|---|---|
| `pwsh: command not found` | PowerShell 7 missing, or installed per-user so the service cannot see it | §5 Step 2 — verify `C:\Program Files\PowerShell\7\pwsh.exe` exists |
| `nuget : The term 'nuget' is not recognized` **in the workflow** | NuGet on the *user* PATH, not the machine PATH | §5 Step 1 — then `Restart-Service actions.runner.*` |
| `nuget` not recognised **when you type it** | Not downloaded, or the shell predates the PATH change | Check `C:\Tools\nuget.exe` exists; open a **new** window |
| `Could not find any self-hosted runner group named "…"` | A name was typed at the *runner group* prompt | Re-run `config.cmd`; press Enter at that question |
| `config.cmd/` — not recognized | The slash goes at the **front**: `./config.cmd` | — |
| Release job queues forever, no error | No runner online, or none whose labels match | Settings → Actions → Runners; start the service |
| `Invalid registration token` | Runner registration tokens expire in about an hour | Refresh the GitHub runner page for a new one |
| `Authentication failed for '...mbi-addin.git'` | `DELIVERY_REPO_TOKEN` missing, expired, or lacks one of the repos | §4 Steps 1–2 |
| Assets workflow fails: *"every client will skip this sync"* | `Version` unchanged and no `ForceRefresh` | §6 Change an icon, step 3 |
| Workflow is **green** but users see nothing | Published to a path clients do not read | Compare the manifest path per endpoint in `DELIVERY_TARGETS` |
| Update prompt returns after every restart | Manifest version ≠ the version the installed DLL reports | The two version files must match |
| Garbled characters in the update prompt | PowerShell or Python defaulted to the ANSI codepage | Keep release notes ASCII; the workflow has a tripwire |
| CI red, but all tests pass locally | `dotnet test` pointed at the solution — it exits 1 because of the VSTO project | List the test projects instead; `ci.yml` already does |
| Your user PATH suddenly has dozens of entries | `$env:Path` was written back into the `'User'` scope | §5 Step 1 warning — the callout there prints a cleaned value |

### Always check what clients actually receive

**A green tick does not mean users got it.**

```bash
curl -s https://raw.githubusercontent.com/muhammadbayoumi/mbiX-hub/main/Xadd-in/json/version.json
curl -s https://raw.githubusercontent.com/muhammadbayoumi/mbi-addin/main/version.json
```

`raw.githubusercontent.com` caches for a few minutes, so immediately after publishing it still shows the
old content. Read the API instead — it is never cached:

```bash
gh api repos/muhammadbayoumi/mbiX-hub/contents/Xadd-in/json/version.json --jq '.content' \
  | tr -d '\n' | base64 -d
```

---

## 10. The manifest contract

`version.json` is the only thing that tells a client an update exists. The code deserializes these five
names **exactly** — rename one and every client fails with *"Invalid server version."* while the build
stays green.

```json
{
  "version": "1.0.1.73",
  "url": "https://github.com/muhammadbayoumi/mbiX-hub/releases/download/v1.0.1.73/1.0.1.73.zip",
  "notes": "shown to the user word for word",
  "sha256": "…",
  "isRequired": false
}
```

- `sha256` must never be empty. An empty value silently disables the integrity check and the package still
  installs.
- `isRequired` is always written `false` by the workflow. It locks the ribbon until the user updates, so it
  stays a deliberate manual edit in the delivery repo.
- Each delivery repo gets its **own** `version.json` pointing at its **own** release asset, so neither
  endpoint depends on the other surviving.
