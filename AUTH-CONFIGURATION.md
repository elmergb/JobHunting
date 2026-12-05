# Authentication configuration

The API reads `Jwt:Secret` from .NET configuration. The tracked `JobHunting/appsettings.json` no longer contains a signing key. The previous local key was moved to .NET User Secrets for the `JobHunting` project, but it must be rotated because it was previously committed to Git.

## Rotate the development key

From the repository root in PowerShell:

```powershell
$newJwtKey = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(64))
dotnet user-secrets set 'Jwt:Secret' $newJwtKey --project .\JobHunting\JobHunting.csproj
Remove-Variable newJwtKey
```

Restart the API after rotation. Existing access JWTs will fail signature validation, but existing refresh sessions can still issue new access JWTs. To force every user to sign in again, revoke all existing sessions in the database through an approved operational procedure. Do not put the new value in Git, logs, chat, or command examples.

For deployment, set `Jwt__Secret` using the host's secret manager or environment configuration. Use a unique random key per environment and keep `Jwt:Issuer` and `Jwt:Audience` configured. The application rejects missing or short signing keys at startup.

## Database integration test

The SQL Server integration test creates and deletes a uniquely named database. Set `JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE` to an accessible SQL Server connection string containing the literal `Database={database}` placeholder, then run:

```powershell
dotnet test .\JobHunting.Tests\JobHunting.Tests.csproj --filter FullyQualifiedName~RefreshSessionStoreDatabaseTests
```

The integration test does not connect to the application database. Without the connection template, the test method returns without running database assertions.
