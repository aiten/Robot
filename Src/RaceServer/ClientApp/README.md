# RaceServer ClientApp

Angular UI for configuring the device mapping of the RaceServer at runtime, using the minimal API:

| Method | Route                     | Description                                       |
|--------|---------------------------|---------------------------------------------------|
| GET    | `api/mapping/entries`     | current mapping as `{ from, to }`                 |
| PUT    | `api/mapping/{from}?to=…` | add / change a mapping (1:1, conflicts removed)   |
| DELETE | `api/mapping/{from}`      | remove a mapping                                  |
| POST   | `api/mapping/reset`       | discard runtime changes, reload appsettings.json  |
| GET    | `api/devices`             | devices seen on MQTT (stat, cmnd, discovery)      |

## Build

Requires Node.js (>= 20.19 or 22.12).

`dotnet build` / `dotnet publish` of `RaceServer.csproj` runs `npm install` (once) and `npm run build`,
which writes the app into `RaceServer/wwwroot` (not under source control). The RaceServer serves it at `/`
(or `/inputserver/`). Use `-p:SkipClientBuild=true` to skip the client build.

## Develop

Start the RaceServer (https://localhost:59625), then:

```
npm install
npm start
```

and open http://localhost:4200 – `api/*` calls are proxied to the RaceServer (`proxy.conf.json`).
