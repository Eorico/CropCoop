# CropCoop Backend

ASP.NET Core (.NET 9) backend for CropCoop, an educational farming and poultry
simulation. DDD + Clean Architecture modular monolith with vertical feature slices,
MongoDB persistence and a Godot client.

## Projects

| Project | Role |
|---|---|
| `src/API` | HTTP entry point: controllers, middleware, auth, rate limiting, health checks |
| `src/Application` | Feature slices (commands/queries/validators/DTOs) and the MediatR behavior pipeline |
| `src/Domain` | Aggregates, value objects, domain events. No framework dependencies |
| `src/Infrastructure` | MongoDB, caching, JWT and password-hashing adapters |
| `src/Worker` | Background jobs host |
| `tests/*` | xUnit tests per layer |

Dependency direction: `API → Application → Domain`, `Infrastructure → Application/Domain`.

## Getting started

Requirements: .NET 9 SDK and MongoDB (local or Atlas).

1. Copy `.env.example` to `.env` and set a real `Jwt__SigningKey` (32+ characters).
   `.env` is git-ignored; never commit it.
2. Build and test:

   ```
   dotnet build
   dotnet test
   ```

3. Run the API: `dotnet run --project src/API/API.csproj`
   - Swagger: `http://localhost:5201/swagger` (Development only)
   - Liveness: `GET /health` · Readiness (checks MongoDB): `GET /health/ready`
4. Run the worker: `dotnet run --project src/Worker/Worker.csproj`

The app refuses to start if required settings are missing or invalid, and names the key.

## Accounts and sign-in

- **Teachers** sign up at `POST /api/v1/auth/register/teacher` with the invite code from
  `Identity__TeacherInviteCode` (leave it empty to turn teacher sign-up off), then create
  sections at `POST /api/v1/teacher/sections`. Each section gets an 8-character join code.
- **Learners** sign up at `POST /api/v1/auth/register` with name, email, password and a join code.
- `POST /api/v1/auth/login` returns a 15-minute access token and a 7-day refresh token.
  `POST /api/v1/auth/refresh` swaps a refresh token for a new pair; each refresh token works once,
  and reusing an old one signs out that whole login. `POST /api/v1/auth/logout` ends a login.
- Every endpoint needs a valid access token unless it is a sign-in endpoint or a health check.
  Learners see only themselves (`GET /api/v1/me`); teachers see only their own sections.
- `src/API/API.http` walks through the whole flow.

## Conventions

- Package versions live only in `Directory.Packages.props`; shared build settings in `Directory.Build.props`.
- Every request gets an `X-Correlation-ID` (or keeps the one sent), returned in the response
  header, error bodies and every log line.
- Add a feature by adding a slice under `src/Application/Features/<Feature>/`.
