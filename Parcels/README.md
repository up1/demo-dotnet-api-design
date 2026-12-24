# Parcels API

`POST /api/parcels/search`: search parcels by parcel number and cadastre map number.
Built from `inputs/flow_search_parcel.md`. The contract is [api/openapi.yaml](api/openapi.yaml).

Requires the .NET 10 SDK and Docker. Run all commands from this folder.

## Run with Docker

```bash
export POSTGRES_PASSWORD=$(openssl rand -hex 16)
export JWT_SIGNING_KEY=$(openssl rand -base64 48)
docker compose -f docker/docker-compose.yml up -d --build
```

The API listens on `http://localhost:8080`. The database is created with two sample parcels.
Set `API_PORT` or `DB_PORT` if 8080 or 5432 is taken. The password is stored in the database volume,
so to change it, remove the volume with `docker compose -f docker/docker-compose.yml down -v` (deletes the data).

## Run locally (with Swagger UI)

```bash
docker compose -f docker/docker-compose.yml up -d db
export ConnectionStrings__Parcels="Host=localhost;Database=parcels;Username=parcels;Password=$POSTGRES_PASSWORD;Maximum Pool Size=50"
export Jwt__SigningKey="$JWT_SIGNING_KEY"
dotnet run --project src/Parcels.Api
```

The API listens on `http://localhost:5080`, Swagger UI is at `http://localhost:5080/swagger` (Development only).

## Try it with curl

Use the same shell (the token is signed with `JWT_SIGNING_KEY`). Change the port to 5080 for a local run.

```bash
TOKEN=$(./scripts/dev-token.sh)

# 200
curl -i http://localhost:8080/api/parcels/search \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"page":1,"pageSize":20,
       "queryParams":{"parcel_no":"1001","cadastremap_no":"5136-I-1234"},
       "fields_to_return":["cadastremapno","ownername","location","parcel_info"]}'

# 400: missing cadastremap_no
curl -i http://localhost:8080/api/parcels/search \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"queryParams":{"parcel_no":"1001"},"fields_to_return":["ownername"]}'

# 401: no token
curl -i http://localhost:8080/api/parcels/search -H 'Content-Type: application/json' -d '{}'

curl -i http://localhost:8080/health
```

## Distributed tracing (OpenTelemetry + Jaeger)

`docker compose` also starts Jaeger. The API exports traces over OTLP/gRPC (`jaeger:4317`) when `OTEL_EXPORTER_OTLP_ENDPOINT` is set (compose sets it). Spans cover each HTTP request (`/health` is excluded) and every Npgsql/EF Core database call, including the SQL text.

Open the UI at <http://localhost:16686> (override with `JAEGER_UI_PORT`) and pick the `parcels-api` service. Without the env var, tracing is off.

## Test

Integration, security and contract tests start PostgreSQL in Docker (Testcontainers).

```bash
dotnet test Parcels.slnx                                              # all
dotnet test Parcels.slnx --filter FullyQualifiedName~.Unit.
dotnet test Parcels.slnx --filter FullyQualifiedName~.Integration.
dotnet test Parcels.slnx --filter FullyQualifiedName~.Security.
dotnet test Parcels.slnx --filter FullyQualifiedName~.Contract.
dotnet format Parcels.slnx --verify-no-changes                        # lint
```

Optional fuzzing against a running API (raise `RateLimiting__PermitsPerMinute` for this run):

```bash
uvx schemathesis run api/openapi.yaml --url http://127.0.0.1:5080 \
  -H "Authorization: Bearer $(./scripts/dev-token.sh)" --checks all
```

## Configuration

| Key | Default | Notes |
| --- | --- | --- |
| `ConnectionStrings:Parcels` | none, required | Npgsql pools connections; size it with `Maximum Pool Size` |
| `Jwt:SigningKey` | none, required | HS256, at least 32 bytes |
| `Jwt:Issuer` / `Jwt:Audience` | `parcels-auth` / `parcels-api` | Must match the token issuer |
| `AllowedHosts` | `localhost;127.0.0.1` | Set to the public host name when deploying |
| `RateLimiting:PermitsPerMinute` | 60 | Per user (`sub`), or per IP when anonymous |
| `RequestTimeoutSeconds` | 10 | |
| `AutoMapper:LicenseKey` | none | AutoMapper requires a license in production |

## Assumptions to confirm

The flow document leaves these open. Each one was decided without confirmation.

| # | Decision | If wrong |
| --- | --- | --- |
| 1 | `geom` is a text column holding **WKT in WGS84** (the document says `string`). The centroid is computed in the API. Unreadable or out-of-range values give `location: null`. | A PostGIS or projected (UTM) column needs a different mapping and `ST_Centroid` / `ST_Transform`. **Check this first.** |
| 2 | A JWT bearer token is required; there is no login endpoint. Any authenticated user may search and see owner names. | Add a scope or role policy, or ownership filtering |
| 3 | `fields_to_return` is required, non-empty, with no unknown or repeated names. | Default to all fields |
| 4 | Both criteria match exactly and case-sensitively, 1-50 characters. | Change the query and add indexes |
| 5 | `page` defaults to 1 (max 10000), `pageSize` to 20 (max 100), ordered by `gid`. No total count, as the response spec has none. | |
| 6 | `gid` is unique and not null. | Choose another key |
| 7 | `lat`, `lng` and `area` are strings, as in the response example. | Change the contract to numbers |
| 8 | `ownername` comes from `owner_check`, as the mapping table says. | |
| 9 | No match returns 200 with an empty `items` list. | |

## Requirement traceability

| Requirement | Result | Tests |
| --- | --- | --- |
| Search by `parcel_no` and `cadastremap_no` | 200 | `Requires_both_criteria_to_match_exactly` |
| Caller chooses the returned fields | 200, only those keys | `Pages_the_query_and_returns_only_requested_fields` |
| Validate parameters | 400 `VALIDATION_ERROR` | `SearchParcelRequestValidatorTests`, `Rejects_invalid_bodies_without_leaking_internals` |
| Map response to database columns | 200 | `Returns_the_documented_shape_with_mapped_columns`, `CentroidTests` |
| Return a list with paging | 200 | `Pages_in_a_stable_order` |

## OWASP API Security Top 10 (2023)

| Risk | Status |
| --- | --- |
| API1 Object level authorization | **Open**: the data has no ownership rule (assumption 2) |
| API2 Authentication | Covered: issuer, audience, lifetime, key and algorithm tests |
| API3 Property level authorization | Covered: field allow list, unknown properties rejected |
| API4 Resource consumption | Covered: 16 KiB body, page limits, rate limit, timeout. The body limit is enforced by Kestrel and was checked manually |
| API5 Function level authorization | Every route except `/health` needs a user; there are no roles |
| API6 Sensitive business flows | **Open**: the rate limit slows but does not stop bulk collection of owner names |
| API7 SSRF | Not applicable: no outbound requests |
| API8 Misconfiguration | Covered: headers, HSTS, host filtering, no CORS, generic errors, docs off outside Development |
| API9 Inventory | Covered: route inventory test |
| API10 Unsafe consumption | Not applicable: no third-party APIs |

## Before production

- Terminate TLS in front of the API. Behind a proxy, configure forwarded headers so anonymous rate limits use the client IP.
- The rate limiter is in memory, so limits apply per instance.
- Use tokens from a real identity provider; `scripts/dev-token.sh` is for local testing.
- Connect with a read-only database user; the compose file uses the owner account.
- Owner names are personal data: decide who may see them and whether searches need an audit log.
