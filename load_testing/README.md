# Load test: Search Parcels API (k6)

Target: `POST /api/parcels/search`
Goal: **500,000 requests in 1 minute** (about 8,333 req/s).

| File | Purpose |
|------|---------|
| `search_parcels.js` | k6 script: signs JWTs, sends searches, checks results |
| `results/summary.json` | Written after each run (git-ignored) |

## How the script works

- Executor `constant-arrival-rate`: starts `TOTAL_REQUESTS` iterations per `DURATION`, whatever the response time. If k6 cannot keep up, it reports `dropped_iterations`.
- Creates `USERS` JWTs (HS256, same issuer and audience as the API) from `JWT_SIGNING_KEY`. Each request uses a random user, because the API limits each `sub`.
- Request mix: 2 matching parcels and 1 no-match search, all with the 4 `fields_to_return`.
- Sends `Host: localhost` because the API only allows `localhost;127.0.0.1`.
- Thresholds (the run fails if broken): failed requests < 1%, p95 < 500 ms, check success > 99%, under 0.1% dropped iterations.

## Steps to run (Docker)

Run from the `Parcels` folder.

```bash
cd Parcels

# 1. Secrets (same as the normal Docker run)
export POSTGRES_PASSWORD=change-me
export JWT_SIGNING_KEY=$(openssl rand -base64 48)

# 2. Raise the per-user rate limit (default 60/min would return 429)
#    500000 requests / 5000 users = 100 per user per minute, so use a higher value.
export RATE_LIMIT_PER_MINUTE=1000000

# 3. Start the database and the API (the healthcheck waits until the API is up)
docker compose -f docker/docker-compose.yml up -d --build db api

# 4. Smoke test first: 600 requests in 10 s
mkdir -p ../load_testing/results
TOTAL_REQUESTS=600 DURATION=10s PRE_VUS=20 MAX_VUS=100 \
  docker compose -f docker/docker-compose.yml --profile loadtest run --rm k6

# 5. Full test: 500,000 requests in 1 minute
docker compose -f docker/docker-compose.yml --profile loadtest run --rm k6

# 6. Clean up
docker compose -f docker/docker-compose.yml down        # add -v to delete the data
```

Note: the API must be recreated after changing `RATE_LIMIT_PER_MINUTE` (`up -d` does this).

## Settings

| Variable | Default | Meaning |
|----------|---------|---------|
| `TOTAL_REQUESTS` | 500000 | Requests sent in `DURATION` |
| `DURATION` | 1m | Test length, for example `30s`, `5m` (the rate is `TOTAL_REQUESTS` per `DURATION`) |
| `USERS` | 5000 | Distinct JWT users |
| `PRE_VUS` / `MAX_VUS` | 2000 / 10000 | k6 virtual users (needed about `rate x latency`) |
| `P95_MS` | 500 | p95 latency threshold |
| `RATE_LIMIT_PER_MINUTE` | 60 | API limit per user (set on the API, not k6) |

## Reading the result

- `dropped iters > 0`: the load generator or the API could not sustain the rate. Raise `MAX_VUS`, give Docker more CPU, or run k6 on another machine.
- `HTTP 429`: raise `RATE_LIMIT_PER_MINUTE` or `USERS`.
- `HTTP 504`: requests took longer than `RequestTimeoutSeconds` (10 s), so the API is saturated.

## Limits to know

- 8,333 req/s from one Docker Desktop machine, with k6, API and PostgreSQL sharing the same CPUs, usually cannot be reached. Treat a local run as a relative measure. For a real 500k/min test, run k6 on a separate host against a deployed API.
- The API connection pool is `Maximum Pool Size=50` and the seed data has only 2 rows. For real results, load the 10M-row data from `query-tunning/` and tune the pool.
- The rate limiter is raised only for load tests. Do not use a high `RATE_LIMIT_PER_MINUTE` in production.

## Troubleshooting

- All requests fail with 500 and the API log says `password authentication failed`: the `parcels_db-data` volume was created with another `POSTGRES_PASSWORD`. Use the same password, or run under another project name (`docker compose -p parcels-load -f docker/docker-compose.yml ...`, for every command above), or delete the volume with `down -v`.

## Reference run (MacBook, everything in Docker Desktop)

500,000 requests in 1 minute target: 480,991 sent (8,005 req/s), 19,013 dropped, 0% failed, 0 HTTP 429, latency avg 26 ms, p95 196 ms, p99 444 ms. The limit here was the single machine, not an API error.
