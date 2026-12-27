# Project rules

Follow [AGENTS.md](AGENTS.md) for global code formatting, naming, logging, error handling, and completion checks.Domain actions own validation, business flow, mapping, and Result outcomes; entry points call their feature ModuleService, which delegates to numbered actions. MVC actions use feature-local HTTP transport.

## Access tokens

- Issue signed HS256 JWT access tokens with exactly one payload claim: `sid`, generated from 32 cryptographically secure random bytes encoded as Base64URL. Do not add identity, permission, issuer, audience, or lifetime claims; expiry and session validity are enforced in the server database on every request.
- API session persistence stores only SHA-256 token hashes. Never log raw tokens or hashes. The client must retain the original credential for transport; MVC keeps it inside its encrypted authentication cookie, never in a session database or plaintext browser storage.
- Resolve user identity, roles, and permissions from current server data. Never encode them in access tokens. The protected `/me` endpoint may return the current user's profile and permissions, without password hashes, token hashes, or signing keys.
- Login responses must contain only `accessToken`. Never add user IDs, usernames, display names, roles, or permission lists to the login payload or MVC authentication claims. MVC loads current details and permissions from `/me` once per authenticated MVC request and checks endpoint requirements on the server; login and permission-check endpoints must never return grant lists; only protected `/me` returns the current user's grants for ordinary profile lookup. The protected administration feature may return managed users, roles, and grants to callers with `administration.manage`. An independent random MVC session nonce may be used for antiforgery binding; it must not contain or derive from user data.
- Verify the JWT signature, allowed algorithm, and exact single-claim payload before looking up the hash. Validate session expiration, revocation, and active user status on every authenticated request. Resolve current identity and permissions from server data.
- Revoke the API session on logout. Let cancellation propagate and log and rethrow unexpected authentication or permission failures.
- Keep database entities and mappings in Database, and shared session implementation in Domain.
- Build affected projects and run relevant security and action tests before completion.

## Simplicity and responsibility

- Apply SRP, KISS, and YAGNI: keep each component focused and make the normal flow easy to read.
- Use Result for expected failures and public action contracts. Private helpers that can only succeed or throw should return their value or Task directly; do not manufacture success-only Results or unreachable failure branches.
- Log useful outcomes and unexpected failures; avoid narrating every assignment or repeating the same outcome at multiple layers.

## Easy-to-remember names

- Use short, familiar words for filenames and class names. Prefer clear action names such as `TokenCheckHandler`, `TokenSendHandler`, `SessionService`, and `LoginAction`.
- Keep filenames and class names aligned, allowing the required numbered action prefix. Avoid unfamiliar abbreviations and protocol terms when ordinary words describe the responsibility clearly.



