# Manual runs, running statistics and shoe mileage

**Phases 1–6 complete · Ready for review** · The manual Runs backend includes five authenticated endpoints, owner-scoped statistics and shoe mileage. No new packages.

**Final product decision.** Runs support create, read, update and permanent deletion. Only an explicit, authorized DELETE removes a run. The shoe and user survive. Shoe retirement, archival, reactivation and restoration remain unchanged and preserve all linked runs.

## Approved decisions

| Question | Recommendation | Trade-off |
| --- | --- | --- |
| Which classification belongs on a run? | Use a new ActivityType enum for the ActivityType property. | A separate vocabulary avoids changing persisted shoe preferences. A shared enum would allow vague shoe labels like Workout on actual activities. |
| Can someone record a run in an old pair? | Allow retired pairs. Allow archived pairs for starts at or before their current archive timestamp. | Retiring marks the end of a rotation, not a prohibition on actual use. Archiving is a stronger signal to stop new assignments. A strict retirement cutoff would reject real use and cannot reconstruct reactivation history. |
| What statistics are needed? | Return count, total meters, total timer seconds, weighted pace and speed across the entire filtered result. | Costs an aggregate query per list request. A separate summary endpoint could save that cost when callers only want records, but expands the API. No calendar buckets or dashboards. |
| How precise should measurements be? | Keep double for the proposed measurements and existing miles. Accept finite values with finite derived results. | Matches Shoes and supports fractional meters. Binary sums need tolerance in tests. Fixed decimal would impose a scale and rounding policy at entry. |
| How should mileage baselines work? | Define StartingMileage as miles outside the recorded run set. | Existing baselines may already include backdated runs. Users must reconcile overlap explicitly before recording those runs. A date cutoff alone cannot describe which activities are included. |
| How should SQL enforce ownership? | Use an optional composite shoe foreign key plus application checks. | Requires a new unique constraint on Shoes. A simple ShoeId FK is cheaper but permits mismatched owners in direct writes. |

## Repository findings

- [Shoe](StrideKit.Domain/Entities/Shoe.cs) stores StartingMileage as double. [ShoeForm](StrideKit.Web/src/features/shoes/ShoeForm.tsx) labels it **mi**. SQL uses float. Preserve the baseline, existing replacement mileage and all existing fields. StartingMileage is editable today.
- [RunType](StrideKit.Domain/Enums/RunType.cs) is a multi-select shoe preference persisted as a JSON primitive collection by [ShoeConfiguration](StrideKit.Infrastructure/Persistence/Configurations/ShoeConfiguration.cs). Its exact values remain TempoRun=0, Speed=1, Raceday=2, Workout=3, LongRun=4, EasyRun=5, RecoveryRun=6. Do not rename, renumber, rewrite JSON or infer a run type from footwear.
- [ShoeService](StrideKit.Application/Implementations/Services/ShoeService.cs) maps entities to responses. [ShoeRepository](StrideKit.Infrastructure/Repositories/ShoeRepository.cs) scopes by owner, reads lists without tracking, tracks edits and saves on add. Shoe archival and retirement are independent. Reactivation and restoration clear their respective shoe timestamps. Neither is a historical ledger.
- [ShoeController](StrideKit.Api/Controllers/ShoeController.cs) uses controller authorization, explicit routes, CreatedAtAction, 200 on PUT and 204 for lifecycle actions. [CurrentUserService](StrideKit.Api/Services/Auth/CurrentUserService.cs) reads NameIdentifier and can return an empty string. Identity login establishes a cookie. Register alone does not. Preserve the existing auth pipeline.
- Follow the solution's scoped DI, per-layer projects, global exception handler and xUnit test projects. No React work, auth redesign, imports, logging, AI, or development database access.

## 1. Domain contract

Run is a separate entity. Keep public getters, private setters, a private EF materialization constructor and a manual creation path taking the trusted owner and validated activity details. Use a small immutable RunDetails value in Domain for the editable measurements and text shared by creation and update. This avoids a long positional constructor and prevents the entity from depending on HTTP DTOs. Shoe selection is resolved separately. No public generic property bag for editing identity or server-managed fields.

| Property | CLR type | Meaning and validation |
| --- | --- | --- |
| Id | int | Database-generated primary key. |
| UserId | string | Required, nonblank, immutable Identity ID. No Identity entity dependency in Domain. |
| Title | string | Required after trimming. Propose 200 characters for a short activity label. |
| ActivityType | ActivityType | Required single defined classification. |
| StartTime | DateTimeOffset | Required actual start with UTC offset. Reject default. Preserve offset, compare instants. No purchase-date or DateAdded cutoff. |
| DistanceMeters | double | Finite, strictly positive, fractional meters allowed. |
| DurationSeconds | int | Strictly positive timer time. Keep proposed name and explicitly document its meaning. |
| Source | RunSource | Set Manual in Domain. Immutable through the manual workflow. |
| DateAdded | DateTimeOffset | Server UTC on creation, immutable. |
| ShoeId | int? | Null or one positive ID from a resolved owned shoe. |
| SurfaceType | SurfaceType? | Defined if supplied. Independent of workout and footwear. |
| RaceDistance | RaceDistance? | Defined only when ActivityType is Race. Optional for races. Category does not override measured distance. |
| ElapsedSeconds | int? | Total wall-clock seconds including pauses, at least DurationSeconds. |
| AverageHeartRate, MaxHeartRate | int? each | Positive bpm when known. Average cannot exceed max when both exist. Either may be absent. |
| AverageCadence | int? | Positive whole steps per minute across both feet. |
| ElevationGainMeters | double? | Finite, nonnegative cumulative ascent, not net elevation. |
| Calories | int? | Nonnegative whole dietary kcal. Zero is valid. |
| PerceivedEffort | int? | Inclusive 1 through 10. |
| Notes | string? | Trim outer whitespace, normalize blank to null. Propose 2,000 characters to match Shoes. |
| ExternalActivityId | string? | Null for Manual. Future opaque provider ID, preserve case and leading zeros. Proposed maximum 128 pending provider review. |

Use null for unknown metrics. No imposed heart-rate, pace, distance, training-date or cadence ceilings based on fitness assumptions. Validate double.IsFinite before comparisons, including derived ratios for extreme inputs. Standard JSON binding rejects malformed numbers. Test direct domain calls for NaN and infinities. Treat absent required value types as invalid at binding rather than silently accepting default enum values. Require explicit ISO 8601 offset or Z on start and date filters to avoid machine-local assumptions, using Runs-only parsing if default binding accepts offsetless input.

### Stable numeric enums

Use explicit positive integer values for new enums so zero catches missing data. Keep numeric JSON consistent with existing Shoes requests. Validate all supplied enum values with Enum.IsDefined and constrain persisted values.

```text
ActivityType   Easy=1, Recovery=2, Long=3, Tempo=4, Interval=5,
               Progression=6, Fartlek=7, Hill=8, Race=9, Other=10
SurfaceType    Road=1, Trail=2, Track=3, Treadmill=4, Mixed=5, Other=6
RaceDistance   OneMile=1, FiveK=2, TenK=3, FifteenK=4, TenMile=5,
               HalfMarathon=6, Marathon=7, Ultra=8, Other=9
RunSource      Manual=1, Garmin=2, Strava=3
```

A long trail effort is (3, 2, null). A treadmill tempo is (4, 4, null). A road half marathon is (9, 1, 6). When changing a race to a training run, require the replacement payload to clear RaceDistance. Reject contradictory values with 400.

### Changes and historical associations

- CreateManual and Update validate the complete candidate before changing any field. Pass a resolved Shoe or null into domain logic. Verify owner equality, persisted ID and historical eligibility there. No run method accepts a replacement owner. A domain method for changing or clearing the shoe is shared by create and update.
- Allow adding, changing and removing shoes on runs. Check eligibility on a new assignment or changed start. Retain an unchanged historical link through unrelated edits even if the shoe later becomes archived. Always permit clearing an association on a run. For a retired and archived shoe, apply the archive cutoff. Exact equality is eligible. No matching of shoe preference tags.
- Changing the status of a shoe never modifies its runs. An owner may edit or permanently delete a historical run even when its shoe is retired or archived. Deletion requires no shoe eligibility check.
- Keep a cross-owner domain guard as a second line of defense. Normal request paths resolve only owned shoes. Treat any mismatch identically to a missing shoe without revealing status or owner.

## 2. Measurements, summaries and mileage

Let D be measured meters and T timer seconds. Use floating-point division and the exact conversion **1 mile = 1,609.344 meters**. Keep the calculations in Domain, ignore computed properties in EF, and map results to read-only DTO fields.

| Output | Formula |
| --- | --- |
| averagePaceSecondsPerMile | T × 1609.344 / D |
| averagePaceSecondsPerKilometer | T × 1000 / D |
| averageSpeedMetersPerSecond | D / T |
| currentMileage on ShoeResponse, in miles | StartingMileage + sum(associated DistanceMeters) / 1609.344 |

Duration counts timer-on seconds. Elapsed includes timer pauses. Moving time would require a separate measurement of motion. Do not infer it from either field. Store no pace, speed, running totals or unit preferences. Round only for display. For a 5,000 m run in 1,500 s, pace is 300 s/km or 482.8032 s/mi and speed is approximately 3.333333 m/s.

**Statistics.** Apply identical owner, date, shoe and activity type filters before aggregation and pagination. Return a long count and total timer seconds (cast before SQL SUM), double total meters and ratios from the totals. Never average individual paces. An empty result returns zeros and null rates. A page past the end has empty items but retains the matching summary. After a committed deletion, the next read computes all totals and rates from the remaining matching rows. No counters or background recalculation are required.

**Shoe reads.** Add currentMileage to ShoeResponse without changing startingMileage or replacement thresholds. For each owned shoe list or detail, project Shoe and the database SUM of linked meters scoped by both owner and shoe, coalescing no matches to zero. Use a correlated aggregate or a grouped left join in a single no-tracking query. Keep the miles conversion in Shoe, for example CalculateCurrentMileage(totalMeters). Map using ShoeService. A new shoe starts at its baseline. After a shoe update read the aggregate again for its response. Existing shoe PATCH actions still return 204. Preserve tracked repository access for mutation. Do not load run collections or issue a query per shoe.

**Worked example.** A starts at 10 mi, B at 4 mi. A 1,609.344 m run with no shoe changes neither. Assigning A produces 11 mi. Editing to 3,218.688 m produces 12 mi. Reassigning to B produces A=10 and B=6. Unlinking returns B to 4 while preserving the run in statistics. Reassign B, then delete the run. B returns to 4 and the log loses one run, 3,218.688 m and its timer seconds. This holds even if B was retired or archived before deletion. No shoe writes are required for any run change.

**Baseline risk.** A runner entering a historical 3 mi activity already included in a 100 mi baseline must first reconcile the baseline to 97 mi to retain 100 mi total. Never subtract automatically based on DateAdded, PurchaseDate or StartTime. Document this in the API. For future imports require an explicit coverage boundary or reviewed reconciliation before associating historical distances. An external-key uniqueness check alone cannot detect miles already in a baseline or a matching manual log.

## 3. HTTP contract and ownership

Add an authorized RunsController with explicit route /api/runs. Bind DTOs, pass the request cancellation token, map successful results and leave rules to Domain and Application. No change to cookies, global JSON options or existing Shoes contracts beyond the additive mileage field.

| Method and path | Success | Behavior |
| --- | --- | --- |
| GET /api/runs | 200 RunListResponse | All matching owned runs, with summary and ordered items. |
| GET /api/runs/{id} | 200 RunResponse | Owned run by ID. |
| POST /api/runs | 201 RunResponse | CreatedAtAction with Location pointing at GET by ID. |
| PUT /api/runs/{id} | 200 RunResponse | Replace editable fields. No upsert. |
| DELETE /api/runs/{id} | 204 No Content | Permanently delete the owned row. No request or response body. |

Example query: `GET /api/runs?from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z&shoeId=42&activityType=3&page=1&pageSize=25`

- Accept optional activityType (numeric ActivityType, 3 means Long). Reject unknown values with 400. Omission includes all types. Apply it with the other filters to both the summary and items before paging. Filter StartTime in [from, to), either bound optional. Reject from >= to. Encode positive offset plus signs as %2B. Sort StartTime DESC then Id DESC for deterministic ties. Require page >= 1 and pageSize 1–100 with defaults 1 and 25. Calculate offsets in long and reject offsets beyond supported Skip range. Offset pagination is simple. Concurrent inserts can shift pages. Consider cursors only if needed later.
- Missing or foreign shoe filters return identical empty results without a separate existence lookup. Missing or foreign run IDs and shoe assignments return identical generic 404s for otherwise valid requests. Nonpositive route or shoe IDs, malformed JSON, unknown enums and invalid measurements return 400. For PUT require the nullable shoeId property explicitly, so an omitted field cannot silently remove a shoe. On POST omission means no shoe. Other omitted optional PUT fields clear their old values.
- Reject userId, source, externalActivityId, server timestamps and other unknown JSON members through a DTO-local unmapped-member policy. The owner and source cannot be reassigned. Do not expose UserId, external identifiers or Identity details on new outputs. Existing ShoeResponse stays compatible.

### JSON examples

POST request. The same editable fields apply to PUT. For assignment replace shoeId with an owned ID, for reassignment change it, and for removal send null.

```json
{
  "title": "River trail",
  "activityType": 3,
  "startTime": "2026-01-12T07:00:00-06:00",
  "distanceMeters": 5000,
  "durationSeconds": 1500,
  "shoeId": 42,
  "surfaceType": 2,
  "raceDistance": null,
  "elapsedSeconds": 1580,
  "averageHeartRate": 142,
  "maxHeartRate": 166,
  "averageCadence": 171,
  "elevationGainMeters": 27.5,
  "calories": 330,
  "perceivedEffort": 5,
  "notes": "Short pause at the bridge."
}
```

Example list with one result. Its item is also the complete 201, detail and PUT response shape. The numeric rates below illustrate JSON precision.

```json
{
  "page": 1,
  "pageSize": 25,
  "summary": {
    "count": 1,
    "totalDistanceMeters": 5000,
    "totalDurationSeconds": 1500,
    "averagePaceSecondsPerMile": 482.8032,
    "averagePaceSecondsPerKilometer": 300,
    "averageSpeedMetersPerSecond": 3.3333333333333335
  },
  "items": [
    {
      "id": 101,
      "title": "River trail",
      "activityType": 3,
      "startTime": "2026-01-12T07:00:00-06:00",
      "distanceMeters": 5000,
      "durationSeconds": 1500,
      "shoeId": 42,
      "surfaceType": 2,
      "raceDistance": null,
      "elapsedSeconds": 1580,
      "averageHeartRate": 142,
      "maxHeartRate": 166,
      "averageCadence": 171,
      "elevationGainMeters": 27.5,
      "calories": 330,
      "perceivedEffort": 5,
      "notes": "Short pause at the bridge.",
      "source": 1,
      "dateAdded": "2026-01-13T14:20:00Z",
      "averagePaceSecondsPerMile": 482.8032,
      "averagePaceSecondsPerKilometer": 300,
      "averageSpeedMetersPerSecond": 3.3333333333333335
    }
  ]
}
```

Full replacement example to unlink footwear and clear optional metrics.

```json
{
  "title": "River trail corrected",
  "activityType": 3,
  "startTime": "2026-01-12T07:00:00-06:00",
  "distanceMeters": 4900,
  "durationSeconds": 1500,
  "shoeId": null
}
```

Example safe ProblemDetails fields for either a foreign or nonexistent assignment.

```json
{ "status": 404, "title": "Not Found", "detail": "The requested resource was not found." }
```

### Service flow and errors

1. Require [Authorize] and a NameIdentifier claim for this controller. Challenge missing identity with 401. In RunService read ICurrentUserService.UserId once per operation. Fail closed for a blank ID before querying. Map a dedicated MissingRunOwnerException to 401 as a fallback. Do not change CurrentUserService behavior for other features.
2. Validate IDs and query ranges. Pass userId explicitly into every read, summary, lookup and deletion. For update, load the owned tracked run first, then resolve any supplied shoe via an owner-scoped lookup including retired and archived shoes. Reuse IShoeRepository.GetByIdAsync initially. A single tracked reference is acceptable for a write flow. Never look up another user's shoe to distinguish missing from forbidden.
3. For create and update, run the domain transition. Save once through AddAsync on creation or SaveChangesAsync on changes, as in Shoes. Map only after success. Propagate CancellationToken through every async boundary, including EF aggregate queries. Avoid parallel calls on one DbContext.
4. Reuse DomainValidationException for 400 and KeyNotFoundException with safe text for 404. Use ShoeHistoryConflictException for 409 on an ineligible assignment after a shoe was archived. Use the existing GlobalExceptionHandler and MVC validation ProblemDetails. Ordinary unauthenticated 401s may have no body. Keep unexpected errors generic. Never return SQL details.
5. Defer optimistic concurrency until an end-to-end design includes client-visible tokens. No RowVersion column or conflict token in this release. Concurrent edits use last-write-wins. If a tracked PUT affects no rows because the owned run was deleted, translate that EF concurrency failure into the same safe 404 after confirming absence by owner and ID. Never recreate it or suppress unrelated persistence errors. Evaluate shoe eligibility at read time. Concurrent shoe status changes preserve any already-resolved link. The composite FK still protects ownership.

### Permanent deletion

- RunsController calls IRunService.DeleteRunAsync(int id, CancellationToken token). RunService validates the ID, reads the authenticated owner and calls IRunRepository.DeleteAsync(int id, string userId, CancellationToken token).
- RunRepository uses EF ExecuteDeleteAsync on Runs filtered by both Id and UserId. Return the affected row count. This one SQL statement commits immediately without loading or tracking the run, loading its shoe, or calling SaveChangesAsync. Keep the operation separate from tracked edits.
- One row deleted yields 204 No Content. Zero rows yields the same generic 404 for absent, previously deleted and foreign runs. Missing authentication yields 401 before deletion. Two concurrent deletes can remove only one row. Leave the shoe, its baseline, the account and all unrelated runs untouched.

Example for the 5 km activity above, assuming it is the only matching run:

```http
DELETE /api/runs/101 HTTP/1.1
```

The authenticated owner receives 204 with an empty body. GET or DELETE on that ID afterwards returns 404. Shoe 42 loses 5000 / 1609.344 miles of derived wear. Repeating the example list query returns:

```json
{
  "page": 1,
  "pageSize": 25,
  "summary": {
    "count": 0,
    "totalDistanceMeters": 0,
    "totalDurationSeconds": 0,
    "averagePaceSecondsPerMile": null,
    "averagePaceSecondsPerKilometer": null,
    "averageSpeedMetersPerSecond": null
  },
  "items": []
}
```

## 4. SQL Server design

```text
AspNetUsers (Id PK)
    1 ───< 0..* Shoes (Id PK, UserId FK, UNIQUE (UserId, Id))
    1 ───< 0..* Runs  (Id PK, UserId FK, ShoeId NULL)
                    │
                    └── (UserId, ShoeId) ──> Shoes (UserId, Id)

Each run has one owner and zero or one shoe. A shoe has zero or more runs.
```

- Add DbSet<Run> Runs and RunConfiguration using assembly discovery. Add ApplicationUser.Runs using the existing Shoes collection pattern. Keep identity types in Infrastructure. No navigation collection on Shoe is necessary. Use SQL int IDENTITY, nvarchar(450) owner matching AspNetUsers, datetimeoffset(7) timestamps, int enums and counts, float(53) measurements and bounded Unicode text.
- Keep existing AspNetUsers → Shoes cascade unchanged. Configure both new references as NO ACTION in SQL and prevent EF client-side nulling on principal deletion (ClientNoAction). A hard delete of a referenced shoe must fail while any run still references it. This also blocks deleting an owner with runs until an account deletion policy exists. No new cascading route through Shoes and no multiple cascade paths. Test tracked and direct database deletes in the isolated fixture.
- Use a nonclustered alternate key on Shoes(UserId, Id) and optional composite FK Runs(UserId, ShoeId). Null ShoeId allows an unshod run while UserId remains required by its independent FK. The owner cannot change through a shoe transition. Inspect generated SQL for duplicate indexes and unintended nullability changes. See [EF principal keys](https://learn.microsoft.com/en-us/ef/core/modeling/relationships/foreign-and-principal-keys) and [SQL Server index limits](https://learn.microsoft.com/en-us/sql/sql-server/maximum-capacity-specifications-for-sql-server).
- Add CHECK constraints for positive distance and timer time, elapsed >= timer, positive heart rates and cadence, heart rate ordering, nonnegative ascent and calories, effort 1–10, defined enum codes, race-only category, nonblank title and manual source with null external ID. Express nullable checks explicitly. Keep finite checks and cross-entity policy in Domain.
- Index (UserId, StartTime DESC, Id DESC) INCLUDE (ActivityType, DistanceMeters, DurationSeconds) for owner chronology, range filtering and summary.
- Index (UserId, ShoeId, StartTime DESC, Id DESC) INCLUDE (DistanceMeters, DurationSeconds) covers shoe history and aggregation. Check for redundant EF convention indexes. Use a filtered unique nonclustered index (UserId, Source, ExternalActivityId) WHERE ExternalActivityId IS NOT NULL. Use case-sensitive ordinal-like binary collation on that column. Check key sizes against actual SQL Server version, especially the 450-character owner. No provider-specific tables.
- IRunRepository returns a no-tracking owner-scoped single read, a separate tracked lookup for changes, and one paged result with raw aggregate values. Share a private filtered IQueryable (owner, date bounds, shoeId and activityType) inside Infrastructure. Execute SQL aggregate and page sequentially, no per-item queries or materialized full history. Two queries can observe concurrent writes between reads. Accept this for the log unless consistent snapshots are required.
- Generate **AddRuns** from the current snapshot after AddUserIdentityAndShoeOwnership. Review Up, Down, designer, snapshot and offline SQL script. No editing existing migrations, rewriting shoe values, dropping existing columns, or seeding users. Down would lose Runs data, so never use it for routine cleanup. Verify an upgrade with existing Identity and shoe records only on a guarded disposable test catalog. Never run database update, startup migrations or destructive commands against development.

## 5. File map

Paths are relative to each project. Each new type uses its own matching .cs file unless noted. No new project or repository base class.

| Project | Add | Update |
| --- | --- | --- |
| StrideKit.Domain | Entities/Run, Entities/RunDetails, Enums/{ActivityType,SurfaceType,RaceDistance,RunSource}, Exceptions/ShoeHistoryConflictException | Entities/Shoe for the miles calculation. Share pure rate calculations between Run and summaries. |
| StrideKit.Application | Interfaces/Services/IRunService, Implementations/Services/RunService, Interfaces/Repositories/IRunRepository, DTOs/Requests/Runs/{CreateRunRequest,UpdateRunRequest,RunQuery}, DTOs/Responses/Runs/{RunResponse,RunListResponse,RunSummaryResponse}, Exceptions/MissingRunOwnerException | Interfaces/Repositories/IShoeRepository, Implementations/Services/ShoeService, DTOs/Responses/Shoes/ShoeResponse. Keep simple internal query result records for shoe plus meters and run page plus totals beside their repository contracts. |
| StrideKit.Infrastructure | Persistence/Configurations/RunConfiguration, Repositories/RunRepository, Persistence/Migrations/*_AddRuns and designer | Identity/Entities/ApplicationUser, Persistence/StrideKitDbContext, Persistence/Configurations/ShoeConfiguration, Repositories/ShoeRepository, Persistence/Migrations/StrideKitDbContextModelSnapshot |
| StrideKit.Api | Controllers/RunsController | Program for scoped IRunService and IRunRepository registrations, ExceptionHandlers/GlobalExceptionHandler for specific new failures |
| Tests | StrideKit.Domain.Tests/Entities/RunTests, StrideKit.Application.Tests/Services/RunServiceTests, StrideKit.Api.IntegrationTests/Runs/RunApiTests | ShoeTests, ShoeServiceTests, ShoeApiTests, Fixtures/StrideKitApiFactory and migration checks |

Use GetAllRunsAsync, GetRunByIdAsync, CreateRunAsync, UpdateRunAsync, and DeleteRunAsync on IRunService. Keep DTO mapping in RunService. Use GetPageAsync, GetByIdAsync, GetForUpdateAsync, AddAsync, SaveChangesAsync and DeleteAsync on IRunRepository. Application contracts expose no IQueryable, EF or ASP.NET types. Keep DTO annotations for transport checks and reuse domain validation for business rules. No separate statistics service is needed.

## 6. Implementation phases and test gates

1. **Domain first.** Implement new enums, RunDetails, Run and mileage calculations. Add xUnit facts and theories for trimmed title and required owner, invalid IDs and timestamps, unknown enums, race transitions, finite measurements, zero/negative values, nullable metrics, effort 1 and 10, rate consistency, elapsed equality, and offset-equivalent starts. Test exact mile conversion, zero wear, weighted rates, create/update parity and failure without partial changes. Cover shoe retirement, the exact shoe archive cutoff, historical links, unlinking and owner mismatch.
2. **Application contracts and services.** Use Moq like ShoeServiceTests. Verify the exact current owner and token for each call, missing identity and invalid inputs before I/O, owned run lookup before shoe lookup, manual source, missing/foreign shoe equivalence, valid backdating, shoe removal, reassignment, activityType and other filter propagation and no writes on failures. Verify DeleteRunAsync passes ID, owner and token once, maps zero affected rows to 404, and never saves or modifies a shoe. Verify exactly one save per successful create or update and mapped summaries, including empty pages. Update existing shoe mocks for aggregate reads while retaining all existing behavioral assertions.
3. **Persistence and migration.** Configure relationships, repositories, indexes and constraints. Review generated SQL and migration diff. Extend [StrideKitApiFactory](Tests/StrideKit.Api.IntegrationTests/Fixtures/StrideKitApiFactory.cs) before database tests. Reset Runs → Shoes → Users. Preserve the named (localdb)\StrideKitTests instance, unique StrideKit_Tests_{GUID} catalog, connection interceptor, server and catalog validation, ownership GUID verification before disposal, migration checks and per-test reset. Never fall back to appsettings or share mutable fixtures across classes. Add assertions for the new migration, unchanged seeded shoe JSON and mileage, null association, rejected cross-owner FK, restricted deletes, duplicate provider keys versus permitted different users/providers, and deletion between a tracked read and save. Exercise SQL constraints through the guarded factory.
4. **API and mileage integration.** Register dependencies and expose all five actions. Reuse real registration and login with separate cookie clients and xUnit cancellation tokens. Assert every route rejects anonymous requests, other users cannot read, change or delete another user’s runs or attach foreign shoes, and identical missing/foreign responses never reveal data. Test 201 Location, DTOs, bad JSON, omitted inputs, owner/source injection, validation errors, 409s, 204s, persisted timestamps and CRUD with no shoe. Verify retiring or archiving a shoe preserves its linked runs and ownership. Assert both shoe totals after every step in the worked example through list and detail, including archived and retired shoe reads, baseline edits and unchanged replacement values. Check existing Shoes POST/PUT response fields as well.
   - **Deletion checks.** Verify anonymous 401 and identical foreign/missing 404 responses leave data unchanged. For an owned run, assert 204 and an empty body, physical absence using a fresh guarded DbContext, subsequent GET and repeat DELETE 404, and absence from the list. Verify the user can still authenticate and the associated shoe, baseline and unrelated runs survive. Exercise unassigned runs and links to active, retired and archived shoes. Check mileage and filtered statistics after deleting one of multiple runs and after deleting the last one. Include the concurrent delete case.
5. **Statistics and regression verification.** Use different distances and rates so an average-of-averages fails. Assert range boundary instants across offsets, stable tie ordering, activityType alone and combined with date and shoe filters, invalid types, omitted types, matching summary across pages, empty filters, out-of-range pages, invalid pagination, total seconds exceeding Int32 and exclusion of another user's metrics. Inspect generated commands for bounded query counts with one versus many shoes. Verify one aggregate and one page query for list data. Keep authentication and Shoes regression suites intact.
6. **Report results after implementation.** Follow [.github/workflows/ci.yml](.github/workflows/ci.yml) and run the three Release test projects below after building. Report passed, failed, skipped and environment blockers separately for each, plus migration review and query observations. Never weaken assertions or redirect tests to development.

```powershell
dotnet test Tests/StrideKit.Domain.Tests/StrideKit.Domain.Tests.csproj --configuration Release
dotnet test Tests/StrideKit.Application.Tests/StrideKit.Application.Tests.csproj --configuration Release
dotnet test Tests/StrideKit.Api.IntegrationTests/StrideKit.Api.IntegrationTests.csproj --configuration Release
```

## 7. Future boundaries and approval

Keep the future import adapter in Infrastructure, mapping provider payloads to validated domain measurements. Review external ID length, account scope, case semantics and manual duplicate reconciliation before enabling synchronization. Separate source ownership and sync conflict policy from manual updates. Splits and laps can later be ordered children of a run. GPS points, heart rate samples and advanced dynamics belong in separate time-series storage with ownership and retention controls. Future AI insights should consume permission-scoped read models and never silently overwrite measured values. No SDKs, jobs, tables for samples, import endpoints or insight services now.

Existing cookie authentication has no explicit antiforgery validation for these writes. Carry forward the separate [Phase B proposal](FrontendAuthPlan.md). Resolve that risk before production deployment without silently expanding this feature.

**Phase 5 and 6 verification**

- The Release solution build passed. Domain passed 81 tests, Application passed 43 and API Integration passed 110. All 234 passed with zero failures and zero skips. Integration tests used only guarded, disposable LocalDB catalogs.
- [RunApiTests](Tests/StrideKit.Api.IntegrationTests/Runs/RunApiTests.cs) verifies combined filters, inclusive and exclusive time boundaries across offsets, tied starts, empty and out-of-range pages, invalid pagination, owner isolation and totals above Int32. The weighted example covers 1,000 m in 600 s plus 3,000 m in 900 s. Both pages report 375 s/km across 4,000 m.
- [RunPersistenceTests](Tests/StrideKit.Api.IntegrationTests/Runs/RunPersistenceTests.cs) captured executed EF commands. At both 1 and 25 shoes, the rotation used one SQL read with SUM. A populated runs query used one aggregate read and one ordered, paginated read. No matches required only the aggregate. These are query counts, not a latency benchmark.
- Offline Release migration review confirmed no pending EF model changes. The upgrade creates Runs, its two noncascading foreign keys and three indexes. The guarded upgrade test verifies existing ownership, mileage and shoe preference JSON. Rolling back AddRuns would drop run data.

Phase 2 shares editable request fields through RunRequest. Phase 3 replaces both temporary IShoeRepository defaults with owner-scoped SQL projections. Shoe reads now require the AddRuns schema. The migration replaces IX_Shoes_UserId with the unique nonclustered key (UserId, Id), preserving the owner prefix. Verify upgrades only in the guarded test catalog.

Review item: the earlier proposal reserved Coros=4, but the committed RunSource enum contains only Manual, Garmin and Strava. The database constraint follows the committed values. Adding another provider requires a corresponding constraint migration.
