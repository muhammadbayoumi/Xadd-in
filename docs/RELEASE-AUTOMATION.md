# Release automation — setup and runbook

How this add-in is built, released and delivered, and what a developer has to do to take part.

Written for someone who has never set any of it up. Follow it top to bottom the first time; afterwards
only [Everyday tasks](#everyday-tasks) matters.

---

## 1. The three repositories

| repo | visibility | what it is |
|---|---|---|
| `muhammadbayoumi/Xadd-in` | **private** | Source of truth. Code, icons, workflows. *(renamed from `mbiXaddin`)* |
| `muhammadbayoumi/mbiX-hub` | **public** | Delivery endpoint for the ecosystem. Four product folders: `Xsite`, `Xadd-in`, `ScrapeX`, `Console`. |
| `muhammadbayoumi/mbi-addin` | **public** | **Legacy** delivery endpoint. Still live. |

### Why three, and not one

`raw.githubusercontent.com` does not serve private repositories. The source repo is private, so it can
never be what an installed add-in fetches from. A separate public repo is the architecture, not
duplication.

### Why `mbi-addin` still exists

Every installed client asks a URL that is **compiled into its assembly**. Clients on 1.0.1.71 and older
read `mbi-addin`; 1.0.1.72 and later read `mbiX-hub`. There is no way to tell an old client about a new
address — it has to update first, and it learns about updates from the old address.

> **Do not delete `mbi-addin`.** Retire it only when telemetry shows no device below 1.0.1.72 in the last
> 90 days (`app_version` is sent with every event). A laptop opened twice a year still reads it.

---

## 2. What is automated

| workflow | trigger | runs on | does |
|---|---|---|---|
| `ci.yml` | every push + PR to `main` | GitHub-hosted | Runs the test suite |
| `publish-assets.yml` | push touching `Icons/**` or `plans.json` | GitHub-hosted | Publishes icons + plans to both delivery repos |
| `release.yml` | `v*` tag, or manual | **self-hosted** | Builds the add-in, creates the releases, rewrites `version.json` |

### Why `release.yml` needs your own machine

A GitHub-hosted runner **cannot** build this project:

- `mbiXaddin.csproj` resolves Excel's type library from the Windows registry (`HKCR\TypeLib`), which
  requires Office to be installed. Hosted runners have no Office.
- `SignManifests=true` needs `mbiXaddin_Key.pfx`, which is gitignored and must never become a secret.

So the build runs on a machine that already has Visual Studio, Excel and the certificate.

### Why `ci.yml` lists projects instead of the solution

`dotnet test mbiXaddin.slnx` **passes every test and still exits 1** — the solution includes the VSTO
project, which the dotnet CLI cannot build at all (MSB4019). A job pointed at the solution is red forever.
Do not "simplify" it back.

---

## 3. One-time setup

### 3.1 Create the delivery token

Both publishing workflows write to repos other than this one. `GITHUB_TOKEN` cannot do that.

1. `github.com` → your avatar → **Settings**
2. Bottom of the left menu → **Developer settings**
3. **Personal access tokens** → **Fine-grained tokens** → **Generate new token**

| field | value |
|---|---|
| Token name | `mbiX delivery` |
| Expiration | 1 year — **write the date down** |
| Resource owner | `muhammadbayoumi` |
| Repository access | **Only select repositories** |
| Select | `mbi-addin` **and** `mbiX-hub` |

4. **Repository permissions** → **Contents** → **Read and write**
   *(`Metadata: Read-only` is added automatically and is mandatory.)*
5. **Generate token**, then copy the value — **it is shown once**.

> Do not select the source repo here. The token only needs to write to the two delivery repos.

### 3.2 Store it as a secret

`Xadd-in` → **Settings** → **Secrets and variables** → **Actions** → **New repository secret**

```
Name:   DELIVERY_REPO_TOKEN
Secret: <paste>
```

The name must match exactly — the workflows read it by that name.

> Paste it straight into GitHub. Never put it in a commit, a chat, or a screenshot.

### 3.3 Install NuGet

`release.yml` starts with `nuget restore`. The project uses `packages.config`, so the `packages/` folder
must be restored before MSBuild will build.

1. Download <https://dist.nuget.org/win-x86-commandline/latest/nuget.exe>
2. ```powershell
   mkdir C:\Tools -Force
   ```
   Move `nuget.exe` into `C:\Tools`, then:
   ```powershell
   [Environment]::SetEnvironmentVariable('Path', $env:Path + ';C:\Tools', 'User')
   ```
3. **Close and reopen PowerShell**, then verify:
   ```powershell
   nuget help
   ```

**Success:** help text prints. If you get "not recognised", the PATH edit did not apply — reopen the shell.

### 3.4 Register the self-hosted runner

Do this on the machine that has Visual Studio, Excel and `mbiXaddin_Key.pfx`.

`Xadd-in` → **Settings** → **Actions** → **Runners** → **New self-hosted runner** → **Windows**

GitHub shows three blocks of commands — Download, Configure, Run. Run them in order.

During `config.cmd`:

| prompt | answer |
|---|---|
| runner group | Enter (default) |
| runner name | Enter (default) |
| **additional labels** | **`windows`** |
| work folder | Enter (default) |

> **The labels line is the one that matters.** `release.yml` requests `[self-hosted, windows]`.
> `self-hosted` is added automatically; `windows` is not. Miss it and jobs queue **forever with no error**.

Then either run it in the foreground:

```powershell
.\run.cmd
```

or install it as a service so it survives reboots:

```powershell
.\svc.cmd install
.\svc.cmd start
```

**Success:** the runner shows **Idle** with a green dot under Settings → Actions → Runners.

> The runner checks the repo out into its own work folder. It does **not** touch your working copy.

### 3.5 Prove it works before trusting it

`Actions` → **Release** → **Run workflow** → leave `dry_run` = **true** → **Run workflow**

This builds and verifies but **publishes nothing**, and attaches the package as an artifact. Download it and
compare its size against the last hand-made release (1.0.1.73 was 5,853,725 bytes). Close numbers mean the
automation produces what your hand produces.

---

## 4. Everyday tasks

### Change or add an icon

1. Put the image under `Icons/<ControlName>/` (a folder per ribbon control) or `Icons/_library/`.
2. Edit `Icons/icons_map.json`.
3. **Make clients actually fetch it** — one of:
   - **one or two icons:** add `"ForceRefresh": true` to those entries (only they re-download);
   - **many changes:** bump the top-level `"Version"` (every client re-downloads all assets, ~4 MB).
4. Commit and push.

`publish-assets.yml` publishes to both delivery repos automatically. **No local setup needed** — it runs on
a GitHub-hosted runner.

> If you skip step 3, the workflow **fails on purpose**: with an unchanged `Version` and no `ForceRefresh`,
> `IconService` skips the sync entirely and no client would ever see the change. A silent no-op is worse
> than a red build.

Remove the `ForceRefresh` flags once the change has gone out, or they re-download on every sync.

### Cut a release

1. Bump the version in **two** files — they must match:
   - `Directory.Build.props` → `<addinVersion>`
   - `mbiXaddin/Properties/AssemblyInfo.cs` → `AssemblyVersion` **and** `AssemblyFileVersion`
2. Write the release notes at the **top** of `RELEASE_NOTES.md` under a `## <version>` heading.
   That text is shown verbatim to end users — write it for them.
3. Commit and push.
4. Tag:
   ```bash
   git tag v1.0.1.74
   git push origin v1.0.1.74
   ```

The workflow builds, packages, creates a release in both delivery repos and rewrites each `version.json`.

> Forgetting one of the two version files does not ship a bug: `VersionConsistencyTests` fails the build and
> names both numbers.

### Why two version files

A legacy (non-SDK) project cannot generate assembly attributes from an MSBuild property without a custom
build step, and adding one to a VSTO publish pipeline is riskier than a test that cannot be ignored.

---

## 5. Working with more than one developer

### What every developer can do with no setup at all

- Write code, run `dotnet test`, open PRs. `ci.yml` runs on every push.
- **Change icons.** `publish-assets.yml` runs on GitHub-hosted runners, so any developer's push publishes
  assets to both delivery repos with nothing installed locally.

### What requires the runner

Only `release.yml` — because only it builds the VSTO project.

**The runner is a shared resource, not a per-developer one.** It is registered to the repository, so once
*one* machine hosts it, **any** developer can cut a release: push a tag from anywhere, and the build happens
on the runner's machine.

The only condition: **that machine must be powered on and the runner running.** Install it as a service
(§3.4) so it survives reboots.

### Adding a second build machine

Register another runner the same way, with the same `windows` label. Jobs go to whichever is free, so
releases keep working when one machine is off.

Each additional machine needs:

- Visual Studio with the **Office/SharePoint development** workload
- Microsoft Excel installed
- `mbiXaddin_Key.pfx` placed in `mbiXaddin/` — it is **gitignored**, so transfer it out of band
  (never commit it, never put it in a secret)
- `nuget.exe` on `PATH`

### What a new developer should read first

1. This document.
2. `Directory.Build.props` — why there is one version number.
3. `mbiXaddin/Core/endpoints.json` — every remote URL, and the comment explaining why it is embedded.

---

## 6. Troubleshooting

Each of these has actually happened.

| symptom | cause | fix |
|---|---|---|
| Release job queues forever, no error | Runner missing the `windows` label | Re-run `config.cmd`, or edit labels in Settings → Runners |
| `nuget restore` — command not found | NuGet not on `PATH` | §3.3 |
| `Authentication failed for '...mbi-addin.git'` | `DELIVERY_REPO_TOKEN` missing, expired, or lacking a repo | §3.1–3.2 |
| Assets workflow fails: "every client will skip this sync" | `Version` unchanged and no `ForceRefresh` | Everyday tasks → Change an icon, step 3 |
| Workflow is green but clients see nothing | Published to a path clients do not read | Check the manifest path per endpoint in `DELIVERY_TARGETS` |
| Update prompt reappears after every restart | Manifest version ≠ the version the installed DLL reports | Both version files must match; the workflow guards this |
| Garbled characters in the update prompt | PowerShell/Python defaulting to the ANSI codepage | Keep release notes ASCII; the workflow has a tripwire |
| CI red but all tests pass locally | `dotnet test` pointed at the solution (exits 1 via the VSTO project) | Enumerate the test projects — `ci.yml` already does |

### Verify what clients actually receive

Never trust the green tick alone. Check the endpoint a client reads:

```bash
curl -s https://raw.githubusercontent.com/muhammadbayoumi/mbiX-hub/main/Xadd-in/json/version.json
curl -s https://raw.githubusercontent.com/muhammadbayoumi/mbi-addin/main/version.json
```

`raw.githubusercontent.com` caches for a few minutes. Right after publishing, read the API instead:

```bash
gh api repos/muhammadbayoumi/mbiX-hub/contents/Xadd-in/json/version.json --jq '.content' \
  | tr -d '\n' | base64 -d
```

---

## 7. Maintenance calendar

| when | what | if ignored |
|---|---|---|
| **~March 2027** | Signing certificate `mbiXaddin_Key.pfx` expires *(verify the exact date — the file is password-protected)* | Releases stop building |
| **July 2027** | `DELIVERY_REPO_TOKEN` expires | Publishing fails with an auth error |
| when telemetry allows | Retire `mbi-addin` | — |

The certificate expires first. Renew it before the token.

---

## 8. Manifest contract

`version.json` is the only thing that tells a client an update exists. `UpdateService.ServerManifest`
deserializes these five names **exactly** — a rename makes every client fail with "Invalid server version."
while the build stays green.

```json
{
  "version": "1.0.1.73",
  "url": "https://github.com/muhammadbayoumi/mbiX-hub/releases/download/v1.0.1.73/1.0.1.73.zip",
  "notes": "shown verbatim to the user",
  "sha256": "…",
  "isRequired": false
}
```

- `sha256` must never be empty — an empty value disables integrity checking and the package still installs.
- `isRequired` is always written `false` by the workflow. It locks the ribbon until the user updates, so it
  stays a deliberate manual edit in the delivery repo.
- Each delivery repo gets its **own** `version.json` pointing at its **own** release asset, so neither
  endpoint depends on the other surviving.
