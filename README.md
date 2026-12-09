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

Requirements: .NET 9 SDK and MongoDB (local or Atlas). Run every command below from this
`backend/` folder.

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

## Farms

- Each learner has one farm. `POST /api/v1/farms` creates it, and a second call returns 409.
  `GET /api/v1/farms/me` reads it, and returns 404 until it exists. These endpoints are for learners only.
- A new farm is a 3×3 grid. The first three plots are free and open; the rest unlock at
  25, 50, 75, 100, 150 and 200 points.
- `POST /api/v1/farms/me/plots/{plotId}/unlock` opens a plot once the learner's points reach its
  cost. Points are a threshold here and are not spent.
- Too few points returns 400 with `Farm.NotEnoughPoints`. A plot that is already open returns 409.
- A farm is saved with a version number. If two requests change the same farm at once,
  the second gets a 409 and should reload.

## Crops

- `GET /api/v1/crops/catalog` lists the crops that can be planted: pechay, mustasa, lettuce and tomato.
  Any signed-in user can read it. Each entry gives growth times and the yield. The catalog lives in
  `src/Infrastructure/Catalog/StaticCropCatalog.cs`.
- `POST /api/v1/crops/plant` plants a crop on an empty, unlocked plot of your farm, and the plot
  becomes Occupied. Planting counts as the first watering.
- The server works out the growth stage (Seed, Seedling, Vegetative, Mature) and soil moisture
  (Wet, Moist, Dry, Wilting) at the moment of each request, from stored UTC times.
  The client never sends them.
- Weather is one value per UTC day, the same for everyone. Rain counts as watering, and a hot day
  dries soil twice as fast.
- `POST /api/v1/crops/{id}/water` and `/fertilize` are care decisions. The server judges each one
  against the crop's condition and returns `isCorrect`, a `verdict` and feedback text.
  Wrong decisions still happen, and each one counts as a mistake.
- `POST /api/v1/crops/{id}/harvest` works only when the crop is mature, and only once.
  - The yield is the catalog amount, minus one per mistake and one more if the crop is wilting. It is at least 1.
  - Harvesting frees the plot.
  - An early harvest returns 400 `Crop.NotMature`. A second harvest returns 409.
- `GET /api/v1/crops/me` lists your growing crops; `GET /api/v1/crops/{id}` inspects one.
  Another learner's crop returns 404.
- A correct care decision earns 2 points, and each harvest earns 5.
- Still to come: seeds and harvested produce go into the inventory in Phase 5.

## Learning activities and points

- `GET /api/v1/activities` lists the activities. `GET /api/v1/activities/{code}` shows one activity's
  decision points and options, never the answers or feedback. Any signed-in user can read both.
  The content is in `src/Infrastructure/Catalog/StaticActivityCatalog.cs`.
- `POST /api/v1/activities/{code}/attempts` starts an attempt. If an unfinished one exists, it returns
  that instead, so retrying is safe.
- `POST /api/v1/attempts/{id}/decisions` takes `{ decisionPointId, optionIds }`. The server judges the
  answer and returns whether it was right, the explanation, the correct options and the points.
  Anything else the client sends, such as `isCorrect`, is ignored.
- There are four kinds of decision, each with its own evaluator: single choice, multiple choice
  (an exact set), ordered steps (an exact order) and identification (partial credit).
  A decision can have a time limit. The server times each answer, and a late answer earns no points.
- Each decision point takes one answer. Sending it again returns the recorded result with `isReplay: true`.
- Points go through the points ledger (`points_ledger`). Each award has a unique source key, so it is
  paid exactly once, even with retries or parallel requests.
  - A decision's points are earned once per learner, and so is each activity's completion bonus.
  - Repeating an activity for practice is scored but not paid again.
- `GET /api/v1/attempts/{id}` shows an attempt with its answers and score.

## Conventions

- Package versions live only in `Directory.Packages.props`; shared build settings in `Directory.Build.props`.
- Every request gets an `X-Correlation-ID` (or keeps the one sent), returned in the response
  header, error bodies and every log line.
- Add a feature by adding a slice under `src/Application/Features/<Feature>/`.
