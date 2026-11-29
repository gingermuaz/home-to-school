# Web app

React, TypeScript and Leaflet, built with Vite.

## Develop

Needs Node.js 22.12 or later. Start the API first (`dotnet run --project src/HomeToSchool.Api` from the repo root, or F5 in Visual Studio), then:

```
npm install
npm run dev
```

The dev server runs on http://localhost:5173 and forwards `/api` requests to the API on port 5080.

## Build

```
npm run build
```

This writes the built app to `../src/HomeToSchool.Api/wwwroot`, where the API serves it. That folder is git-ignored: the Docker build and the CI pipeline produce it from source every time.

## Structure

- `src/api.ts` has the types and the API calls.
- `src/dates.ts` has the date helpers, including who is due to travel on a day. `src/dates.test.ts` tests them: `npm test`.
- `src/usePlanner.ts` holds the planner's state. It sits above the views, so a plan is still there after a look at another tab.
- `src/components/SavedRuns.tsx` lists saved runs and reopens or deletes them.
- `src/week.ts` adds up the planned days of a week.
- Routes, the run sheet and the progress board name the driver and call sign (`route.driverName`, `route.callSign`), built by the API.
- `src/sheet.ts` reads and writes the links to a run sheet and a progress board; `src/components/RunSheet.tsx` shows it and sends each mark to the API. A driver opens it from a private link and never signs in.
- `src/components/SignIn.tsx` is the office's sign-in page, and `src/components/DriverLink.tsx` makes a driver's link.
- `src/components/DispatchBoard.tsx` is the progress board for a saved run. It asks the API again every few seconds.
- `src/components/RouteMap.tsx` draws the map. Routes are coloured by vehicle class.
- `src/components/Comparison.tsx` draws the shared-versus-alone bars.
- `src/components/RouteList.tsx` lists routes and draws the timetable for the chosen one.
- `src/styles.css` holds every style, with the design notes at the top.
