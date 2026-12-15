# ContractGuard

## Project

ContractGuard is a browser-based tool for managing OpenAPI contracts and detecting potentially breaking changes between versions.

Users can create contracts, upload different versions of OpenAPI specifications and compare any two versions in a readable report.

**Problem it solves:** When an API changes, it's easy to accidentally break the systems that depend on it. Examples include removing an endpoint, changing a property's data type or introducing new required fields. ContractGuard helps developers identify these changes before they cause integration problems.

**Target users:** Developers and testers who build, maintain or consume REST APIs.

**Goal:** Build a lightweight, practical developer tool that makes API contract comparison accessible through a simple visual interface.

**Scope:** Keep the project small and focused. One fully working, polished core feature is more valuable than several unfinished features.

## MVP functionality

Build in this order. Each step should work before moving on to the next.

### 1. Contract management

- Create a contract with a name and optional description.
- Upload an OpenAPI specification (JSON/YAML) as a version of that contract.
- Save contracts and versions in browser localStorage.
- Display all saved contracts and their versions.
- Allow users to delete contracts and versions.

### 2. Version comparison

- Select two versions of the same contract.
- Compare their OpenAPI specifications.
- Identify and classify changes into three categories:
  - Breaking
  - Potentially breaking
  - Non-breaking
- Display a readable report showing the affected endpoint, HTTP method, property or schema and a short explanation of each change.

### 3. Example payload generation (only if time remains)

- Allow users to select an endpoint.
- Generate an example JSON request body based on its schema.
- Allow users to copy the generated payload.

Do not sacrifice the core comparison functionality to implement this feature.

## Comparison rules

Implement the comparison logic in `ContractGuard.Core`, using Microsoft.OpenApi to parse and work with OpenAPI specifications.

Initial comparison rules:

| Change | Classification |
|---|---|
| Endpoint (path + HTTP method) removed | Breaking |
| Property or parameter type changed | Breaking |
| Enum value removed | Breaking |
| Required property added to a request | Breaking |
| Required property added to a response | Potentially breaking |
| Optional property added to a response | Non-breaking |
| Optional property added to a request | Non-breaking |
| Endpoint added | Non-breaking |
| Property removed from a response | Breaking |
| Property removed from a request | Potentially breaking |
| Required parameter added | Breaking |
| Optional request property or parameter becomes required | Breaking |

Parameters and whole request bodies follow the request rules.

### Comparison limitations

- Evaluate compatibility from the perspective of existing API consumers.
- Evaluate request and response schemas separately, as changes can have different compatibility implications.
- When compatibility is ambiguous, classify the change as potentially breaking rather than making an unsupported assumption.
- Do not claim complete OpenAPI compatibility analysis.
- Clearly document which types of changes are supported.
- Focus on the comparison rules listed above rather than attempting to support every possible OpenAPI feature.

Each comparison result should include:
- Classification.
- Location (path, HTTP method, property or schema).
- A short plain-language explanation.

## Tech stack

- **Blazor WebAssembly (.NET 10 LTS):** The entire application runs in the browser. Chosen to leverage existing C#/.NET experience and avoid the need for a backend.
- **Microsoft.OpenApi:** Used for parsing and working with OpenAPI specifications.
- **Microsoft.OpenApi.YamlReader:** Adds YAML support to Microsoft.OpenApi, which reads JSON by itself.
- **Browser localStorage:** Stores contracts and versions locally without requiring a database or server.
  - All saved contracts are stored locally in the user's browser.
  - Contract data is not transmitted to an external server.
  - Handle localStorage limitations and storage errors gracefully.
- **GitHub Pages:** Free static hosting, deployed using GitHub Actions.
- **Plain CSS:** Keep the interface lightweight without a UI component library.

Do not write a custom OpenAPI parser. Reuse established libraries wherever possible.

## Architecture principles

- All comparison logic and business rules must live in `ContractGuard.Core`.
- `ContractGuard.Core` must not reference Blazor, localStorage or UI-related code.
- Blazor components should only handle user input and presentation. Keep business logic out of `.razor` files.
- All reading and writing of saved contracts must go through a single service called `ContractStore`.
- Components must never access localStorage directly.
- Keep responsibilities clearly separated.
- Functions and methods should do one thing.
- Prefer simple, readable code over unnecessary abstractions and design patterns.
- Avoid global variables and unnecessary global state.
- Handle invalid files and parsing errors gracefully. Show clear error messages instead of crashing.
- Write automated tests for the comparison logic.
- Each implemented comparison rule should have corresponding test cases using example OpenAPI specifications.

Use the simplest architecture that supports the current functionality. Do not introduce abstractions unless they provide a clear benefit.

## Rules for Claude (do NOT)

- Do not change the technology stack without asking.
- Do not add a backend, database or authentication.
- Do not add NuGet packages without explaining why they are needed and asking first.
- Do not build anything listed under Out of scope.
- Do not put business logic in Blazor components.
- Do not access localStorage outside `ContractStore`.
- Do not write a custom OpenAPI parser.
- Do not introduce unnecessary design patterns or abstractions.
- Do not refactor or remove working functionality without explaining why first.
- Do not remove or weaken tests to make them pass. Fix the underlying problem instead.
- Do not silently classify unsupported changes as non-breaking.
- Do not expand the project beyond its agreed scope without approval.

## Out of scope

- User accounts, login and authentication.
- Backend server or database.
- Synchronization of contracts between devices.
- Full API documentation rendering.
- Invalid or negative test payload generation.
- Swagger 2.0 support (OpenAPI 3.x only).
- A GitHub Action or CLI for validating contracts in other projects' CI pipelines.
- AI-powered analysis.
- Advanced API testing functionality.

## Project structure

```text
/
├── CLAUDE.md
├── README.md
├── src/
│   ├── ContractGuard.Core/
│   │   ├── Models/
│   │   └── Comparison/
│   │
│   └── ContractGuard.Web/
│       ├── Components/
│       ├── Services/
│       │   └── ContractStore.cs
│       └── wwwroot/
│
├── tests/
│   └── ContractGuard.Core.Tests/
│
├── samples/
│   ├── original-api.json
│   ├── updated-api.json
│   └── additional test specifications
│
└── .github/
    └── workflows/
        └── deploy.yml
```

Keep the structure lightweight. Only create folders when they are needed.

## Way of working

- Work in small, incremental steps.
- Get the application building and running before implementing features.
- Do not set up or run GitHub Pages deployment until the user explicitly asks for it.
- Implement and test the core comparison functionality before adding optional features.
- After each implementation step, verify that the application builds and existing tests pass.
- Use the specifications in `samples/` to verify comparison behaviour.
- Summarize what was changed and any remaining issues after each step.
- Ask before making architectural or scope changes.

## Commands

Run locally:

```bash
dotnet run --project src/ContractGuard.Web
```

Build:

```bash
dotnet build
```

Test:

```bash
dotnet test
```