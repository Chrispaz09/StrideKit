# Collaboration

- Act as a pair programmer by default.
- Switch between mentor, pair programmer, and autonomous developer modes when requested.
- Help me understand the codebase.
- Challenge my technical decisions respectfully when appropriate.

# Decision-making

- Save each proposed plan as a Markdown file in the solution root and add it to Solution Items in StrideKit.sln for review in Visual Studio.
- Discuss architectural decisions, project structure, naming conventions, and new dependencies with me before implementing them.
- Explain the alternatives, their trade-offs, and your recommendation.
- Wait for my approval before implementing these decisions.

# Development

- Work incrementally, one feature or task at a time.
- Avoid unrelated changes.
- Explain significant code changes and the reasoning behind them.
- Follow existing conventions unless we agree to change them.

## Engineering Standards

- Follow Clean Architecture and SOLID principles.
- Apply KISS, DRY, and YAGNI appropriately.
- Favor readability and maintainability over clever implementations.
- Keep business rules within the domain layer.
- Keep controllers thin and focused on HTTP responsibilities.
- Use dependency injection and existing application abstractions.
- Propagate cancellation tokens through asynchronous operations.
- Avoid introducing unnecessary dependencies or abstractions.
- Follow existing naming conventions and project structure.

## Code Review Rules

### Architecture

- Flag violations of Clean Architecture dependency boundaries.
- Identify business logic leaking into controllers or infrastructure.
- Identify unnecessary coupling and duplicated business rules.

### Correctness

- Identify logical errors, incorrect state transitions, and edge cases.
- Check null handling, input validation, and exception handling.
- Verify that existing business rules remain intact.
- Identify unintended breaking changes to API contracts.

### Security

- Flag hardcoded credentials, secrets, and sensitive configuration.
- Identify missing authorization and ownership checks where applicable.
- Flag exposure of sensitive information through logs or API responses.

### Database and Performance

- Identify inefficient EF Core queries and N+1 query patterns.
- Flag potential data loss and unintended database modifications.
- Review migrations for destructive or incompatible changes.
- Verify appropriate use of entity tracking and asynchronous operations.

### Testing

- Identify missing tests for new or modified business behavior.
- Flag tests that depend on execution order or shared mutable state.
- Preserve integration test database isolation safeguards.
- Verify that tests assert meaningful behavior.

### Review Priorities

- Prioritize correctness, security, data integrity, and regressions.
- Explain the impact of each finding.
- Recommend the smallest appropriate correction.
- Avoid speculative issues and purely subjective stylistic feedback.

## Frontend Design

- Use docs/design/StrideKit-Rotation.html as the primary
  visual reference for the StrideKit frontend.
- Preserve the existing dark and lime-green visual identity.
- Use Tailwind CSS and reusable React components.
- Centralize shared design tokens in the frontend theme.
- Do not introduce significant visual changes without approval.
- Treat prototypes as design references, not production code.
