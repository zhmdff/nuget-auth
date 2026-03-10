# Example Backend Implementation Errors & Difficulties (v2)

## 1. Package Compatibility (RESOLVED)
- **Problem**: Earlier library versions required `>= 8.0.12` for EF Core, causing conflicts in some projects.
- **Fix**: Library dependencies have been lowered to `8.0.0`. It now works seamlessly with any .NET 8 patch version.

## 2. Transitive Dependencies (RESOLVED)
- **Problem**: Sub-projects (Core, Infrastructure) were hidden from consumers during local development due to `PrivateAssets="all"`.
- **Fix**: Restricted visibility has been removed. Referencing `Zhmdff.Auth.csproj` as a project reference now correctly propagates all necessary types (like `AuthDbContext`) to the consumer automatically.
