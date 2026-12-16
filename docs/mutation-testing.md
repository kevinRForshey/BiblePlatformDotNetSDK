# Mutation testing

[Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) checks whether the test
suites actually assert on behavior, not just execute it: it makes small deliberate changes
("mutants") to the source — flipping a `>` to `>=`, deleting a null-check, changing a boundary
constant — and reruns the tests against each one. A mutant that no test fails on ("survives")
marks a gap: the code path ran, but nothing verified its result.

It is set up as a [local .NET tool](../.config/dotnet-tools.json) (`dotnet tool restore` pulls it
in) rather than a CI gate — a full mutation run is much slower than the regular test suite, so it's
a periodic/manual check, not something that blocks every push.

## Running it

```bash
dotnet tool restore
cd <Project>.Tests
dotnet dotnet-stryker
```

Each testable library has its own `stryker-config.json` in its `*.Tests` project directory (that's
also where the HTML report lands, under `StrykerOutput/`). The `project` key in each config picks
the source project to mutate out of the test project's references, since most test projects here
reference more than one project in the `Models -> API -> Services -> Components` chain.

## Coverage

| Project | Config | Status |
|---|---|---|
| `BiblePlatform.UsfmReferences` | [`BiblePlatform.UsfmReferences.Tests/stryker-config.json`](../BiblePlatform.UsfmReferences.Tests/stryker-config.json) | Runs in CI. Score 98.6% (2026-12-15); fails below 90%. |
| `Platform.SDK.Services` | [`Platform.SDK.Services.Tests/stryker-config.json`](../Platform.SDK.Services.Tests/stryker-config.json) | Runs in CI. Score 97.4% (2026-12-15); fails below 90%. |
| `Platform.API` | [`Platform.API.Tests/stryker-config.json`](../Platform.API.Tests/stryker-config.json) | Runs in CI. Score 90.1% (2026-12-15); fails below 85%. |
| `Platform.SDK.Components` | [`Platform.SDK.Components.Tests/stryker-config.json`](../Platform.SDK.Components.Tests/stryker-config.json) | Does not currently run — Stryker.NET's rollback-on-compile-error step can't handle mutating an overridden Blazor lifecycle method (e.g. `OnParametersSetAsync`) in a `.razor.cs` code-behind partial class, and the whole run aborts with an internal compilation error. This is a known category of issue with Stryker.NET and Razor component code-behind, not something fixable from this repo's side. The config is left in place in case a future Stryker.NET release resolves it. |

## CI gate

[`.github/workflows/mutation.yml`](../.github/workflows/mutation.yml) runs Stryker for the three
libraries above on every pull request and push to `Main` (about five minutes in total). Each job
fails when its library's score drops below the `break` threshold in its `stryker-config.json`, and
uploads the HTML report as a workflow artifact. The job summary shows each score.

Thresholds sit a few points under the measured score, so ordinary churn passes but a change that
adds untested behavior does not. When a library's score rises and stays up, raise its `break`
threshold to lock the gain in. Stryker requires `low` to be at least `break`.
