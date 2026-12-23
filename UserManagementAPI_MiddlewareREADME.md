# TechHive Solutions User Management API: Middleware Phase

This builds on the previous debugged ASP.NET Core 10 Minimal API and retains CRUD, validation, uniqueness, pagination, and synchronized in-memory storage.

## Setup
Install .NET 10 SDK. Set a **long, random** development-only bearer token in an environment variable (do not commit it to source control):

```bash
export USER_API_TOKEN='replace-with-a-long-random-secret'
dotnet restore
dotnet run --urls http://localhost:5000
```

Use HTTPS in any deployed environment. The HTTP localhost address is for local testing only. Send `Authorization: Bearer <your token>` in Postman.

## Middleware and Copilot contributions
1. Exception handler is first, logs exceptions and returns HTTP 500 JSON Problem Details with title `An unexpected error occurred`.
2. Token authentication is second, compares the supplied bearer token with a server-side environment variable using fixed-time digest comparison. Missing/invalid token or unset server token returns HTTP 401 JSON `{ "error": "Unauthorized." }`. Auth failures are logged in this middleware.
3. Logging is last, logs method, path, status, elapsed milliseconds for requests that pass authentication. The authentication middleware logs rejected requests separately to ensure audit coverage.

Copilot assisted with code scaffolding, middleware ordering, safe token comparison, logging, and test planning. No token values, headers, or request bodies are logged.

**Security scope:** This is a single shared static bearer token demonstration, NOT JWT validation, OAuth/OIDC, user-specific identity, token expiration/revocation, authorization roles, or a production identity provider. For corporate deployment replace it with ASP.NET Core JWT bearer authentication and an external trusted issuer; add authorization policies, durable audit storage, HTTPS enforcement, and secret management. Do not use this prototype with real HR records.

## Postman test plan
Set `baseUrl=http://localhost:5000` and `token` to the value of USER_API_TOKEN. Include `Authorization: Bearer {{token}}` on authenticated requests.

| Test | Request | Expected |
|---|---|---|
| Missing token | GET /api/users | 401 JSON |
| Wrong token | GET /api/users, Bearer invalid | 401 JSON |
| Valid token | GET /api/users, Bearer {{token}} | 200 JSON with pagination |
| Create | POST /api/users, valid JSON | 201 |
| Invalid data | POST /api/users, invalid email | 400 |
| Duplicate email | POST /api/users, same email ignoring case | 409 |
| Missing user | GET /api/users/999 | 404 |
| Update | PUT /api/users/1, valid JSON | 200 |
| Delete | DELETE /api/users/1 | 204 |
| Invalid pagination | GET /api/users?page=0 | 400 |
| Unset server token | Remove USER_API_TOKEN, restart, GET /api/users | 401 |

Valid JSON example: `{"name":"Alex Morgan","email":"alex@example.com","department":"IT"}`.

For exception behavior, use an integration test with a deliberately throwing test-only endpoint or dependency. Do not add an exception-triggering route to production. Confirm a 500 response and a server-side error log without leaking a stack trace. No such test-only route is included in this deliverable.

## Verification
Source review and ZIP integrity were completed. The environment has no .NET SDK or Postman, so compilation, HTTP requests, and exception-injection tests **were not executed**. Actual status codes and audit output must be verified locally before submission.
