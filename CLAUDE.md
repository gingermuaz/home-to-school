# Home to School

A route planner for SEND home-to-school transport. ASP.NET Core API (.NET 11), OR-Tools optimiser, React web app. See README.md for what it does and why.

## Commands

```
dotnet build HomeToSchool.slnx
dotnet test --solution HomeToSchool.slnx
dotnet run --project src/HomeToSchool.Api        # http://localhost:5080, sign in as "office"; the password is in the console

cd web
npm install
npm run dev        # http://localhost:5173, proxies /api to :5080
npm run lint
npm test           # Vitest, for the web app's own logic (dates, week totals, run sheets)
npm run build      # writes to src/HomeToSchool.Api/wwwroot

docker compose up --build                         # http://localhost:8080
docker compose -f docker-compose.yml -f docker-compose.db.yml up --build   # the same, with PostgreSQL for saved runs

cd infra/azure
terraform fmt -recursive
terraform init -backend=false
terraform validate
terraform test     # the deployment's rules, against a mocked Azure; needs no subscription
tflint --init && tflint
```

Run `dotnet test` and, if anything under `web/` changed, `npm run lint && npm test && npm run build` before calling a change done. If anything under `infra/` changed, run the Terraform commands above too; if a workflow changed, run `actionlint`.

## Where things live

- `src/HomeToSchool.Core` holds the domain and all planning logic. It must not take package dependencies.
- `src/HomeToSchool.Optimisation` is the only project allowed to reference OR-Tools. It implements `IRoutingSolver` and nothing else.
- `src/HomeToSchool.Persistence` is the only project allowed to reference Entity Framework and Npgsql. It implements `IPlanStore` for PostgreSQL and brings the database up to date (`SchemaMigrator`, with the scripts in `Migrations/`), and nothing else.
- `src/HomeToSchool.Api` is a thin minimal-API layer. Keep logic out of it. Sign-in lives here (`Auth.cs`): one office account and a cookie.
- Saved runs, and the stops drivers mark as done on them, go through `IPlanStore` (in `Core/Storage`). `InMemoryPlanStore` is the default; `PostgresPlanStore` is used when `ConnectionStrings:Database` is set. `RunProgress` (also in `Core/Storage`) turns a run and its marks into what the progress board shows.
- The flow is `Scenario` → `RoutingProblemBuilder` → `IRoutingSolver` → `PlanBuilder` → `PlanValidator` → `PlanSummary`, orchestrated by `RoutePlanner`.
- `src/HomeToSchool.Core/Compliance` holds fleet compliance: `ComplianceEvaluator` and the report types. A vehicle's checks live on `Vehicle.Compliance`. When `PlanningOptions.ServiceDate` is set, a vehicle lapsed on that date is kept out of planning (builder) and that is checked independently (validator), like every other rule.
- `infra/azure` is the Terraform for Azure Container Apps (app, environment, logs, optional PostgreSQL, optional budget), with unit tests in `infra/azure/tests`. `infra/bootstrap/bootstrap.sh` is the one-off set-up the subscription owner runs. `docs/deploy.md` is the runbook.
- `.github/workflows`: `ci.yml` tests, builds, scans and (on `main` and `v*` tags only) publishes the image to GHCR; `codeql.yml`; `deploy.yml` runs after CI passes on `main`, or by hand, and skips itself until the Azure variables are set.
- Drivers are linked to vehicles and routes by a call sign (`Vehicle.CallSign`, `Driver.CallSign`, `Scenario.Drivers`). `Dispatch` (in `Core/Planning`) resolves the driver on a vehicle's call sign and answers whether the vehicle is dispatchable. Driver-badge checks (`DriverBadge`, `DriverSchoolBadge`) live on `Driver.Compliance`, subject `Driver`.

## Rules for changes

- **Every planning rule lives in two places.** `RoutingProblemBuilder` (plus the solver) enforces it, and `PlanValidator` checks it independently. A new rule is not finished until both exist, with a `PlanValidatorTests` case that breaks the rule by hand and a test that runs the real optimiser.
- **Never add real data, apart from the public school list.** No real pupil details, home addresses, drivers or contract prices, in code, tests, fixtures or docs. Use `SyntheticScenarioGenerator` or `TestData`. The one exception is `Synthetic/Data/west-midlands-special-schools.tsv`: real special schools, built from the public GIAS register by `scripts/schools/build_schools.py`, which keeps only facts about each school. Change it only by running that script; never add a column about a person (GIAS also publishes head teachers' names). Tests of the logic use made-up fixture schools (`RealSchoolTests`); only `RealSchoolDataTests` reads the real list, and it checks shape, not names or counts.
- A scenario built around real schools has `Scenario.SchoolSource` set, and anything that shows such a scenario shows that attribution: the Open Government Licence asks for it.
- **Be honest about the numbers.** The baseline is a worst case and travel times may be estimates. Anything that shows savings must keep those caveats visible.
- Times in a `RoutingProblem` are seconds since midnight and money is whole pence. Convert at the edges only.
- Optimiser tests assert that rules hold, not exact routes: the search is time-limited and results vary between machines.
- British English in user-facing text and docs ("optimise", "kilometre").
- With `PlanningOptions.ServiceDate` set, only pupils due to travel that day (`Pupil.TravelsOn`) are planned. This is a planning rule like any other: builder and validator, with both kinds of test (`TravelDayTests`).
- The dispatch rule is a planning rule too: a vehicle is only usable if `Dispatch.IsDispatchable` (a driver on its call sign, compliant on the date). Builder keeps undispatchable vehicles out; validator checks independently (`DriverDispatchTests`). It is off when the scenario has no drivers, so existing driverless scenarios are unaffected.
- A run is saved by planning it: `POST /api/runs` plans and saves in one step. Do not add a way to save figures sent by the browser.
- **Everything under `/api` is closed unless it says otherwise.** The group requires the office to be signed in. Only sign-in itself, `/api/info` and the token-opened `/api/sheets/...` are marked `AllowAnonymous`. Think twice before adding to that list.
- **Deployment is by immutable image tag.** `sha-<full commit>` or `vX.Y.Z`, never `latest` or `main`; `var.image_tag`'s validation enforces it. Only pushes to `main` and release tags publish images; pull requests never get `packages: write` or Azure access.
- **The pipeline's Azure identity can change one resource group and the state container, nothing else.** Anything needing wider rights goes in `bootstrap.sh`, run once by a person, not in Terraform. No cloud credential is stored in GitHub: sign-in is OpenID Connect. Azure IDs are repository variables, not files. Never commit a `.tfvars` (it is git-ignored) or a state file.
- A new Terraform rule (a setting the deployment must keep) gets a `run` in `infra/azure/tests/deploy.tftest.hcl`. Use `command = plan` there: the mocked provider makes up IDs that real validation would reject on apply.
- Third-party actions are pinned to a full commit hash with the version in a comment; GitHub's own (`actions/*`) use a major tag. Dependabot updates both.
- The deployed app runs with `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` behind Azure's ingress, and as one replica (sign-in keys and, without a database, saved runs are in memory). Anything that depends on the request's scheme or address, or that assumes more than one copy, must account for that.
- **No password is ever written down in this repository**, in code, tests, compose files, docs or CI. Tests and CI make one up for each run and pass it as `Auth__OfficePassword`. A driver's link token is a secret too: only its hash is stored, and it is never logged.
- A driver is sent only their own route. `DriverSheet` (in `Core/Storage`) builds the sheet on the server and `DriverSheetTests` checks it carries no other route and no coordinates. Do not send a driver's page the saved run.
- In `web/`, planner state lives in `usePlanner`, called once in `Office` (in `App.tsx`), which exists only while the office is signed in, so it survives a change of tab. Keep it there. Plans are kept by the date they are for; changing the scenario for one date must drop that date's plan and no other.
- In `web/`, `RunSheet` shows a driver's run sheet when the page's hash is a run sheet link (`sheet.ts` reads the link). It never asks who is signed in. Keep it free of links to outside services: a stop is a child's home.
- In `web/`, map colours are data colours and have been checked for colour-blind separation. Do not add route colours without re-checking, and do not use them for text.

## Things that are easy to get wrong

- The namespace is `HomeToSchool.Optimisation`, not `HomeToSchool.Solver`, because OR-Tools has a class called `Solver` and the two would clash.
- OR-Tools 9.15's C# `SetAllowedVehiclesForIndex` is awkward to call, so disallowed vehicles are removed from `VehicleVar` instead.
- `FirstSolutionStrategy.PathCheapestArc` finds no solution for this problem. Keep an insertion strategy.
- The Docker image must stay glibc-based (not Alpine) for the OR-Tools native library.
- A request is not a pupil. Requests are numbered over the pupils being planned, which is fewer than all pupils when a service date leaves some out. Go from a node to a pupil through `RoutingProblemBuilder.RequestOf` and `RoutingProblem.RequestPupil`, never by arithmetic on the node number.
- `web/src/dates.ts` has `travelsOn` and `notTravellingOn`, copies of `Pupil.TravelsOn` and `Attendance.NotTravelling`, used to show a day before it is planned. Change both sides together, and the tests in `dates.test.ts`. Once there is a plan, the web app shows the API's list, not its own. Dates in the web app are "2026-11-30" strings read as local calendar days; do not pass them through `toISOString`.
- The made-up attendance, compliance and drivers in `SyntheticScenarioGenerator` each draw from their own random stream so that a seed still gives the same homes, schools and fleet. Keep new made-up data off the main stream for the same reason. Driver names are invented staff names; never real people.
- Office calls in `web/src/api.ts` go through `ask()`, which turns a 401 into "show the sign-in page". A driver's calls and the session calls use `fetch` directly. Use the right one for a new call.
- The unit tests never touch a database. `PostgresPlanStore` and `SchemaMigrator` are proved in CI, where the image is run against a real PostgreSQL: on an empty database, and on one made before migrations existed. A change to either is not verified until that job passes.
- The database is changed only by adding a numbered SQL script to `src/HomeToSchool.Persistence/Migrations` (`003_...sql` next). Never edit a script that has been merged: databases that have run it will not run it again. `PlanDbContext` does not create tables, so its table and column names must match the scripts by hand, and a change to `StoredRun` or `StoredStopTick` needs a script in the same change.
- Progress is what drivers have marked, set against what was planned. Do not add anything that calls a route early or late: nothing here knows where a vehicle is.
- Saved runs are stored as JSON through `RunJson`. Renaming a property on `Scenario`, `PlanningOptions` or `PlanResult` breaks reading runs saved before the rename.
- Saved runs hold the synthetic domain model only (with real schools when the scenario was built around them). The "never add real data" rule applies to anything written to the database too.
- `dotnet test` runs in Microsoft Testing Platform mode (set in `global.json`), which xUnit v3 needs on the .NET 10 SDK and later. Pass the solution with `--solution`; the older `dotnet test HomeToSchool.slnx` form fails.
