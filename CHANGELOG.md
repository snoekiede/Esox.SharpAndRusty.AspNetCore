# Changelog

Notable changes to this project are documented here. Changes under **Unreleased** have not been identified as a published release.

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
- The parameterless Minimal API `Result<T, Error>.ToCreatedResult()` currently returns 200 OK on success. Use its location-taking overload for a 201 Created response.
