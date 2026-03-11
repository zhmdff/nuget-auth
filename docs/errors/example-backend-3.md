# Zhmdff.Auth Implementation Errors & Difficulties (v3 - backendd)

This file tracks all issues encountered while implementing `Zhmdff.Auth` v3.1.2 into the `backendd` example project.

## Initial Observations
- Project started as a minimal Web API.
- `Zhmdff.Auth` v3.1.2 already added to `.csproj`.

---
## Errors & Difficulties

### 1. Missing `Microsoft.EntityFrameworkCore.Design` in Startup Project
- **Problem**: Even if the library (`Zhmdff.Auth`) references the `Design` package, the EF Core tools require it to be present in the **startup project** (`backendd`) to generate migrations.
- **Error**: `Your startup project 'backendd' doesn't reference Microsoft.EntityFrameworkCore.Design.`
- **Fix**: Manually add the package to the project: `dotnet add package Microsoft.EntityFrameworkCore.Design`.
- **Note for `usage.md`**: Ensure it's clear that this is a **mandatory** step for the entry-point project.
