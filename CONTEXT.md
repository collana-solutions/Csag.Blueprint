# Csag.Blueprint

The shared packages CSAG Blueprint applications are built on; this file names the concepts the packages own, so code, docs and reviews use one word for each.

## Language

### Sessions

**Session**:
One signed-in presence of a user account, held server-side and identified to the browser only by the session cookie. It belongs to one account, is scoped to at most one tenant at a time, and ends when it expires, is signed out, or is revoked.
_Avoid_: Login, ticket, cookie

**Session lifecycle**:
Everything that happens to sessions after sign-in in response to what happens to accounts and tenants — which sessions end, which keep running with rebuilt claims. The packages own it; the application only states intents.
_Avoid_: Session management

**Tracking record**:
The stored description of a session — its account, tenant, expiry, and the device and address it signed in from — that lets sessions be listed and revoked.
_Avoid_: Session row, active session entry

**Revocation**:
Ending sessions before they expire, so their next request is unauthenticated.
_Avoid_: Invalidation, logout (logout is the user ending their own current session)

**Revocation participant**:
An application component that ends the application's own credentials (refresh tokens, API keys) whenever the session lifecycle revokes sessions, for a subject that is a user or a service account.
_Avoid_: Revocation hook, listener

**Session eligibility**:
The application's answer to whether an account may hold a session at all; asked at sign-in and whenever a session slides.
_Avoid_: Account status check

### Session lifecycle intents

**Credentials changed**:
An account's password or second factor changed. Its sessions end, and when the caller's own session belongs to that account the caller continues in a new session under a new key, so a copy of its old cookie stops working. Exception: a password reset that signs in the person on the same request ends the sessions with **access revoked**, then signs in once.

**Access revoked**:
An account lost access, everywhere or in one tenant; its sessions there end.

**Claims changed**:
Something an account's session claims are built from changed; its sessions keep running with rebuilt claims.

**Tenant removed**:
A tenant was removed; every session scoped to it ends.

**Switch my session's tenant**:
The caller moves their own session to another tenant they are a member of.

**List my sessions**:
The caller sees their account's sessions, with their own marked as current.

**Revoke one of my sessions**:
The caller ends one of their account's sessions; ending their own signs them out.

### Service accounts

**Service account**:
A tenant-owned, non-human account that calls the API with bearer tokens instead of a session cookie; each token it is issued is backed by a service-account session.

**Service-account credential**:
A service account's client id and secret — the package generates the secret, hands it out once, stores only its hash, and exchanges it for bearer tokens.

**Token kind**:
One family of bearer tokens with its own validating scheme.

**Selector**:
A scheme that forwards each request to exactly one other scheme: the `Bearer` selector to one token kind, the `SessionOrBearer` selector to either the session cookie or `Bearer`.

### Time zones

**Tenant zone**:
The time zone of a tenant: the zone of the place whose clock gives the tenant's local readings their meaning, and the zone that decides what "today" is for the tenant. Every tenant has one. A place without its own zone uses it. It is UTC when this host cannot resolve it.
_Avoid_: Default time zone, server time zone, tenant time zone setting
