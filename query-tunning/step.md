# Workshop: PostgreSQL Query Tuning with 10 Million Parcels

Goal: take a "works fine on 2 rows" search-with-paging query and make it fast on **10,000,000 rows**.

| Part | What you do |
|------|-------------|
| 0 | Start PostgreSQL, load the schema |
| 1 | Generate 10M records |
| 2 | Measure the baseline query |
| 3 | Problems and solutions (8 problems, 2+ solutions each) |
| 4 | Summary and cleanup |

Files in this folder: `01-schema.sql`, `02-sample-data.sql`, `demo.sql` (baseline query).

> Numbers differ per machine. Compare **before vs after**, not absolute values.
> Disk needed: about 10 GB free. Time to load: 5-15 minutes.

---

## Part 0 - Setup

```bash
docker run -d --name pg-tuning \
  -e POSTGRES_PASSWORD=postgres \
  -p 5432:5432 --shm-size=1g \
  postgres:17 \
  -c shared_preload_libraries=pg_stat_statements \
  -c shared_buffers=1GB -c work_mem=32MB \
  -c maintenance_work_mem=1GB -c max_wal_size=8GB

docker exec -i pg-tuning psql -U postgres -c "CREATE DATABASE workshop;"
docker exec -i pg-tuning psql -U postgres -d workshop < 01-schema.sql
```

Open a psql session (used for the rest of the workshop):

```bash
docker exec -it pg-tuning psql -U postgres -d workshop
```

```sql
\timing on
CREATE EXTENSION IF NOT EXISTS pg_stat_statements;
CREATE EXTENSION IF NOT EXISTS pg_trgm;
```

> `01-schema.sql` already creates `ix_parcels_search (parcelno, cadastremapno, gid)`.
> For a faster load we drop it first and recreate it afterwards.

---

## Part 1 - Generate 10 million records

Design of the fake data (so the problems later are realistic):

| Column | Rule | Distinct values |
|--------|------|-----------------|
| gid | `g` as text | 10,000,000 |
| parcelno | `g / 100000 + 1` | 100 (low selectivity) |
| cadastremapno | `g % 100000` formatted `5136-012-0345` | 100,000 (about 100 parcels each) |
| district | `District-NN` | 50 (about 200k rows each) |
| geom | WKT polygon text (about 150 bytes) | unique |
| "Description" | 128 chars of md5 text | unique |

`parcelno + cadastremapno` is unique, and rows of one map sheet are **scattered** across the table, like real data.

### Step 1.1 - Drop the search index, load the data

```sql
DROP INDEX IF EXISTS ix_parcels_search;
TRUNCATE parcels;

INSERT INTO parcels (gid, parcelno, cadastremapno, road, unit, village, district, province,
                     purpose, status, area, geom, perimeter, qualitystatus, "Description",
                     geoid, villagecode, isstate, owner_check, updated)
SELECT
    g::text,
    (g / 100000 + 1)::text,
    '5136-' || lpad(((g % 100000) / 1000)::text, 3, '0') || '-' || lpad((g % 1000)::text, 4, '0'),
    'Road ' || (g % 2000),
    (g % 40)::text,
    'Village ' || (g % 5000),
    'District-' || (g % 50),
    'Province-' || (g % 77),
    (ARRAY['Residence','Agriculture','Commerce','Industry'])[g % 4 + 1],
    (ARRAY['active','active','active','pending'])[g % 4 + 1],
    (g % 50) || '-' || (g % 4) || '-' || (g % 100),
    format('POLYGON((%s %s, %s %s, %s %s, %s %s, %s %s))',
           x, y, x + 0.0004, y, x + 0.0004, y + 0.0004, x, y + 0.0004, x, y),
    (200 + g % 800)::text,
    'ok',
    repeat(md5(g::text), 4),
    'G' || lpad(g::text, 9, '0'),
    'V' || lpad((g % 5000)::text, 6, '0'),
    CASE WHEN g % 20 = 0 THEN 'Y' ELSE 'N' END,
    'Owner ' || substr(md5(g::text), 1, 10),
    (timestamp '2024-01-01' + (g % 100000) * interval '5 minutes')::text
FROM generate_series(0, 9999999) AS g,
     LATERAL (SELECT round((100 + (g % 3000) * 0.0005)::numeric, 4) AS x,
                     round((13 + (g / 3000) * 0.0005)::numeric, 4)   AS y) AS c;
```

Hint: if memory/time is a problem, run it in 10 slices: replace `generate_series(0, 9999999)` with
`generate_series(0, 999999)`, then `1000000..1999999`, and so on.

### Step 1.2 - Recreate the primary-key stats and the original index

```sql
CREATE INDEX ix_parcels_search ON parcels (parcelno, cadastremapno, gid);
VACUUM (ANALYZE) parcels;
```

### Step 1.3 - Verify

```sql
SELECT count(*) FROM parcels;                       -- 10,000,000
SELECT gid, parcelno, cadastremapno, left(geom, 60) FROM parcels WHERE gid = '4912345';

SELECT pg_size_pretty(pg_table_size('parcels'))          AS table_size,
       pg_size_pretty(pg_indexes_size('parcels'))        AS index_size,
       pg_size_pretty(pg_total_relation_size('parcels')) AS total;
```

---

## Part 2 - Baseline

`demo.sql` contains a typo (`paparcelno`); the real baseline is:

```sql
SELECT * FROM parcels
WHERE parcelno = '50' AND cadastremapno = '5136-012-0345'
LIMIT 100;
```

Always measure with:

```sql
EXPLAIN (ANALYZE, BUFFERS) <query>;
```

What to read in the plan:

| Item | Meaning |
|------|---------|
| `Seq Scan` on 10M rows | no usable index, the worst case |
| `Index Scan` vs `Index Only Scan` | `Index Only Scan` with `Heap Fetches: 0` is the best |
| `Buffers: shared read=` | pages read from disk, the real cost |
| `Rows Removed by Filter` | work thrown away |
| `Execution Time` | what the user feels |

Run it a few times. Record the result in this table:

| Query | Plan | Time | Buffers |
|-------|------|------|---------|
| Baseline (parcelno + cadastremapno) | | | |

The baseline is already fast, because the index matches the filter exactly. The next problems appear
when users change the search, the paging, or the amount of data.

---

## Part 3 - Problems and solutions

### Problem 1 - Search by `cadastremapno` only: index cannot be used

The index is `(parcelno, cadastremapno, gid)`. Postgres can only use an index efficiently from its
**leftmost column**. A search by `cadastremapno` alone skips `parcelno`.

**Reproduce**

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT * FROM parcels
WHERE cadastremapno = '5136-012-0345'
ORDER BY gid
LIMIT 100;
```

Expect `Seq Scan` / parallel seq scan or a full index scan: reads millions of rows to return 100.

**Solution 1A - add an index that starts with the searched column**

```sql
CREATE INDEX CONCURRENTLY ix_parcels_map_gid ON parcels (cadastremapno, gid);
ANALYZE parcels;
```

Re-run the query: `Index Scan using ix_parcels_map_gid`, no sort node (index already ordered by `gid`).

**Solution 1B - redesign the existing index (do not keep redundant indexes)**

Decide the access paths, then keep the minimum number of indexes:

```sql
-- the search always has cadastremapno; parcelno is optional -> put the common column first
DROP INDEX ix_parcels_search;
CREATE INDEX CONCURRENTLY ix_parcels_map_parcel_gid ON parcels (cadastremapno, parcelno, gid);
```

One index now serves `cadastremapno`, and `cadastremapno + parcelno`. A search on `parcelno` alone
needs its own index, so only add it if the screen really allows that search.

**Solution 1C (bonus) - partial index for a hot subset**

```sql
CREATE INDEX CONCURRENTLY ix_parcels_pending ON parcels (cadastremapno, gid)
WHERE status = 'pending';
```

Smaller and faster, but only used when the query repeats `status = 'pending'`.

Check index sizes: `SELECT indexrelid::regclass, pg_size_pretty(pg_relation_size(indexrelid)) FROM pg_index WHERE indrelid = 'parcels'::regclass;`

---

### Problem 2 - `SELECT *` on a wide table

`parcels` has 36 columns, including `geom` (WKT text) and `"Description"`. `SELECT *` reads and sends all
of them, even if the grid shows 5 columns. Large values are also stored in TOAST, which costs extra reads.

**Reproduce**

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT * FROM parcels
WHERE cadastremapno = '5136-012-0345' ORDER BY gid LIMIT 100;

EXPLAIN (ANALYZE, BUFFERS)
SELECT gid, parcelno, cadastremapno, owner_check, district
FROM parcels
WHERE cadastremapno = '5136-012-0345' ORDER BY gid LIMIT 100;
```

Compare `Buffers` and the plan width (`width=`).

**Solution 2A - select only needed columns (list view), load geom on demand**

```sql
-- list page
SELECT gid, parcelno, cadastremapno, owner_check, district, area
FROM parcels WHERE cadastremapno = $1 ORDER BY gid LIMIT 100;

-- detail page, only 1 row
SELECT geom, "Description" FROM parcels WHERE gid = $1;
```

**Solution 2B - covering index for an index-only scan**

```sql
CREATE INDEX CONCURRENTLY ix_parcels_map_cover
ON parcels (cadastremapno, gid) INCLUDE (parcelno, owner_check, district, area);

VACUUM (ANALYZE) parcels;   -- sets the visibility map, required for Index Only Scan
```

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT gid, parcelno, cadastremapno, owner_check, district, area
FROM parcels WHERE cadastremapno = '5136-012-0345' ORDER BY gid LIMIT 100;
```

Expect `Index Only Scan` and `Heap Fetches: 0`. Trade-off: bigger index, slower writes.

**Solution 2C - vertical split: move heavy columns to another table**

```sql
CREATE TABLE parcel_geom AS SELECT gid, geom, "Description" FROM parcels;
ALTER TABLE parcel_geom ADD PRIMARY KEY (gid);
-- later: ALTER TABLE parcels DROP COLUMN geom, DROP COLUMN "Description";
```

The hot table gets smaller, so more rows fit in `shared_buffers`. Join only when the detail is needed.

---

### Problem 3 - Paging: `LIMIT` without `ORDER BY`, and deep `OFFSET`

`LIMIT 100` with no `ORDER BY` returns **any** 100 rows: page 2 can repeat or miss rows. The usual fix
`OFFSET n` is slow for deep pages because Postgres reads and discards `n` rows.

**Reproduce**

```sql
-- page 1 vs deep page
EXPLAIN (ANALYZE, BUFFERS)
SELECT gid, parcelno, cadastremapno FROM parcels ORDER BY gid LIMIT 100 OFFSET 0;

EXPLAIN (ANALYZE, BUFFERS)
SELECT gid, parcelno, cadastremapno FROM parcels ORDER BY gid LIMIT 100 OFFSET 5000000;
```

Time grows linearly with the offset.

**Solution 3A - keyset (seek) pagination**

Remember the last `gid` of the previous page and continue from it:

```sql
-- page 1
SELECT gid, parcelno, cadastremapno FROM parcels ORDER BY gid LIMIT 100;

-- next page: $1 = last gid of the previous page
SELECT gid, parcelno, cadastremapno FROM parcels WHERE gid > $1 ORDER BY gid LIMIT 100;
```

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT gid, parcelno, cadastremapno FROM parcels
WHERE gid > '5000099' ORDER BY gid LIMIT 100;
```

Constant time for every page. Note: `gid` is text, so order is lexicographic (`'10' < '2'`); it is
consistent, so paging is still correct. Limitations: no "jump to page 500", needs a unique sort key.
For a non-unique sort column use a tuple: `WHERE (district, gid) > ($1, $2) ORDER BY district, gid`
with an index on `(district, gid)`.

**Solution 3B - keep OFFSET but use a deferred join (when page numbers are required)**

Page through the narrow index first, fetch wide rows only for the 100 winners:

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT p.*
FROM parcels p
JOIN (SELECT gid FROM parcels ORDER BY gid LIMIT 100 OFFSET 5000000) s USING (gid)
ORDER BY p.gid;
```

Still scans the offset in the index, but avoids 5M heap fetches. Also cap the maximum page number in the API
(for example, max 100 pages) and ask users to add filters.

**Solution 3C (bonus) - always add a deterministic ORDER BY that matches an index**

```sql
SELECT gid, parcelno FROM parcels
WHERE cadastremapno = $1 ORDER BY gid LIMIT 100;   -- uses ix_parcels_map_gid, no sort
```

---

### Problem 4 - Search patterns that cannot use a B-tree index

Typical screens: "starts with", "contains", "case-insensitive".

**Reproduce**

```sql
EXPLAIN (ANALYZE, BUFFERS) SELECT gid FROM parcels WHERE cadastremapno LIKE '5136-012-%' LIMIT 100;
EXPLAIN (ANALYZE, BUFFERS) SELECT gid FROM parcels WHERE owner_check ILIKE '%a1b2%' LIMIT 100;
EXPLAIN (ANALYZE, BUFFERS) SELECT gid FROM parcels WHERE lower(owner_check) = 'owner abc' LIMIT 100;
```

Problems: `LIKE 'x%'` needs a `C` collation or `text_pattern_ops` index; `%x%`/`ILIKE` cannot use a B-tree; a
function on the column (`lower(col)`) hides the column from the index.

**Solution 4A - prefix search: `text_pattern_ops` (or `COLLATE "C"`) index**

```sql
CREATE INDEX CONCURRENTLY ix_parcels_map_prefix ON parcels (cadastremapno text_pattern_ops);
```

Re-run the `LIKE '5136-012-%'` query: it becomes an index range scan.

**Solution 4B - contains / case-insensitive search: trigram GIN index**

```sql
CREATE INDEX CONCURRENTLY ix_parcels_owner_trgm ON parcels USING gin (owner_check gin_trgm_ops);
```

`ILIKE '%a1b2%'` now uses a `Bitmap Index Scan`. Trigram indexes are big and slow to build; use them only on
columns that users really search.

**Solution 4C - expression index for exact case-insensitive match**

```sql
CREATE INDEX CONCURRENTLY ix_parcels_owner_lower ON parcels (lower(owner_check));
```

The query must use exactly the same expression `lower(owner_check) = ...`.
Alternative: normalise data on write and search with `=`.

---

### Problem 5 - `count(*)` for "total pages"

Many paging APIs run `SELECT count(*) ...` on every request. Counting a big result set reads all matches.

**Reproduce**

```sql
EXPLAIN (ANALYZE, BUFFERS) SELECT count(*) FROM parcels;
EXPLAIN (ANALYZE, BUFFERS) SELECT count(*) FROM parcels WHERE district = 'District-7';
```

Seconds on 10M rows, and Postgres has no stored row count (MVCC).

**Solution 5A - do not count: fetch `limit + 1` to know "has next page"**

```sql
SELECT gid, parcelno FROM parcels WHERE gid > $1 ORDER BY gid LIMIT 101;
-- got 101 rows -> there is a next page; return only 100
```

**Solution 5B - capped count**

```sql
SELECT count(*) FROM (
    SELECT 1 FROM parcels WHERE district = 'District-7' LIMIT 1001
) t;   -- UI shows "1000+"
```

**Solution 5C - estimated count from the planner / statistics**

```sql
-- whole table
SELECT reltuples::bigint AS estimate FROM pg_class WHERE oid = 'parcels'::regclass;

-- filtered query: read the estimate from EXPLAIN
EXPLAIN (FORMAT JSON) SELECT 1 FROM parcels WHERE district = 'District-7';  -- "Plan Rows"
```

**Solution 5D (bonus) - cache exact count** in a summary table or materialized view refreshed on a schedule.

---

### Problem 6 - Everything is `text`: bigger keys, slower compare, locale collation

`gid`, `area`, `updated`, ... are `text`. Text keys are larger than integers, comparisons use the database
locale (`en_US.utf8` is much slower than `C`), and numeric/date meaning is lost.

**Reproduce**

```sql
SELECT pg_size_pretty(pg_relation_size('parcels_pkey')) AS pkey_size;
SHOW lc_collate;

EXPLAIN (ANALYZE, BUFFERS) SELECT gid FROM parcels ORDER BY gid LIMIT 100 OFFSET 2000000;
```

**Solution 6A - use proper types (new table with `bigint` key)**

```sql
CREATE TABLE parcels_typed AS
SELECT gid::bigint AS gid, parcelno, cadastremapno, owner_check, district,
       updated::timestamp AS updated
FROM parcels;
ALTER TABLE parcels_typed ADD PRIMARY KEY (gid);
CREATE INDEX ON parcels_typed (cadastremapno, gid);
VACUUM (ANALYZE) parcels_typed;

SELECT pg_size_pretty(pg_relation_size('parcels_typed_pkey')) AS bigint_pkey_size;
```

Compare index size and the same `ORDER BY gid ... OFFSET` timing. In production do this with a
migration: add a new column, back-fill in batches, switch the application, then drop the old column.

**Solution 6B - keep `text` but use `COLLATE "C"` on the indexed columns**

```sql
CREATE INDEX CONCURRENTLY ix_parcels_map_c ON parcels (cadastremapno COLLATE "C", gid COLLATE "C");

EXPLAIN (ANALYZE, BUFFERS)
SELECT gid FROM parcels WHERE cadastremapno = '5136-012-0345' COLLATE "C"
ORDER BY gid COLLATE "C" LIMIT 100;
```

Byte-wise comparison is faster and also makes `LIKE 'x%'` index-friendly. Trade-off: sort order is not
linguistic (fine for codes and numbers, not for names).

**Solution 6C (bonus) - generated column for a numeric view of a text column**

```sql
ALTER TABLE parcels ADD COLUMN area_rai numeric
GENERATED ALWAYS AS (split_part(area, '-', 1)::numeric) STORED;   -- rewrites the table, test on a copy
```

---

### Problem 7 - Stale statistics, table bloat, and no plan monitoring

After big loads or many updates, Postgres may choose a bad plan from old statistics, and dead tuples
make the table and indexes bigger than needed. Index-only scans stop working when the visibility map is old.

**Reproduce (simulate a bulk change)**

```sql
UPDATE parcels SET status = 'active' WHERE gid::bigint < 2000000;   -- 2M dead tuples

SELECT relname, n_live_tup, n_dead_tup, last_autovacuum, last_autoanalyze
FROM pg_stat_user_tables WHERE relname = 'parcels';

SELECT pg_size_pretty(pg_table_size('parcels'));   -- grew
```

Re-run the covering-index query from Problem 2: `Heap Fetches` is no longer 0.

**Solution 7A - VACUUM / ANALYZE and tune autovacuum per table**

```sql
VACUUM (ANALYZE, VERBOSE) parcels;

ALTER TABLE parcels SET (autovacuum_vacuum_scale_factor = 0.02,
                         autovacuum_analyze_scale_factor = 0.01);
```

Also run `ANALYZE` right after every bulk load. For heavy bloat use `pg_repack` (online) instead of `VACUUM FULL` (locks table).

**Solution 7B - find slow queries with `pg_stat_statements`, then tune from facts**

```sql
SELECT calls, round(mean_exec_time::numeric, 2) AS mean_ms, rows, left(query, 80) AS query
FROM pg_stat_statements
ORDER BY total_exec_time DESC LIMIT 10;
```

Also enable `log_min_duration_statement = 500` and `auto_explain` in a test environment.

**Solution 7C - adjust memory settings and use prepared statements**

```sql
SHOW shared_buffers; SHOW work_mem; SHOW effective_cache_size;
SET work_mem = '64MB';   -- per sort/hash node, per session; test before changing globally
SET effective_cache_size = '3GB';

PREPARE page(text, text) AS
SELECT gid, parcelno, cadastremapno, owner_check FROM parcels
WHERE cadastremapno = $1 AND gid > $2 ORDER BY gid LIMIT 100;
EXPLAIN (ANALYZE) EXECUTE page('5136-012-0345', '');
```

Rule of thumb: `shared_buffers` ~25% of RAM, `effective_cache_size` ~50-75% of RAM. Prepared statements (or a pool that
uses them) save parse and plan time on hot queries.

---

### Problem 8 (bonus) - `geom` stored as text: no spatial search

`geom` is a WKT string. A "parcels inside this map window" query would parse text for every row.

**Reproduce**

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT gid FROM parcels
WHERE geom LIKE 'POLYGON((100.50%' LIMIT 100;       -- meaningless, but shows the full scan
```

**Solution 8A - PostGIS `geometry` column + GiST index**

```sql
CREATE EXTENSION IF NOT EXISTS postgis;   -- needs the postgis image: postgis/postgis:17-3.5

ALTER TABLE parcels ADD COLUMN geom_g geometry(Polygon, 4326);
UPDATE parcels SET geom_g = ST_GeomFromText(geom, 4326) WHERE gid::bigint < 1000000;  -- batch it
CREATE INDEX ix_parcels_geom_g ON parcels USING gist (geom_g);

SELECT gid FROM parcels
WHERE geom_g && ST_MakeEnvelope(100.50, 13.75, 100.52, 13.76, 4326) LIMIT 100;
```

**Solution 8B - no extension: bounding-box columns with a B-tree / range index**

```sql
ALTER TABLE parcels ADD COLUMN min_x numeric, ADD COLUMN min_y numeric;
UPDATE parcels
SET min_x = substring(geom from 'POLYGON\(\(([0-9.]+) ')::numeric,
    min_y = substring(geom from 'POLYGON\(\([0-9.]+ ([0-9.]+),')::numeric
WHERE gid::bigint < 1000000;                      -- batch it
CREATE INDEX ix_parcels_bbox ON parcels (min_x, min_y);

SELECT gid FROM parcels WHERE min_x BETWEEN 100.50 AND 100.52 AND min_y BETWEEN 13.75 AND 13.76 LIMIT 100;
```

---

## Part 4 - Summary and cleanup

| # | Problem | Symptom in `EXPLAIN` | Solutions |
|---|---------|----------------------|-----------|
| 1 | Filter does not match leftmost index column | `Seq Scan`, many rows removed | new index `(cadastremapno, gid)`; redesign index; partial index |
| 2 | `SELECT *` on wide table | large `width`, many buffers | select needed columns; covering index; split heavy columns |
| 3 | No `ORDER BY` / deep `OFFSET` | time grows with offset | keyset paging; deferred join; deterministic index order |
| 4 | `LIKE`, `ILIKE`, `lower()` | `Seq Scan` | `text_pattern_ops`; trigram GIN; expression index |
| 5 | `count(*)` for total | slow aggregate | `limit + 1`; capped count; estimate; cached count |
| 6 | All columns `text` | big index, slow compare | proper types; `COLLATE "C"`; generated column |
| 7 | Stale stats, bloat, no monitoring | `Heap Fetches` high, bad estimates | VACUUM/ANALYZE + autovacuum; `pg_stat_statements`; memory + prepared statements |
| 8 | Spatial data as text | full scan | PostGIS + GiST; bounding-box columns |

Final check: the optimized paging query

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT gid, parcelno, cadastremapno, owner_check, district, area
FROM parcels
WHERE cadastremapno = '5136-012-0345' AND gid > ''
ORDER BY gid
LIMIT 100;
```

should show: `Index Only Scan`, `Heap Fetches: 0`, no `Sort`, and a few buffers.

Discussion questions:

1. Each index speeds up reads but slows down `INSERT/UPDATE`. Which of your indexes can you drop?
2. Which fix needs an application change (keyset paging, narrow columns), and which is database-only?
3. How would you keep these results stable as the table grows from 10M to 100M rows (partitioning, archiving)?

Cleanup:

```bash
docker rm -f pg-tuning
```
