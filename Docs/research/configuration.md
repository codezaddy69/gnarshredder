# Configuration Best Practices (C#/.NET)

**Sources**:
1. Microsoft Learn – *Configuration - .NET* (https://learn.microsoft.com/en-us/dotnet/core/extensions/configuration)
2. Microsoft Learn – *Configuration providers* – Environment Variables section (https://learn.microsoft.com/en-us/dotnet/core/extensions/configuration-providers#environment-variables)
3. Microsoft Learn – *Secret storage of app secrets* (https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets)

**Key take‑aways**
- Use `IConfigurationBuilder` with providers ordered by precedence (environment variables override JSON, which overrides defaults).
- Prefer **environment variables** or **User‑Secrets** for sensitive data (API keys).  `__` double‑underscore is the cross‑platform hierarchy delimiter.
- Bind configuration sections to POCOs via the *options pattern* for strong‑typed access.
- In console/WPF apps add the required NuGet packages (`Microsoft.Extensions.Configuration`, `Microsoft.Extensions.Configuration.Json`, `Microsoft.Extensions.Configuration.EnvironmentVariables`).
- For production, consider Azure Key Vault or other secret managers.
