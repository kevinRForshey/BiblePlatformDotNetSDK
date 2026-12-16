---
_layout: landing
title: Overview
---

# Bible Platform SDK for .NET

An unofficial .NET SDK for the [Platform REST API](https://developers.youversion.com): typed HTTP
clients, OAuth/PKCE authentication, and Blazor components for browsing Bible versions, reading
passages and managing highlights.

> **Not affiliated with or endorsed by YouVersion / Life.Church.** This is an independent reference
> implementation built against the platform's public API.

## Where to start

- [Getting started](getting-started.md): install the SDK and make a first read-only API call.
- [Authentication](authentication.md) and the [OAuth guide](oauth-guide.md): app keys and user
  sign-in with OAuth/PKCE.
- [API reference](api/index.md): every public type, generated from the XML doc comments.
- [Architecture decisions](adr/README.md): why the SDK is structured the way it is.

## Packages

| Package | What it contains |
|---|---|
| `Platform.API.Models` | Zero-dependency domain model types. |
| `Platform.API` | Typed HTTP clients, OAuth+PKCE, caching decorators, resilience and rate limiting, DI wiring. |
| `Platform.SDK.Services` | Business-logic services between the API clients and the UI. |
| `Platform.SDK.Components` | Blazor components: pickers, `BibleReader`, click-to-highlight verses, sign-in. |
| `BiblePlatform.UsfmReferences` | Parsing and validation of USFM scripture references. |

Source, issues and releases: [GitHub](https://github.com/kevinRForshey/BiblePlatformDotNetSDK).
