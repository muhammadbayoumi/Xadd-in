# Release automation — setup and runbook

How this add-in is built, released and delivered to users, and what you have to do to take part.

**Written for someone who has never done any of this.** Every command says what it does and what you should
see afterwards. Follow it top to bottom the first time. Afterwards you only need
[Everyday tasks](#5-everyday-tasks).

---

## 0. Before you start

**Time:** about 30 minutes, once.

**You need, on the machine you will build releases from:**

- Visual Studio with the **Office/SharePoint development** workload
- Microsoft Excel installed
- `mbiXaddin/mbiXaddin_Key.pfx` present *(it is gitignored — get it from whoever has it)*
- A GitHub account with admin access to the three repositories

**If you only want to write code or change icons, you need none of that.** Skip to
[§6 Working with more than one developer](#6-working-with-more-than-one-developer).

### Words used here

| term | what it means |
|---|---|
| **workflow** | An automated job GitHub runs for you. Defined by a `.yml` file in `.github/workflows/`. |
| **runner** | The computer a workflow runs on. GitHub lends you free Linux/Windows ones; a **self-hosted** runner is your own machine. |
| **PAT** | Personal Access Token. A password-like string that lets a workflow act on your behalf. |
| **secret** | A value stored encrypted in GitHub. Workflows can read it; people cannot. |
| **manifest** | `version.json` — the small file that tells an installed add-in that an update exists. |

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
| `publish-assets.yml` | a push that touches `Icons/**` or `plans.json` | GitHub's runner | Publishes icons and plans to both delivery repos |
| `release.yml` | a `v*` tag, or you click Run | **your machine** | Builds the add-in, creates the releases, rewrites `version.json` |

### Why `release.yml` must run on your machine

GitHub's runners **cannot** build this project:

- The project reads Excel's type library from the Windows registry, so **Office must be installed**.
  GitHub's runners have no Office.
- Signing needs `mbiXaddin_Key.pfx`, which is deliberately not in the repository and must never be
  uploaded as a secret.

The other two workflows need neither, so they run on GitHub's free runners.

---

## 3. One-time setup

### Step 1 — Create the delivery token

The publishing workflows write into **other** repositories. GitHub's built-in token cannot do that, so you
create one that can.

1. Go to `github.com` → click your avatar (top right) → **Settings**
2. Scroll to the bottom of the left menu → **Developer settings**
3. **Personal access tokens** → **Fine-grained tokens** → **Generate new token**

Fill it in:

| field | value |
|---|---|
| Token name | `mbiX delivery` |
| Expiration | 1 year — **write the date in your calendar** |
| Resource owner | `muhammadbayoumi` |
| Repository access | **Only select repositories** |
| Select repositories | `mbi-addin` **and** `mbiX-hub` |

4. Open **Repository permissions**, find **Contents**, set it to **Read and write**
5. Click **Generate token**

**What you should see:** a confirmation listing **2 permissions for 2 repositories** — `Contents:
Read and write` and `Metadata: Read-only`. Metadata is added automatically and is required.

6. Copy the token. **It is shown once and never again.**

> Do **not** grant access to the source repo. The token only needs to write to the two delivery repos.

### Step 2 — Store the token as a secret

1. Go to the `Xadd-in` repository → **Settings**
2. Left menu → **Secrets and variables** → **Actions**
3. **New repository secret**

```
Name:   DELIVERY_REPO_TOKEN
Secret: <paste the token>
```

4. **Add secret**

**What you should see:** `DELIVERY_REPO_TOKEN` listed under Repository secrets.

The name must match **exactly** — the workflows look it up by that name.

> Paste it straight into GitHub. Never put a token in a commit, a chat message, or a screenshot. If one
> does leak, regenerate it: **Developer settings → Fine-grained tokens → the token → Regenerate token**,
> then update the secret. The name stays the same, so nothing else changes.

### Step 3 — Install NuGet

`release.yml` starts with `nuget restore`. This project stores its dependency list in `packages.config`,
which MSBuild cannot restore on its own.

**3a. Create a folder for command-line tools:**

```powershell
mkdir C:\Tools -Force
```

**3b. Download NuGet into it:**

```powershell
Invoke-WebRequest -Uri https://dist.nuget.org/win-x86-commandline/latest/nuget.exe -OutFile C:\Tools\nuget.exe
```

*(~8 MB, from NuGet's official distribution site.)*

**3c. Add that folder to your PATH** — this is what lets you type `nuget` from anywhere:

```powershell
$userPath = [Environment]::GetEnvironmentVariable('Path','User')
[Environment]::SetEnvironmentVariable('Path', "$userPath;C:\Tools", 'User')
```

> #### ⚠️ Read the two lines above carefully
> It is tempting to write `$env:Path + ';C:\Tools'` instead. **Do not.** `$env:Path` is the *combined*
> machine-wide and user PATH. Writing that whole thing back into the **user** variable copies every
> machine entry into your personal one — a silent duplication that grows each time and can eventually
> exceed the length limit. Always read the `'User'` value, and write the `'User'` value.
>
> If you already did it the wrong way, this prints a cleaned value you can set:
> ```powershell
> $u = [Environment]::GetEnvironmentVariable('Path','User')
> $m = [Environment]::GetEnvironmentVariable('Path','Machine')
> if ($u.StartsWith($m)) { ($u.Substring($m.Length).TrimStart(';')) } else { 'No machine prefix found.' }
> ```

**3d. Close PowerShell and open it again** — a PATH change only reaches *new* windows.

**3e. Verify:**

```powershell
nuget help
```

**What you should see:** several screens of help text.
**If you see "not recognized":** the new window did not pick up the PATH, or `nuget.exe` is not actually in
`C:\Tools`. Check with `Get-ChildItem C:\Tools`.

### Step 4 — Register the self-hosted runner

Do this on the machine with Visual Studio, Excel and the `.pfx`.

1. Go to the `Xadd-in` repository → **Settings**
2. Left menu → **Actions** → **Runners**
3. **New self-hosted runner** → choose **Windows**

GitHub now shows three blocks of commands: **Download**, **Configure**, **Run**. Copy and run them in that
order, in PowerShell. They include a registration token, so use the ones GitHub shows *you* — they are not
reusable from another machine.

During the **Configure** step (`config.cmd`) you are asked four questions:

| prompt | what to type |
|---|---|
| Enter the name of the runner group | press **Enter** |
| Enter the name of this runner | press **Enter** |
| **Enter any additional labels** | **`windows`** ← type this |
| Enter name of work folder | press **Enter** |

> #### ⚠️ The labels question is the one that matters
> `release.yml` asks for a runner labelled `[self-hosted, windows]`. GitHub adds `self-hosted` for you;
> `windows` it does not. If you miss it, release jobs sit in the queue **forever, with no error message** —
> nothing fails, nothing runs, and there is no clue why.
>
> You can fix it afterwards: Settings → Actions → Runners → click the runner → edit its labels.

**4a. Start it.** Either in the foreground, which stops when you close the window:

```powershell
.\run.cmd
```

or as a Windows service, which starts automatically after a reboot — **recommended**:

```powershell
.\svc.cmd install
.\svc.cmd start
```

**What you should see:** in Settings → Actions → Runners, your runner appears as **Idle** with a green dot.

> The runner clones the repository into its own work folder. It never touches the copy you edit in.

### Step 5 — Prove it works before you trust it

Run the release workflow in a mode that builds everything but publishes nothing.

1. `Xadd-in` → **Actions** tab
2. Left list → **Release**
3. **Run workflow** → leave **dry_run** ticked (`true`) → **Run workflow**

**What you should see:** a green tick, and at the bottom of the run page an **Artifact** containing the
built package.

Download it and check its size. The last hand-built release, 1.0.1.73, was **5,853,725 bytes**. A close
number means the automation produces what a manual build produces.

**If it fails,** open the failed step and read the log — [§7 Troubleshooting](#7-troubleshooting) covers
every failure seen so far.

---

## 4. You are done

From now on, releasing is:

```bash
git tag v1.0.1.74
git push origin v1.0.1.74
```

---

## 5. Everyday tasks

### Change or add an icon

1. Put the image in `Icons/<ControlName>/` — one folder per ribbon control — or in `Icons/_library/` if no
   control uses it yet.
2. Edit `Icons/icons_map.json` to point at it.
3. **Make clients actually fetch it.** Pick one:
   - **one or two icons changed:** add `"ForceRefresh": true` to those entries — only they re-download;
   - **many changes:** bump the top-level `"Version"` — every client re-downloads all assets, about 4 MB.
4. Commit and push.

That is all. `publish-assets.yml` publishes to both delivery repos automatically, on GitHub's runner, with
**nothing installed on your machine**.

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
   shown to end users word for word** — write it for them, not for developers. No file paths, no commit
   hashes, no internal names.
3. Commit and push.
4. Tag and push the tag:

   ```bash
   git tag v1.0.1.74
   git push origin v1.0.1.74
   ```

The workflow builds, packages, creates a release in both delivery repos, and rewrites each `version.json`.

> Forgetting one of the two version files cannot ship: `VersionConsistencyTests` fails the build and prints
> both numbers. There is also a guard inside `release.yml` that compares the **built DLL's** version against
> the tag before anything is published.

#### Why two files instead of one

An old-style (non-SDK) project cannot generate assembly attributes from a build property without a custom
build step, and adding one to a VSTO publishing pipeline is riskier than a test that cannot be ignored.

---

## 6. Working with more than one developer

### With no setup at all, any developer can:

- Write code, run `dotnet test`, open pull requests. `ci.yml` runs on every push.
- **Change icons.** `publish-assets.yml` runs on GitHub's runners, so any developer's push publishes assets
  with nothing installed locally.

### Only releases need the runner

**The runner belongs to the repository, not to a person.** Once *one* machine hosts it, **any** developer
can cut a release from anywhere — push a tag, and the build happens on the runner's machine.

A second developer needs **no** Visual Studio, **no** Office, **no** certificate.

The only condition: **that machine must be switched on with the runner running.** Install it as a service
(Step 4a) so it survives reboots.

### Adding a second build machine

Register another runner the same way, with the same `windows` label. Jobs go to whichever is free, so
releases keep working when one machine is off.

Each extra machine needs Visual Studio with the Office workload, Excel, `nuget.exe` on `PATH`, and a copy of
`mbiXaddin_Key.pfx` placed in `mbiXaddin/`. **Transfer the certificate out of band** — never commit it,
never store it as a secret.

### What a new developer should read first

1. This document.
2. `Directory.Build.props` — why there is exactly one version number.
3. `mbiXaddin/Core/endpoints.json` — every remote URL, with a comment explaining why it is embedded.

---

## 7. Troubleshooting

Every row below is a failure that actually happened while building this.

| what you see | why | fix |
|---|---|---|
| Release job sits in the queue forever, no error | Runner is missing the `windows` label | Settings → Actions → Runners → edit labels |
| `nuget : The term 'nuget' is not recognized` | NuGet not downloaded, or PATH change not picked up | Step 3 — and open a **new** PowerShell window |
| `Authentication failed for '...mbi-addin.git'` | `DELIVERY_REPO_TOKEN` missing, expired, or lacks one of the repos | Steps 1–2 |
| Assets workflow fails: *"every client will skip this sync"* | `Version` unchanged and no `ForceRefresh` | Everyday tasks → Change an icon, step 3 |
| Workflow is **green** but users see nothing | Published to a path clients do not read | Compare the manifest path per endpoint in `DELIVERY_TARGETS` |
| Update prompt returns after every restart | Manifest version ≠ the version the installed DLL reports | The two version files must match |
| Garbled characters in the update prompt | PowerShell or Python defaulted to the ANSI codepage | Keep release notes ASCII; the workflow has a tripwire |
| CI red, but all tests pass locally | `dotnet test` was pointed at the solution — it exits 1 because of the VSTO project | List the test projects instead; `ci.yml` already does |

### Always check what clients actually receive

**A green tick does not mean users got it.** Check the endpoint a client reads:

```bash
curl -s https://raw.githubusercontent.com/muhammadbayoumi/mbiX-hub/main/Xadd-in/json/version.json
curl -s https://raw.githubusercontent.com/muhammadbayoumi/mbi-addin/main/version.json
```

`raw.githubusercontent.com` caches for a few minutes. Immediately after publishing it will still show the
old content — read the API instead, which is never cached:

```bash
gh api repos/muhammadbayoumi/mbiX-hub/contents/Xadd-in/json/version.json --jq '.content' \
  | tr -d '\n' | base64 -d
```

---

## 8. Maintenance calendar

| when | what expires | what breaks |
|---|---|---|
| **~March 2027** | Signing certificate `mbiXaddin_Key.pfx` *(verify the exact date — the file is password-protected)* | Releases stop building |
| **July 2027** | `DELIVERY_REPO_TOKEN` | Publishing fails with an auth error |
| when telemetry allows | — | Retire `mbi-addin` |

The certificate expires **first**. Renew it before the token.

---

## 9. The manifest contract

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
