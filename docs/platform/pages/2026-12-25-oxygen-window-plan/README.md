# Oxygen and MBI Window — architecture and rollout plan

> **[Owner’s decision on 2026-12-26](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085921982)**
>
> RebarX will move to a WebView2 window in two steps.
>
> 1. Keep the native window in use while testing a real RebarX drawing page on two monitors with different display scaling.
> 2. Only if the test passes, migrate one page at a time.
>
> If the test fails and there is no sound fix, return the decision to the owner.

**Original proposal · 25 December 2026.** This proposal covers shared UI across websites, browser extensions and desktop add-ins. It does not authorize migration or change any shipped product. Excel passed the local smoke test. Civil 3D and standalone AutoCAD still need runtime verification.

## Ten principles for review

Use these principles when reviewing each [affected change](#incremental-work-in-every-affected-pr). They guide design today. Building an additional platform requires a separate decision.

<div dir="rtl" lang="ar">

### ما الذي يجب أن نأخذه في الحسبان من الآن؟

أوصي بإضافة المبادئ التالية للخطة قبل اعتمادها النهائي.

- استقلال كل مشروع عن البرنامج الذي يستضيفه.
- استقلال كل مشروع عن المشاريع الأخرى، مع إمكانية تجميعها.
- منع محركات الحسابات من الاعتماد على Windows أو Excel أو Autodesk.
- فصل بيانات المشروع عن طريقة تخزينها.
- توفير نموذج بيانات موحّد قابل للإصدار والترقية.
- فصل MBI UI المشترك عن خصائص MBI Window الخاصة بسطح المكتب.
- تصميم الواجهات بصورة Responsive من البداية.
- دعم اختلاف إمكانيات كل منصة، بحيث تظهر الوظائف المتاحة فقط.
- اختبار إمكانية تشغيل المحركات خارج Excel ضمن اختبارات المشروع.
- عدم فرض وجود سيرفر أو إنترنت على نسخة سطح المكتب.

### رأيي النهائي

لو أنا ببني المشروع من البداية برؤيتك الحالية، هعتبر **RebarX وStationX منتجات مستقلة، وExcel وAutoCAD وRevit والويب منصات لتشغيلها، وOxygen نظام التصميم الموحد بينها.**

كده لما تقرر بعد سنتين تعمل RebarX Web، يكون الجزء الأكبر من العمل متعلقًا بتوصيله بالمنصة الجديدة وتجربة الاستخدام المناسبة لها، مع الاحتفاظ بالمحرك ومنطق العمل والمكونات المشتركة.

مش مطلوب نبني أي منصة إضافية حاليًا. المطلوب إن قراراتنا النهارده تحافظ على إمكانية إضافتها مستقبلًا.

</div>

## Portability scope

**Owner-approved direction, for architecture review.** Apply the boundaries below to new work from the start. The current feasibility study covers only the shared window in Excel, AutoCAD and Civil 3D. A successful window test would establish that the host can display it. It would leave product integration, editing and distribution to separate decisions.

| Future option to keep open | Design choice today | Deferred until separately requested |
|---|---|---|
| RebarX and StationX together or separately | Compose either module or both at startup. Each module owns its workflows, settings and data. | Combining products, splitting packages or changing how they ship |
| Move a module to CAD or offer it in Excel and CAD | Let each host supply document access and supported actions to the same use cases. Keep desktop work local and usable offline. | Production CAD adapters, document editing and live Excel–CAD synchronization |
| Revit add-in | Keep element identity, transaction handling and command scheduling inside a Revit adapter. | Revit SDK integration, BIM mappings and deployment |
| Full web application | Keep the UI independent of WebView2. Pass plain, versioned project data across the application boundary. | Choosing server-side .NET or browser WebAssembly, hosting and account services |
| Mobile web, installable PWA or native Android and iOS | Design for narrow layouts, touch, keyboard and accessible controls. Keep desktop window features optional. | Mobile packaging, native integrations, offline synchronization and app distribution |

These options guide design reviews. They add no platform builds, dependencies, servers, delivery commitments or acceptance tests for unrequested platforms. The existing three-host feasibility requirement still applies.

## Questions for reviewers

1. Can a single Oxygen navigation control serve a plain page, an extension and a React shell without exposing product details or requiring React everywhere?
2. Is the split between window state, module state and document identity safe when the user changes an active workbook or drawing?
3. What evidence would rule out in-process WebView2 in any host? Check installation, permissions, keyboard focus, native ownership, runtime compatibility and rollback.
4. How should we reconcile the sidebar width rule with drag-to-hide before an implementation ships?
5. Could either module run alone or alongside the other without an Excel dependency in its use cases? Will the [incremental review checklist](#incremental-work-in-every-affected-pr) prevent new coupling?

## Proposed architecture

Extend Oxygen from a design reference and generated packs into a framework-independent library that owns shared controls and their behavior. A web page, a Manifest V3 extension and a React desktop window can all consume its web implementation. Build reusable MBI UI in React and TypeScript on top of Oxygen. MBI Window hosts that UI locally in WebView2 with a thin .NET owner in each desktop process. Prove the same build in Excel, AutoCAD and Civil 3D before replacing any production screen. Use English sample content, blank test documents and isolated preferences. Never save a workbook or drawing during this test.

| Owner | Owns | Must stay out |
|---|---|---|
| Oxygen | Roles, typography, states, buttons, menus, selects, lists, reusable page layouts, accessible interaction, keyboard, motion, responsive behavior, reusable empty/error patterns, performance budgets, examples and regression tests | Project data, native handles, per-user storage |
| MBI UI | Responsive panel layouts, navigation, settings views and shared presentation using Oxygen | Window handles, WebView2 calls, native shortcuts and product-specific rules |
| MBI Window | Desktop frame, resizing, desktop shortcuts and placement. Connects MBI UI to native services and existing window rules | Product data, duplicated UI logic and copies of Oxygen controls |
| Native host | Native window ownership and lifetime, document identity, thread dispatch, commands, undo, capabilities, approved bridge operations | Product pages and theme copies |
| Xadd-in, RebarX and StationX | Their own pages, commands, settings, workflows and business rules. Each application layer coordinates its use cases and calls its own core. | Direct host or storage calls from the core and use cases, or a dependency on another product |
| Host and storage adapters | Map host documents and persisted data to the operations and models requested by each product | Decisions about engineering calculations and product workflows |
| Composition root | Which products are available in this installation and which capability each requires | Dependencies between unrelated products |

Use **Clean Architecture with ports and adapters**. Dependencies point inward. Each product defines its use cases and the operations they need. The host implements those operations. Keep [RebarX Core](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/modules/rebarx/mbi.rebarx.core/mbi.rebarx.core.csproj#L4-L17) and [StationX Core](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/modules/stationx/mbi.stationx.core/mbi.stationx.core.csproj#L4-L17) independent of one another, Windows, WinForms, Excel, Autodesk SDKs and storage. Keep both engines and their use cases testable outside the host with small in-memory fixtures.

For example, a RebarX use case asks for piles by project identity. The Excel adapter maps table rows to that module's data model. A future drawing adapter could supply the same inputs from drawing objects. The calculation and its tests stay the same. Give each module a versioned project schema, stable identifiers, explicit units and migration tests for earlier samples. Keep file formats, databases and remote transport behind the storage boundary. Do not require a server for desktop work.

Expose actions through explicit host capabilities. Show only actions supported in the current context, and recheck capability and document identity before execution. Opening the same product in two hosts does not imply a shared live document or automatic synchronization.

## Incremental work in every affected PR

When a change touches an area below, use that change to remove a concrete dependency or complete a missing shared capability. Keep the existing route working. Limit the change to the behavior under development. A change elsewhere carries no unrelated migration work.

| Area and current coupling | Action when touched | Evidence for the reviewer |
|---|---|---|
| RebarX UI uses [WinForms](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/modules/rebarx/mbi.rebarx.ui/mbi.rebarx.ui.csproj#L31) and [workbook tables and result sheets](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/modules/rebarx/mbi.rebarx.ui/RebarXModule.cs#L70-L87) | Move the affected operation into a RebarX use case that accepts project data. Keep cell reads, sheet writes and form events at the edges. | Run the use case on a sample project without Excel or a form. Check the existing Excel result. |
| StationX UI uses [WinForms](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/modules/stationx/mbi.stationx.ui/StationXModule.cs#L4) and [the active workbook](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/modules/stationx/mbi.stationx.ui/StationXModule.cs#L64) | Extract the changed workflow from the form. Pass plain input to StationX and return results a host can display or export. | Run the workflow without a workbook, UI thread or RebarX dependency. Check the current host route. |
| Module contracts expose [WorkbookRef and a window handle](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/platform/mbi.platform/Modules/EntryContext.cs#L12-L23), [IWorkbookTables](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/platform/mbi.platform/Modules/IWorkbookTables.cs#L10-L19) and [IResultSheets](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/platform/mbi.platform/Modules/IResultSheets.cs#L10-L26) | Define the smallest host-neutral operation needed by the change. Wrap the existing Excel contract in an adapter and migrate callers incrementally. Keep workbook types out of new shared signatures. | Exercise the contract with an in-memory implementation and the Excel adapter. Include an unavailable capability and a document switch. |
| Oxygen has shared packs and rules. Its reusable component library is incomplete. | Reuse the existing component when available. For a gap or defect, add the missing state or interaction and its regression case in Oxygen once. Link the Oxygen change and consume the reviewed version. | Show the affected state in the gallery and consumer. Check keyboard, pointer, focus and responsive behavior. Reject a duplicate product-specific implementation. |

**Review checklist for each affected PR**

- [ ] Identify the affected row, the dependency removed or shared behavior completed, and the tests that demonstrate it.
- [ ] Verify that the change adds no new host dependency to shared code and preserves the existing user workflow.
- [ ] If part of the old coupling must remain, explain why, identify its boundary and record the next small step. Avoid a broad rewrite or a placeholder adapter for an unrequested host.

## Window and data lifetime

- Follow [Xadd-in #1174](https://github.com/muhammadbayoumi/Xadd-in/issues/1174) for the combined Excel add-in. [ShellHost](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/platform/mbi.platform/Hosting/ShellHost.cs#L12-L19) currently scopes windows by module and workbook. The proposed model uses one modeless window per running suite instance. A second press brings it forward. Change the active module in place. A separately launched product can own its own instance of the same shell. Never reparent a single HWND across processes.
- Keep view state per (application instance, immutable document identity, module). A switch saves the outgoing view and rebinds the incoming one. No background write may target whichever document happens to be active when it completes. On close, cancel work and dispose subscriptions. Until this contract is tested, the probe has no document actions.
- Shared user preferences cover appearance, font, accessibility and language. Window geometry and panel state belong to an application or workspace. Product preferences belong to their module. Project engineering settings belong to the project and never propagate to other projects. The lab saves only the selected light or dark mode in isolated storage.
- Define neutral inputs and outputs as actual use cases need them. Keep Civil-specific types behind the Civil adapter. File export via mbi.cad is independent of editing the active DWG.
- Retain the independent [mbi.window.core](https://github.com/muhammadbayoumi/Xadd-in/tree/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/platform/mbi.window.core) for window rules. NavigationHistory and command state already exist. A host sends page identity and available actions. Oxygen renders the row consistently. The product supplies labels, routes and actions. Migrate each existing behavior once, without mirroring state machines in C# and TypeScript.

## One change across products

For example, a navigation row stays selected while the pointer moves over it. Arrow keys move focus. Enter or Space changes the current page. A disabled row is skipped. The shared component enforces these transitions. The consumer supplies item IDs, labels and the destination for each selection.

1. In Oxygen, treat a component as implementation, appearance, states, accessible semantics, keyboard and pointer transitions, localization, examples, test data and a change record. Provide framework-neutral Web Components using native HTML semantics, CSS variables and TypeScript. React binds data and events. A plain page uses the same registered element. No product writes its own hover or selected rule. Use native Windows and Office controls where the platform requires them and test equivalent behavior there.
2. Publish a small core and individually importable components. A navigation list, an action menu, a single-choice select and a searchable combobox have different accessibility contracts. Share styling and testing foundations, preserve those distinctions. Put page templates, forms, settings layouts, validation, loading, empty, retry and error patterns above primitives. Preserve project workflows, data and copy in their respective products.
3. For the first cross-product slice, promote only the navigation primitive after approval of the visual states. Add an Oxygen gallery and test the default state, hover on a selected row, disabled, keyboard focus, long text, RTL, high contrast, zoom, 320–480 px side panels and large windows. Measure bytes, rendering, keyboard latency and retained memory against baselines before setting budgets. Use mbi-lab to test buttons and Select next. Do not silently change 20 native selects.
4. Block new local substitutes in migrated scope with lint rules for raw duplicate controls, forbidden local styling, generated-file drift, a version compatibility check and visual/behavior tests. Keep a dated exception list for legacy components during migration. Add the failing example to Oxygen first, fix it once, then run each consuming surface against the same fixture. Include a test that deliberately reintroduces the fault.
5. Under the proposed release process, each website pins one Oxygen version for its entire build. For 100 pages in one site, changing the pin and rebuilding once updates all pages using the component. Across independent deployments, the Oxygen release opens one automated upgrade PR per consumer. Owner review, CI, release and rollback happen per consumer. A new optional feature is available to all. Using it in a new workflow takes a product decision. Existing copies stay on their previous version until shipped. Never load arbitrary mutable UI code from a remote server into Office, CAD or an extension.
6. Share the preference schema, valid settings, defaults and presentation in Oxygen. MBI Window can store a user-level choice shared across its modules. A website and an extension have separate storage and permissions. Cross-device or cross-product personal settings sync would need a separate opt-in identity and storage design. It is outside this trial.

## Installation goal

- No separate MBI desktop executable, background service, localhost web server or Node installation on the user's computer. Ship compiled web assets with each add-in. Excel keeps a signed [VSTO ClickOnce manifest](https://learn.microsoft.com/en-us/visualstudio/vsto/deploying-an-office-solution-by-using-clickonce?view=vs-2022). Opening the manifest directly assumes its prerequisites are installed.
- For Autodesk, plan a signed .bundle containing the compatible DLLs and local assets. Detect installed products and exact runtime versions. Test per-user ApplicationPlugins and IT-managed distribution with normal trust policy. Keep SECURELOAD unchanged and document any trust or administrator prompts.
- For mbi-lab, package local JS/CSS in the [Manifest V3 extension](https://developer.chrome.com/docs/extensions/reference/manifest/content-security-policy). Websites use their normal build and deployment. Existing engine installation is outside scope.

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

These are observations from an isolated development environment. The prototype, signing material, machine logs and application binaries are outside this review. The component is a candidate for Oxygen. Neither Oxygen nor mbi-lab has shipped it.

| Target | Observed result | Remaining work |
|---|---|---|
| React, plain HTML and a permission-free Manifest V3 test extension | One shared navigation implementation produced the same selection color, font, row height, radius and padding. Keyboard activation and hover kept exactly one current row. | Test the actual mbi-lab surfaces after approval. Verify accessibility, real workloads and performance separately. |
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
| 5 · Two clients | RebarX Cage joints read-only and a small StationX page inside the same shell | Test each module alone and both together in the existing harness. Share appearance, isolate project values and exercise each use case outside Excel. No new product packaging. |
| 6 · Pilot | Replace one route behind a switch, retain existing native route during pilot | Tests, rollback, review, pilot sign-off, then migrate by page. Keep a tested fallback |

Review and land each step separately. Proceed beyond stage 1 only after all three hosts pass. If a host cannot meet the requirements, return to architecture review before expanding the shell. During the pilot, a regression in document binding, keyboard handling or host stability switches the route back to the current implementation.

## Source and release strategy

Use [Oxygen](https://github.com/muhammadbayoumi/oxygen/tree/e7b66338af488e06ebedfb3daf4202a601c5a956) as the home of shared controls. Its [consumer register](https://github.com/muhammadbayoumi/oxygen/blob/e7b66338af488e06ebedfb3daf4202a601c5a956/consumers/registry.json) lists Xadd-in with a null declaration. Link the [existing Xadd-in declaration](https://github.com/muhammadbayoumi/Xadd-in/blob/6476bc1c891f5de68f22f772a7d17057ebb0c5fa/oxygen.json) and onboard mbi-lab as a distinct consumer. Verify the [second consumer release rule](https://github.com/muhammadbayoumi/oxygen/blob/e7b66338af488e06ebedfb3daf4202a601c5a956/CHANGELOG.md) first.

In mbi-lab, one sync tool supplies design assets to both the web UI and the extension. The Supabase source uses the same upstream commit. Confirm Oxygen release delivery independently. Generate CSS variables directly from versioned Oxygen packs with the original notices. The local experiment used verified generated C# only as an interim build input.

Keep MBI UI independently importable so a web page can use it without the desktop runtime. Version the MBI Window desktop package, its bridge contracts and .NET integration together with contract tests. Extract a dedicated repository when the second independently released client needs it. Existing consumers pin versions. The proposed release automation opens upgrade PRs with screenshots and compatibility tests. No runtime pull from GitHub and no public release of product code through Oxygen.

Keep software updates separate from preference synchronization. In production use a user-scoped versioned preference store with atomic field updates, cross-process notification, migration and recovery. A preference must not change a project. Use a small typed bridge with protocol version, origin checks, capability allowlist, document IDs, request IDs, cancellation and validation on both sides. Never expose COM, arbitrary native objects, eval or file access to web content.

## Reference and test boundaries

- [Oxygen v0.1.4](https://github.com/muhammadbayoumi/oxygen/tree/e7b66338af488e06ebedfb3daf4202a601c5a956) and the Xadd-in design profile. [Rules 0028–0031](https://github.com/muhammadbayoumi/oxygen/blob/e7b66338af488e06ebedfb3daf4202a601c5a956/sources/mandates.json) cover the frame, Claude structure, pack sources and sidebar. The requested resizable sidebar with a maximum width and a drag-to-hide threshold conflicts with the fixed width in 0031. Keep drag behavior in the study until the shared rule is reconciled. The probe checks only collapse/restore.
- [Appearance study](https://github.com/muhammadbayoumi/Xadd-in/pull/1953) supplies the General theme behavior. Code palettes stay inside their two Code pickers. They do not become navigation entries. Light and dark are the two modes exercised by the host probe. It is not a replacement for the Appearance sheet.
- The host probe uses a standard Windows diagnostic frame for the native lifetime test. Custom title bar, window controls, menus and styling fidelity are a later reviewed surface. Do not merge this frame as production UI.
- [Microsoft WebView2 threading](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/threading-model), [Autodesk .NET libraries](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-DevGuide/files/GUID-267E68C8-AD2D-4F7F-87DF-831018D56CDB.htm), [Autodesk deployment and trust](https://help.autodesk.com/view/OARX/2026/ENU/?guid=GUID-5E50A846-C80B-4FFD-8DD3-C20B22098008). Target the installed builds first. Even point updates can change the .NET runtime.
