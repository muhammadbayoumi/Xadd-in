# Archived: IdentityIntelligence

**Status:** Retained (planned feature) — **NOT dead code**, **NOT compiled**.

These files (`IdentityIntelligence.Core.cs`, `IdentityIntelligence.Engines.cs`) are kept
intentionally for a future identity-intelligence feature. They are:

- **Excluded from the build** — not listed as `<Compile>` items in `mbiXaddin.csproj`.
- **Not registered** — the DI registration in `Core/Bootstrap/AddinServices.cs` is commented out
  (`//services.AddSingleton<IIdentityIntelligence, IdentityIntelligence>();`).

Archived here (CQ2-B) to make their non-built, planned status explicit and to keep the project
root clean. Do not delete them.

## ⚠️ Before activating this feature

The engines collect **personal data**: they crawl Outlook stores, extract sender email
addresses, and scan desktop files for email patterns, writing results to the local DB. Before
this is ever compiled and enabled:

1. **Consent / privacy review is mandatory** — this is PII collection and must be opt-in with
   clear user disclosure (GDPR and similar).
2. **Fix the empty `catch {}` blocks** (~15 of them) per Conventions Rule 6 — every exception
   must be logged.
3. Route all hashing/HTTP/COM through the project utilities (`HashUtility`, `IHttpClientService`,
   `ComInterop.Release`) per the Conventions guide.

## To re-enable

Add the two files back as `<Compile>` items in `mbiXaddin.csproj` (with their `_Archive\...`
paths or after moving them back), uncomment the DI registration, and complete the review above.
