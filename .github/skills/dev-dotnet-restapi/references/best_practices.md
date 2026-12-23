# Best practices

## Contents
1. REST design
2. Contract
3. .NET implementation
4. Pitfalls found in practice

## 1. REST design
| Case | Use |
| --- | --- |
| Read / create / replace / partial / remove | GET / POST / PUT / PATCH / DELETE |
| Created | 201 with `Location` |
| Malformed or invalid input | 400 with per-field errors |
| Not authenticated / not allowed | 401 / 403 |
| Missing, or another user's object | 404 |
| Conflicts with current state | 409 |
| Well formed but breaks a business rule | 422 |
| Too many requests | 429 with `Retry-After` |

- Plural nouns for resources. A state change with its own rules may be `POST /x/{id}/cancel`.
- Every list is paginated with a maximum page size and a stable order.
- Retryable creates that cost money or stock need an `Idempotency-Key`.
- Concurrent edits need `ETag` / `If-Match`.
- Within a version: don't remove or rename fields, or add required input.

## 2. Contract
- State each constraint in the schema so clients and fuzzers can see it.
- The server must accept everything the schema allows and reject everything it forbids.
- `date-time` requires an offset; say which range of years is supported.
- Document framework-produced statuses too (401, 413, 414, 415, 429).

## 3. .NET implementation
- Separate DTOs from entities. Binding a request to an entity lets clients set server fields.
- `async` all the way for I/O and pass `CancellationToken`.
- Inject `TimeProvider`; don't read `DateTime.Now` in rules.
- Make check-then-write atomic: database constraint or transaction. An in-process lock works only for one instance.
- `AddProblemDetails()` + `UseExceptionHandler()`; never return exception text.
- Secrets come from user-secrets or a vault, never from the repo.
- Log with structured properties; no tokens or personal data.
- Add health checks and request correlation for deployed services.

## 4. Pitfalls found in practice
| Symptom | Cause | Fix (already in the templates where noted) |
| --- | --- | --- |
| Malformed JSON returns 500 in Development | Bad-request exception reaches the exception handler | `RouteHandlerOptions.ThrowOnBadRequest = false` (template) |
| `"2030-01-15T09:00:00"` accepted as server local time | Default `DateTimeOffset` parsing | Offset-required converter (template) |
| `5.0` rejected for an integer field | JSON Schema allows it, serializer doesn't | Whole-number converter (template); extend for `long` if used |
| Year 0001 with a positive offset returns 400 | Below .NET's minimum date | Limit the year range in the spec's `pattern` and server |
| Offset `+14:02` returns 400 | .NET offsets stop at 14:00 | Say so in the spec |
| Rate limit or per-user rules make fuzzing mostly fail | Protections doing their job | Raise limits for the test run only; document 422/409 as valid answers |