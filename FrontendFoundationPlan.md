# StrideKit frontend foundation and Shoes

**Proposed for approval** · Build one read-only **My shoes** screen in the existing StrideKit.Web project. Start with the active rotation. A runner can select a pair and inspect its recorded details. Leave all .NET projects, persistence, API contracts and business rules unchanged.

## What to keep

- Keep the Visual Studio project and solution registration, npm lockfile, React 19, TypeScript, Vite, React plugin, development tools, ESLint and current scripts. Keep the StrictMode entry point in main.tsx. The project starts with npm run dev and skips automatic npm installation and builds, so document those steps in the web README.
- Keep index.html and App.tsx as entry points. Replace the demo title, counter, starter CSS and template links. Remove demo assets only after checking references. There is no existing Shoes UI to migrate.
- Use [the rotation prototype](docs/design/StrideKit-Rotation.html) as the visual reference. Rebuild the selected dark variant in React. Do not ship its scripts, embedded photos, example records or hardcoded user initials.

## Decisions for review

| Decision | Recommendation and trade-off |
| --- | --- |
| Styling | Add only tailwindcss and @tailwindcss/vite as development dependencies after checking compatibility with the installed Vite and Node versions. Prefer the Vite plugin over a separate PostCSS pipeline to keep configuration small. Import Tailwind in index.css and define shared colors, typography, spacing and radii with @theme. |
| Organization | Group Shoes files together. Global folders by technical type would spread one feature across several directories. Keep the app shell at the root and extract shared UI only when another feature needs it. |
| Navigation and state | Render ShoesPage directly. Native buttons, local React state and fetch cover selection and one request. A router or query cache would add dependencies for deep linking or cache sharing that this screen does not need. |
| API access | Proxy /api in Vite development to the existing HTTPS profile at https://localhost:7032 with a trusted development certificate. This avoids backend CORS changes. Relative URLs require same-origin routing in production. Confirm hosting separately before deployment. |

## Proposed source layout

```text
StrideKit.Web/src/
  main.tsx
  App.tsx                         Brand header and page composition
  index.css                       Tailwind theme and global defaults
  features/
    shoes/
      ShoesPage.tsx               Request state, active list and selected ID
      ShoeCard.tsx                Shared content for featured and compact views
      shoesApi.ts                 getShoes(signal) and HTTP error handling
      shoeTypes.ts                Response shape and numeric enum labels
```

Use PascalCase for components and camelCase for modules and functions. Use relative imports. Keep the list and its controls in ShoesPage until their complexity warrants extraction. Avoid empty folders, barrel files, generic HTTP wrappers and a global store.

## Implementation sequence after approval

1. **Establish the shell.** Run npm ci and record baseline lint and build results. Add Tailwind alongside the existing React plugin, update the lockfile and replace the starter screen. Match the prototype's charcoal background (#101215), lime accent (#ceff44), high-contrast type and rounded cards. Verify responsive spacing and visible keyboard focus before connecting data.
2. **Read the rotation.** Configure the proxy and call GET /api/shoes?archived=false. [ShoeController](StrideKit.Api/Controllers/ShoeController.cs) returns an array. The [repository](StrideKit.Infrastructure/Repositories/ShoeRepository.cs) filters by archive date only. For the active rotation, display only Active records (status 0), excluding Retired (1). Derive the count from that list. Never treat an unknown status as active.
3. **Render the selection.** Start with the first active pair in response order. Store its ID and derive the selected record and remaining rail from the array. Reuse ShoeCard in the featured panel and scrollable list. Stack the layout at the prototype's 950px breakpoint. Support keyboard selection, preserve focus when cards move and announce the updated selection. Hide unnecessary rail controls for a single pair.
4. **Verify and document.** Complete the checks below and add local startup instructions to the web README. Review the screen against the prototype before expanding scope.

### Contract and design limits

- Match [ShoeResponse](StrideKit.Application/DTOs/Responses/Shoes/ShoeResponse.cs) and confirm the actual JSON with the running API. Expect camelCase keys, numeric status and runTypes, nullable fields and string dates. Keep date-only values calendar-based. Use named constants for display mappings and a fallback for unknown run types.
- Show brand, model, optional nickname, colorway and run types. Use a placeholder for absent or broken images. Label startingMileage as **Starting mileage** and show suggestedReplacementMileage separately when present. Neither field establishes current mileage. Defer progress meters, run counts, rankings and performance sorting until supporting data exists. Do not simulate those values or change the API.
- Pass AbortSignal to fetch and abort on cleanup or replacement. Ignore cancelled results, check HTTP status and distinguish loading, empty rotation and failure with retry. Keep raw server errors out of the UI.
- Defer create, edit, archive, restore, retire and reactivate workflows. The collection already includes the fields needed for selection, so avoid a detail request per shoe. Leave other features and authentication out of scope.

## Acceptance checks

- Run npm run lint and npm run build in StrideKit.Web. Confirm the Visual Studio launch command still starts Vite and the development proxy reaches the API.
- Check zero, one and many active shoes, mixed retired and active records, missing optional fields, broken images, slow responses, cancellation and retry after an outage. Use local development data or temporary browser response overrides without writing to the database.
- Compare desktop and mobile views with the reference. Verify keyboard navigation, focus after selection, scrolling, readable contrast and no horizontal overflow. Confirm selection causes no additional network request.
- Use manual browser checks for this first slice. A test runner would add setup and dependencies. Revisit automated component coverage before introducing write workflows.

**Approval requested** for the proposed layout, naming, two Tailwind packages, development proxy and read-only scope, including the omissions from the prototype described above.
