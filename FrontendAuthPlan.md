# StrideKit.Web authentication and My shoes

**Proposed for approval** · Implement the React slice against the current API. Decide separately on the backend CSRF work below. No new packages, migrations, or changes to shoe business rules.

## Decisions for review

| Decision | Recommendation and trade-off |
| --- | --- |
| Session ownership | Mount AuthProvider inside StrictMode around App. Read state and actions with useAuth. App-local state takes fewer files but would spread session handling across the header, forms and protected screen. Keep form inputs and shoe data local. |
| Navigation | Switch between login and registration in place and render My shoes only for an authenticated session. A router would add history and deep links at the cost of a new dependency for two form modes. |
| Request handling | Keep feature-specific fetch functions and a small shared response helper. Use a typed unauthorized error and a session-bound expiry callback from App to ShoesPage. This keeps React out of API modules and avoids a global interceptor that could expire a newer session. |
| Styling | Use the live header, ShoeForm and index.css theme. The referenced docs/design/StrideKit-Rotation.html is missing from this checkout. Compare it if restored before implementation. Keep the current rotation layout intact. |

## Proposed files under StrideKit.Web/src

- Add features/auth/authTypes.ts for the credentials, UserResponse and session union, authApi.ts for four requests and response checks, and authFormFields.ts for pure validation.
- Add features/auth/AuthProvider.tsx for transitions and request lifetime, useAuth.ts for context and its guarded hook, and AuthForm.tsx for both modes with a local reusable password control. Follow the existing PascalCase component and camelCase module conventions.
- Add api/apiError.ts for status, ProblemDetails and field errors. Keep shoe-specific messages, retries and response checks in features/shoes/shoesApi.ts.
- Update main.tsx and App.tsx for the provider, screen selection and header. Update features/shoes/ShoesPage.tsx and shoesApi.ts for expiry. Check ShoeForm.tsx and ShoeLifecycleDialog.tsx cleanup and change only where needed for cancellation.
- Add App.test.tsx and features/auth/authFormFields.test.ts. Extend features/shoes/ShoesPage.test.tsx where needed. Reuse index.css tokens and add shared tokens only if needed.

## API contract checked against controllers, AuthService, GlobalExceptionHandler and AuthApiTests

Use relative URLs through the existing Vite /api proxy to localhost:5069. Keep browser-managed same-origin cookies and same-origin production hosting. Pass AbortSignal through fetch. Never read the Identity cookie, persist credentials or tokens, introduce JWTs or send user IDs with shoes. Build each JSON credentials body explicitly from username and password. Validate nonempty string id and username on successful user responses.

| Request | Expected result | Failure handling |
| --- | --- | --- |
| POST /api/auth/register | 200 UserResponse, no sign-in | 400 may contain joined password feedback or generic registration failure. Do not infer username availability. |
| POST /api/auth/login | 200 UserResponse plus nonpersistent Identity cookie | Invalid credentials return **400** with generic detail. Keep the same message for unknown users and wrong passwords. Never automatically retry login because failed attempts count toward lockout. |
| GET /api/auth/me | 200 UserResponse | Initial 401 means anonymous. Treat transport errors, malformed success and server failures as unresolved with retry. |
| POST /api/auth/logout | 204 with no JSON body | 401 means already unauthenticated. Other failures leave sign-out unconfirmed. |

Map validation errors case-insensitively to known fields, show safe 400 detail or a fallback summary, and distinguish connection failures from 5xx errors. Suppress intentional aborts. Preserve 403, 404 and 409 as separate from expiry. Never replay mutations automatically.

## Implementation order and acceptance criteria

1. **Restore and gate access.** Start in checking, show a branded loading status and call /me. Transition to authenticated, anonymous or check failed with manual retry. Only authenticated renders the username, My shoes navigation, heading and ShoesPage. Both rotation and archive requests start inside that subtree. Abort superseded checks on cleanup and ignore stale completions, including StrictMode effect restarts. Never require exactly one development fetch.
2. **Sign in and register.** Use a compact responsive form with the existing mark, Inter headings, night background, line borders and lime primary action. Provide visible labels, username and current/new-password autocomplete, keyboard submission, independent accessible show/hide buttons, focus rings, linked errors, first-error focus and announced status. Guard duplicate submissions immediately and disable submit and mode switching while pending. Login checks only required fields. Use the returned user to mount My shoes.
3. **Match Identity feedback.** Program.cs leaves the [Identity password defaults](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0) in place. Show live text and visual checks for at least six characters, ASCII uppercase, lowercase, digit and a character outside ASCII letters and digits. Require a nonblank username, password and exact confirmation. Preserve password whitespace. The server has final authority. On registration success clear secrets, return to login with the returned username and announce account creation. Never send confirmation or authenticate from registration.
4. **Expire safely.** Detect 401 before retry or error wrapping on both lists, create, update, all lifecycle PATCH calls and their follow-up GET. Preserve unauthorized errors through the existing reconciliation catch. Handle them at the list, save and transition boundaries. Only the current session may expire once. Return to login with a brief notice and no automatic /me loop. Keep existing transient list retries and never repeat a successful PATCH.
5. **Sign out and isolate accounts.** Fit username and logout into the header with wrapping on narrow screens. Disable repeat logout and block shoe interaction while pending. On 204 or 401 discard the session. On ambiguous failure show a retryable warning and recheck /me before resuming protected access. Never claim successful logout on failure. Key the protected tree by session generation, invalidate old callbacks and abort reads, delays and writes on teardown. Drop lists, selection, drafts, dialogs and notices. Ignore late successes and 401s even after the same user signs back in. For cookie changes in another tab, broadcast sign-in/out invalidation without credentials and recheck on tab return, hiding stale content during revalidation. Browser cancellation cannot undo a server write.

## Separate approval B · CSRF protection before production

The API uses AddIdentity, authentication and authorization middleware and [Authorize] on shoes, me and logout. Program.cs has no explicit application cookie configuration or antiforgery validation. The frontend can use today's API, but client-side gating cannot enforce CSRF protection. Recommend the [ASP.NET Core antiforgery token pair](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0) over relying solely on SameSite. This adds a bootstrap request and requires coordinated client changes.

- **API changes only with approval.** In StrideKit.Api/Program.cs configure antiforgery with X-CSRF-TOKEN and global AutoValidateAntiforgeryTokenAttribute for unsafe controller requests. Add anonymous-accessible GET /api/auth/antiforgery in AuthController using IAntiforgery.GetAndStoreTokens for the current principal. Return only the request token as JSON with no-store caching. Keep cookies HttpOnly, use Secure in HTTPS deployments and review SameSite=Lax for Identity with Strict for antiforgery. Preserve local HTTP development or coordinate HTTPS for both hosts.
- **Coverage.** Validate register, login, logout, shoe POST, PUT and every status PATCH, plus future unsafe verbs. Leave safe GETs exempt. Return a recognizable 400 ProblemDetails for antiforgery failure so it stays distinct from credentials and expiry.
- **Coordinated frontend.** Obtain a token before the first mutation for the resolved identity, keep it in memory and attach the header only to same-origin unsafe API calls. Discard and renew after login, logout, expiry or account change. Registration keeps the anonymous identity. On token rejection recheck identity and renew before explicit resubmission. Never send a write with a stale token or replay it silently.
- **Swagger and tests.** Document the header in development OpenAPI and provide Swagger UI token acquisition/header injection with refresh on identity change, keeping validation enabled. Update integration helpers to obtain tokens per cookie-preserving client and principal, including anonymous registration/login and shoe setup. Test missing, wrong-client and stale tokens, valid writes and unaffected GETs. Preserve existing LocalDB isolation and authorization assertions. Coordinate enforcement with client rollout to avoid breaking current writes.

## Verification after approval

- Use Vitest, jsdom, Testing Library, user-event and existing fetch stubs. Assert visible screens, focus, messages and request bodies. Cover required inputs, password boundaries and mismatch, visibility toggles, Enter, duplicate prevention, registration success and errors, generic invalid login and successful login.
- Exercise delayed restoration, anonymous startup, retry after offline/5xx, malformed responses, successful and failed logout, expiry across shoe operations and no protected UI or requests before authentication. Resolve old requests after account switching and verify neither data nor errors cross sessions. Retain all Shoes regression tests.
- In StrideKit.Web run npx tsc -b, npm run lint, npm test and npm run build. Run dotnet test StrideKit.sln where supported with the existing guarded test database. Report skipped checks and blockers.
- Check phone and desktop widths, long usernames, keyboard flow and feedback. Through Vite and an isolated development database verify registration, login, refresh, own shoes, edits, expiry, logout, second-account isolation and tab switching. Avoid changes to personal data.

**Approval A** covers the frontend against current contracts. **Approval B** covers the coordinated antiforgery changes separately. Keep all other features out of scope. No commits or pushes.
