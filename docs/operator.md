# Operator guide: cPanel License plugin

> **This plugin has NOT been tested against a real cPanel License Reseller (Manage2) account.** Its tests run against an
> in-process stub whose reply bodies follow the examples of the Manage2 documentation. Try it with one licence on a test
> address before you sell with it, and read the list of assumptions at the end of this page.

## What you need

- A cPanel License Reseller (Manage2) partner account, with a user name and a password.
- In Manage2, under *Dashboard > Security > Add an Access IP*, the public address the Hostpanel server calls from.
- In Hostpanel, a server of this plugin (module `cpanellicense`) with:
  - host name `manage2.cpanel.net` (no other host is accepted), port empty or 443, SSL on;
  - **Username** and **Password**: the Manage2 partner user name and password. This is the one credential type the plugin
    uses: HTTP Basic authentication, as the Manage2 documentation describes for user name and password. Manage2's key-based
    authentication is not used. The host stores the password encrypted, the plugin sends it only in the authorization header
    to `manage2.cpanel.net`, and it is never logged;
  - **Group ID** (optional): the Manage2 group id, such as `G294658`, new licences are added to. Empty means the account's
    default group. The *Test connection* button checks that the group belongs to the account.
- A Hostpanel product per cPanel package. The product's licence id is the Manage2 package id, which the product form
  offers from the plugin's list (only valid cPanel and WHM packages).

## Behaviour to know

- A licence is for **one IP address**. A client who enters a host name is refused with an invalid address message.
- Ordering for an address that already holds a licence of another package or another holder is refused as *address taken*.
  A repeated order for the same service finds its licence and buys nothing.
- **Changing the IP address** moves the licence in place and keeps its package. If Manage2 gives the licence a new id, the
  host stores the new one.
- **Cancel** expires the licence. This is final: Manage2 stops billing it. Reactivating an expired licence is not offered by
  the plugin.
- **Suspend is not available.** Manage2 has no function that suspends a licence, so a suspended Hostpanel service leaves its
  licence active until it is cancelled.
- A failure of Manage2 that is not a clear answer (it is down, rate limiting, or answers something unexpected) leaves the
  service pending; the host retries. Manage2's own error sentences are never shown, so the reason a rejection is given as is
  only *other* unless it is an address or package problem. Look at the Manage2 account if an order keeps being refused.

## Assumptions not verified against a real account

These are read from the documentation and have to be checked on the first real use:

1. **Calling address.** Manage2 needs the calling address registered as an access address. How a call from an unlisted
   address is answered (HTTP 401 or 403, or HTTP 200 with `status` 0) is not documented. HTTP 401 and 403 are read as
   refused credentials; `status` 0 on the connection test (a read with no argument) is also read that way.
2. **Empty answers.** A lookup of an address that holds no licence is assumed to answer an empty list or `status` 0, and a
   read of a licence id the account does not hold is assumed to answer `status` 1 with no licence. A read that answers
   `status` 0 for an unknown id would be thrown, and a cancel of such a licence would keep failing.
3. **Raw Lookup scope.** `XMLRawlookup.cgi` is assumed to list the licences of an address, whoever holds them. If it lists
   only the account's own, a licence another partner holds on the address is found out only when the add is rejected, and
   the refusal is then `Other` instead of `AddressTaken`.
4. **Expired licences.** An expired licence is read with `expired=1` of `XMLlicenseInfo.cgi`; the documentation says to pass
   it only from a browser. If the licence list does not return it, a read of an expired licence answers *not found*.
5. **The move.** `XMLtransfer.cgi` moves a licence in place. The documentation's JSON example shows `status` 0 for a move
   that happened and its XML example shows another address than its request, so the plugin ignores the reply and reads the
   new address. Whether a move keeps the licence id and the external notes is unknown; both cases are handled.
6. **Identifiers.** The documentation writes package ids as `P2`, `008` and `21159`, and group ids as `G294658` and `013`.
   Package ids are compared ignoring case and the leading zeros of a number. Whether the id of `XMLpackageInfo.cgi` is the
   one `XMLlicenseInfo.cgi` and `XMLRawlookup.cgi` return is not documented.
7. **Products.** Only packages with `producttype` 1 and `valid` 1 are listed, because other Manage2 products need more than
   an IP address. That 1 is the cPanel and WHM licence is taken from the package list example.
8. **Add.** `force=0` and `dryrun=0` are sent explicitly. Whether `force=0` also stops Manage2 from reactivating a recently
   expired licence of the address, and what Manage2 says when the balance is exhausted, is not documented; both would be a
   rejection, answered `Other`.
9. **Addresses.** The plugin accepts the addresses the SDK accepts (public IPv4 and IPv6). Whether Manage2 licenses an IPv6
   address is not documented.
10. **Methods.** Reads are GET and changes are POST with a form body. The documentation says both methods are supported.

## Manage2 documentation used

- Guide to the Manage2 API: https://docs.cpanel.net/manage2/knowledge-base/guide-to-the-manage2-api/
- Manage2 Authentication Methods: https://docs.cpanel.net/manage2/knowledge-base/manage2-authentication-methods/
- Add Licenses (`XMLlicenseAdd.cgi`): https://docs.cpanel.net/manage2/api/manage2-api-add-licenses/
- List License Information (`XMLlicenseInfo.cgi`): https://docs.cpanel.net/manage2/api/manage2-api-list-license-information/
- Raw Lookup (`XMLRawlookup.cgi`): https://docs.cpanel.net/manage2/api/manage2-api-raw-lookup/
- Expire Licenses (`XMLlicenseExpire.cgi`): https://docs.cpanel.net/manage2/api/manage2-api-expire-licenses/
- Change a License IP Address (`XMLtransfer.cgi`): https://docs.cpanel.net/manage2/api/manage2-api-change-a-license-ip-address/
- List Package Information (`XMLpackageInfo.cgi`): https://docs.cpanel.net/manage2/api/manage2-api-list-package-information/
- Display Groups (`XMLgroupInfo.cgi`): https://docs.cpanel.net/manage2/api/manage2-api-display-groups/
