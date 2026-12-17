# Volleyball API

ASP.NET Core Web API (.NET 10) for the volleyball app. The Angular app that uses it is in its own
repository: [MobMani/VolleyBall](https://github.com/MobMani/VolleyBall). There is no database: the data is kept in
JSON files in `VolleyBall.Api/App_Data`. The API handles logging in, checks every change against
the rules, saves it, and tells every open app what changed.

```
  VolleyBall.slnx                 open this in Visual Studio
  VolleyBall.Api/
    App_Data/                     the data (.json) and uploaded pictures (uploads/)
    Auth/                         SMS log-in codes, tokens, settings
    Controllers/                  the HTTP endpoints, and who may call each one
    Models/Models.cs              same shape as the app's src/app/models/models.ts
    Services/Commands.cs          every change and its rules (registering, auction, room)
    Services/AuctionRules.cs      next bid, purse, who may bid (same as auction-rules.ts)
    Services/Standings.cs         points table and data checks (same as standings.ts)
    Services/ChangeFeed.cs        live updates for open apps
    Services/ImageStore.cs        saves picked photos and logos as files
    Storage/DataStore.cs          all the files, and the one lock that changes go through
    Storage/JsonFileStore.cs      reads and writes one JSON file safely
    VolleyBall.Api.http           example requests for Visual Studio / VS Code
  VolleyBall.Api.Tests/           xUnit tests
```

## Run it

```
dotnet run --project VolleyBall.Api
```

The API listens on http://localhost:5080. In Visual Studio, open `VolleyBall.slnx` and press
F5. The description of every endpoint is at http://localhost:5080/openapi/v1.json while developing.

**Swagger UI** (development only): http://localhost:5080/swagger lists every endpoint and lets you
try it. For the ones with a padlock, call `POST /api/auth/login` with `{ "phone": "..." }`, copy the
`token` from the answer, click **Authorize** and paste it (without "Bearer ").

```
dotnet test
```

### With the Angular app

Clone both repositories side by side:

```
volleyball-app/
  VolleyBall/            the Angular app (https://github.com/MobMani/VolleyBall)
  Volleyballbackend/     this API
```

Start the API here (`dotnet run --project VolleyBall.Api`), then `npm start` in the app. The app's
development server sends `/api` requests to http://localhost:5080, so nothing else needs setting.
If the app is put online on a different site from the API, add the app's address to
`Cors:Origins` and set the API's address in the app's `src/app/api.config.ts`.

## Log in and SMS

1. `POST /api/auth/code` `{ "phone": "9876543210" }` sends a 6-digit code to the number.
2. `POST /api/auth/login` `{ "phone": "9876543210", "code": "123456" }` returns a token.
3. Send the token with each request: `Authorization: Bearer <token>`. It lasts 12 hours
   (`Auth:TokenHours`). The app keeps it for the browser tab only.

A code lasts 5 minutes and allows 5 tries; a new one can be asked for after 30 seconds.

**While developing** (`appsettings.Development.json`), no SMS is sent: the code is written in the
API's console (`Auth:LogCodes`), and `+910000000000` (typed 0000000000) always logs in with
`123456` (`Auth:TestCodes`).

**To send real SMS**, write a class for your SMS provider (MSG91, Twilio, AWS SNS, ...) that
implements `ISmsSender` in `Auth/SmsSender.cs`, and register it in `Program.cs` in place of
`NoSmsSender`. Until then, only the numbers in `Auth:TestCodes` can log in outside development.

### Who may do what

| Who              | How the API knows                              | May                                        |
| ---------------- | ---------------------------------------------- | ------------------------------------------ |
| Organiser        | Number is in `Auth:Admins`                     | Everything below, plus matches and scores  |
| Team bidder      | Number is the team's bidder number (organiser) | Enter the auction room, bid for their team |
| Player           | Number is a registered player's                | Join and leave tournaments                 |
| Anyone logged in |                                                | Register themselves as a player, once      |
| Anyone           |                                                | Read everything except mobile numbers      |

## Endpoints

Reading (anyone):

| Request                          | Returns                                                        |
| -------------------------------- | -------------------------------------------------------------- |
| `GET /api/state`                 | Everything the app shows, by area. `?areas=auction,players`    |
| `GET /api/events`                | Live updates (server-sent events): `changed` names the areas   |
| `GET /api/tournament`            | Name, dates, best-of, points per result                        |
| `GET /api/rules`                 | The Rules page text                                            |
| `GET /api/teams[/{id}]`          | Teams; `/api/teams/{id}/players` is the squad                  |
| `GET /api/players[/{id}]`        | Players (no phone numbers)                                     |
| `GET /api/matches[/{id}]`        | Matches by date; `?status=upcoming\|live\|completed`           |
| `GET /api/standings`             | The points table                                               |
| `GET /api/tournaments`           | Tournaments created in the app                                 |
| `GET /api/auction`               | Auction rules, player up now, bids, unsold, who is in the room |
| `GET /api/uploads/{kind}/{file}` | A picked photo or logo                                         |

Changes:

| Request                                         | Who         | Does                                        |
| ----------------------------------------------- | ----------- | ------------------------------------------- |
| `GET /api/auth/me`                              | logged in   | Phone, organiser?, player id, bidder team   |
| `GET /api/private`                              | organiser   | Mobile numbers of players and bidders       |
| `POST /api/teams`                               | organiser   | Register a team `{name, shortName, logo}`   |
| `DELETE /api/teams/{id}`                        | organiser   | Delete; its players go back to the pool     |
| `PUT /api/teams/{id}/captain`                   | organiser   | `{playerId}`                                |
| `PUT /api/teams/{id}/bidder`                    | organiser   | `{phone}`, empty for none                   |
| `POST /api/players`                             | organiser   | `{name, position, photo, jerseyNo, mobile}` |
| `POST /api/players/me`                          | logged in   | Register yourself `{name, position, ...}`   |
| `DELETE /api/players/{id}`                      | organiser   | Delete; the team gets the money back        |
| `POST /api/players/{id}/release`                | organiser   | Undo a sale                                 |
| `POST /api/tournaments`                         | organiser   | `{name, startDate, endDate, format}`        |
| `DELETE /api/tournaments/{id}`                  | organiser   |                                             |
| `POST\|DELETE /api/tournaments/{id}/entries/me` | player      | Join or leave                               |
| `PUT /api/auction/settings`                     | organiser   | `{purse, basePrice, increment, maxSquad}`   |
| `POST /api/auction/lot`                         | organiser   | Put a player up `{playerId}`                |
| `POST /api/auction/bids`                        | organiser   | Bid for a team `{teamId}`                   |
| `POST /api/auction/undo\|sell\|unsold\|cancel`  | organiser   |                                             |
| `POST\|DELETE /api/room/me`                     | team bidder | Enter or leave the room                     |
| `POST /api/room/bids`                           | team bidder | `{playerId, amount}`: what they saw         |
| `DELETE /api/room/{teamId}`                     | organiser   | Take a bidder out of the room               |
| `POST /api/matches`                             | organiser   | Add `{homeId, awayId, dateTime, venue}`     |
| `PUT /api/matches/{id}`                         | organiser   | Change teams, time, venue; the score stays  |
| `PUT /api/matches/{id}/score`                   | organiser   | `{status, sets: [{home, away}]}`            |
| `DELETE /api/matches/{id}`                      | organiser   |                                             |
| `POST /api/admin/reload`                        | organiser   | Read the files again after editing by hand  |

A refused change returns an error whose `title` is a message for the person, e.g.
`409 {"title": "Your bid was not taken. Someone may have bid first. Try again."}`.

## Scores

`PUT /api/matches/{id}/score` checks the score with `Services/SetRules.cs` before saving:

- A set is won at 25 points (15 in the deciding set) with a 2-point lead; past that it goes on until
  one team leads by 2 (26-24, 27-25). `setPoints` and `decidingSetPoints` in `tournament.json`
  change the numbers.
- `upcoming` has no sets. `live` may have the last set still going on. `completed` needs every set
  finished and a winner, and no set after the match was won.
- `dateTime` is local time, `yyyy-MM-ddTHH:mm`.

The app sends the whole score on every tap, so a lost or repeated request cannot add a point twice.

## How the JSON files work without a database

- **Start-up:** each file is read once and kept in memory. A missing file is created empty. A
  broken file stops the API with an error. Mistakes in the data (unknown teams, duplicate ids,
  unfinished results) are logged as warnings.
- **Reading:** requests are answered from memory, so the files are not opened on every request.
- **Changing:** every change goes through `DataStore.ChangeAsync`, which holds one lock, so
  changes happen one at a time, in the order they arrive. That is what makes two bids in the
  same second safe: the second one is checked against the first. The change is made on copies;
  if it is refused, nothing is saved. Each changed file is written to `name.json.tmp` and then
  swapped in for `name.json`, keeping the previous version as `name.json.bak`, so a crash never
  leaves half a file.
- **Live updates:** after each change, every open app gets an event naming what changed (e.g.
  `auction,players`) and fetches just that.
- **Edited a file by hand?** Restart the API, or call `POST /api/admin/reload`.
- **Run one copy of the API only.** The lock works inside one process, so do not run it on
  several servers or in a web farm.

## Settings (`appsettings.json`)

| Setting           | Meaning                                                                    |
| ----------------- | -------------------------------------------------------------------------- |
| `DataFolder`      | Where the JSON files are (`App_Data`). Relative to the API, or a full path |
| `Cors:Origins`    | Addresses of the Angular app if it is on another site                      |
| `Auth:Admins`     | Organisers' numbers, e.g. `["+919876543210"]`                              |
| `Auth:JwtKey`     | Secret for signing tokens, 32+ random characters. **Required**             |
| `Auth:TokenHours` | How long a log-in lasts (12)                                               |
| `Auth:TestCodes`  | Numbers that log in with a fixed code, no SMS. Empty in production         |
| `Auth:LogCodes`   | Write codes to the log instead of SMS. Development only                    |

Keep `Auth:JwtKey` out of git: set it on the server as the environment variable `Auth__JwtKey`
(or with `dotnet user-secrets` while developing). Anyone who has it can log in as anyone.

## Deploy

```
dotnet publish VolleyBall.Api -c Release -o publish
```

`App_Data` is **not** included in the published files, so a new release never overwrites the live
data. On the first deploy, copy `App_Data` to the server next to the API (or set `DataFolder` to
another folder) and give the API's account write access to it. On IIS that is the application
pool identity, e.g. `IIS AppPool\VolleyBall`. Back the folder up: it holds everything entered in
the app, including mobile numbers.

Set `Auth__JwtKey` and `Auth__Admins__0` (the organiser's number) as environment variables on the
server, and set up an SMS provider (see above).

Live updates use a long-lived HTTP response (`/api/events`). Behind IIS or nginx, make sure
response buffering is off for it (the API already sends `X-Accel-Buffering: no` for nginx).
