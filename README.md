# Hostpanel cPanel License plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A licence plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that sells cPanel and WHM licences through a
cPanel License Reseller (Manage2) partner account. It is owned and published by Innovayse. It is an external plugin: a
separate .NET class library that references only the published `Hostpanel.Sdk` package and implements
`ILicenceProviderPlugin`.

- Plugin id: `cpanellicense`, type `Provisioning`, capability `licence`, server module `cpanellicense`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0**, pinned in `Directory.Packages.props`, the first SDK release that contains
  `ILicenceProviderPlugin`; it first ships with host 0.12.0 (`minHostVersion`).
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).
- **Not tested against a real reseller account.** Read [docs/operator.md](docs/operator.md) before using it.

## What it does

One plugin instance serves every Manage2 partner account. The host sends the server record with each call and the plugin
keeps no state. The provisioning reference of a licence is its Manage2 licence id. A product is a Manage2 package id
(for example `8`); the plugin lists the valid cPanel and WHM packages (`producttype` 1) of the account, each bound to an IP
address only.

| Host operation | Manage2 function (`https://manage2.cpanel.net/...`) | Notes |
|---|---|---|
| List products | `XMLpackageInfo.cgi?expand` | Valid packages of product type 1, each once, `Bindings` = `IpAddress`. |
| Issue | `XMLRawlookup.cgi?ip=&all=1`, then `XMLlicenseAdd.cgi` (POST: `ip`, `packageid`, `groupid`, `external_notes`, `force=0`, `dryrun=0`) | Looks at the address first; see Idempotency. |
| Read | `XMLlicenseInfo.cgi?liscid=` (and `expired=1` for an expired licence) | Active, or expired. Manage2 has no suspended or pending state. |
| Change the IP address | `XMLtransfer.cgi` (POST: `oldip`, `newip`, `packageid`, `force=0`, `dryrun=0`) | In place. The result is read back from the new address. |
| Cancel | `XMLlicenseExpire.cgi` (POST: `liscid`, `reason`, `expcode=normal`) | Expires the licence for good; billing stops, the address is free. |
| Suspend, unsuspend | none | `NotSupported`: Manage2 has no function that suspends a licence. Nothing is sent. |
| Test connection | `XMLgroupInfo.cgi?expand` | Read only. Also checks that a configured group id belongs to the account. |

Every call asks for JSON (`output=json`). All calls go through the host's `IPanelTransport`; the plugin never creates its
own `HttpClient`.

### Credentials

The credentials are the **Manage2 partner user name and password**, used with **HTTP Basic authentication** (the
`Authorization` header; Manage2 also offers key-based authentication, which is limited to a subset of the account and is
not used). In the host's server form:

| Server field | Value |
|---|---|
| Host name | `manage2.cpanel.net` (no other host is accepted) |
| Port | empty or `443` |
| SSL | on |
| Username | the Manage2 user name (no colon) |
| Password | the Manage2 password |
| Group ID | optional: the id of the Manage2 group new licences are added to (letters and digits, for example `G294658`); empty means the account's default group |

The host stores the password encrypted. The plugin sends it only in the authorization header, to `manage2.cpanel.net` on
443, and never writes it to an address, a log line, an exception message or a result. Manage2 also requires the calling
address to be listed in Manage2 under *Dashboard > Security > Add an Access IP*; the address of the Hostpanel server must
be listed there.

### Idempotency and failing safely

- **Order.** The host's reference is written as the licence's external notes (at most 64 characters, so a longer reference
  is stored as its SHA-256). An order first looks up the address. A licence on it that is active, of the same package and
  carries the notes of this service is the answer of an earlier attempt: `AlreadyApplied`, nothing is bought again. Any
  other active licence on the address, whoever holds it, is refused with `AddressTaken`. Only then is a licence added.
  `force=0` is sent, so Manage2 never adds a licence over an existing one.
- **Cancel** reads the licence first; an expired, unknown or unlisted licence is `AlreadyApplied`, never `NotFound`. A
  licence that is still active after a failed expiry is `Refused`.
- **Move** answers `AlreadyApplied` for a licence already on the address, and finds a move whose answer was lost, even if
  Manage2 gave the licence a new id, by the notes of this service at the new address.
- **A vendor that cannot be reached** (or answers 429, 5xx, a redirect, something that is not JSON, too much, too slowly) is
  thrown as a `Manage2ApiException`, so the host keeps the service pending and retries. A licence is never reported
  issued unless Manage2 said so (its `status` 1 and a licence id).

### Refusals

Manage2 explains a failure only in prose (`reason`), which the plugin never reads or repeats. Refusals are therefore decided
from what can be read: `AddressInvalid` for a host name (cPanel licences are IP licences), `AddressTaken` as above,
`PackageUnknown` when an add was rejected and the account's package list does not hold the package, `AccessDenied` for
HTTP 401 or 403, and `Other` for any other rejection. `LimitReached` is never answered: Manage2 documents no way to tell an
exhausted balance from another rejection.

## Not implemented

- Suspend and unsuspend (not offered by Manage2).
- Licences of the products that need more than an IP address (360 Monitoring, Business Email, WHMCS Cloud and the like): they
  are not listed as products.
- A licence key: a cPanel licence is checked by its address.

## Assumptions to verify against a real account

See [docs/operator.md](docs/operator.md), which lists them. The tests run against a stub whose reply bodies follow the
examples of the Manage2 documentation, not against Manage2.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`. The listing icon is the official cPanel
logomark (`assets/icon.svg`); there are no screenshots yet.
