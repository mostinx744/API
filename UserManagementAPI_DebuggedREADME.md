# TechHive Solutions: Debugged UserManagementAPI

## Run
Requires .NET 10 SDK. Run `dotnet restore` and `dotnet run --urls http://localhost:5000` from this directory.

## Improvements
- Rejects missing/blank names, invalid emails, blank departments and excessive field lengths (400).
- Enforces case-insensitive email uniqueness (409) under a synchronized in-memory store.
- Returns 404 for missing GET, PUT, DELETE targets.
- Uses centralized exception handling, server-side logging, and generic HTTP 500 responses.
- Paginates GET /api/users with `page` (default 1) and `pageSize` (default 20, max 100); returns `{page,pageSize,total,items}`.
- Preserves 201 Created and 204 No Content semantics.

## Postman regression checklist
Use `http://localhost:5000` as base URL; set Content-Type: application/json for POST and PUT.

| Test | Request | Expected |
|---|---|---|
| Empty collection | GET /api/users | 200, items=[] |
| Create | POST /api/users with valid JSON | 201, ID and Location |
| Read existing | GET /api/users/1 | 200 |
| Missing read | GET /api/users/999 | 404 |
| Missing name | POST /api/users with name="" | 400 |
| Invalid email | POST /api/users with email="invalid" | 400 |
| Too-long name | POST /api/users with 101-character name | 400 |
| Duplicate email | POST same email with different case | 409 |
| Update | PUT /api/users/1 with valid changed department | 200 |
| Missing update | PUT /api/users/999 with valid body | 404 |
| Delete | DELETE /api/users/1 | 204 |
| Repeat delete | DELETE /api/users/1 | 404 |
| Invalid paging | GET /api/users?page=0&pageSize=101 | 400 |
| Pagination | GET /api/users?page=1&pageSize=10 | 200, max 10 items |

Valid example body: `{"name":"Alex Morgan","email":"alex@example.com","department":"IT"}`.
Run tests sequentially on a fresh instance; the store resets on restart.

## Copilot-assisted review and changes
Copilot reviewed the initial source and suggested stronger validation, case-insensitive uniqueness, consistent 404/409 responses, centralized exception handling, and paginated retrieval. These suggestions were incorporated in Program.cs. The original version already handled basic missing records and required fields; the new version strengthens those checks. The previous GET endpoint sorted the entire collection; paging now bounds response size, although the current in-memory implementation still sorts all records and is not a database query optimization.

## Verification and limitations
Static review and archive integrity checks were performed. The .NET SDK and Postman are unavailable in the execution environment, so build, runtime, automated HTTP tests and performance benchmarks have **not** been executed. This is not a verified production deployment. Data remains in-memory and is lost on restart. Authentication, authorization, persistent storage, audit logs, and production load testing remain necessary for HR/IT use.
