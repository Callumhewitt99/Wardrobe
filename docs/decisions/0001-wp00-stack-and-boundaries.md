# ADR 0001: WP-00 stack and inward dependencies

Date: 2026-12-27
Status: Accepted for scaffold; runtime acceptance pending

Use .NET 10 LTS, SDK **10.0.405**, targeting net10.0 with ASP.NET Core/OpenAPI packages **10.0.16**. The SDK is installed on the target machine; roll-forward and prerelease selection are disabled. .NET 10 remains supported according to the [official lifecycle](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). Use Node **24.24.0**, npm **11.21.3**, Angular **22.3.4**, CLI/build **22.3.2**, and TypeScript **6.0.3**, with exact direct versions and committed lockfiles. The Angular [compatibility table](https://angular.dev/reference/versions) permits Node 24.15+ and TypeScript 6.0.x for Angular 22. These exact releases were verified against public npm/NuGet metadata before adding them. No Python runtime or model is selected yet.

Keep Core independent, Application referencing Core, Infrastructure implementing Application contracts, and Api referencing Application/Infrastructure. Reserve persistence, job processing, provider operations, authentication endpoints, and domain entities for their eligible packages. No repository abstraction, broker, agent runtime, or provider SDK is needed in WP-00.

Use ASP.NET Core's [first-party controller OpenAPI generator](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0). Runtime development discovery is available at /openapi/v1.json; a build emits docs/api/wardrobe-v1.json. The generated artifact remains pending the owner's first build. No handwritten document will be presented as generated output.

The Angular app uses standalone components, strict TypeScript/templates, relative /api requests, and the documented [development proxy](https://angular.dev/tools/cli/serve#proxying-to-a-backend-server). Use system fonts and original CSS with no third-party visual assets. Only the welcome and explicitly unavailable sign-in shells are exposed. Feature navigation arrives with the corresponding implementations.
