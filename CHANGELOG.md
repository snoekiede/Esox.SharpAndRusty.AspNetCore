# Changelog

Notable changes to this project are documented here. Changes under **Unreleased** have not been identified as a published release.

## Unreleased

### Changed

- **Breaking:** The parameterless Minimal API `Result<T, Error>.ToCreatedResult()` now returns 201 Created instead of 200 OK on success, without a Location header.
- Added a location-selector overload for Minimal API `Result<T, Error>.ToCreatedResult()`.
- **Breaking:** Minimal API `Result<T, E>.ToNoContentResult()` is now limited to `Result<Unit, E>` so it cannot discard a success value.
- Problem Details responses now use `about:blank` rather than incorrect RFC section links, and no longer include error metadata in the detail. The middleware explicitly includes the request trace ID and path, and includes stack traces only when configured.
- The ASP.NET Core option converter now writes a null option reference as JSON null. Documented the choice between unwrapped API JSON and core tagged union JSON.
- Minimal API result conversions now handle null error payloads with a generic problem detail. MVC and Minimal API error-mapped overloads use HTTP 500 when no error kind is available.

## Version 1.3.1

### Added

- Added .NET 11 as a target for the library and test project while retaining .NET 8, 9, and 10 support.
- Added Minimal API `IResult` conversions for `Result<T, E>` and `ExtendedResult<T, E>`, including OK, created, accepted, no-content, problem, and custom-handler responses where supported.
- Added `Error.ToResultProblemDetails()` for Minimal API problem responses with status codes mapped from `ErrorKind`.
- Added tests for `ExtendedResult` Minimal API conversions and included .NET 11 in the test matrix.

### Changed

- Placed the Minimal API result extensions in `Esox.SharpAndRusty.AspNetCore.MinimalApi` to distinguish them from MVC `IActionResult` extensions.
- Updated CI to use the .NET 11 SDK.

### Notes

- The parameterless Minimal API `ToResult()` returns a 400 problem response for failures, including `Error` values. Specialized created, accepted, and no-content overloads map `ErrorKind` to HTTP status codes.
- In this release, the parameterless Minimal API `Result<T, Error>.ToCreatedResult()` returns 200 OK on success; this is changed under Unreleased.
