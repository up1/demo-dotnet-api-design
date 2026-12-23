---
name: dev-dotnet-restapi
description: Develop REST APIs with .NET C# from user's requirements and unit, integration and contract tests
---

## REST API with .NET
 
Turn an API spec and requirements into working, tested ASP.NET Core code. The spec is the contract: change it first, then the code.

## Inputs
| Input | Typical form | If missing |
| --- | --- | --- |
| Requirements | User flows, business rules, API spec, acceptance criteria, edge cases | Derive rules from the spec, list them as assumptions, ask to confirm |
 
If both are missing, ask what the API should do. If an existing codebase is given, follow its structure, framework version, test library and error format. The layout here is for new projects; don't restructure someone's repo unasked.

## Workflow
1. Read and trace
Read both inputs fully. Build a traceability table: each requirement or rule → operation → status code and error code → test. It exposes rules no endpoint covers and endpoints no requirement asks for.
 
2. Reconcile
Look for conflicts and gaps: spec and requirement disagree, a rule has no error response, unbounded lists, unclear ownership ("who may cancel?"), time zones, concurrency. Ask about the ones that would change behaviour or data. For minor ones choose the safer option and record it. Never silently pick a side between spec and requirement.

3. Implement and test
- Implement the API endpoints according to the reconciled requirements and spec, MUST follow from project structure, `references/best_practices.md` and OWASP TOP 10 API 2023 `references/security.md`.
- Write unit tests for individual components.
- Write integration tests to ensure components work together.
- Write contract tests to validate the API against the spec.
- Run all tests and fix any issues until all tests pass successfully.

4. Review and iterate
- Review the implemented API and tests to ensure they meet the requirements and spec.
- Write steps to run and testing with curl in file `README.md`.

## Technical Stack
- .NET 8+
- ASP.NET Core
- xUnit for testing
- Database with PostgreSQL (using Entity Framework Core) and use connection pooling
- AutoMapper for object mapping
- Swagger for HTML API documentation
- Validation with FluentValidation
- JWT for authentication and authorization (using bearer tokens and stateless tokens)
- FluentAssertions for assertions
- Moq for mocking dependencies

## Project Structure with feature-based organization

Organize your project by features rather than layers. Each feature folder contains its controllers, services, models, and tests. This keeps related code together and makes it easier to navigate and maintain.

Example structure:

```
<ProjectName>/
├── <ProjectName>.slnx
├── src/<ProjectName>.Api/
│   ├── Program.cs               # wiring only: services, middleware, route groups
│   ├── Startup.cs               # optional, for configuring services and middleware
│   ├── Features/               # one folder per feature, containing controllers, services, models, etc.
│   │   └── <FeatureName>/
│   │       ├── Controllers/
│   │       ├── Services/
│   │       ├── Repositories/
│   │       ├── Models/
│   │       └── Validators/
│   └── Shared/                 # shared components across features, e.g., base classes, utilities
│       ├── Controllers/
│       ├── Services/
│       └── Models/
├── tests/<ProjectName>.Api.Tests/
│   ├── Unit/                    # domain rules, no HTTP
│   ├── Integration/             # through HTTP with WebApplicationFactory
│   └── Security/    # security-related tests, e.g., authentication, authorization
└── docker/
    ├── Dockerfile
    └── docker-compose.yml (services: api, db)
```

## Command line to run the API and tests
- Format code: `dotnet format`
- Linters: `dotnet format --verify-no-changes`
- Build the API: `dotnet build src/<ProjectName>.Api/<ProjectName>.Api.csproj`
- Run the API: `dotnet run --project src/<ProjectName>.Api/<ProjectName>.Api.csproj`
- Run unit tests: `dotnet test tests/<ProjectName>.Api.Tests/Unit`
- Run integration tests: `dotnet test tests/<ProjectName>.Api.Tests/Integration`
- Run security tests: `dotnet test tests/<ProjectName>.Api.Tests/Security`

