# Changelog

All notable changes to this project are documented here. Format loosely follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Package versions are MinVer-derived from
git tags (see `README.md` — "Versioning & Releases").

## [Unreleased]

### Build
- The release workflow no longer has a NuGet.org push step. The Platform API's license terms do not
  allow publishing this SDK to NuGet.org; packages are attached to the GitHub release only.

## [0.3.0] - 2026-12-16

### Added
- `OAuthTokenResponse.IsExpired(TimeProvider, int)` overload and an
  `AuthSessionService(ITokenProvider, TimeProvider)` constructor, so token expiry can be judged
  against an injected clock. The existing overloads use `TimeProvider.System` and are unchanged.
- `AddBibleApiClients` and `AddBibleComponents` register `TimeProvider.System` (with `TryAdd`, so an
  app's own `TimeProvider` registration wins). The OAuth bearer handler, outbound rate limiter and
  `AuthSessionService` use it.
- Each library package now embeds an SPDX 2.2 software bill of materials
  (`_manifest/spdx_2.2/manifest.spdx.json`).
- `VerseRange` (BiblePlatform.UsfmReferences) has `<`, `<=`, `>` and `>=` operators, consistent
  with its existing `CompareTo`.

### Changed
- All library logging goes through source-generated `[LoggerMessage]` methods instead of
  `logger.LogDebug(...)`-style extension calls: no message parsing or argument boxing per call, and
  nothing is formatted when the level is disabled. Messages and levels are unchanged; each log event
  now has a stable event name (its method name).
- The outbound rate limiter is now an internal `TimeProvider`-driven token bucket instead of
  `System.Threading.RateLimiting.TokenBucketRateLimiter`, whose refill timer cannot be faked. Burst
  size, refill rate, queue limit, oldest-first queueing and cancellation behave as before. Its tests
  advance a fake clock instead of sleeping, removing the flaky-timing class of failure fixed in #39.

### Build
- CodeQL code scanning (C# and workflow files) on pushes, PRs and weekly.
- Mutation testing (Stryker.NET) in CI with an enforced minimum score per library.
- Library projects are analyzed at `AnalysisLevel=latest-recommended`, with warnings as errors.
- Releases are automated: pushing a `v*` tag builds, tests, validates and packs the libraries and
  publishes a GitHub release with the tag's changelog section and the packages attached.
- A documentation site (DocFX: guides plus a generated API reference) is published to GitHub Pages
  from `Main`; PRs fail on broken doc links or cross-references.

## [0.2.0] - 2026-12-15

### Added
- `ISearchService` / `SearchService` (Platform.SDK.Services): `SearchVersesAsync` returns a
  `VerseSearchPage` of `VerseSearchHit`s, each with a typed `Reference` and its plain-text
  `Passage` resolved from the searched version (bounded-parallel lookups; a verse that can't be
  fetched comes back without text instead of failing the page). `GetSuggestionsAsync` returns
  completions, or trending queries for a blank query. Registered by `AddBibleComponents`.
- `BibleSearch` component (Platform.SDK.Components): search box with debounced suggestions and
  trending queries, verse results with text, did-you-mean, "Load more" paging, and an
  `OnVerseSelected` callback. Demonstrated on `PlatformTestApp`'s `/search` page.
- `PlatformTestApp` feature-demo pages, one per new SDK surface: `/versions`
  (`BibleVersionsQuery`), `/search` (every `ISearchClient` endpoint, including video search),
  `/videos` (`IVideoClient`), `/organizations` (`OrganizationsQuery` and playlists), `/audio`
  (`IAudioBibleClient`, with verse-timing highlight and per-verse playback), and `/notes`
  (`INoteClient` create/edit/delete, edits sent as a changed-fields-only `PATCH`). `/auth/login`
  now accepts a local-only `returnUrl`, so signing in from a page returns to it.
- `INoteClient` for the signed-in user's notes (`/v1/notes`): `GetNotesAsync(NotesQuery)` (overlapping
  `passage_id`, `bible_id`, paging; 204 → empty page), `GetNoteAsync`, `CreateNoteAsync(CreateNoteRequest)`
  (idempotent via an auto-generated or caller-supplied `RequestId`), `UpdateNoteAsync(UpdateNoteRequest)`
  (PATCH), and `DeleteNoteAsync`. New models `Note`, `NotePassage`, `NoteStatus`. Registered by
  `AddBibleApiClients`; `AddBibleOAuth` attaches the bearer token to its pipeline. Colors are validated
  and lowercased, and fields the API would reject with a 400 are caught client-side.
- `Optional<T>` (Platform.API.Models): a set-or-unset wrapper for partial updates, where an omitted
  field (keep) and an explicit `null` (clear) mean different things. Assign values directly
  (`Title = null`) via its implicit conversion.
- `IAudioBibleClient` covering all seven `GET /v1/audio-bibles` routes: list (`AudioBiblesQuery` —
  `bible_id`, ordered `language_ranges[]`, up to 50 `stable_ids[]`, paging), get, index, books,
  book, chapters, and the playable chapter (`AudioChapter` with HLS/MP3 `PlaybackSources`, duration,
  and per-verse `AudioVerseTiming`s). Structure routes reuse `BibleIndex` / `IndexBook` /
  `IndexChapter`. Registered by `AddBibleApiClients`. No caching decorator, since playback URLs are
  signed and listing ids are per-response.
- `IOrganizationClient.GetOrganizationPlaylistsAsync` / `GetOrganizationPlaylistAsync`
  (`GET /v1/organizations/{id}/playlists[/{playlist_id}]`) returning the new `Playlist` model, with
  `fields[]` selection, paging (including `page_size=*`), and `Accept-Language`, all via
  `OrganizationPlaylistsQuery`. Playlist video ids resolve via `IVideoClient`. A 204 from the list
  endpoint (nothing licensed / no language match) is an empty page.
- `IBibleClient.GetVersionsAsync(BibleVersionsQuery)` overload exposing the `/v1/bibles` parameters
  the string overload can't: multiple ordered `language_ranges[]`, `all_available`, `license_id`,
  `fields[]`, and `page_size=*` (`ReturnAll`). Cached by `CachingBibleClient` under a key covering
  every member. The existing `GetVersionsAsync(string, ...)` overload is unchanged.
- `IOrganizationClient.GetOrganizationsAsync(OrganizationsQuery)` overload adding `fields[]` and
  `page_size=*` to `/v1/organizations`. The existing positional overload is unchanged.
- `ReturnAll` (`page_size=*`) is validated client-side against the API's rules — 1-3 fields, and no
  `PageSize` or `PageToken` — so a misuse throws `ArgumentException` instead of round-tripping to a 400.
- `ISearchClient.SearchVideosAsync` (`GET /v1/search-videos`) — the one search endpoint that had no
  coverage — returning `VideoSearchResult` with full `Video` metadata, spelling suggestions, and
  paging. Filters by organization and honors `Accept-Language`. A no-match / no-license result is an
  empty page rather than an exception, since the endpoint is license-filtered and paged.
- `UnifiedSearchResult.Videos` — `search-unified` also returns a `videos` bucket (ids only, resolved
  via `IVideoClient.GetVideoAsync`), which was previously dropped on deserialization. `videos` is
  now a documented `fields[]` value.
- `IVideoClient` — the Videos category (`GET /v1/videos`, `GET /v1/videos/{video_id}`), the first
  of the platform-parity gaps identified against the published API reference (search-videos,
  organization playlists, audio Bibles, and notes are still outstanding). Filters by organization,
  playlist, language, and runtime; `runtime_ranges[]` is modeled as a `VideoRuntimeRange` type so
  the malformed ranges the API rejects with 400 can't be constructed. New models: `Video`,
  `VideoThumbnail`, `VideoOrientation` (unrecognized values map to `Unknown` rather than failing
  deserialization), and `PlaybackSource` (shared with the upcoming audio Bibles client). Ships
  client-only, per `docs/adr/0006-no-services-wrapper-for-newer-categories.md`.
- `specs/` — versioned, verified records of the platform's actual wire contract (as opposed to
  `docs/adr/`'s records of decisions this repo made), starting with
  `0001-oauth-signin-and-data-exchange.md`. Added in response to the `requested_permissions[]`
  and `granted_permissions`-hop bugs below, both of which shipped past a fully green test suite
  because nothing encoded the platform's actual observed behavior as a checked assertion.
- `PlatformTestApp.Tests/Auth/OAuthCallbackHandlersTests.cs` — the OAuth callback dispatch logic
  in `OAuthCallbackHandlers.cs` had no test coverage at all before this; now covers all four
  callback shapes, including a regression test for the `granted_permissions`-hop bug below.
- `docs/adr/0006-no-services-wrapper-for-newer-categories.md` — records, as a deliberate decision
  rather than a gap, that the nine newer API categories intentionally ship client-only with no
  `Platform.SDK.Services` wrapper.
- Clients for the nine remaining Bible Platform API categories that had no .NET coverage:
  `IAppClient`, `ILanguageClient`, `IFontClient`, `ILicenseClient`, `IOrganizationClient`,
  `IImageClient`, `IVerseOfTheDayClient`, `IPermissionClient` (OAuth-authenticated), and
  `ISearchClient` (query suggestions, unified/topic/verse/image search). Registered via
  `AddBibleApiClients`/`AddBibleOAuth` alongside the existing Bible/Passage/Highlight clients, with
  matching models in `Platform.API.Models`.

- Mutation-testing coverage (via Stryker.NET) for the files it previously found weakest:
  `CachingBibleClientTests`/`CachingPassageClientTests` (new; both decorators were previously at
  0% mutation score, every mutant `NoCoverage`) and an expanded `OAuthClientTests` covering
  `BibleOAuthClient`'s redirect-uri/scope wiring, `BuildDirectDataExchangeUrl` (previously almost
  entirely untested), the Data Exchange approval's status/Location check, and query-string
  parsing edge cases. `BibleOAuthClient.cs`'s mutation score moved from 52.27% to 67.05%; see
  `docs/adr/0002-caching-decorator-over-hybridcache.md` for the caching-side fix this also
  uncovered. Project-wide mutation score moved from 48.89% to 53.99% as a result. Also added a
  full `ServiceCollectionExtensionsTests` suite (client registration for all twelve typed clients,
  both `AddBibleApiClients` overloads, `AddBibleOAuth` null checks/options propagation/handler
  pipeline, and a previously-untested `AddBibleCaching`), moving `ServiceCollectionExtensions.cs`
  from 28.21% to 89.74% (the remaining survivors are confirmed-equivalent mutants — see commit
  history for the empirical verification). `FontClientTests` likewise grew to cover the
  `GetFontsAsync` request path and its null-body fallback, the exception messages both guard
  clauses produce, and — the one real bug risk the gap analysis surfaced — `GetStylesheetAsync`'s
  `fontId <= 0` guard, which had no test at all, leaving its boundary and its throw uncovered.
  `FontClient.cs` moved from 30.30% to 51.52%; every mutant that survives it is now either a
  `logger.LogDebug` template/statement mutation or `ConfigureAwait(false)` → `(true)`, neither of
  which is observable behavior in this codebase (all tests use `NullLogger`, and no host here
  installs a `SynchronizationContext`). Added `ApiRequestHelperTests.cs` — the shared
  `EnsureSuccessAsync`/`GetJsonAsync` helper every typed client calls through had no dedicated
  test file and relied entirely on incidental coverage from individual client tests; the new
  tests assert directly on the error-path `BibleApiException`'s status code, message text, and
  response body, and on the `configureRequest` overload actually applying per-request headers
  (e.g. `Accept-Language`) before the request is sent. `ApiRequestHelper.cs` moved from 33.33% to
  41.67%; the remaining survivors are the same two established non-issues (`ConfigureAwait`
  true/false equivalence and unasserted `logger.LogError` calls). `HighlightClientTests` grew to
  cover the null-passage/null-color guard clauses across `GetHighlightsAsync`,
  `CreateOrUpdateHighlightAsync`, and `ClearHighlightsAsync`; the null-body-returns-empty-list
  fallback for `GetHighlightsAsync`/`GetRecentColorsAsync`; the previously `NoCoverage`
  `BibleEmptyResponseException` thrown when `CreateOrUpdateHighlightAsync` gets an empty response
  body; and the previously `NoCoverage` `ToNormalizedUsfm` catch block, which wraps a
  `Reference.ToString()` failure as a `BibleApiException` — confirmed reachable (not
  defensive/dead code) via `Reference.FromString("GEN")`, a book-only reference whose `ToString()`
  throws `InvalidOperationException` by its own documented contract. `HighlightClient.cs` moved
  from 40.35% to 63.16%; the remaining survivors are the same two established non-issues.
  `OrganizationClientTests` grew to cover the previously-untested `pageToken`/`pageSize` guard
  clauses across all three methods (including the `pageSize == 0` boundary, which a weaker `< 0`
  check would have let through), the `Accept-Language` header actually being attached when
  provided, and exact (not just substring) query-string assertions for `GetOrganizationsAsync`'s
  and `GetOrganizationBiblesAsync`'s URL builders — the prior substring (`.Contain(...)`)
  assertions let query-separator bugs (`?` vs `&` placement) survive undetected.
  `OrganizationClient.cs` moved from 44.09% to 84.95%; the lone non-logging/non-ConfigureAwait
  survivor (`BuildOrganizationBiblesUrl`'s first separator check) is a mathematically equivalent
  mutant — `hasQuery` is provably `false` at that call site on every reachable path, since it's
  the first possible separator-insertion point in the method. Added a dedicated
  `OAuthTokenResponseTests.cs`, consolidating and extending the handful of `OAuthTokenResponse`
  tests that previously lived incidentally inside `OAuthClientTests.cs`: direct tests for
  `IsExpired`'s JWT-`exp`-claim fallback path, including which of `IdToken`/`AccessToken` takes
  precedence when both carry an `exp` claim and the buffer-seconds boundary around it; the
  previously `NoCoverage` early-return when `AccessToken` is null/empty/whitespace; and full
  precedence coverage for the 4-way claim-fallback chains in `GetUserName()`, `GetEmail()`, and
  `GetDisplayIdentity()` (each claim source tested in isolation plus the priority ordering between
  adjacent sources, since none of those branches had dedicated tests before — only incidental,
  partial coverage via two higher-level `GetDisplayIdentity` tests). `OAuthTokenResponse.cs` moved
  from 33.90% to 96.61%; the only two survivors are `>=` → `>` equality mutations on the two
  expiration-boundary comparisons, both empirically confirmed equivalent — `DateTimeOffset.UtcNow`
  is a live, monotonically-advancing clock with no injectable abstraction in this type, so by the
  time it's read inside `IsExpired`, it has always already advanced strictly past any
  previously-computed threshold, making exact equality unreachable in a real test. Remaining weak
  spots are concentrated in `OAuthBearerTokenHandler.cs` (~39%), `InMemoryTokenProvider.cs`
  (~42%), `VerseOfTheDayClient.cs` (~44%), `AppClient.cs` (~46%), and `PermissionClient.cs` (50%)
  — not yet addressed.

### Changed
- Relicensed from MIT to Apache License 2.0 (all five packages, including
  `BiblePlatform.UsfmReferences`). See `LICENSE` and the new `NOTICE` file.
- Repositioned this repository as a clone-and-build reference implementation rather than an
  installable SDK, and removed remaining "YouVersion"/"Life.Church" branding from identifiers,
  doc comments, and messages (factual/technical references — API URLs, header names, JSON
  property names, the required non-affiliation disclaimer — are unaffected).
- CI now merges every test project's coverage output and fails the build if merged line coverage
  drops below 65%, instead of only publishing a coverage summary with no enforced threshold. See
  the "Enforce coverage floor" step in `.github/workflows/ci.yml`.

- CI now runs on pushes and pull requests to `Main`. The trigger said `main`, and branch filters are
  case-sensitive, so changes to the default branch were never built or tested by CI.
- CI fails when the NuGet vulnerability scan finds anything (the scan command always exits 0), and
  runs `Platform.API.Analyzers.Tests`, which enforce the layer boundaries.
- CI checks out the full git history, so MinVer versions CI builds from tags instead of `0.0.0-alpha`.
- NuGet package validation is back on in CI, with the last release tag as its baseline (see
  `README.md`, "Versioning & Releases").
- Patched vulnerable transitive dependencies (`System.Security.Cryptography.Pkcs`,
  `Microsoft.Extensions.Validation`, `AngleSharp`). `Microsoft.Extensions.*` packages are now
  10.0.16, and the component tests moved to bunit 2.
- `BibleSearch` logs a warning when loading suggestions fails, instead of swallowing it silently.
  The UI still just shows no suggestions.

### Fixed
- `OAuthBearerTokenHandler` could stop refreshing expired tokens for good. When a refresh completed
  before the handler stored it (a fast or synchronous refresh), the completed task stayed cached,
  and every later expired-token request reused its stale result instead of refreshing. Requests
  then failed authentication once that token expired too. The handler now shares a refresh only
  while it is still running.
- `IOrganizationClient.GetOrganizationAsync` now URL-escapes `organizationId`; an id containing `/` or `?`
  previously produced a request to the wrong path.
- `ISearchClient` now rejects a `query` longer than 100 characters up front, matching the platform's
  documented 1-100 limit on every search endpoint except `search-queries` (which has no limit and
  is unchanged). Previously this round-tripped to a server-side 4xx.
- `ApiRequestHelper.GetJsonAsync` threw `JsonException` ("The input does not contain any JSON
  tokens") on a `204 No Content` response, because it tried to deserialize the empty body. The
  platform documents 204 for "no matches / paged past the end" on several list endpoints
  (organizations today; videos, playlists, and audio Bibles next), so a perfectly normal empty
  result surfaced as a crash. A 204 now deserializes to `default`, so list methods return an
  empty page through their existing null fallback, and single-resource methods throw
  `BibleEmptyResponseException` as they already did for a null body.
- `CachingBibleClient.GetIndexAsync` (backing `GetBooksAsync`/`GetChaptersAsync`/`GetVersesAsync`)
  was wired to `BibleCacheOptions.VersionsTtl` instead of `BooksTtl`, making `BooksTtl` dead
  config. Found via mutation testing — both caching decorators had zero test coverage before this.
  See `docs/adr/0002-caching-decorator-over-hybridcache.md`.
- `IBibleOAuthClient.CompleteIdentityCallbackAsync` sent identity fields (`yvp_id`, `user_name`,
  `user_email`, `profile_picture`) from the OAuth callback redirect back to the platform to
  retrieve a code. Following the platform's 2026-07-20/21 sign-in change, the callback redirect no
  longer carries those fields at all — only `state` — so that method could never succeed. Replaced
  it with `CompleteAuthorizationCallbackAsync(state, codeVerifier)`, which replays `state` alone to
  `AuthCallbackEndpoint` and returns the new `AuthorizationCallbackResult` (the redeemed token, plus
  `GrantedPermissions` distinguishing "not requested" from "requested and empty"). User identity is
  now read from the token's `id_token` claims instead of the callback query string. Updated
  `PlatformTestApp`'s callback handling and `docs/oauth-guide.md` to match.
- `Platform.API/README.md`'s install snippet showed a stale `Version="1.0.0"` that doesn't exist on
  the feed (actual published version was `0.1.0`), which would cause a restore failure for anyone
  copying it as-is.
- The "Additional docs" links (Getting started / Authentication / OAuth guide) on
  `Platform.API/README.md` were relative markdown links that resolve fine on GitHub but render as
  dead links on NuGet.org's README renderer. Converted to absolute GitHub URLs; same fix applied to
  the top-level `README.md`'s OAuth/PKCE guide link. `docs/getting-started.md` and
  `docs/authentication.md` were also missing entirely (the "Getting started" and "Authentication"
  links pointed at files that had never been created) — both added.
- `BuildAuthorizationUrl`/`BuildDirectDataExchangeUrl` sent requested Data Exchange permissions as
  a bare `requested_permissions=highlights` query parameter. The platform requires the array-bracket
  form (`requested_permissions[]=highlights`) and silently ignores the unbracketed name, so the
  consent UI never showed the permission and the resulting callback never carried
  `granted_permissions` — a sign-in would succeed but a subsequent "grant highlights access" request
  made during that same sign-in redirect would never actually be granted.

## [0.1.0] - 2026-07-14

### Added
- `IYouVersionOAuthClient.BuildAuthorizationUrl` now accepts an optional `requestedPermissions`
  parameter, appended to `/auth/authorize` as repeated `requested_permissions=...` query
  parameters. This shows the Data Exchange consent UI as part of the sign-in redirect itself,
  rather than requiring a separate `RequestPermissionsAsync` + `BuildDataExchangeApprovalUrl`
  round trip after sign-in completes; the result comes back as `granted_permissions` on the same
  callback that carries `code`/`state`. This is the recommended way to request a resource
  permission (e.g. `highlights`) at sign-in time — `RequestPermissionsAsync`/
  `BuildDataExchangeApprovalUrl` remain for requesting a permission later, without a full
  sign-in round trip.
- `IYouVersionOAuthClient.ParseDataExchangeCallback` — parses the `data_exchange_status`,
  `granted_permissions`, `denied_permissions`, `error`, and `error_description` query parameters
  YouVersion appends to the app's callback URL after the Data Exchange approval page, returning a
  typed `DataExchangeCallbackResult`/`DataExchangeStatus`.
- `IYouVersionOAuthClient.CompleteDataExchangeApprovalAsync(dataExchangeToken)` — completes a Data
  Exchange approval via `POST /data-exchange?token={token}` using a previously-issued
  `RequestPermissionsAsync` token, for confidential clients that can skip the browser-rendered
  approval page. Requires the OAuth `HttpClient` to have `AllowAutoRedirect` disabled so the `303`
  response's `Location` header can be read directly.
- Data Exchange documentation section in `Platform.API/README.md` covering the full
  request-token → approval-page → callback flow.

### Fixed
- The Data Exchange approval page never appeared during `PlatformTestApp`'s sign-in flow.
  Compounding causes: (1) `PlatformTestApp` was missing `requested_permissions` on
  `/auth/authorize` entirely, which is what actually triggers the consent UI during sign-in (see
  the `Added` entry for `BuildAuthorizationUrl`'s new `requestedPermissions` parameter);
  (2) `Results.Redirect` was called with `Uri.ToString()` instead of `Uri.AbsoluteUri` on the
  authorization/approval URLs in `PlatformTestApp/Program.cs` — `.ToString()` un-escapes
  percent-encoded characters for display (e.g. turning `scope=openid%20profile%20email` back into
  a literal, RFC-invalid `scope=openid profile email` with raw spaces), silently corrupting the
  outbound redirect. Note: in live testing, the completed consent grant has been observed coming
  back both as `granted_permissions` on the same callback as `code` *and* as a separate
  `data_exchange_status` callback (the same shape `ParseDataExchangeCallback`/
  `BuildDataExchangeApprovalUrl` use) — `PlatformTestApp` handles both; don't remove either path
  without confirming via a real completed sign-in that it's unreachable.
- `BuildDataExchangeApprovalUrl` was missing the app key entirely. The Data Exchange approval
  page is a top-level browser redirect and can't carry the `X-YVP-App-Key` header, so the app key
  must be sent as an `x-yvp-app-key` query parameter instead — the URL would otherwise fail to
  resolve the calling app. `YouVersionOAuthClient` now reads `YouVersionApiOptions.AppKey` for
  this (and throws `InvalidOperationException` if it isn't configured).
- `RequestPermissionsAsync` (`POST /data-exchange/token`) wasn't sending `x-yvp-app-key` either,
  even though the API reference lists it as an accepted query parameter for resolving the calling
  app on that endpoint; it's now included alongside the existing bearer token.
- `CompleteDataExchangeApprovalAsync` sent a `requested_permissions` JSON body and an
  `Authorization` bearer header to `POST /data-exchange` — neither matches the documented
  contract. That endpoint takes **no request body**; the permissions granted are whatever was
  fixed when the Data Exchange token was created via `RequestPermissionsAsync`. The method now
  takes that token directly (`CompleteDataExchangeApprovalAsync(dataExchangeToken)`) and sends it
  as the `token` query parameter, matching `POST /data-exchange?token={token}`. **Breaking change**
  to the (unreleased) method signature.
- `PlatformTestApp`'s `/auth/callback-complete` swallowed any failure from
  `RequestPermissionsAsync`/`BuildDataExchangeApprovalUrl` and silently redirected to the same URL
  as a successful sign-in (`/?auth_mode=code`), so a broken Data Exchange request looked identical
  to the user never being asked for `highlights` at all. The error now reaches the `oauth_error`
  query parameter the home page already renders.
- Cross-user OAuth token leakage: `PlatformTestApp` now registers a scoped, session-backed
  `SessionTokenProvider` before calling `AddYouVersionOAuth`, instead of relying on the library's
  default singleton `InMemoryTokenProvider` (which is documented as console/test-only).
- `IHighlightClient`'s HTTP pipeline was missing `OAuthBearerTokenHandler`, causing authenticated
  highlight requests to fail silently.
- OAuth token exchange used a relative URI against an `HttpClient` with no `BaseAddress`.
- `InMemoryTokenProvider` is now thread-safe (`SemaphoreSlim`-guarded) and `IDisposable`.
- `OAuthBearerTokenHandler` now single-flights concurrent token refreshes instead of firing a
  separate refresh call per in-flight request at token expiry.
- `Verse.cs` used the incorrect namespace `Platform.API.Models.Models`; corrected to
  `Platform.API.Models`.
- `BibleVersionSummary.Copyright` was missing `[JsonPropertyName("copyright")]` and likely never
  deserialized from real API responses.
- `YouVersion.UsfmReferences` package metadata incorrectly attributed copyright to "YouVersion";
  corrected to reflect it as an unofficial, independently-authored port.

### Changed
- `YouVersionApiException` no longer overloads `HttpStatusCode.OK`/`NotFound` to mean "empty body" —
  introduced a dedicated `YouVersionEmptyResponseException` for that case.
- `Reference`/`VerseRange` construction centralized in `PassageService` instead of being duplicated
  across `BibleReader.razor.cs`, `PassageDisplay.razor.cs`, and `CustomReader.razor`.
- The synthetic unsigned-JWT query-parameter sign-in shortcut in `PlatformTestApp` is now gated
  behind `IsDevelopment()`.

### Removed
- `Microsoft.FluentUI.AspNetCore.Components` (+ `.Emoji`/`.Icons`) dependency from
  `Platform.SDK.Components` — the SDK's Bible components never used any Fluent tags; the dependency
  moved to `PlatformTestApp`, the actual consumer of Fluent's toast/dialog/tooltip providers.
- Dead code: `OAuthCallback.razor` (superseded, unreachable OAuth callback duplicate), `PassageDisplay`
  component (broken, unreferenced), empty `BibleVerseComponent.*` scaffolding, `Areas/MyFeature`
  Razor Class Library template page, unused `VerseComponent.razor.js`, five unused `[Parameter]`s
  on `VersePicker`, and the default `Counter.razor`/`Weather.razor` scaffold pages (with their
  `NavMenu` links).
- `RichardSzalay.MockHttp` test dependency (unused) and consolidated duplicate hand-rolled
  `CapturingHandler` test fakes into one shared implementation.

### Added
- `Platform.API.Tests/Architecture/ApiClientBoundaryTests.cs` — architecture-fitness test enforcing
  that `PlatformTestApp`/`Platform.SDK.Components` never reference `Platform.API` client types
  directly.
- Integration test resolving `IHighlightClient` from DI and asserting a real `Authorization` header
  reaches the outgoing request.
- `[Required]` validation on `YouVersionOAuthOptions.ClientId`; both API-client and OAuth options
  now use `AddOptions<T>().ValidateOnStart()` so misconfiguration fails at startup, not mid-request.
