# Oxygen and MBI Window — architecture and rollout plan

**For review · 25 December 2026.** This proposal covers shared UI across websites, browser extensions and desktop add-ins. It does not authorize migration or change any shipped product. Excel passed the local smoke test. Civil 3D and standalone AutoCAD still need runtime verification.

## Questions for reviewers

1. Can a single Oxygen navigation control serve a plain page, an extension and a React shell without exposing product details or requiring React everywhere?
2. Is the split between window state, module state and document identity safe when the user changes an active workbook or drawing?
3. What evidence would rule out in-process WebView2 in any host? Check installation, permissions, keyboard focus, native ownership, runtime compatibility and rollback.
4. How should we reconcile the sidebar width rule with drag-to-hide before an implementation ships?

## Proposed architecture

Extend Oxygen from a design reference and generated packs into a framework-independent library that owns shared controls and their behavior. A web page, a Manifest V3 extension and a React desktop window can all consume its web implementation. Build MBI Window as one of those consumers, with a React + TypeScript renderer running locally in WebView2 and a thin .NET owner in each process. Prove the same build in Excel, AutoCAD and Civil 3D before replacing any production screen. Use English sample content, blank test documents and isolated preferences. Never save a workbook or drawing during this test.

| Owner | Owns | Must stay out |
|---|---|---|
| Oxygen | Roles, typography, states, buttons, menus, selects, lists, reusable page layouts, accessible interaction, keyboard, motion, responsive behavior, reusable empty/error patterns, performance budgets, examples and regression tests | Project data, native handles, per-user storage |
| MBI Window | Window layout, panel composition, navigation history, native chrome, host shortcuts, resizing, settings composition and preference persistence. Uses Oxygen for controls and patterns | Product names, geometry, workbook tables, Autodesk types, its own copies of controls |
| Native host | Native window ownership and lifetime, document identity, thread dispatch, commands, undo, capabilities, approved bridge operations | Product pages and theme copies |
| Xadd-in, RebarX and StationX | Their own navigation contributions, pages, commands, settings and domain services | Branching the shell or duplicating its buttons and navigation |
| Composition root | Which products are available in this installation and which capability each requires | Dependencies between unrelated products |

An application can compose one or several products. A host is where the code runs. A product is what the user is working on. Three hosts and three products do not imply nine UI projects.

## Window and data lifetime

- Follow [Xadd-in #1174](https://github.com/muhammadbayoumi/Xadd-in/issues/1174) for the combined Excel add-in. [ShellHost](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/platform/mbi.platform/Hosting/ShellHost.cs#L12-L19) currently scopes windows by module and workbook. The proposed model uses one modeless window per running suite instance. A second press brings it forward. Change the active module in place. A separately launched product can own its own instance of the same shell. Never reparent a single HWND across processes.
- Keep view state per (application instance, immutable document identity, module). A switch saves the outgoing view and rebinds the incoming one. No background write may target whichever document happens to be active when it completes. On close, cancel work and dispose subscriptions. Until this contract is tested, the probe has no document actions.
- Shared user preferences cover appearance, font, accessibility and language. Window geometry and panel state belong to an application or workspace. Product preferences belong to their module. Project engineering settings belong to the project and never propagate to other projects. The lab saves only the selected light or dark mode in isolated storage.
- Keep the existing RebarX and StationX engines. Extract neutral inputs and outputs only where real adapters need them. No Excel dependency in AutoCAD. Civil-specific types live behind an optional Civil adapter loaded only by Civil. File export via mbi.cad is independent of editing the active DWG.
- Retain the independent [mbi.window.core](https://github.com/muhammadbayoumi/Xadd-in/tree/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/platform/mbi.window.core) for window rules. NavigationHistory and command state already exist. A host sends page identity and available actions. Oxygen renders the row consistently. The product supplies labels, routes and actions. Migrate each existing behavior once, without mirroring state machines in C# and TypeScript.

## One change across products

For example, a navigation row stays selected while the pointer moves over it. Arrow keys move focus. Enter or Space changes the current page. A disabled row is skipped. The shared component enforces these transitions. The consumer supplies item IDs, labels and the destination for each selection.

1. In Oxygen, treat a component as implementation, appearance, states, accessible semantics, keyboard and pointer transitions, localization, examples, test data and a change record. Provide framework-neutral Web Components using native HTML semantics, CSS variables and TypeScript. React binds data and events. A plain page uses the same registered element. No product writes its own hover or selected rule. Use native Windows and Office controls where the platform requires them and test equivalent behavior there.
2. Publish a small core and individually importable components. A navigation list, an action menu, a single-choice select and a searchable combobox have different accessibility contracts. Share styling and testing foundations, preserve those distinctions. Put page templates, forms, settings layouts, validation, loading, empty, retry and error patterns above primitives. Preserve project workflows, data and copy in their respective products.
3. For the first cross-product slice, promote only the navigation primitive after approval of the visual states. Add an Oxygen gallery and test the default state, hover on a selected row, disabled, keyboard focus, long text, RTL, high contrast, zoom, 320–480 px side panels and large windows. Measure bytes, rendering, keyboard latency and retained memory against baselines before setting budgets. Promote buttons and Select next using [ScrapeX #2082](https://github.com/muhammadbayoumi/ScrapeX/issues/2082). Do not silently change 20 native selects.
4. Block new local substitutes in migrated scope with lint rules for raw duplicate controls, forbidden local styling, generated-file drift, a version compatibility check and visual/behavior tests. Keep a dated exception list for legacy components during migration. Add the failing example to Oxygen first, fix it once, then run each consuming surface against the same fixture. Include a test that deliberately reintroduces the fault.
5. Under the proposed release process, each website pins one Oxygen version for its entire build. For 100 pages in one site, changing the pin and rebuilding once updates all pages using the component. Across independent deployments, the Oxygen release opens one automated upgrade PR per consumer. Owner review, CI, release and rollback happen per consumer. A new optional feature is available to all. Using it in a new workflow takes a product decision. Existing copies stay on their previous version until shipped. Never load arbitrary mutable UI code from a remote server into Office, CAD or an extension.
6. Share the preference schema, valid settings, defaults and presentation in Oxygen. MBI Window can store a user-level choice shared across its modules. A website and an extension have separate storage and permissions. Cross-device or cross-product personal settings sync would need a separate opt-in identity and storage design. It is outside this trial.

## Installation goal

- No separate MBI desktop executable, background service, localhost web server or Node installation on the user's computer. Ship compiled web assets with each add-in. Excel keeps a signed [VSTO ClickOnce manifest](https://learn.microsoft.com/en-us/visualstudio/vsto/deploying-an-office-solution-by-using-clickonce?view=vs-2022). Opening the manifest directly assumes its prerequisites are installed.
- For Autodesk, plan a signed .bundle containing the compatible DLLs and local assets. Detect installed products and exact runtime versions. Test per-user ApplicationPlugins and IT-managed distribution with normal trust policy. Keep SECURELOAD unchanged and document any trust or administrator prompts.
- For ScrapeX, package local JS/CSS in the [Manifest V3 extension](https://developer.chrome.com/docs/extensions/reference/manifest/content-security-policy). Websites use their normal build and deployment. Existing engine installation is outside scope.

### When WebView2 is missing

**Owner-approved flow for Excel, AutoCAD and Civil 3D.** Check for a usable Microsoft Edge WebView2 Runtime when the user asks to open MBI Window. If available, open the requested page immediately, including offline. Only a missing runtime triggers the following dialog. Render it with native host controls so it works before WebView2 starts.

> **Microsoft Edge WebView2 is required**
>
> MBI Window requires Microsoft Edge WebView2 Runtime to display its interface.
>
> Download and install it from Microsoft's official website, then try again.
>
> **Download from Microsoft**　 **Retry**　 **Cancel**

| Action | Expected behavior |
|---|---|
| Download from Microsoft | Open the [official Microsoft download page](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) in the default browser. Direct the user to **Evergreen Bootstrapper**. The user chooses whether to run Microsoft's installer. Keep the dialog available for Retry. |
| Retry | Check again without opening the browser. If the runtime is available, close the dialog and open the requested page once, provided the original document is still available. Otherwise keep the dialog open. |
| Cancel, Escape or close | Dismiss the dialog and return focus to the host. Leave the workbook or drawing unchanged and keep unrelated commands available. |

The add-in ships no installer executable, requests no elevation and never downloads or runs an installer automatically. Microsoft's [Evergreen Bootstrapper](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution) requires internet access and selects the device architecture. It supports per-user installation. If installation is blocked by policy or the machine is offline, direct the user to IT for deployment and allow a later retry. Report other initialization errors separately to avoid an unnecessary installation loop.

**Stage 3 acceptance tests, pending on each host.** Use a standard account. Verify offline startup with the runtime present, the native dialog when absent, the exact Microsoft destination, Retry before and after installation, Cancel and reopen, and a blocked download. Verify that changing or closing the document while installing cannot redirect the request to another document. The earlier Excel test covered an installed runtime only.

## Evidence from the local feasibility study

These are observations from an isolated development environment. The prototype, signing material, machine logs and application binaries are outside this review. The component is a candidate for Oxygen. Neither Oxygen nor ScrapeX has shipped it.

| Target | Observed result | Remaining work |
|---|---|---|
| React, plain HTML and a permission-free Manifest V3 test extension | One shared navigation implementation produced the same selection color, font, row height, radius and padding. Keyboard activation and hover kept exactly one current row. | Test the actual ScrapeX surfaces after approval. Verify accessibility, real workloads and performance separately. |
| Repeated navigation fixture | 100 loads of one template with varying inputs across four packs. A deliberately duplicated selection failed the check. | Exercise distinct production pages and establish performance baselines. |
| Excel x64, VSTO and WebView2 | A signed development add-in ran inside Excel with a blank read-only workbook. The UI acknowledged its host, switched modules, collapsed and restored the sidebar, changed theme and restored it. Excel exited normally and the test registration was removed. | An earlier run lost the UI thread during a callback, and another stalled on shutdown. Retest the corrected dispatcher and close sequence with real commands and multiple documents. |
| Civil 3D 2026 | The isolated host opened a blank drawing. No command log or UI acknowledgement arrived before timeout. | Inspect startup and NETLOAD prompts in a supervised session. Confirm the Civil API and normal exit. The failure cause is unknown. |
| Standalone AutoCAD | The adapter compiled against the installed managed APIs. Only Civil 3D was registered as an installed Autodesk CAD product on the test machine. | Run on an independent AutoCAD installation. A [Civil workspace](https://www.autodesk.com/support/technical/article/caas/sfdcarticles/sfdcarticles/Start-shortcut-Civil-3d-as-AutoCAD-is-not-available.html) cannot establish this result. |

For each desktop rerun, record the host product and build, exact runtime, payload hash, command entry, web acknowledgement, state changes, capture and clean shutdown. A new payload requires a fresh comparison across hosts. Production migration stays on hold if any host fails this test.

## Build sequence and stop conditions

| Stage | Small deliverable | Required evidence to proceed |
|---|---|---|
| 0 · Inventory | Record Oxygen pin, existing window/session rules, install paths and host runtime versions | No replacement of existing add-in registration or production files |
| 0a · Shared component | Prove the Oxygen implementation works with React, plain JS and a permission-free MV3 fixture | One selected row, keyboard and pointer parity. Observe a deliberate regression fail |
| 1 · Host feasibility | One offline web payload identified by its hash, a signed development VSTO host, one managed Autodesk command and a Civil API check | For each host, native identity, UI handshake, module switch, preference round trip, screenshot and clean close. Build alone is insufficient |
| 2 · Lifecycle | Real ribbon/commands reopen the same window. Test document change, focus return, close and reopen, two workbooks and two drawings | Keyboard focus, no stale state or writes, no leaks, no host hang or leftover registrations |
| 3 · Distribution | Separate packages by installed host and supported runtime. Signed per-user install and rollback | Run the [WebView2 checks](#when-webview2-is-missing) on a clean machine. Cover IT policy and x86 Excel if supported. Never relax host security |
| 4 · Shell | Oxygen controls in React, sidebar, title bar, optional contextual inspector, settings and search. Implement native frame behaviors | Approve visual comparisons at minimum and normal size, 100/125/150/200% DPI, keyboard, screen reader, high contrast, both packs and both modes |
| 5 · Two clients | RebarX Cage joints read-only and a small StationX page inside the same shell | Both consume the package with no module condition inside it. The same preference carries over and the project values stay isolated |
| 6 · Pilot | Replace one route behind a switch, retain existing native route during pilot | Tests, rollback, review, pilot sign-off, then migrate by page. Keep a tested fallback |

Review and land each step separately. Proceed beyond stage 1 only after all three hosts pass. If a host cannot meet the requirements, return to architecture review before expanding the shell. During the pilot, a regression in document binding, keyboard handling or host stability switches the route back to the current implementation.

## Source and release strategy

Use [Oxygen](https://github.com/muhammadbayoumi/oxygen/tree/e7b66338af488e06ebedfb3daf4202a601c5a956) as the home of shared controls. Its [consumer register](https://github.com/muhammadbayoumi/oxygen/blob/e7b66338af488e06ebedfb3daf4202a601c5a956/consumers/registry.json) lists Xadd-in with a null declaration. Link the [existing Xadd-in declaration](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/oxygen.json) and onboard ScrapeX as a distinct consumer. Verify the [second consumer release rule](https://github.com/muhammadbayoumi/oxygen/blob/e7b66338af488e06ebedfb3daf4202a601c5a956/CHANGELOG.md) first.

[ScrapeX design assets](https://github.com/muhammadbayoumi/ScrapeX/tree/53a18cdbe1c7276e8d1e72decf9eed35ade838a1/design) already serve the web UI and extension through [one sync tool](https://github.com/muhammadbayoumi/ScrapeX/blob/53a18cdbe1c7276e8d1e72decf9eed35ade838a1/tools/sync_design_assets.py). Its [Supabase source](https://github.com/muhammadbayoumi/ScrapeX/blob/53a18cdbe1c7276e8d1e72decf9eed35ade838a1/design/supabase.NOTICE.txt) uses the same upstream commit. Confirm Oxygen release delivery independently. Generate CSS variables directly from versioned Oxygen packs with the original notices. The local experiment used verified generated C# only as an interim build input.

Version MBI Window as one package, initially within the existing platform or an isolated workspace. Publish the renderer, contracts and .NET integration from one release with contract tests. Extract a dedicated repository when the second independently released client needs it. Existing consumers pin versions. The proposed release automation opens upgrade PRs with screenshots and compatibility tests. No runtime pull from GitHub and no public release of product code through Oxygen.

Keep software updates separate from preference synchronization. In production use a user-scoped versioned preference store with atomic field updates, cross-process notification, migration and recovery. A preference must not change a project. Use a small typed bridge with protocol version, origin checks, capability allowlist, document IDs, request IDs, cancellation and validation on both sides. Never expose COM, arbitrary native objects, eval or file access to web content.

## Reference and test boundaries

- [Oxygen v0.1.4](https://github.com/muhammadbayoumi/oxygen/tree/e7b66338af488e06ebedfb3daf4202a601c5a956) and the Xadd-in design profile. [Rules 0028–0031](https://github.com/muhammadbayoumi/oxygen/blob/e7b66338af488e06ebedfb3daf4202a601c5a956/sources/mandates.json) cover the frame, Claude structure, pack sources and sidebar. The requested resizable sidebar with a maximum width and a drag-to-hide threshold conflicts with the fixed width in 0031. Keep drag behavior in the study until the shared rule is reconciled. The probe checks only collapse/restore.
- [Appearance study](https://github.com/muhammadbayoumi/Xadd-in/pull/1953) supplies the General theme behavior. Code palettes stay inside their two Code pickers. They do not become navigation entries. Light and dark are the two modes exercised by the host probe. It is not a replacement for the Appearance sheet.
- The host probe uses a standard Windows diagnostic frame for the native lifetime test. Custom title bar, window controls, menus and styling fidelity are a later reviewed surface. Do not merge this frame as production UI.
- [Microsoft WebView2 threading](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/threading-model), [Autodesk .NET libraries](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-DevGuide/files/GUID-267E68C8-AD2D-4F7F-87DF-831018D56CDB.htm), [Autodesk deployment and trust](https://help.autodesk.com/view/OARX/2026/ENU/?guid=GUID-5E50A846-C80B-4FFD-8DD3-C20B22098008). Target the installed builds first. Even point updates can change the .NET runtime.
