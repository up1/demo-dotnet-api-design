// k6 load test: POST /api/parcels/search
//
// Default profile: 500,000 requests in 1 minute (~8,333 req/s), open model
// (constant-arrival-rate), so the request rate does not slow down when the API does.
//
// Env vars (all optional except JWT_SIGNING_KEY):
//   BASE_URL        http://api:8080
//   JWT_SIGNING_KEY signing key of the API (>= 32 bytes)
//   TOTAL_REQUESTS  500000   requests sent in DURATION
//   DURATION        1m
//   USERS           5000     distinct JWT subjects (the API rate-limits per "sub")
//   PRE_VUS         2000     pre-allocated VUs
//   MAX_VUS         10000    upper bound of VUs
//   P95_MS          500      threshold for p(95) latency
import http from 'k6/http';
import { check } from 'k6';
import { Counter, Rate } from 'k6/metrics';
import crypto from 'k6/crypto';
import encoding from 'k6/encoding';

const BASE_URL = __ENV.BASE_URL || 'http://api:8080';
const SIGNING_KEY = __ENV.JWT_SIGNING_KEY;
const TOTAL = parseInt(__ENV.TOTAL_REQUESTS || '500000', 10);
const DURATION = __ENV.DURATION || '1m';
const USERS = parseInt(__ENV.USERS || '5000', 10);
const P95_MS = parseInt(__ENV.P95_MS || '500', 10);

const rateLimited = new Counter('rate_limited_429');
const businessOk = new Rate('search_ok');

export const options = {
  scenarios: {
    search_parcels: {
      executor: 'constant-arrival-rate',
      rate: TOTAL,
      timeUnit: DURATION,
      duration: DURATION,
      preAllocatedVUs: parseInt(__ENV.PRE_VUS || '2000', 10),
      maxVUs: parseInt(__ENV.MAX_VUS || '10000', 10),
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: [`p(95)<${P95_MS}`],
    search_ok: ['rate>0.99'],
    dropped_iterations: [`count<${Math.max(1, TOTAL * 0.001)}`], // load generator kept up (<0.1% dropped)
  },
  summaryTrendStats: ['avg', 'min', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
};

// Seed data of docker/initdb/02-sample-data.sql plus a no-match case.
const SEARCHES = [
  { parcel_no: '1001', cadastremap_no: '5136-I-1234' },
  { parcel_no: '1002', cadastremap_no: '5136-I-1234' },
  { parcel_no: '9999', cadastremap_no: 'NOT-FOUND' },
];
const FIELDS = ['cadastremapno', 'ownername', 'location', 'parcel_info'];

function b64url(input) {
  return encoding.b64encode(input, 'rawurl');
}

function makeToken(sub) {
  const now = Math.floor(Date.now() / 1000);
  const header = b64url(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const payload = b64url(JSON.stringify({
    sub,
    iss: 'parcels-auth',
    aud: 'parcels-api',
    nbf: now - 10,
    exp: now + 3600,
  }));
  const signature = crypto.hmac('sha256', SIGNING_KEY, `${header}.${payload}`, 'base64rawurl');
  return `${header}.${payload}.${signature}`;
}

export function setup() {
  if (!SIGNING_KEY) {
    throw new Error('JWT_SIGNING_KEY is required');
  }
  const tokens = [];
  for (let i = 0; i < USERS; i++) {
    tokens.push(makeToken(`load-user-${i}`));
  }
  const health = http.get(`${BASE_URL}/health`, { headers: { Host: 'localhost' } });
  if (health.status !== 200) {
    throw new Error(`API not healthy at ${BASE_URL}: status ${health.status}`);
  }
  return { tokens };
}

export default function (data) {
  const token = data.tokens[Math.floor(Math.random() * data.tokens.length)];
  const body = JSON.stringify({
    page: 1,
    pageSize: 20,
    queryParams: SEARCHES[Math.floor(Math.random() * SEARCHES.length)],
    fields_to_return: FIELDS,
  });

  const res = http.post(`${BASE_URL}/api/parcels/search`, body, {
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${token}`,
      Host: 'localhost', // API AllowedHosts is "localhost;127.0.0.1"
    },
    tags: { name: 'POST /api/parcels/search' },
  });

  if (res.status === 429) {
    rateLimited.add(1);
  }
  const ok = check(res, {
    'status is 200': (r) => r.status === 200,
    'has items array': (r) => r.status === 200 && Array.isArray(r.json('items')),
  });
  businessOk.add(ok);
}

export function handleSummary(data) {
  return {
    stdout: textSummary(data),
    '/results/summary.json': JSON.stringify(data, null, 2),
  };
}

function textSummary(data) {
  const m = data.metrics;
  const v = (name, key) => (m[name] && m[name].values[key] !== undefined ? m[name].values[key] : NaN);
  const f = (n) => (Number.isFinite(n) ? n.toFixed(2) : 'n/a');
  return [
    '',
    '=== Search parcels load test ===',
    `requests         : ${v('http_reqs', 'count')} (${f(v('http_reqs', 'rate'))} req/s)`,
    `dropped iters    : ${v('dropped_iterations', 'count') || 0}`,
    `failed           : ${f(v('http_req_failed', 'rate') * 100)} %`,
    `HTTP 429         : ${v('rate_limited_429', 'count') || 0}`,
    `latency avg/p95/p99/max (ms): ${f(v('http_req_duration', 'avg'))} / ${f(v('http_req_duration', 'p(95)'))} / ${f(v('http_req_duration', 'p(99)'))} / ${f(v('http_req_duration', 'max'))}`,
    `max VUs          : ${v('vus_max', 'max')}`,
    '',
  ].join('\n');
}
