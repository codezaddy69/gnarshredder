# Storing Secrets in .NET Applications

**Sources**:
1. Microsoft Docs – *Safe storage of app secrets in development* (https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets)
2. Microsoft Docs – *User Secrets* (https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets#user-secrets)
3. Microsoft Docs – *Configuration providers – Environment variables* (https://learn.microsoft.com/en-us/dotnet/core/extensions/configuration-providers#environment-variables)

**Take‑aways**
- **Never** hard‑code API keys in source. Use `dotnet user-secrets` (development) or environment variables (deployment).
- User‑Secrets are stored in `%APPDATA%\Microsoft\UserSecrets\<guid>\secrets.json` on Windows – never checked into source control.
- Environment variables are read by the `EnvironmentVariablesConfigurationProvider`; they override other providers.
- When using `:` in keys, replace with `__` for cross‑platform compatibility.
- In production, inject secrets via CI/CD pipelines or secret managers (Azure Key Vault, AWS Secrets Manager, etc.).
