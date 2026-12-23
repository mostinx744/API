# TechHive Solutions: UserManagementAPI

ASP.NET Core 10 Minimal API implementing user CRUD operations.

## Setup
Install the .NET 10 SDK. From this directory run:

```bash
dotnet restore
dotnet run --urls http://localhost:5000
```

## Routes
| Method | Route | Expected success |
|---|---|---|
| GET | /api/users | 200, user list |
| GET | /api/users/1 | 200, user; 404 if absent |
| POST | /api/users | 201, created user and Location header |
| PUT | /api/users/1 | 200, updated user; 404 if absent |
| DELETE | /api/users/1 | 204; 404 if absent |

POST and PUT require a JSON body:

```json
{"name":"Alex Morgan","email":"alex@example.com","department":"IT"}
```

Invalid required fields or email produce HTTP 400 with validation details.

## Postman test sequence
Set base URL to `http://localhost:5000` and Content-Type to `application/json` for POST/PUT.

1. GET `/api/users`: expect 200 and `[]`.
2. POST `/api/users` with sample JSON above: expect 201 and an ID (typically 1 on a fresh run).
3. GET `/api/users/1`: expect 200 and the created user.
4. PUT `/api/users/1` with `{"name":"Alex Morgan","email":"alex@example.com","department":"HR"}`: expect 200 and department HR.
5. GET `/api/users/1`: expect 200 and department HR.
6. DELETE `/api/users/1`: expect 204.
7. GET `/api/users/1`: expect 404.
8. POST `/api/users` with invalid email: expect 400.
9. PUT `/api/users/999` with valid JSON: expect 404.

Run tests sequentially on a fresh server. IDs are allocated incrementally.

## How Microsoft Copilot assisted
- Generated the ASP.NET Core project structure and Program.cs boilerplate.
- Scaffolded GET, POST, PUT, DELETE route handlers.
- Added input validation and explicit HTTP status responses.
- Added a thread-safe in-memory store for basic concurrent requests.
- Prepared Postman test scenarios, including error cases.

## Important limitations
Data is lost on restart. There is no authentication, authorization, persistence, uniqueness check, or audit log. Do not store real employee records until these are implemented. The project has not been compiled or exercised with Postman in this environment because the .NET SDK is unavailable.
