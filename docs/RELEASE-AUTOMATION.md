# Release automation — setup and runbook

How this add-in is built, released and delivered to users, and what you have to do to take part.

**Written for someone who has never done any of this.** Every command says what it does and what you should
see afterwards. Every trap in [§11 Troubleshooting](#11-troubleshooting) is something that actually broke
during setup, not a hypothetical.

**Setting up a second machine?** Follow the standalone checklist in
[SETUP-NEW-MACHINE.md](SETUP-NEW-MACHINE.md) — it is self-contained and does not require reading this
document first. [§6](#6-adding-another-build-machine) below explains the reasoning behind it.

---

## 0. Quick map

| you want to… | you need |
|---|---|
| Write code, run tests, open PRs | Nothing beyond Git and the SDK |
| Change an icon and ship it | Nothing — [§7](#7-everyday-tasks) |
| Release from a machine that is set up | Push a tag — [§7](#7-everyday-tasks) |
| Release from a **new** machine | [SETUP-NEW-MACHINE.md](SETUP-NEW-MACHINE.md), ~45 min |
| Understand the certificate | [§4](#4-the-signing-certificate) |

### Words used here

| term | what it means |
|---|---|
| **workflow** | An automated job GitHub runs for you, defined by a `.yml` file in `.github/workflows/`. |
| **runner** | The computer a workflow runs on. GitHub lends free ones; a **self-hosted** runner is your own machine. |
| **PAT** | Personal Access Token — a password-like string that lets a workflow act on your behalf. |
| **secret** | A value stored encrypted in GitHub. Workflows read it; people cannot. |
| **manifest** | `version.json` — the file that tells an installed add-in an update exists. |
| **ClickOnce / VSTO** | Microsoft's deployment system for Office add-ins. It requires every deployment to be signed. |

---

## 1. The two repositories

| repo | visibility | what it is |
|---|---|---|
| `muhammadbayoumi/Xadd-in` | **private** | Source of truth. Code, icons, workflows. *(renamed from `mbiXaddin`)* |
| `muhammadbayoumi/mbiX-hub` | **public** | The delivery endpoint. Four product folders, among them `Xsite`, `Xadd-in` and `Console`. |

### Why two and not one

`raw.githubusercontent.com` refuses to serve files from a **private** repository. The source repo is
private, so it can never be what an installed add-in downloads from. A separate public repo is not
duplication — it is the only way this works.

### The retired endpoint

There was a third: `muhammadbayoumi/mbi-addin`, the original delivery endpoint. **Nothing publishes to it
any more** — it is out of `DELIVERY_TARGETS` in both workflows, and the script that mirrored assets out of
it is gone.

It was retired by **freezing, not deleting**, and that distinction is load-bearing. Each installed copy asks
a URL **compiled into it**: 1.0.1.71 and older ask `mbi-addin`, 1.0.1.72 and newer ask `mbiX-hub`. You
cannot tell an old copy about a new address — it only ever learns from the old one.

Its `version.json` was left standing at **1.0.1.77**, pointing at a working release asset. So every
remaining old client still gets exactly one more update — and that update is the one that moves it onto a
build that reads `mbiX-hub`. The migration finishes itself, with nothing further to publish.

> ### ⚠️ Do not delete the `mbi-addin` repository
> Not the repo, not its `version.json`, not its `v1.0.1.77` release asset. Those three together are the
> only remaining path to a client that has not checked for updates yet. A laptop opened twice a year still
> reads it; deleting cuts those users off permanently, with no way left to reach them.
>
> Delete it only when telemetry shows **zero** devices below 1.0.1.72 in the last 90 days (`app_version`
> is sent with every event).

---

## 2. What is automated

| workflow | runs when | runs where | what it does |
|---|---|---|---|
| `ci.yml` | every push and PR to `main` | GitHub's runner | Runs the test suite |
| `publish-assets.yml` | a push touching `Icons/**` or `plans.json` | GitHub's runner | Publishes icons and plans to the delivery repo |
| `release.yml` | a `v*` tag, or you click Run | **a self-hosted runner** | Builds, signs, releases, rewrites `version.json` |

### Why `release.yml` needs your own machine

GitHub's runners cannot build this project: it resolves Excel's type library from the Windows registry, so
**Office must be installed**, and hosted runners have none.

---

## 3. Project-level setup (once, ever)

**This is already done.** It is recorded so it can be repeated or audited, not because you need to redo it.

Three secrets exist on `Xadd-in`:

| secret | what it is |
|---|---|
| `DELIVERY_REPO_TOKEN` | Fine-grained PAT with **Contents: Read and write** on `mbiX-hub` |
| `SIGNING_CERT_BASE64` | The signing certificate, exported and base64-encoded |
| `SIGNING_CERT_PASSWORD` | The password chosen when exporting it |

<details>
<summary>How the delivery token was created</summary>

`github.com` → avatar → **Settings** → **Developer settings** → **Personal access tokens** →
**Fine-grained tokens** → **Generate new token**

| field | value |
|---|---|
| Token name | `mbiX delivery` |
| Expiration | 1 year |
| Resource owner | `muhammadbayoumi` |
| Repository access | **Only select repositories** → `mbiX-hub` |
| Repository permissions | **Contents → Read and write** |

`Metadata: Read-only` is added automatically and is required. Do **not** grant access to the source repo.

The token that exists today was issued when there were two delivery repos, so it still carries write access
to `mbi-addin`. Harmless — nothing writes there — and it can simply be dropped at the next renewal.

Then `Xadd-in` → **Settings** → **Secrets and variables** → **Actions** → **New repository secret**, named
exactly `DELIVERY_REPO_TOKEN`.
</details>

> Never put a token in a commit, a chat message, or a screenshot. If one leaks: regenerate it and update
> the secret — the name stays the same, so nothing else changes.

---

## 4. The signing certificate

If you have never dealt with code signing, read this before touching anything.

### What it actually is

A `.pfx` file holds two things:

1. a **private key** — a secret number only you have;
2. a **certificate** — a public statement of who that key belongs to.

### What it does

ClickOnce refuses to install anything unsigned. During the build, MSBuild uses the private key to compute a
**digital signature** over the deployment manifests. When a user installs or updates, Windows recomputes
it. If the files changed after signing — a broken download, or tampering — the numbers disagree and
installation is refused.

**It does not encrypt anything and does not protect your source code.** It answers one question: *did this
package come from the same publisher as the last one, unmodified?*

### This project's certificate

Read out of the signed manifest of release 1.0.1.73:

| property | value |
|---|---|
| Subject | `CN=RUH-503126\User01` |
| Issuer | `CN=RUH-503126\User01` — same as Subject, so **self-signed** |
| Thumbprint | `28BB254EE25047B70BC4D082165AE9D8E965FEA3` |
| Valid | 2026-03-12 → **2027-03-12** |

**Self-signed** means no public authority vouches for it — you vouched for yourself. It satisfies
ClickOnce's requirement and proves continuity of publisher. It does **not** make Windows show a verified
publisher; users may still see an unknown-publisher warning on first install. Removing that requires a
paid certificate from a certificate authority, which is a separate decision.

### ⚠️ The thing that is easy to get wrong

`mbiXaddin.csproj` sets **both** of these:

```xml
<ManifestKeyFile>mbiXaddin_Key.pfx</ManifestKeyFile>
<ManifestCertificateThumbprint>28BB254EE25047B70BC4D082165AE9D8E965FEA3</ManifestCertificateThumbprint>
```

When a thumbprint is present, **MSBuild looks the certificate up in the Windows certificate store of the
account running the build — it does not read the `.pfx` file.** Having the `.pfx` sitting in the folder
changes nothing.

That is why the build works when *you* run it (your store has the certificate, imported once long ago) and
fails on the runner with:

```
error MSB3323: Unable to find manifest signing certificate in the certificate store.
```

The runner service runs as `NT AUTHORITY\NETWORK SERVICE`, whose store is empty.

### How this project solves it

The certificate is stored as two GitHub secrets. `release.yml` imports it into the runner account's store
before the build and **removes it again afterwards**, in a step that runs whether the build succeeded or
failed. The decoded `.pfx` is deleted in a `finally` block, so it does not survive a failed import either.

Before publishing, the workflow verifies two fingerprints of the same certificate. The Windows
thumbprint selects the signer in the project file. The SHA-256 digest of the DER certificate in
`BackgroundUpdateService.Publisher` identifies the signer the new client accepts for background updates.

<details>
<summary>How the certificate secrets were created — and how to redo them</summary>

You do **not** need the original `.pfx` password. The certificate is already in your user store with an
exportable private key, so you export it again with a **new password of your choosing**.

```powershell
$pw = Read-Host -AsSecureString "choose a NEW password for the exported file"
$c = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Thumbprint -eq '28BB254EE25047B70BC4D082165AE9D8E965FEA3' }
Export-PfxCertificate -Cert $c -FilePath "$env:TEMP\signing.pfx" -Password $pw | Out-Null
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$env:TEMP\signing.pfx")) | Set-Content "$env:TEMP\cert.b64" -NoNewline
```

Upload — note the **pipe**, not `<`; PowerShell has no input redirection:

```powershell
Get-Content "$env:TEMP\cert.b64" -Raw | gh secret set SIGNING_CERT_BASE64 --repo muhammadbayoumi/Xadd-in
gh secret set SIGNING_CERT_PASSWORD --repo muhammadbayoumi/Xadd-in
```

The second prompts for the value. Do not use `--body`: that puts the password in your shell history.

Then delete the traces immediately:

```powershell
Remove-Item "$env:TEMP\signing.pfx","$env:TEMP\cert.b64" -Force
```
</details>

### The trade-off, stated honestly

Storing a signing key as a CI secret is a normal industry pattern, and it is also a real exposure: **anyone
with write access to the repository can extract it via a workflow.**

The alternative is running the runner service under a user account whose store already holds the
certificate — no secret needed. That requires the machine's Windows password and was not available here.

For this project the exposure is bounded: the certificate is self-signed, so its only power is to sign
packages that appear to continue this publisher's line, and distributing them would also require write
access to a delivery repo. If it ever leaks, rotate the certificate and both fingerprints as described
in [§10.1](#101-renewing-the-signing-certificate).

### When it expires (2027-03-12)

Plan a manual transition before expiry. Background staging checks certificate validity on the
user's machine. Follow [§10.1](#101-renewing-the-signing-certificate) for every renewal.

---

## 5. First-machine setup

Only needed if no machine is set up yet. **One is already registered** (`RUH-503126`).

Everything below is the same as [§6](#6-adding-another-build-machine) — go there.

---

## 6. Adding another build machine

The common case: you have a work machine and want to release from home too.

### First: you may not need one

**The runner belongs to the repository, not to a person or a machine.** Push a tag from any computer with
nothing installed, and the build happens on whichever registered runner is online:

```bash
git tag v1.0.1.75
git push origin v1.0.1.75
```

The only condition is that **at least one runner machine is switched on**, with the service running. That
is why it is installed as a service rather than run from a console window.

Set up a second machine only if you want to release when the first is off.

### What the second machine does **not** need

| | why |
|---|---|
| The `.pfx` file | The certificate comes from the repository secrets at build time |
| A new PAT | `DELIVERY_REPO_TOKEN` is per-repository and already exists |
| Any GitHub configuration | Secrets are shared by every runner on the repo |

### Checklist

#### 1. Visual Studio + Excel

Install Visual Studio with the **Office/SharePoint development** workload, and Microsoft Excel.

#### 2. Clone the repo

```bash
git clone https://github.com/muhammadbayoumi/Xadd-in.git
```

#### 3. NuGet — **machine-wide**

```powershell
mkdir C:\Tools -Force
Invoke-WebRequest -Uri https://dist.nuget.org/win-x86-commandline/latest/nuget.exe -OutFile C:\Tools\nuget.exe
```

Then in an **Administrator** PowerShell:

```powershell
$m = [Environment]::GetEnvironmentVariable('Path','Machine')
if ($m -notlike '*C:\Tools*') { [Environment]::SetEnvironmentVariable('Path', "$m;C:\Tools", 'Machine') }
```

> #### ⚠️ Two mistakes to avoid
>
> **Do not use `$env:Path`.** It is the *combined* machine and user value. Writing it back into either
> scope copies every entry from the other one. Doing this once turned 10 user PATH entries into 34.
>
> **Do not use the `'User'` scope.** The runner is a service under `NT AUTHORITY\NETWORK SERVICE` and never
> sees your personal PATH. `nuget` will work when *you* type it and fail inside the workflow.
>
> Always read the same scope you write.

Open a **new** PowerShell and verify:

```powershell
nuget help
```

#### 4. PowerShell 7 — **machine-wide**

The workflows run `shell: pwsh`. GitHub's runners ship it; a normal Windows machine does not.

In an **Administrator** PowerShell:

```powershell
winget install --id Microsoft.PowerShell --source winget --scope machine --accept-package-agreements --accept-source-agreements
Test-Path 'C:\Program Files\PowerShell\7\pwsh.exe'
```

**That must print `True`.**

> #### ⚠️ If it prints `False`, or winget fails with `0x80070005`
> winget may install the **per-user** package instead, which resolves under
> `C:\Users\<you>\AppData\Local\Microsoft\WindowsApps\` — invisible to the service account. It works when
> you type `pwsh` and the workflow still fails with `pwsh: command not found`.
>
> Install the MSI directly instead — deterministic, and it writes a log you can read:
>
> ```powershell
> Invoke-WebRequest -Uri https://github.com/PowerShell/PowerShell/releases/download/v7.6.4/PowerShell-7.6.4-win-x64.msi -OutFile C:\Tools\ps7.msi
> msiexec /i C:\Tools\ps7.msi /qn /norestart /l*v C:\Tools\ps7-install.log
> Test-Path 'C:\Program Files\PowerShell\7\pwsh.exe'
> ```

#### 5. Register the runner

`Xadd-in` → **Settings** → **Actions** → **Runners** → **New self-hosted runner** → **Windows**

GitHub shows three blocks — **Download**, **Configure**, **Run**. Put the runner somewhere stable rather
than wherever your prompt happens to be:

```powershell
mkdir C:\actions-runner -Force
cd C:\actions-runner
```

then run *your page's* `Invoke-WebRequest`, checksum and extract lines — the version number changes, so
copy them from your own page.

> Ignore the `$` at the start of each line on the web page; it is a prompt marker, not part of the command.
>
> Keep the checksum line even though GitHub calls it optional. It verifies you downloaded what GitHub
> published — this is a program that will run on your machine with permissions.

Then the **Configure** line, and answer:

| prompt | what to type |
|---|---|
| Enter the name of the runner group | press **Enter** |
| Enter the name of this runner | e.g. `HOME-PC`, or **Enter** for the machine name |
| Enter any additional labels | press **Enter** |
| Enter name of work folder | press **Enter** |
| Run the runner as service? | **`Y`** |
| User account for the service | press **Enter** |

> #### ⚠️ The runner-group question is not asking for a name for your machine
> Groups are an organisation-level feature and you have none. Pressing Enter is the only correct answer.
> Typing a name aborts setup with *"Could not find any self-hosted runner group named …"*.
>
> **Labels can be left empty.** The runner automatically gets `self-hosted`, `Windows` and `X64`.
> `release.yml` asks for `[self-hosted, windows]`, and label matching is **not case-sensitive**, so
> `Windows` satisfies `windows`.

**Success:** `Service … started successfully`, and under Settings → Actions → Runners the new runner shows
a green dot and **Idle**.

#### 6. Prove it before trusting it

`Actions` → **Release** → **Run workflow** → leave **dry_run** = `true` → **Run workflow**

This builds, signs and packages but **publishes nothing**, attaching the package as an artifact.

**Success:** green tick and an artifact. On 1.0.1.74 the artifact was 5,939,470 bytes — GitHub re-compresses
artifacts, so it will not match a locally built zip byte for byte. Compare the ballpark, not the exact size.

> With two runners registered, GitHub picks whichever is free — you cannot choose. To be sure the *new* one
> is exercised, stop the other machine's service first:
> ```powershell
> Stop-Service actions.runner.*
> ```

---

## 7. Everyday tasks

### Change or add an icon

1. Put the image in `Icons/<ControlName>/` — one folder per ribbon control — or in `Icons/_library/`.
2. Edit `Icons/icons_map.json` to point at it.
3. **Make clients actually fetch it.** Pick one:
   - **one or two icons changed:** add `"ForceRefresh": true` to those entries — only they re-download;
   - **many changes:** bump the top-level `"Version"` — every client re-downloads all assets, about 4 MB.
4. Commit and push.

`publish-assets.yml` publishes to the delivery repo automatically, on GitHub's runner, with **nothing
installed on your machine**.

> #### Why step 3 is not optional
> The add-in skips the whole icon sync when the manifest `Version` is unchanged and nothing is flagged
> `ForceRefresh`. Publish without step 3 and the files land correctly but **no client ever looks at them**.
> The workflow therefore **fails on purpose**. A silent no-op is worse than a red build.

Remove the `ForceRefresh` flags once the change has gone out, or those icons re-download on every sync.

### When to release: the owner's rules

Recorded word for word on [#358](https://github.com/muhammadbayoumi/Xadd-in/issues/358). On 2026-12-14
the owner replaced the earlier rules (a release after every merge, then one release per turn) with this:
«… خلى الاصدارات لجلسة منفصلة … بحيث نقدر نعمل اصدار عندما انا اطلب وليس مع كل pr».

| rule | what it says |
|---|---|
| **R1, when** | A release is cut **only when the owner asks for one**, by the release session, following [Cut a release](#cut-a-release). Merging a PR never releases it: a PR takes no version number, and its session does not bump, tag or run `release.yml`. |
| **R2, unfinished features merge hidden** | A feature that is not finished merges Developer-only or unwired, so a release never waits for a feature. |
| **R3, the note is written in the PR** | A PR that changes what users see adds its line, written for users, under `## Unreleased` at the top of `RELEASE_NOTES.md`, and adds that heading if it is not there. A PR whose change users cannot see adds no line. |
| **R4, what blocks a release** | CI is green, the dry run is green, and the owner has done the 10-minute check on the dry run's package. A check that can only run on the first real update (like #261) goes out with the release. A change to the install or update path blocks the release until its hand checks pass (like #324). |

**The shipped paths** are `mbiXaddin/**` and the projects the add-in references (`mbiXaddin.csproj`'s
`ProjectReference`s: today `platform/mbi.platform`, `modules/stationx/mbi.stationx.core` and
`mbi.stationx.ui`). Only changes there reach users, so they decide what a release carries and what its
check covers.

### Cut a release

Done by the release session when the owner asks:

1. **Branch from today's `main`** as `claude/release-<version>`. The version is the next number after
   `main`'s `<addinVersion>`.
2. **Bump the two files.** They must match:

   | file | what to change |
   |---|---|
   | `Directory.Build.props` | `<addinVersion>` |
   | `mbiXaddin/Properties/AssemblyInfo.cs` | `AssemblyVersion` **and** `AssemblyFileVersion` |

   Then build the web window's page: `npm ci --ignore-scripts` and `npm run build` in `platform/mbi.window.web/app`,
   and commit `platform/mbi.window.web/page` if it changed. It is built in batches
   ([#1969](https://github.com/muhammadbayoumi/Xadd-in/issues/1969)), and on a branch named
   `claude/release-…` an older one fails `Web.Tests`.

3. **The notes:** in `RELEASE_NOTES.md`, rename `## Unreleased` to `## <version>`. If there is no
   `## Unreleased`, write `## <version>` with one line that says so: "Nothing you use changes in this
   update." **This text is shown to end users word for word.** No file paths, no commit hashes, no internal
   names. On a tag, `release.yml` fails if the top heading is not `## <version>`.
4. **Open the PR, then run the dry run** on its branch:

   ```bash
   gh workflow run release.yml --ref claude/release-<version> -f dry_run=true
   ```

5. **The owner's check (R4):** give the owner the dry run's artifact (`mbiXaddin-<version>`) and the check
   list, built from what changed on the shipped paths since the last tag. Wait for their word, and for
   green CI on this exact head.
6. **Merge and tag:** `git fetch origin` again. If `main` gained a shipped-path change since the dry run,
   merge `main` into the branch and run the dry run and the check again. Otherwise merge with
   `--match-head-commit <head>`, then tag the merge commit:

   ```bash
   git tag -a v<version> -m "<version>" <merge commit>   # only after the check below
   git push origin v<version>
   ```

   **Before the tag, compare the web window's page on that very commit.** `release.yml` does not, and a page task that merged
   after the branch's last CI run would ship with an older page and no word. In a checkout of `<merge commit>`, in
   PowerShell:

   ```powershell
   $env:MBI_PAGE_MUST_MATCH = '1'; dotnet test tests/Web.Tests --filter FullyQualifiedName~committed_page; Remove-Item Env:\MBI_PAGE_MUST_MATCH
   ```

   It has to say `Passed:     9`. If it fails, build the page as in step 2 in a pull request, and tag that merge instead.

7. **Check what clients receive** (see [§11](#always-check-what-clients-actually-receive)), not the Summary
   step ([#333](https://github.com/muhammadbayoumi/Xadd-in/issues/333)). Then run the after-merge steps on
   the main checkout, and record the release on #358.

> Forgetting one of the two version files cannot ship: `VersionConsistencyTests` fails the build, and
> `release.yml` compares the **built DLL's** version against the tag before publishing.

#### Why two files instead of one

An old-style (non-SDK) project cannot generate assembly attributes from a build property without a custom
build step, and adding one to a VSTO publishing pipeline is riskier than a test that cannot be ignored.

---

## 8. What a release actually does

1. Reads `addinVersion` from `Directory.Build.props`.
2. Refuses to continue unless it is **newer than every** published endpoint.
3. `nuget restore`.
4. Imports the signing certificate and verifies the project thumbprint and the client's SHA-256 certificate pin.
5. `msbuild /t:Publish`.
6. Refuses to continue unless the **built DLL** reports that exact version.
7. Zips the publish output, **excluding `setup.exe`** (the ClickOnce bootstrapper — the updater never uses
   it, and dropping it saves ~966 KB).
8. Computes SHA-256; refuses an empty hash.
9. Refuses to continue unless the module system's DLLs are packaged within their budgets (guard **G12**,
   design 2.3.2). Each catalogue module's assemblies, and `mbi.platform`, must be installed by the application
   manifest, with a digest, and within its budget. So must the web window's six files (#2674): its two
   assemblies, WebView2's two, and WebView2's loader for 64-bit and 32-bit Excel. They have no budget of their
   own; the step prints their sizes. The package may grow at most 15 % over 1.0.1.89's. It warns
   at 80 % of a budget. `mbi.platform`'s size only warns, above its budget too (#2012). A dry run runs it too. Its check is `tools/release-g12.ps1`, which CI runs on manifests
   it builds.
10. Creates a release in **each** delivery repo.
11. Writes `version.json` **at each repo's own path**, pointing at **that repo's own asset**.
12. Commits the **`mbiX-hub` copy** back to this repo's root `version.json` — the mirror. Warns and moves on
    if it cannot; the release is already out by then.
13. Removes the certificate from the store, whatever happened.

> ### The root `version.json` is a mirror — never edit it by hand
> It is not read by anything at run time. It exists so `VersionConsistencyTests` can refuse a build that is
> **below what users already have**, and so the published manifest is reviewable in a diff. Step 12 owns it.
>
> Before step 12 existed nothing wrote it: it sat at 1.0.1.74 while 1.0.1.75, .76 and .77 shipped, and the
> floor check kept passing against a three-release-old number — green, and guarding nothing.
>
> It mirrors `mbiX-hub`, which is now the only endpoint published to — see [§1](#1-the-two-repositories).

---

## 9. Maintenance calendar

| date | what expires | what breaks |
|---|---|---|
| **2027-03-12** | Signing certificate | Releases stop building. Installed copies keep working. |
| **2027-07-30** | `DELIVERY_REPO_TOKEN` | Publishing fails with an authentication error |
| when telemetry allows | — | Delete the frozen `mbi-addin` repo — nothing publishes to it, but it must stay *served* ([§1](#1-the-two-repositories)) |

**The certificate expires first — 4½ months before the token.** Renewing it changes the publisher identity,
which may force users to reinstall rather than update, so plan it early.

Set two reminders now: **2027-02-01** (certificate) and **2027-07-01** (token).

Both renewal procedures are written out in full in [§10 Renewals](#10-renewals) — the certificate one
changes the publisher identity, so read it before the day you need it.

---

## 10. Renewals

Two things expire. Both procedures are here in full so you do not have to reconstruct them under pressure.

### 10.1 Renewing the signing certificate

Do this **before** 2027-03-12, or any time the key is compromised or you move to a paid certificate.

Changing development machines alone does not require a new release certificate. Each release
runner imports the same certificate from GitHub secrets. If a local copy is lost but the release
secrets remain usable and the key is secure, continue using the release workflow. If the signing
key is lost entirely or the certificate expires, follow the steps below with a replacement.
The client reads the old public certificate from the installed manifest for comparison. The old
private key is unnecessary for this transition. Repeat the same procedure for each replacement.

> #### ⚠️ Read this first
> Every replacement certificate has a new SHA-256 fingerprint, even with the same subject or key.
> Ship the first build signed by the replacement as a **manual update**. Users may need to confirm
> the new publisher in VSTO or reinstall. That build must already pin its own signer for subsequent
> background updates.

**Step 1 — Create the new certificate.** On the machine where you keep the key, use PowerShell 7:

```powershell
$cert = New-SelfSignedCertificate `
    -Type CodeSigningCert `
    -Subject "CN=mbiX" `
    -CertStoreLocation Cert:\CurrentUser\My `
    -KeyAlgorithm RSA -KeyLength 2048 `
    -KeyExportPolicy Exportable `
    -NotAfter (Get-Date).AddYears(3)

$cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -ErrorAction Stop
$cert.Thumbprint
$cert.GetCertHashString([System.Security.Cryptography.HashAlgorithmName]::SHA256).ToLowerInvariant()
```

> `-KeyExportPolicy Exportable` is **not optional**. Without it the private key can never be exported
> again, and you could not upload it as a secret or move it to another machine. The current certificate is
> exportable, which is the only reason this project could switch to secrets without the original password.
>
> Pick a `-Subject` you are happy for users to see. The current one, `CN=RUH-503126\User01`, is a machine
> and account name — `CN=mbiX` or your company name reads better in a publisher prompt.

The two outputs identify the public certificate. Keep the private key, PFX and password out of the repository.

**Step 2 — Update both fingerprints in the same change.**

Use the first output (Windows SHA-1 thumbprint, 40 hexadecimal digits) in `mbiXaddin/mbiXaddin.csproj`:

```xml
<ManifestCertificateThumbprint>NEW-THUMBPRINT-HERE</ManifestCertificateThumbprint>
```

Leave `<ManifestKeyFile>` unchanged. Copy the second output (64 hexadecimal digits) into the
`Publisher` constant in `mbiXaddin/Infrastructure/Update/BackgroundUpdateService.cs`. This is the
SHA-256 digest of the entire DER-encoded certificate. The `sha256` field in `version.json` covers
the release ZIP and must remain separate.

**Step 3 — Export it and update the two secrets.**

```powershell
$pw = Read-Host -AsSecureString "choose a NEW password for the exported file"
Export-PfxCertificate -Cert $cert -FilePath "$env:TEMP\signing.pfx" -Password $pw | Out-Null
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$env:TEMP\signing.pfx")) | Set-Content "$env:TEMP\cert.b64" -NoNewline

Get-Content "$env:TEMP\cert.b64" -Raw | gh secret set SIGNING_CERT_BASE64 --repo muhammadbayoumi/Xadd-in
gh secret set SIGNING_CERT_PASSWORD --repo muhammadbayoumi/Xadd-in

Remove-Item "$env:TEMP\signing.pfx","$env:TEMP\cert.b64" -Force
```

The second command prompts for the value — type the same new password. Do not use `--body`; it would put
the password in your shell history.

**Step 4 — Verify before releasing anything.**

```bash
git add mbiXaddin/mbiXaddin.csproj mbiXaddin/Infrastructure/Update/BackgroundUpdateService.cs
git commit -m "chore: renew the signing certificate"
git push
```

Select the branch with both changes under `Actions` → **Release** → **Run workflow** and keep
**dry_run = true**. The import step stops before MSBuild if either
fingerprint disagrees with the signing certificate. A missing or malformed `Publisher` also stops the build.

**Step 5 — Test the transition on Windows.** Start with the old client. Confirm that a valid package
signed by the replacement takes the manual route, even if a client encounters it with
`"isBackground": true`. An invalid signature, mismatched manifest signers or a corrupt payload must
block installation. After accepting the new signer, test a second build signed with that certificate
and confirm that background staging works again. Repeat this test on each rotation.

When the release is authorized, leave `"isBackground": false` for the first build with the new
signer. Follow [§12](#12-the-manifest-contract) to opt in on a later release.

**Step 6 — Update the calendar.** Note the new expiry and set a reminder six weeks before it.

<details>
<summary>If the old certificate is gone and builds already fail</summary>

Use the replacement certificate for steps 1–6. Warn users that this update may require an interactive
installation. Test with an expired old certificate as well as a still-valid one.
</details>

---

### 10.2 Renewing the delivery token

Do this **before** 2027-07-30, or immediately if the value is ever exposed — in a screenshot, a commit, a
chat message, or a shared screen.

**The fast path — regenerate in place.** The token keeps its name, scopes and repository list, so nothing
else needs changing:

1. `github.com` → avatar → **Settings** → **Developer settings**
2. **Personal access tokens** → **Fine-grained tokens**
3. Click **mbiX delivery** → **Regenerate token**
4. Choose an expiry — **write the new date down** — and confirm
5. Copy the new value (**shown once**)

Then replace the secret:

```powershell
gh secret set DELIVERY_REPO_TOKEN --repo muhammadbayoumi/Xadd-in
```

It prompts for the value — paste it there. The old value stops working the moment you regenerate, so do
both steps together.

**If you create a brand-new token instead** — same settings as the original:

| field | value |
|---|---|
| Resource owner | `muhammadbayoumi` |
| Repository access | **Only select repositories** → `mbiX-hub` |
| Repository permissions | **Contents → Read and write** |

`Metadata: Read-only` appears automatically. Do **not** grant access to the source repo — the workflows
already run inside it and use the built-in token for that.

**Verify it works** without touching a release: `Actions` → **Publish assets** → **Run workflow**.

That job clones and pushes to the delivery repo, so it exercises the token end to end. If the token is
wrong you get:

```
remote: Invalid username or token
fatal: Authentication failed for '.../mbiX-hub.git'
```

> If the assets workflow refuses with *"every endpoint already publishes Version …"*, that is the icon
> guard, not the token — it means there is nothing new to publish. Test with a real release instead, or
> bump the manifest `Version` when you next change an icon.

---

## 11. Troubleshooting

Every row is a failure that actually happened during setup.

| what you see | why | fix |
|---|---|---|
| `error MSB3323: Unable to find manifest signing certificate` | The build reads the certificate **store**, not the `.pfx`; the runner account's store is empty | §4 — the workflow imports it from secrets |
| `pwsh: command not found` | PowerShell 7 missing, or installed per-user | §6 step 4 — `C:\Program Files\PowerShell\7\pwsh.exe` must exist |
| winget install fails `0x80070005` | It removed the per-user package then could not write machine-wide | §6 step 4 — use the MSI |
| `nuget` not recognised **in the workflow** | On the *user* PATH, not the machine PATH | §6 step 3, then `Restart-Service actions.runner.*` |
| `nuget` not recognised **when you type it** | Not downloaded, or the shell predates the PATH change | Check `C:\Tools\nuget.exe`; open a **new** window |
| Service will not start: *"unable to log on … password is incorrect"* | The account was changed to a user whose password is unknown (Windows Hello PIN ≠ password) | Revert: `sc.exe config <svc> obj= "NT AUTHORITY\NETWORK SERVICE"` then `Start-Service` |
| The service is not in `services.msc` | It sorts by **display name** — look under **G**: *GitHub Actions Runner (…)* | — |
| `Could not find any self-hosted runner group named "…"` | A name was typed at the *runner group* prompt | Re-run `config.cmd`; press Enter there |
| `config.cmd/` — not recognized | The slash goes at the **front**: `./config.cmd` | — |
| `Invalid registration token` | Runner registration tokens expire in about an hour | Refresh the GitHub runner page |
| Release job queues forever, no error | No runner online, or none whose labels match | Settings → Actions → Runners; start the service |
| `Authentication failed for '...mbiX-hub.git'` | `DELIVERY_REPO_TOKEN` missing, expired, or lacks the repo | §3 |
| Assets workflow: *"every client will skip this sync"* | `Version` unchanged and no `ForceRefresh` | §7 |
| Workflow **green** but users see nothing | Published to a path clients do not read | Check the per-repo manifest path in `DELIVERY_TARGETS` |
| Update prompt returns after every restart | Manifest version ≠ the version the installed DLL reports | The two version files must match |
| Garbled characters in the update prompt | PowerShell or Python defaulted to the ANSI codepage | Keep release notes ASCII; the workflow has a tripwire |
| CI red, tests pass locally | `dotnet test` pointed at the solution — exits 1 via the VSTO project | List the test projects; `ci.yml` already does |
| Your user PATH suddenly has dozens of entries | `$env:Path` written into the `'User'` scope | §6 step 3 warning |

### The pattern behind most of these

Three separate failures had the same root cause: **the runner service does not run as you.** It runs as
`NT AUTHORITY\NETWORK SERVICE`, which has its own PATH, its own certificate store, and no access to
anything installed only for your account. When something works in your terminal and fails in the workflow,
check the scope first.

### Always check what clients actually receive

**A green tick does not mean users got it.**

```bash
curl -s https://raw.githubusercontent.com/muhammadbayoumi/mbiX-hub/main/Xadd-in/json/version.json
```

`raw.githubusercontent.com` caches for a few minutes, so right after publishing it still shows the old
content. Read the API instead — never cached:

```bash
gh api repos/muhammadbayoumi/mbiX-hub/contents/Xadd-in/json/version.json --jq '.content' \
  | tr -d '\n' | base64 -d
```

---

## 12. The manifest contract

Clients read `version.json` from the delivery repo. The workflow resets both flags to `false`
for each release so users can choose when to update from the ribbon.

```json
{
  "version": "1.0.1.77",
  "url": "https://github.com/muhammadbayoumi/mbiX-hub/releases/download/v1.0.1.77/1.0.1.77.zip",
  "notes": "shown to the user word for word",
  "sha256": "…",
  "isRequired": false,
  "isBackground": false
}
```

### Enable background updates for one release

The Package step runs `tools/verify-release-root.ps1` on the publish directory,
on the staged copy and on the completed ZIP before calculating its digest.
Each directory must have one non-empty, regular `mbiXaddin.vsto` at the root.
The ZIP must contain exactly one `<version>/mbiXaddin.vsto`. A second copy under
`Application Files/mbiXaddin_<version_with_underscores>/` cannot satisfy this check.
If this fails, rebuild the publish output. Never promote or rename a nested copy.

1. After publishing, check the version and ZIP link in
   [`mbiX-hub/Xadd-in/json/version.json`](https://github.com/muhammadbayoumi/mbiX-hub/blob/main/Xadd-in/json/version.json).
   Every update requires the four-part version, matching hub release URL and 64-digit hexadecimal
   SHA-256 digest generated by the workflow. Missing digests and the old skip values are rejected.
2. In that file, set `"isBackground": true` and leave `"isRequired": false`. Use JSON booleans
   without quotes. The root `version.json` in this repo is a mirror.
3. [Verify what clients receive](#always-check-what-clients-actually-receive). To return to the
   usual ribbon flow for future checks, set `isBackground` back to `false`.

Clients that predate this flag ignore it. Ship the supporting client through the usual update flow
first. A missing `isBackground` keeps that flow. A required update (`"isRequired": true`) takes priority
and locks the ribbon until the user updates. Windows and VSTO still enforce trust on each machine.

### Manual and required updates

The ribbon and the required-update pane share one operation. A required release needs a click.
If another Excel process holds the update lock, the required update stays in force. Retry after
the other process finishes. A completed deployment prevents duplicate installs. An error
retry checks the current offer. Changing the version, ZIP digest, URL or requirement asks for
confirmation again. An optional offer releases the required-update lock on the ribbon.

Both routes verify the ZIP digest, publisher, root deployment manifest, application manifest,
version and payload before publishing. Retry an interrupted download from the pane. If the
incoming package fails verification, publish a corrected signed release with its matching digest.
When the downloaded bytes match the published digest but the package is malformed or its
signature is invalid, the same version and digest stay rejected across Excel sessions. A
network interruption, different downloaded bytes or an incorrect clock does not permanently
reject the published package.

The add-in also checks the registered source. Missing registration, a missing or damaged
local manifest or payload, and an interrupted deployment can require manual recovery.
The updater verifies the incoming package in isolation, preserves the existing files and
asks you to review the incoming certificate. The same review applies to [certificate
rotation](#101-renewing-the-signing-certificate). Compare the SHA-256 fingerprint with
the publisher's copy before confirming. The updater downloads the ZIP again and checks the
approved fingerprint. An expired installed certificate can be replaced this way. An expired
incoming certificate fails verification. Never approve a signer by editing `version.json`.

- For a registered source under `%LOCALAPPDATA%\MBI\mbiXaddin\Updates\<session>\<version>`,
  same-certificate updates keep the existing deployment URL and switch the root manifest atomically.
  The preceding manifest remains in `mbiXaddin.vsto.previous` beside the registered file.
- For optional background updates on that managed source, the client runs the installed
  [VSTO installer](https://learn.microsoft.com/en-us/visualstudio/vsto/deploying-an-office-solution-by-using-clickonce)
  with `/Install "<registered manifest>" /Silent` while Excel is running. Both signatures
  must match the pinned publisher. Office can prepare the ClickOnce cache before the next
  startup. The version already running in Excel keeps serving open workbooks.
  Manual and required updates keep their existing user-initiated flow.
- A silent install cannot grant trust. On a known failure the client verifies and restores
  the previous manifest, keeps the downloaded files for recovery and offers a manual update.
  If the outcome or source is uncertain, check the registered location and let any installer
  finish before attempting repair. Never change trust settings to suppress a prompt.
- For recovery, a certificate change or a source outside this layout, the updater uses a new
  folder and starts VSTOInstaller only after confirmation.
  The updater waits for its exit code and verifies the registered URL and the files again.
  On cancellation, trust refusal or an unexpected URL, investigate the error and retry from the
  pane. An existing subscription at another URL may require separate maintenance.
- A first installation from Downloads or another folder chosen in the website instructions
  needs a transition through the add-in's **Update** button. Review the publisher and finish
  the interactive installation. Confirm the new version and the managed source in a fresh
  Excel process before expecting unattended staging. Keep the original folder through this step.
- No update uninstalls the add-in, clears ClickOnce or deletes other subscription folders.

**Update Ready** appears after the silent installer exits successfully and the registered
deployment passes verification. Only a new Excel process can confirm which version loaded.
Existing clients may still show Office's progress window when first upgrading to a version
with this feature. **Restart Excel** shows instructions. The user
saves workbooks and closes Excel normally. ClickOnce checks the local manifest on the next load.
The updater keeps the last publication policy in the Updates folder independently of the registered source.
Offline startup reads it before enabling cached data. It cannot authorize installation.
Before switching the registered manifest, the updater checks for a changed publication
under the same lock that records the feed. A decision about an inaccessible source survives
a later feed change. Withdrawing a newer requirement also releases the earlier receipt's lock.
If the feed reverts to the running version, the old receipt no longer requests a restart
or blocks the ribbon, including on offline startup. See the recovery steps below.
An already open Excel process also releases its ribbon when it reads the withdrawal saved
by another process. It still reports an offline or unverified check until it reaches the feed.
For a new source, the updater records the candidate both in Updates and beside the new
manifest before VSTOInstaller starts, so a missing registration cannot start a second install.
If the result is unknown, finish the installer and reopen Excel to confirm activation. The updater
records a successful exit and matching registration even if Excel has started closing.
If activation is still unconfirmed, a newer corrected release can be installed manually
after the tracked installer exits. It requires fresh confirmation and a new source.
A pending receipt beside the manifest records the source, release, package and manifest hashes.
Checks reverify the signed files against the registered location before showing readiness again.
If a fresh Excel process started after the receipt was written and still loads the older
version, an online check offers manual repair at a new source. An Excel process already
open when staging finished continues to show restart instructions. A missing or damaged
installed application manifest or payload also requires a manual recovery.
Older installers unpacked a second deployment manifest inside the version payload.
That legacy copy must be identical to the signed registered manifest. It is never
used to select a source or to replace a missing root manifest.
If the published digest changes for the same version, the updater remembers the conflict and
withholds readiness even offline. Restore the matching publication or publish a newer corrected
release for manual recovery. Changing the flag alone cannot undo a completed switch.

#### Withdraw a release before activation

Restore the complete feed for the last known-good release, including its original URL
and digest. Turning off background staging only affects future transfers. Clients need to
observe the withdrawal. A client that has already loaded the withdrawn build needs a
higher corrected release. The same applies once VSTO has cached the new version, even
before a restart. The client records the manifest hash in `.cached` and refuses to roll
back that subscription by replacing the source manifest alone. The separate `.activated`
record still requires a verified load. Do not reuse the withdrawn version for different bytes.

The updater invalidates the archived offers above the restored version under the publication
lock. This decision survives an inaccessible registration, another process holding the update
lock and a later mandatory correction. If the feed is older than a prepared build, the
updater checks the pending receipt and verifies the signed backup against the actual
running version, pinned publisher and payload. It rechecks the registration, publication
and other sessions before atomically restoring the running manifest. Both payloads stay
on disk. The client then evaluates the replacement offer against its own version.

For example, a client on 1.0.1.88 that prepared 1.0.1.90 can still install 1.0.1.89
after 1.0.1.90 is withdrawn. A client on 1.0.1.89 stays there, even if the feed returns
to 1.0.1.88. A verified load is recorded independently of the feed, including on an
offline check. An older process cannot roll back that activation.

If the source cannot be confirmed, let any installer finish, save workbooks and close
other Excel sessions normally. Check again before restarting the remaining session.
Do not accept a restart prompt from an older instance until it has checked the new policy.
If another process still holds the lock, the next check can retry using the saved withdrawal.
A missing or unverified backup requires a verified installation. A newer correction can
use a separate source after publisher confirmation.

#### Recovery when the add-in does not start

1. Save workbooks and close all Excel processes normally. Let VSTOInstaller finish. Keep
   the original source, its `.previous`, `.pending` and application folders together.
2. Read the `Manifest` value under
   `HKCU\Software\Microsoft\Office\Excel\Addins\mbiXaddin`. Record the location without
   personal data. Do not edit it. If the source is missing, outside the managed layout
   or has no verified backup, use the official corrected installer and its trust prompt.
3. When the pane is available after reopening, check for an update and follow manual
   recovery from the pane. If the add-in still cannot load, obtain a known-good signed ZIP
   from the publisher and compare its SHA-256 with the independently published digest.
   Extract to a new folder and use the root deployment manifest. Check the publisher
   before accepting the installer. If ClickOnce reports an existing subscription at another
   URL, stop and use Office add-in maintenance with the recorded source. Never clear
   the cache, remove another subscription, rename an unverified backup or bypass trust.
4. Reopen Excel. Confirm the loaded version and the registered source. Record any prompt.
   A downloaded package or a successful installer exit alone does not prove activation.

#### Retention after confirmed activation

The running version, registered manifest and stored release digest must agree. A valid
signed previous deployment must also be present. The updater keeps both releases, keeps
any unconfirmed payload and only removes verified payloads older than the previous one
within this registration's `Application Files` folder. Each running add-in holds a temporary
file in Updates until it exits. Another add-in session, a missing local marker, an installer
or an unresolved install marker defers cleanup. Before deleting any files the updater
checks the entire retired payload for locks. One locked file defers the folder until
a later check, even in the same process. A `.retiring` marker records the signed application
manifest digest until removal completes. If interrupted, cleanup verifies the signature
and every remaining file against that inventory before resuming. It removes the application
manifest last. Unknown folders, modified payloads, links and extra files are left for inspection.
Separate subscriptions
from publisher changes or manual repairs need their own maintenance after checking which
sources are still registered. Never remove a session solely because of its age.

Before enabling this for users, test on Windows with two signed builds. Install the supporting
build through the regular updater, leave a workbook open while the next build stages, then close
Excel normally. Check the new version on launch, verify that the registered URL did not change
and check for trust prompts. Repeat with a regular release between two background releases.
