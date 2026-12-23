# Testing

| Layer | Question | Tool |
| --- | --- | --- |
| Unit | Are the rules right? | xUnit, fake `TimeProvider` |
| Integration | Does HTTP behave as specified? | `WebApplicationFactory<Program>` |
| Contract | Does the running API match the spec? | Schemathesis, plus the route inventory test |
| Security | Can an attacker do it? | Integration tests as a second user, no token, low role |

## What to cover per operation
- Success: status, body, headers (`Location`)
- Each documented error, asserting status **and** `code`
- Each business rule at both sides of its boundary
- Invalid input: missing, too long, wrong type, unknown field, malformed JSON, wrong content type
- Concurrency where a rule spans records: fire parallel requests and count successes
- Authorization: anonymous, wrong user, missing scope or role

## Keeping tests reliable
- Dates relative to the injected clock or today; a hard-coded future date eventually fails a "max days ahead" rule.
- One `WebApplicationFactory` per test class instance keeps in-memory state isolated. With a database, reset it between tests and test against the real engine (Testcontainers), not the EF in-memory provider.
- Test authentication with real signed tokens and a throwaway key supplied through configuration, so the app's own validation runs. Don't add a test-only bypass to production code.
- `WebApplicationFactory` does not use Kestrel, so check Kestrel limits (body size, headers) against a running server.
- Content files of the API are not reliably copied to the test output; find the spec by walking up to `api/openapi.yaml`.

## Contract tests
```bash
schemathesis run api/openapi.yaml --url http://127.0.0.1:5080 -H "Authorization: Bearer $TOKEN"
```
`schemathesis.toml` in the template lists 409 and 422 as acceptable answers to schema-valid requests. Fuzzing is random: one green run is weak evidence, so repeat it after risky changes. Read its warnings; "mostly rejected" means the core logic was not reached.