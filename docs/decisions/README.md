# Design decisions

Each entry below is a choice made while building version 0.1, with the short reason for it. They are notes, not finished records.

**Before an interview, write each one up in your own words** using the template at the bottom, one file per decision (`0001-optimiser-in-process.md` and so on). You will be asked why, and "it was like that when I got here" is not an answer. If you disagree with a choice after thinking it through, change the code and record that instead.

## Decisions so far

1. **Model the problem as pickup-and-delivery with time windows, solved by OR-Tools.**
   Each pupil is a pickup (home) and a delivery (school). This handles mixed-school runs for free and maps directly onto a well-tested solver. The alternative, writing a heuristic by hand, would be weaker and harder to trust.

2. **Run the optimiser in-process in C#, not as a separate Python service.**
   OR-Tools has an official .NET package, so one deployable unit does the job. A separate solver service would add a network hop, a second runtime and a second pipeline for no benefit at this size. Revisit if solves need to scale independently of the API.

3. **Keep OR-Tools behind `IRoutingSolver`, in its own project.**
   `Core` builds a `RoutingProblem` of plain numbers and gets back a `RoutingSolution`. The domain can be tested without the solver, and the solver could be swapped (or moved out of process later) without touching the domain.

4. **Validate every plan independently of the optimiser.**
   `PlanValidator` re-checks all rules from the scenario and travel matrix alone. In a safeguarding setting a silently wrong plan is the worst outcome, so the check runs on every request, not just in tests.

5. **Minimise cost in money, not distance or vehicle count.**
   Fixed day rate per vehicle used plus a rate per kilometre, in pence. This lets the optimiser trade a bigger vehicle against two small ones the way a planner would.

6. **A vehicle and its crew are a single resource.**
   A taxi with a passenger assistant is a different fleet entry from one without (one fewer seat, higher day rate). This avoids modelling crew assignment as a separate decision, at the cost of a longer fleet list.

7. **"Must travel alone" as a capacity dimension.**
   A third capacity of 1,000 units per vehicle: a solo pupil takes all 1,000, anyone else takes 1. Nobody can be on board with them, and it needs no special-case code.

8. **Leaving a pupil out is allowed, at a huge penalty.**
   If the fleet or time windows make a full plan impossible, the user gets a partial plan and a list of who is missing rather than an error.

9. **Straight-line fallback when OSRM is not available.**
   The app runs with nothing but Docker, and tests need no network. The response always states which source was used so estimates are never mistaken for road data.

10. **Self-hosted OSRM rather than a paid routing API.**
    Pupil home locations never leave the deployment, there is no per-request cost for a large matrix, and results are reproducible. The cost is running and updating a map server.

11. **The baseline is single occupancy, and labelled as a worst case.**
    It is simple, reproducible and needs no private data. It overstates savings, so every place that shows a saving says so.

12. **Synthetic data only, and a domain model with no personal details.**
    The repository can be public and demonstrated freely. Pupils are an ID, a location and four routing facts.

13. **One container image for API and web app.**
    The API serves the built React app from `wwwroot`. One thing to build, version and deploy. Split them if the front end ever needs its own release cycle or a CDN.

14. **Stateless and synchronous for version 0.1.**
    No database and no job queue until there is something worth persisting. A concurrency limit protects the server in the meantime. *Superseded in part by 19: runs can now be saved. Planning is still synchronous.*

15. **.NET 11 as the target.**
    It is the current release. .NET 10 (long-term support) would be the more conservative choice for a system that needs the longest support window.

16. **Compliance is a property of the vehicle, and a missing check does not block it.**
    Each vehicle carries its own checks, defaulting to none (so nothing already built changed). A vehicle is blocked only when a check it *does* hold has lapsed; a check that is absent from the records is surfaced but never used to keep a vehicle off the road, because a gap in paperwork is not evidence of a fault. Which checks a vehicle is expected to hold is derived from the vehicle itself (a lift inspection only for a vehicle with a lift, a passenger-assistant DBS only for a crewed one).

17. **Compliance-aware planning is a planning rule, so it lives in two places.**
    When a service date is given, the problem builder keeps a lapsed vehicle out of planning and `PlanValidator` independently rejects any plan that uses one, with tests on both sides — the same pattern as every other rule. The service date is optional (`PlanningOptions.ServiceDate`); left unset, compliance is ignored and planning behaves exactly as before.

18. **The compliance feature list was built from public descriptions, with synthetic data.**
    The capabilities (compliance tracking and so on) are generic to transport-management software and were built from published feature descriptions, not by copying any operator's live system. No real fleet, licence or DBS data is used anywhere.

19. **Saved runs sit behind an interface: in memory by default, PostgreSQL when configured.**
    `IPlanStore` lives in Core with an in-memory implementation, so the app still runs with nothing installed and the tests need no database. Setting a connection string switches to PostgreSQL. This is the same shape as the road network, which uses OSRM when configured and an estimate otherwise.

20. **A saved run is one row: headline figures in columns, the rest as JSON.**
    A run is written once and read back whole, so it does not need a table per route and stop. The figures a list shows have their own columns, so listing runs never opens the JSON. The cost is that the database cannot answer questions about individual routes or pupils. Move to proper tables when something needs that.

21. **The database schema is created on first start, with no migrations yet.** *Superseded by 35.*
    `EnsureCreated` is enough for one table that has never changed, and avoids carrying migration files nobody has needed. It cannot alter an existing table, so the first change to the shape of a saved run has to bring migrations in with it.

22. **Entity Framework stays in its own project.**
    `HomeToSchool.Persistence` is the only project that references it, as `HomeToSchool.Optimisation` is for OR-Tools. Core keeps no package dependencies and the planning logic never sees the database.

23. **A run is saved by planning it, not by posting a finished plan.**
    The web app asks for a name before planning and sends the scenario to `POST /api/runs`, which plans and saves in one step and returns the saved run. The obvious alternative, a "save" button that posts the plan already on screen, would have the server store costs and savings it had not worked out. The search is time-limited, so planning again to check them would give a different plan. The cost is that a plan made without a name has to be planned again to be kept.

24. **The planner's state lives above the views.**
    `usePlanner` is called once in `App`, not inside the planner view, so a plan survives a visit to another tab and a saved run can be handed to the planner from the saved-runs screen. Views are still mounted one at a time, which keeps the map simple.

25. **A pupil who is not travelling is left out of the problem altogether.**
    With a service date, `RoutingProblemBuilder` gives a request only to pupils due to travel that day, so requests are numbered separately from pupils and `RoutingProblem.RequestPupil` maps one to the other. The alternative was to keep a request for every pupil and forbid the absent ones every vehicle. The optimiser would then report them as pupils it could not carry and charge the penalty for each, which mixes up "not due to travel" with "could not be fitted in". `PlanValidator` checks the rule independently against the whole scenario.

26. **Travel days are a pattern on the pupil; absences are dates. No reasons are held.**
    A pupil's travel days are days of the week, empty meaning Monday to Friday, and absences are a list of dates. That is enough to plan a day, and it keeps to the rule that only facts that affect routing are stored: why a pupil is away is nobody's business here.

27. **A plan is for one day, so changing the date clears it.** *Superseded by 30: each day now keeps its own plan.*
    The web app could have kept the old plan on screen with a "this is for another day" label. Clearing it is simpler and cannot mislead. The week at a glance is counted in the browser from the scenario, mirroring `Pupil.TravelsOn`, so looking across the week costs no planning. The plan itself is always decided by the API.

28. **Marking a pupil away changes the scenario in the browser.**
    The scenario already lives in the web app and is sent whole with each planning request, so an absence is one more date on a pupil there. No new endpoint and nothing stored: the change lasts until a new scenario is loaded, and is kept only inside a saved run. A real system would keep bookings on the server, with who changed what and when. That waits for sign-in.

29. **The web app's date logic has unit tests of its own.**
    The week at a glance and the day section are worked out in the browser, and dates are an easy place to be a day out. `dates.ts` treats a date as a calendar day and never as a moment, and Vitest checks it, including across a clock change. It is the only web code with unit tests, because it is the only web code with logic the API does not decide.

30. **A week is planned as five requests from the browser, and each day keeps its own plan.**
    Planning a week asks the API for one day at a time and keeps the results by date. Each day shows as soon as it is ready, a slow week never ties up one long request, and the API stays as it was: one plan for one day. Looking at another day shows that day's plan if it has one, and marking a pupil away drops only the plan for that date. The cost is that the days know nothing of each other, so a pupil is not kept on the same vehicle through the week.

31. **A run sheet is a link to one route of a saved run.** *Changed by 39 and 40: the link now carries a token, and the API builds the sheet.*
    The web app has no router, so a run sheet's address lives in the page's hash (`#/sheet/{run}/{route}`) and the app shows the sheet alone when it sees one. It is built in the browser from the saved run the API already serves, so there is no new endpoint and the sheet can never disagree with the saved plan. Only a saved run has sheets, because only a saved run has an address that still means something tomorrow.

32. **A run sheet has no links to a maps app.**
    A "directions" link on each stop would be useful to a driver, and it would hand a child's home location to whoever runs the maps service every time it was pressed. With made-up data that harms nobody, but it is the wrong habit to build in. It needs a data-protection decision first, not a line of code.

33. **Ticks on a run sheet stay on the phone.** *Superseded by 34: marks are now kept by the API.*
    They are kept in the browser's own storage, so a reload does not lose the driver's place and nothing has to be signed in to. The office cannot see them. Sharing progress needs accounts and somewhere to keep it, which is the dispatch work still to come.

34. **A stop marked as done is one row, kept by the API.**
    Marks moved from the driver's phone to the server so the office can see them. Each mark is a row keyed by run, route and stop, and taking a mark back deletes the row. Marking is one `INSERT ... ON CONFLICT DO NOTHING`, so a second tap, or two phones at once, cannot fail and never moves the time a stop was first marked. Deleting a run removes its marks through the foreign key.

35. **The database is changed by numbered SQL scripts that the app runs at start-up.**
    The first change to the schema needed migrations, as decision 21 said it would. The scripts are plain SQL, embedded in the Persistence assembly and run in order by `SchemaMigrator`: each once, each in a transaction with the record that it ran, behind an advisory lock so two copies of the app starting together cannot both run them. Entity Framework's own migrations were the other choice. Their generated files have to be made by tooling and kept in step with a model snapshot, where a SQL script says exactly what will happen to the database and can be read in a review. The cost is that `PlanDbContext` and the scripts are kept in step by hand. The first script creates the runs table only if it is missing, which is how a database made before migrations existed is taken on. CI proves both paths against a real PostgreSQL: an empty database, and one made the old way.

36. **The progress board asks again every few seconds.**
    A board that updates as stops are marked could be pushed to over a websocket. Polling one small endpoint every five seconds is a few lines, survives restarts and proxies without thought, and is fast enough for a school run. Push becomes worth it with many boards open or with vehicle positions arriving every second.

37. **Progress never says a route is late.**
    The board sets what drivers have marked against the times that were planned and stops there. Telling early from late needs to know where the vehicle is and when the mark was really made, and a mark is only someone tapping a phone. Claiming more would be the same mistake as quoting the worst-case saving as a real one.

38. **The office signs in. Signing in is always on.**
    Everything under `/api` needs a signed-in office unless it is marked as open, so a new endpoint is closed by default. Sign-in is ASP.NET Core's own cookie authentication, with no package added. There is one office account, its password hashed in memory with the framework's password hasher. The password comes from configuration, or is made up at start-up and written once in the log, so the repository holds no password and a fresh copy is never open to the world. A table of users with roles, and the council's own sign-in through OpenID Connect, are what a real deployment would use. They are on the roadmap, and nothing here stands in their way.

39. **A driver gets a private link, not an account.**
    Making every driver remember a password to tick off stops would be a reason not to use the sheet. The office makes a link for a route, and the link's token is the key: 24 random bytes, good for ten days, opening that one route's sheet and its stop marks and nothing else. Only a hash of the token is stored, so the database holds nothing that would open a sheet. The weakness is the usual one for such links: whoever is forwarded it gets in. So a link opens very little, and dies with its run.

40. **The API builds the run sheet, so a phone is sent only its own route.**
    The sheet used to be built in the browser from the whole saved run, which meant sending every pupil's home to every driver's phone. `DriverSheet`, in Core, now builds it on the server and sends only what one route needs: no other route, and no coordinates at all. A test holds it to that.

41. **The cookie is the only thing that says who you are, so it is locked down.**
    It is HTTP-only, `SameSite=Strict`, and sent with every request by the browser alone. A request that is not signed in gets a 401 to act on, not a redirect to a page, because this is an API. `SameSite=Strict` and JSON-only bodies are the defence against another site making requests in the office's name. Signing in is limited to ten tries a minute from one address. The web app treats any 401 as "you are signed out" and shows the sign-in page.

42. **A driver is linked to a vehicle and its routes by a call sign.**
    This is how a dispatch system ties a driver, a vehicle and a booking together, and it keeps drivers additive: a `Driver` carries an id, a made-up name and a call sign, a `Vehicle` gains a matching call sign, and the two are joined by `Dispatch.DriverFor`. A scenario with no drivers plans exactly as before, so nothing already built had to change to accommodate them.

43. **"A vehicle needs a compliant driver on its call sign" is a planning rule like any other.**
    `RoutingProblemBuilder` keeps a vehicle out of planning when no driver is on its call sign, or when (on the service date) that driver's badges have lapsed, exactly as it already did for a vehicle's own compliance; `PlanValidator` checks the finished plan independently, including that the route names the right driver. The alternative — assigning drivers after planning — would let the optimiser pick a vehicle that cannot actually go out.

44. **Driver badges live on the driver; the vehicle's crew checks were left where they were.**
    The new driver-badge checks (`DriverBadge`, `DriverSchoolBadge`) are the thing a dispatch system records against the person, and they sit on `Driver.Compliance`. The existing `DriverLicence` and `DriverDbs` checks stay on the vehicle's crew record for now, to avoid disturbing the compliance dashboard that already reads them. Moving them onto the driver, and showing driver compliance on the dashboard, is a follow-up; this change is deliberately additive.

45. **Real special schools, from the public register, with everything else made up.**
    Invented "Demo School A" made the demo look like a toy, and the domain is only convincing on a real map. School names and positions are public (GIAS, Open Government Licence), so the special schools of the seven West Midlands boroughs, and of the three shire counties around them, are built into the app. Pupils, homes, bell times, drivers and prices stay invented, so nothing about a real child, a real journey or a real contract is implied.

46. **The school list is a checked-in file built by a script, not fetched at run time.**
    The app has to start with no network, the CI and tests must be repeatable, and the register's download is a 60 MB file of every establishment in England. A small TSV, embedded in `Core`, keeps only eight facts per school; `scripts/schools/build_schools.py` rebuilds it from a new download and refuses one that does not look like the register.

47. **A scenario takes a cluster of nearby schools, not the whole area.**
    One operator's contract covers schools near each other, and spreading 60 pupils across 69 schools would give mostly one-pupil schools and nothing to share. A random school and its nearest neighbours are chosen; homes are placed a few kilometres from each pupil's school, so journeys stay within guideline times.

48. **The shire counties around the boroughs are in the list too.**
    Councils send pupils across their borders, and an operator working for Birmingham also works for its neighbours. Staffordshire, Warwickshire and Worcestershire add 44 schools, some far from Birmingham (Leek, Evesham), so the importer's position check was widened to cover them. They are separate areas in the picker, so a cluster never mixes Leek with Coventry unless "all" is chosen.

49. **Azure Container Apps, on the consumption plan.**
    It runs the image CI already tests, unchanged, with HTTPS and a certificate handled by Azure, and it scales to zero, so an idle demo costs next to nothing. App Service would bill around the clock. AKS would be a cluster to run for one container. Azure, in UK South, is also what UK councils and .NET employers mostly use. The cost of scaling to zero is a slow first visit, and `MIN_REPLICAS=1` trades money for speed.

50. **Terraform, not Bicep.**
    Bicep is Azure's own language and needs no state file, but Terraform is what most infrastructure roles ask for. It also has a test framework with mocked providers, so the deployment's rules (one copy, HTTPS only, the password as a secret, no moving image tags) are checked on every pull request without an Azure subscription. The state is kept in Azure Storage, reachable only with an Entra ID role, and versioned.

51. **The pipeline signs in with OpenID Connect, as an identity that can touch one resource group.**
    No client secret or publish profile is stored in GitHub, so there is nothing to leak or rotate. A user-assigned managed identity trusts tokens from this repository's `production` environment only. Anything that needs rights across the subscription (registering resource providers, making the resource groups, assigning roles) is done once by the owner in `infra/bootstrap/bootstrap.sh`, not by Terraform on every run. That is why Terraform reads the resource group rather than creating it.

52. **Images are published from main only, tagged by commit, with an SBOM and provenance.**
    A pull request's build is tested and scanned but never pushed, so code that has not been reviewed cannot reach the registry. Tags are `sha-<full commit>` or a release version, never `latest`, and Terraform refuses anything else, so what is running can always be traced to a commit and rolled back by naming an earlier one. The image is built again for publishing rather than carried between jobs; the build cache keeps that quick.

53. **Security checks fail the build rather than only report.**
    Trivy fails CI on a high or critical vulnerability with a fix available in the image, and on a high or critical misconfiguration in the Terraform or Dockerfile. CodeQL runs on the C#, the TypeScript and the workflows. Vulnerabilities with no fix yet are left out on purpose: there is nothing to do about them but wait, and a gate that cannot be passed gets switched off. Third-party actions are pinned to a commit, because a tag can be moved to point at different code; GitHub's own actions are pinned to a major version, as before.

54. **The database is optional, and off by default.**
    A PostgreSQL server is billed every hour it exists, and the demo works without one. With it, the connection uses TLS with the certificate checked (`VerifyFull`), and the server accepts connections from Azure services only, because Container Apps on the consumption plan has no fixed outbound address. A private network would be tighter, at a cost; it is on the roadmap with managed-identity sign-in to the database.

55. **Behind Azure's ingress, the app trusts the forwarded headers, set by one environment variable.**
    Azure ends HTTPS and passes requests on over HTTP. Without `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, the app would think every request was plain HTTP, so the sign-in cookie would not be marked Secure, and every visitor would share the ingress's address for the sign-in rate limit. ASP.NET Core takes only the last address in `X-Forwarded-For`, the one the ingress adds, so a client cannot dodge the limit by sending its own. CI starts the image the same way and checks the cookie is Secure behind HTTPS and not otherwise.

## Template

```markdown
# N. Title

Date: YYYY-MM-DD
Status: accepted | superseded by N

## Context
What problem were we facing, and what constraints mattered?

## Decision
What did we choose?

## Alternatives considered
What else could we have done, and why not?

## Consequences
What gets easier? What gets harder? What would make us revisit this?
```
