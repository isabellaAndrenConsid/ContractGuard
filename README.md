# ContractGuard

ContractGuard is a browser-based tool for developers and testers who work with REST APIs. Upload different versions of an OpenAPI specification and see which changes could break the systems that depend on it.

Contracts are saved only in your browser's localStorage and are never sent to a server.

## Run locally

You need the .NET 10 SDK.

```bash
dotnet run --project src/ContractGuard.Web
```

Then open <http://localhost:5176>.

Run the tests with `dotnet test`.

## Try it

1. Create a contract.
2. Upload `samples/original-api.json`, then `samples/updated-api.json`.
3. Select **Compare**.

## What is compared

ContractGuard supports OpenAPI 3.x in JSON and YAML. It is not a complete compatibility analysis. Changes are judged from the perspective of existing API consumers.

| Change | In a request | In a response |
|---|---|---|
| Type changed | Breaking | Breaking |
| Enum value removed | Breaking | Breaking |
| Required property added | Breaking | Potentially breaking |
| Optional property added | Non-breaking | Non-breaking |
| Property removed | Potentially breaking | Breaking |
| Optional property becomes required | Breaking | Potentially breaking |

- A removed endpoint is breaking, and an added endpoint is non-breaking.
- Parameters and whole request bodies follow the request rules.

**Reported as potentially breaking for manual review:** added enum values, formats, limits, pattern properties, nullability, combined schemas (`allOf`, `oneOf`, `anyOf`), request data that becomes optional, response properties that become required or optional, added or removed responses and content types, and references to other files.

**Not checked:** security, servers, headers, callbacks, webhooks, default values, parameter formatting, read-only and write-only markers, discriminators, descriptions, examples, and less common schema keywords such as `not`, `if` and `contains`.

**Good to know**
- A renamed path parameter is shown as one removed and one added endpoint.
- If a request or response uses the same schema several times, its changes are listed once.
- References to other files are never downloaded.
