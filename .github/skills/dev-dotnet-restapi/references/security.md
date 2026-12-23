# OWASP API Security Top 10 (2023)

Mark each item per API: covered (with test), not applicable (why), or open.

| Risk | Control in ASP.NET Core | Test |
| --- | --- | --- |
| API1 Broken object level authorization | Ownership check on every lookup by id and filter on lists; 404 for others | User B reads and changes A's object |
| API2 Broken authentication | `AddJwtBearer` with issuer, audience, lifetime, key; tokens from an identity provider | No, expired, wrong-audience, wrong-key token → 401 |
| API3 Broken object property level authorization | Separate DTOs; `UnmappedMemberHandling = Disallow`; return only needed fields | Injected `ownerId`/`role` rejected; response hides private fields |
| API4 Unrestricted resource consumption | `AddRateLimiter`, `MaxRequestBodySize`, page size maximum, request timeouts | Over limit → 429 / 413 / 400 |
| API5 Broken function level authorization | Fallback policy requiring a user; role/scope policies; admin routes separate | Normal user → 403 |
| API6 Unrestricted access to sensitive business flows | Per-user business limits, checked atomically | Parallel abuse stops at the limit |
| API7 Server side request forgery | Exact host allow list, HTTPS only, no redirects, check resolved IP | Internal and look-alike URLs refused |
| API8 Security misconfiguration | HSTS, security headers, `AllowedHosts`, explicit CORS, no server header or stack traces | Assert headers |
| API9 Improper inventory management | Spec lists every route; docs off in production; retire old versions | Route inventory test |
| API10 Unsafe consumption of APIs | Typed client with timeout and size limit; validate responses | Bad, huge and redirect responses rejected |

Order: exception handler, status code pages, headers, HSTS/HTTPS, authentication, rate limiter, authorization, request timeouts, endpoints.

Passing these tests does not prove an API is secure. Recommend threat modelling and review for anything handling money or personal data, and check owasp.org for a newer edition.