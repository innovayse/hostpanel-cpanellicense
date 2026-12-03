# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for cPanel License Reseller (the cPanel Manage2 API), published by
Innovayse. The plugin contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in
`Directory.Packages.props`. Move the pin deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.CpanelLicense/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: licences, packages, groups, notes, package ids, results
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (CpanelLicenseProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the platform, as IManage2Api
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and credentials, scripts, argument names, operation labels, limits
tests/Innovayse.Hostpanel.Plugins.CpanelLicense.Tests/   mirrors src/, plus Architecture/ and Support/
docs/operator.md               what an operator needs to run the plugin, and what has not been verified
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client, because the host
creates the plugin and the plugin has to compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `licence`, the interface
  (`ILicenceProviderPlugin`) the provider implements; a capability is declared only when it is implemented. `serverModules`
  lists the module ids the plugin serves. `serverAccountIdLabel` is `Group ID`: the account id of the server record is the
  Manage2 group new licences are added to.
- `minHostVersion` is the first host that knows the licence contract of the SDK. It is 0.12.0 (SDK 3.19.0 / host 0.12.0).
- `entryPoint` is the full name of the provider class and must be updated if the class moves.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`: the host already loads it.
- **Reach the platform only through `IPanelTransport`.** The plugin never creates its own `HttpClient`.
- **The credentials go only to the API's own host and port**, `manage2.cpanel.net` on 443, over SSL, in the `Authorization`
  header (HTTP Basic, the partner's Manage2 user name and password). A server record that names another host or port, or
  is saved without SSL, gets no endpoint. An answer that finally came from another address, and a redirect, are thrown.
- **A transport fault is wrapped, never passed on.** Infrastructure turns every `HttpRequestException` and `IOException` into
  a `Manage2ApiException` of kind `Unreachable` without the inner exception, because the message of a fault names the host
  and the port. Every unknown outcome is a `Manage2ApiException` with a kind (`RateLimited`, `ServerError`, `Unreachable`,
  `TimedOut`, `Unexpected`).
- **Refusals, missing licences and unsupported operations are outcomes**, never exceptions. Throw only when the result is
  unknown (a rate limit, a server error, a platform that cannot be reached, an answer that is not the documented JSON), so
  the host keeps the service pending and retries.
- **An outcome is decided from the HTTP status and the structured members** (`status`, `result`, the licence list) only,
  never from the `reason` text. The text is not even read, returned or logged.
- **A change is checked against the state.** Manage2's replies for a move and a failed add do not say why or reliably
  whether, so the plugin reads the licence or the address afterwards and answers from what is there.
- **A licence is marked with the host's reference.** The reference is written as the licence's external notes (at most 64
  characters, hashed when longer), which is how a retried order tells its own licence from somebody else's.
- **Every operation is idempotent**, as the SDK contract states. A cancel of an expired, unknown or unlisted licence is
  `AlreadyApplied`.
- **Never log or report a credential, and never put one in an address.**
- **No external product names beyond the vendor, internal system names or real server data** in code, comments, fixtures or
  documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
