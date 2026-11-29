# Home to School

A route planner for home-to-school transport for pupils with special educational needs and disabilities (SEND). It works out which pupils can share a vehicle, in what order, and what that costs compared with every pupil travelling alone.

> **Everyone and everything that travels is made up.** Pupils, their homes, drivers, the fleet and prices are invented: homes are random points on a map and prices are illustrative. The only real data is a list of special schools in and around the West Midlands, taken from the Department for Education's public register (see [Real schools](#real-schools)). No real pupil, address or contract is used anywhere, and none should ever be committed.

## The problem

Councils in England must provide free transport to school for eligible pupils, and for pupils with SEND that often means a taxi or minibus, sometimes with a passenger assistant on board.

- Spending on SEND home-to-school transport reached nearly £2bn in 2024/25, up more than 200% since 2015/16, and is projected to reach £3.4bn by 2030/31 ([County Councils Network, February 2026](https://www.countycouncilsnetwork.org.uk/publications/home-to-school-transport-how-send-reform-can-make-services-more-sustainable)).
- The Department for Education estimates that around 9% of the 180,000 pre-16 pupils on home-to-school transport in 2024/25 travelled in a vehicle on their own ([reported February 2026](https://www.hellorayo.co.uk/tay/uk/news/school-send-transport-bill-34-billion-by-2030)).

Sharing vehicles is the obvious saving, but the rules that make SEND transport safe are exactly what make it hard to plan by hand: who needs a wheelchair space, who needs an assistant, who cannot share, how long each child can reasonably be on board, and when each school opens its gates.

## What it does

Given a set of pupils, schools and vehicles, the planner produces a timetable for each vehicle that respects every rule below, at the lowest daily cost it can find in the time allowed.

| Rule | How it is handled |
| --- | --- |
| Seats and wheelchair spaces | A wheelchair user takes a wheelchair space, everyone else a seat. Neither is ever exceeded. |
| Passenger assistants | A pupil who needs one only travels on a vehicle crewed with one. The assistant takes a seat and adds to the day rate. |
| Must travel alone | That pupil is never on board with anyone else. |
| Journey time | Each pupil has a maximum time on board. The sample data uses the guideline figures of 45 minutes (primary age) and 75 minutes (secondary age). |
| School arrival | Pupils arrive between 20 and 5 minutes before their school's bell. |
| Mixed runs | One vehicle may serve more than one school if the times work. |
| Drivers and call signs | Each vehicle has a call sign and a driver on it; a vehicle is only used if a compliant driver is assigned. |
| Travel days and absences | Each pupil has the days of the week they travel and any dates they are away. Planning for a date carries only the pupils due to travel that day. |

It then compares the result with a baseline in which every pupil has a vehicle to themselves.

**That baseline is a worst case, not the status quo.** Councils already share most runs, so the percentage saved against it is a yardstick for the planner, not a claim about what any council would save. The useful comparison is against a council's actual current routes, which is on the roadmap.

### Planning for a day

A school run is a standing booking with daily changes: one pupil travels three days a week, another is away on Thursday. Give the planner a date and it plans exactly the pupils due to travel that day. The others are listed with the reason, and are never counted as pupils the plan failed to carry. The web app shows the week at a glance, with how many pupils are due to travel on each day.

The whole week can be planned in one go. The days are planned one after another and each keeps its own plan, so the week reads like a timetable: pupils, vehicles and cost for each day, with the week's cost and its busiest day underneath. Looking at another day never loses a plan.

In the web app a pupil can be marked away for the day, or an absence cancelled, and that day planned again without them, leaving the other days as they were. The change is made to the scenario in the browser, so it lasts until a new scenario is loaded and is kept only as part of a saved run.

Without a date, every pupil is planned, whatever their travel days. A weekend date gives an empty plan, because nobody travels.

### Drivers and call signs

Each vehicle has a **call sign**, and a **driver** is assigned to it on the same call sign — the link between a driver, their vehicle and the routes they run, as a dispatch system works. A route names its driver and call sign, and so do the run sheet and the progress board.

This becomes a planning rule: a vehicle can only be used if a driver is on its call sign, and, on the day being planned, that driver's own records (their council badge and school badge) are in date. A vehicle with no driver, or whose driver's badge has lapsed, is left out of planning and the plan says how many were. Like every planning rule it is enforced by the builder and checked independently by the validator. Drivers are optional: a scenario with none is planned as before.

Driver names in the sample data are made up — they are staff, not children.

### Real schools

The sample scenario can be built around real special schools in ten authorities: the seven West Midlands boroughs (Birmingham, Coventry, Dudley, Sandwell, Solihull, Walsall and Wolverhampton) and the three shire counties around them (Staffordshire, Warwickshire and Worcestershire). The web app starts with Birmingham's. Any one authority, or all ten together, can be chosen instead, or the schools can be made up.

A scenario takes a cluster of nearby schools, as one operator's contract would, and puts made-up pupils at them, each with a made-up home a few kilometres away. A pupil's journey-time limit follows the age range their school takes. The schools' names, positions and age ranges are real. Their bell times are not in the register, so they are made up, like everything else.

The list comes from [Get Information about Schools](https://get-information-schools.service.gov.uk), filtered to open state-funded and non-maintained special schools (independent special schools are left out). It is built by `scripts/schools/build_schools.py`, which keeps only facts about each school and reads nothing about any person, and checked in as `src/HomeToSchool.Core/Synthetic/Data/west-midlands-special-schools.tsv`. To refresh it, download the "all establishment data" file from the register's Downloads page and run the script on it.

### The driver's run sheet

A plan is only useful once it reaches the person driving it. Every route of a saved run has a run sheet, made to be opened on a phone: when to leave, each stop in order with its time, who gets on and what they need (a wheelchair space, the passenger assistant, to travel alone), who gets off at each school and when it starts. The driver marks each stop as done as they go. The marks are kept by the API, so they are still there after a reload and the office can see them.

A driver does not sign in. The office makes a private link for a route and sends it to that route's driver. The link opens that one run sheet and nothing else, and the API sends the driver's phone only what is on that route: no other pupil's home, and no coordinates at all.

If the plan was made without real road times, the sheet says its times are estimates.

### Who can do what

| | How they get in | What they can do |
| --- | --- | --- |
| The office | Signs in with a username and password | Everything: plan, save, open and delete runs, see progress, make links for drivers |
| A driver | Opens the link the office sent | See their own route's run sheet and mark its stops as done |
| Anyone else | | See the sign-in page |

Nothing but the sign-in page, the health check and a driver's own link is open to someone who has not signed in.

### The progress board

Each saved run has a progress board for the office: every route, how many of its stops are done, whether it has not started, is on the road or has finished, and the next stop with its planned time. It reads the marks drivers make on their run sheets and asks again every few seconds, so a stop marked on a phone shows on the board without anyone refreshing it.

The board reports what drivers have marked against what was planned. Nothing in it knows where a vehicle is, so it never says a route is late.

### Fleet compliance

A SEND operator has to keep every vehicle and its crew legal: MOT, insurance, tax and lift inspections on the vehicle, licence and DBS on the driver and any passenger assistant. The **Fleet compliance** view evaluates a fleet on a chosen date and shows what is in date, what is close to lapsing and what has lapsed, with the vehicles that need chasing listed first.

This is wired into planning. The sample scenario's fleet has made-up records as of the week it is for, a few of them lapsed, so planning a day leaves a few vehicles out and says how many. When a plan is asked for with a service date, a vehicle whose recorded compliance has lapsed on that date is kept out of planning, and (as with every rule here) `PlanValidator` checks independently that no plan uses one. A check that is simply missing from the records is shown but does not block a vehicle, because a gap in paperwork is not proof of a fault.

## How it works

```mermaid
flowchart LR
    UI["Web app<br/>React, TypeScript, Leaflet"] -->|"POST /api/plans"| API["API<br/>ASP.NET Core"]
    API --> Planner["RoutePlanner"]
    Planner -->|"travel times"| Roads{"Road network"}
    Roads -->|"if configured"| OSRM["OSRM<br/>self-hosted, OpenStreetMap"]
    Roads -->|"otherwise"| Estimate["Straight-line estimate"]
    Planner -->|"RoutingProblem"| Solver["OR-Tools<br/>routing solver"]
    Solver -->|"RoutingSolution"| Planner
    Planner --> Validator["PlanValidator<br/>independent rule check"]
    Planner --> Baseline["Baseline and savings"]
    API -->|"saved runs"| Store{"Run store"}
    Store -->|"if configured"| Postgres["PostgreSQL"]
    Store -->|"otherwise"| Memory["In memory"]
```

1. **Travel times.** The planner asks for a time and distance matrix between every home, school and the depot. With an [OSRM](https://project-osrm.org) server configured these are real road figures from OpenStreetMap. Without one it falls back to a straight-line estimate and says so in the response and on screen.
2. **Optimisation.** The scenario is turned into a pickup-and-delivery problem with time windows and solved with [Google OR-Tools](https://developers.google.com/optimization/routing). The objective is money: a day rate for each vehicle used plus a rate per kilometre.
3. **Independent check.** Every plan is re-checked against all the rules by `PlanValidator`, which shares no code with the optimiser. If the two ever disagree, the response says so and the UI refuses to present the plan as usable.
4. **Comparison.** The plan is costed against the single-occupancy baseline, counting only pupils the plan actually carries.
5. **Saving.** Name a run before planning it and it is kept with the scenario and options that produced it. The saved-runs screen lists them and reopens any of them on the map. Runs go to PostgreSQL if a database is configured and are held in memory if not, and the screen says which.

### Layout

| Path | What it is |
| --- | --- |
| `src/HomeToSchool.Core` | Domain model, problem building, validation, baseline and costing. No package dependencies. |
| `src/HomeToSchool.Optimisation` | The OR-Tools adapter. The only project that references OR-Tools. |
| `src/HomeToSchool.Persistence` | The PostgreSQL store for saved runs. The only project that references Entity Framework. |
| `src/HomeToSchool.Api` | ASP.NET Core API. Also serves the built web app. |
| `tests/HomeToSchool.Tests` | xUnit tests, including ones that run the real optimiser. |
| `web` | React web app: map, comparison and route timetables. |
| `scripts`, `docker-compose*.yml`, `Dockerfile` | Container build, optional OSRM server and optional database, and the script that builds the real schools list. |
| `infra/azure` | Terraform for Azure Container Apps, with its own tests. |
| `infra/bootstrap` | The one-off Azure set-up that Terraform should not do for itself. |
| `.github` | CI, CodeQL and deploy workflows, and Dependabot configuration. |

## Running it

### Docker (nothing else to install)

```
docker compose up --build
```

Open http://localhost:8080 and sign in as `office`.

No password is set in this repository. If you do not set one, the app makes one up each time it starts and writes it once in its log:

```
docker compose logs app | grep "password"
```

To choose your own, set `Auth__OfficePassword` (at least 12 characters) before starting, putting your own in place of the words in angle brackets: `Auth__OfficePassword='<a password of your own>' docker compose up --build`. Put a real one in a secret store, not in a file in the repository.

### With real road times

```
./scripts/osrm-prepare.ps1
docker compose -f docker-compose.yml -f docker-compose.osrm.yml up --build
```

The first command downloads the West Midlands extract from [Geofabrik](https://download.geofabrik.de/europe/united-kingdom/england.html) (around 100 MB) and pre-processes it, which takes a few minutes. If the download fails, check the region path on that page and pass it with `-Region`.

### With saved runs kept in a database

```
docker compose -f docker-compose.yml -f docker-compose.db.yml up --build
```

This adds PostgreSQL. When the app starts it brings the database up to date by running the numbered SQL scripts in `src/HomeToSchool.Persistence/Migrations` that have not been run yet, and records each one, so the same image works on an empty database and on one from an earlier version. Without it, saved runs are kept in memory and are gone when the app stops. `GET /api/info` says which store is in use.

To use a database of your own, set the `ConnectionStrings__Database` environment variable to a PostgreSQL connection string. The credentials in `docker-compose.db.yml` are for your own machine only.

### For development

You need the .NET 11 SDK and, for the web app, Node.js 22.12 or later.

```
dotnet run --project src/HomeToSchool.Api     # API on http://localhost:5080
cd web && npm install && npm run dev          # web app on http://localhost:5173
```

Or open `HomeToSchool.slnx` in Visual Studio and press F5. If the web app has been built (`npm run build` in `web`), the API serves it at http://localhost:5080.

### Tests

```
dotnet test --solution HomeToSchool.slnx      # the planner, with the real optimiser
cd web && npm test                            # the web app's date and attendance logic
cd infra/azure && terraform init -backend=false && terraform test   # the deployment, against a mocked Azure
```

### On Azure

The app deploys to Azure Container Apps, described in Terraform (`infra/azure`), by a GitHub Actions workflow that signs in with OpenID Connect, so no cloud credential is stored anywhere. Every commit that passes CI on `main` is published as an image tagged with its commit and then deployed. [docs/deploy.md](docs/deploy.md) has the one-off set-up, day-to-day running, costs and limits.

```mermaid
flowchart LR
  pr[Pull request] --> ci[CI: tests, image build and smoke test, image and config scans, Terraform checks]
  pr --> codeql[CodeQL]
  ci --> merge[Merge to main]
  merge --> publish["Publish image<br/>sha-&lt;commit&gt;, with SBOM and provenance"]
  publish --> deploy["Deploy: OIDC sign-in,<br/>terraform plan and apply"]
  deploy --> smoke[Smoke test the live app]
```

What CI checks on every pull request:

- **Code:** the .NET tests (with the real optimiser), the web app's lint, tests and build, and CodeQL on the C#, the TypeScript and the workflows.
- **The image:** it is built, started and driven through sign-in, planning, saving, driver links and database migrations against a real PostgreSQL. Trivy then scans it, and a known vulnerability with a fix available fails the build.
- **The infrastructure:** `terraform fmt`, `validate` and `test`, TFLint with the Azure rules, a Trivy scan of the Terraform and the Dockerfile, ShellCheck on the bootstrap script, and actionlint on the workflows.

Third-party actions are pinned to a commit, and Dependabot keeps them, the packages, the base images and the Terraform providers up to date.

## API

| Method | Path | Purpose |
| --- | --- | --- |
| GET | `/api/scenarios/sample?pupils=60&seed=42&weekOf=2026-11-30&area=Birmingham` | A made-up scenario. The same seed always gives the same one. `weekOf` is optional: with it, a few pupils are given absences in the fortnight from that week's Monday, and the fleet has compliance records as of that Monday. `area` is optional too: with it, the schools are real special schools in that authority (or `West Midlands` for all ten), and everything else is still made up. |
| GET | `/api/areas` | The areas with real schools, and the attribution their source asks for. |
| GET | `/api/compliance/sample?vehicles=20&seed=42&asOf=2026-11-29&warnWithinDays=30` | A made-up fleet evaluated for compliance on `asOf`. |
| POST | `/api/plans` | Body: `{ "scenario": { ... }, "options": { ... } }`. Returns routes, the baseline, a summary, warnings and any rule breaches. Set `options.serviceDate` to plan for one day: the result then also lists who was not travelling. |
| POST | `/api/runs` | Body: `{ "name": "...", "scenario": { ... }, "options": { ... } }`. Plans the scenario, saves the result and returns the saved run. |
| GET | `/api/runs?limit=50` | Saved runs, most recent first, with headline figures only. |
| GET | `/api/runs/{id}` | One saved run in full: the scenario, the options and the result. |
| DELETE | `/api/runs/{id}` | Removes a saved run, and the stops marked as done on it. |
| GET | `/api/runs/{id}/progress` | How far each route of a saved run has got: stops done, status and the next stop. |
| PUT | `/api/runs/{id}/routes/{route}/stops/{stop}` | Body: `{ "done": true }`. Marks a stop as done, or as not done after all. Stops count from 0 at the depot. |
| POST | `/api/runs/{id}/routes/{route}/sheet-link` | Makes a private link to that route's run sheet. Returns its token once. |
| GET | `/api/sheets/{token}` | **Open to the holder of the token.** The run sheet for that one route. |
| PUT | `/api/sheets/{token}/stops/{stop}` | **Open to the holder of the token.** Body: `{ "done": true }`. Marks a stop on that route. |
| POST | `/api/session` | **Open.** Body: `{ "username": "...", "password": "..." }`. Signs in and sets a cookie. Ten tries a minute. |
| GET | `/api/session` | **Open.** Who is signed in, or a null username if nobody is. |
| DELETE | `/api/session` | **Open.** Signs out. |
| GET | `/api/info` | **Open.** Which travel-time source and which store for saved runs are in use. |
| GET | `/healthz` | **Open.** Health check. |

Everything not marked open needs the office to be signed in, and answers 401 otherwise.

Planning is CPU-bound, so the API limits how many requests run at once (`Planning:MaxConcurrentRuns`) and answers 429 beyond a short queue. Saving a run plans it first, so it counts towards the same limit.

A saved run's daily saving is measured against the single-occupancy baseline, which is a deliberate worst case, and each run records where its travel times came from. Read the figures in a list of runs with both in mind.

## Assumptions and limits

- **Morning run only.** Mileage is doubled on the assumption that the afternoon mirrors the morning.
- **Costs are illustrative.** A day rate per vehicle (higher with an assistant) plus a rate per kilometre. Real contracts are priced in many ways.
- **One depot.** Every vehicle starts and ends at the same place.
- **A vehicle and its crew are one resource.** A taxi with an assistant is listed separately from a taxi without.
- **Not optimal, just good.** The optimiser is a heuristic search with a time limit. A longer search usually finds a cheaper plan.
- **Ride-time limits are relaxed only when impossible.** If a pupil lives too far away for the guideline time even on a direct journey, their limit is raised to 15% above the direct time and a warning is returned.
- **Requests are synchronous.** A plan is computed while the request waits.
- **Real schools, made-up everything else.** Schools in a cluster are real and so are their positions, but bell times, homes and the pupils at each school are invented, so the numbers say nothing about any real school's transport.
- **Any weekday is a school day.** There are no term dates, holidays or school closure days yet, and an absence is a whole day.
- **A week is five separate plans.** Each day is planned on its own, so the same pupil may be on a different vehicle, with a different crew, from one day to the next. Many pupils with SEND need the opposite, and keeping crews consistent across the week is not attempted yet.
- **One driver to a vehicle, and the office does not manage them yet.** A vehicle has at most one driver on its call sign, and there is no screen to add, edit or reassign drivers; they come from the scenario. A driver's licence and DBS still sit with the vehicle's crew record, not the driver, so only the driver's badges are checked against the dispatch rule.
- **Deployed, it runs as one copy.** On Azure the app signs the office out when a new version is deployed, and without a database its saved runs go when it scales to zero. Travel times there are straight-line estimates. See [docs/deploy.md](docs/deploy.md#limits-and-what-would-come-next).
- **A run sheet is a link, not a message.** Nothing sends it to a driver, and a sheet does not change if the day is planned again under a new name. A mark needs a signal: there is no queue for marks made while offline.
- **Progress is marks, not positions.** The board knows which stops a driver has marked as done and nothing else. It cannot tell early from late.
- **One account for the whole office.** Everyone in the office shares one sign-in, so nothing records who did what, and there are no roles within the office.
- **A driver's link is a key.** Whoever holds it can open that route's run sheet and mark its stops until it expires, ten days after it was made. A link cannot be cancelled on its own: deleting the run cancels all of its links.
- **Replacing the app's container signs the office out.** The key that seals sign-in cookies is kept inside the container, so it survives a restart but not a new deployment, and it is not shared between copies of the app. Drivers' links are kept in the database and are not affected.
- **It expects HTTPS in front of it.** The app itself speaks plain HTTP, as is usual behind a proxy. Signing in over plain HTTP sends the password in the clear, which is fine on your own machine and nowhere else.
- **Saved runs are a record, not a schedule.** A run is kept exactly as it was planned. It cannot be edited or compared with another yet.
- **A run is saved by planning it.** The name goes in before planning, because the server works out every stored figure itself and never accepts one from the browser. A plan made without a name has to be planned again to be kept.

## Roadmap

- Import a council's current routes and compare against those instead of the worst-case baseline.
- An account for each person, through the council's own sign-in (OpenID Connect), with a record of who did what.
- Cancel one driver's link.
- Compare two saved runs side by side.
- Term dates and closure days.
- Send a run sheet to its driver, and let marks made without a signal go through when it returns.
- Real vehicle positions, so the board can say when a route is running late.
- Keep a pupil on the same vehicle and crew through the week where the rules allow.
- A screen to manage drivers and vehicles, reassign call signs, and show driver badges on the compliance dashboard.
- Show what changed between two plans for the same day, for example after a pupil is marked away.
- Run long plans as background jobs with progress.
- Afternoon runs, multiple depots and operators, and vehicles reused across school start times.
- OpenAPI description and contract tests.
- Keep the office signed in across deployments by storing the sign-in keys outside the container, then allow more than one copy.
- Sign in to the database with the app's managed identity instead of a password, and put the app and database on a private network.
- Metrics, traces and dashboards (OpenTelemetry), and a staging environment.

## Data protection

Real SEND transport data is special category personal data about children. This project is built so that it never needs any to demonstrate what it does. The domain model deliberately holds no names, dates of birth or diagnoses, only the facts that affect routing. A driver's phone is sent only its own route, never the whole plan. Driver names in the sample data are invented staff names, not real people. The real school list holds only what the public register publishes about each school, and nothing about any pupil or member of staff. Saved runs store that same model and nothing more. Anyone adapting it for real use would need a data protection impact assessment, access control, audit logging and a hosting arrangement agreed with the data controller before a single real record went near it.

## Credits

Map data © [OpenStreetMap](https://www.openstreetmap.org/copyright) contributors. School list from [Get Information about Schools](https://get-information-schools.service.gov.uk), Department for Education: contains public sector information licensed under the [Open Government Licence v3.0](https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/). Routing by [OSRM](https://project-osrm.org). Optimisation by [Google OR-Tools](https://developers.google.com/optimization). Typeface: [Overpass](https://overpassfont.org). The public OpenStreetMap tile server is used for the map background, which is fine for a demo but [not for heavy use](https://operations.osmfoundation.org/policies/tiles/).

Built with AI assistance (Claude). The reasoning behind each design choice is in [docs/decisions](docs/decisions/README.md).
