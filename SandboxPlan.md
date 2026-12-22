# StrideKit Sandbox

Proposed for approval before lifecycle work. The goal is a second F5 option for exercising real workflows without touching development shoes.

## Launch and isolation

- Keep StrideKit Local unchanged. Add StrideKit Sandbox to StrideKit.slnLaunch and a Sandbox launch target in StrideKit.Api/Properties/launchSettings.json. Bind only to http://127.0.0.1:51879 and open the browser there.
- Recommend one API process serving a fresh build of StrideKit.Web from a dedicated ignored output directory. Build on sandbox launch and stop on failure. Use same-origin /api requests, bypassing Vite proxy selection entirely. A separate Vite process offers hot reload but needs a second coordinated launch path and protection against accidentally routing to Local. The single-process option requires restarting to see frontend edits.
- Display a conspicuous SANDBOX badge using existing theme tokens only in the sandbox build. Pair the sandbox launch marker with the Sandbox environment and refuse conflicting settings before opening a database. Keep sandbox startup code separate from normal registration in the API project. No new packages, projects, business rules or API contracts.

## Data lifetime

- Recommend a persistent, initially empty StrideKit_Sandbox database on the existing (localdb)\StrideKitTests instance. The integration suite continues to generate distinct StrideKit_Tests_<GUID> databases. Generate the sandbox connection explicitly with integrated authentication. Ignore normal connection strings and validate the actual EF target before migrations or requests. Fail closed if LocalDB is unavailable. Do not fall back to localhost or StrideKitDb.
- Apply existing migrations to the verified sandbox only. Reject an unrelated pre-existing database at that name. No copies of personal records, automatic deletes, reset command or seeding. Persistence makes it possible to close Visual Studio and resume lifecycle testing later.
- Alternative: generate a fresh database each run and verify ownership before cleanup. This matches disposable browser tests but loses fixtures across sessions and can leave orphan databases when debugging stops abruptly.

## Verification

1. Check profile selection, startup with missing or conflicting configuration, database identity and normal Local behavior. Test guard failures without attempting writes to development or test-suite databases.
2. Verify the browser badge, add and edit unique synthetic shoes only after checking isolation, restart and verify the chosen persistence behavior. Confirm no requests go through the Local proxy. Document how to start and identify each environment.
3. Run frontend build, lint, automated tests and backend suites. Keep the integration fixture safeguards intact.
