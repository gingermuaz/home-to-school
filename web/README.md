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

- `src/api.ts` has the types and the two API calls.
- `src/components/RouteMap.tsx` draws the map. Routes are coloured by vehicle class.
- `src/components/Comparison.tsx` draws the shared-versus-alone bars.
- `src/components/RouteList.tsx` lists routes and draws the timetable for the chosen one.
- `src/styles.css` holds every style, with the design notes at the top.
