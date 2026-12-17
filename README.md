# Volleyball API

ASP.NET Core Web API (.NET 10) for the volleyball app. There is no database: the data is kept in
JSON files in `VolleyBall.Api/App_Data`.

```
api/
  VolleyBall.slnx                 open this in Visual Studio
  VolleyBall.Api/
    App_Data/                     the data: tournament, teams, players, matches, rules (.json)
    Controllers/                  the HTTP endpoints
    Models/Models.cs              same shape as src/app/models/models.ts
    Services/Standings.cs         points table and data checks (same as standings.ts)
    Storage/JsonFileStore.cs      reads and writes one JSON file safely
    Storage/DataStore.cs          all the files together
    VolleyBall.Api.http           example requests for Visual Studio / VS Code
  VolleyBall.Api.Tests/           xUnit tests
```

## Run it

```
dotnet run --project api/VolleyBall.Api      # or "npm run api" from the app folder
```

The API listens on http://localhost:5080. In Visual Studio, open `api/VolleyBall.slnx` and press
F5. The description of every endpoint is at http://localhost:5080/openapi/v1.json while developing.

```
dotnet test api
```

## Endpoints

| Request                          | Returns                                                |
| -------------------------------- | ------------------------------------------------------ |
| `GET /api/tournament`            | Name, dates, best-of, points per result                |
| `GET /api/rules`                 | The Rules page text                                    |
| `GET /api/teams`                 | All teams                                              |
| `GET /api/teams/{id}`            | One team (404 if unknown)                              |
| `GET /api/teams/{id}/players`    | The team's squad                                       |
| `GET /api/players`               | All players (no phone numbers)                         |
| `GET /api/players/{id}`          | One player                                             |
| `GET /api/matches?status=…`      | Matches by date; `status` is upcoming, live, completed |
| `GET /api/matches/{id}`          | One match                                              |
| `GET /api/standings`             | The points table, worked out from completed matches    |

So far the API only reads. Registering teams and players, the auction and tournaments are still
saved by the Angular app (in the browser or in Firebase), as before.

## How the JSON files work without a database

- **Start-up:** each file is read once and kept in memory. A missing file is created empty. A
  broken file stops the API with an error. Mistakes in the data (unknown teams, duplicate ids,
  unfinished results) are logged as warnings.
- **Reading:** requests are answered from memory, so the files are not opened on every request.
- **Writing** (for the next steps): `JsonFileStore.UpdateAsync` takes a lock, so changes happen one
  at a time. It changes a copy, writes it to `name.json.tmp`, then swaps that in for `name.json`.
  The previous version is kept as `name.json.bak`. If the server stops half-way, the old file is
  still whole. Requests that are reading at that moment keep using the old copy.
- **Edited a file by hand?** Restart the API, because it works from the copy in memory.
- **Run one copy of the API only.** The lock works inside one process, so do not run it on
  several servers or in a web farm.

## Settings (`appsettings.json`)

| Setting        | Default    | Meaning                                                              |
| -------------- | ---------- | -------------------------------------------------------------------- |
| `DataFolder`   | `App_Data` | Where the JSON files are. Relative to the API folder, or a full path |
| `Cors:Origins` | none       | Addresses of the Angular app if it is on another site. Development   |
|                |            | allows `http://localhost:4200` (`appsettings.Development.json`)      |

## Deploy

```
dotnet publish api/VolleyBall.Api -c Release -o publish
```

`App_Data` is **not** included in the published files, so a new release never overwrites the live
data. On the first deploy, copy `App_Data` to the server next to the API (or set `DataFolder` to
another folder) and give the API's account write access to it. On IIS that is the application
pool identity, e.g. `IIS AppPool\VolleyBall`. Back the folder up.
