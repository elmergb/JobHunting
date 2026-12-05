# JWT Token Rotation Guide

This guide describes the code currently in this repository. It distinguishes what the code is designed to do from what has been verified against a running database.

## 1. Overview
I want you to create a Markdown documentation file (`JWT-TOKEN-ROTATION-GUIDE.md`) explaining the JWT Token Rotation implementation in this project.

My goal is not just to understand how it works, but also to learn the C# concepts, syntax, and architectural decisions used in the actual implementation.

**Please follow these guidelines:**

1. **Explain the overall flow**
   - Explain how JWT authentication and token rotation work.
   - Walk me through the complete process, from login, token generation, refresh token validation, token rotation, up to logout or token expiration.
   - Explain how the different components communicate with each other.

2. **Explain the actual code**
   - Walk through the important classes, methods, and files involved.
   - Explain what each method does and why it is needed.
   - Don't just describe what the code does. Explain why it was implemented that way.

3. **Explain unfamiliar C# syntax and concepts**
   - Explain unfamiliar declarations, keywords, interfaces, properties, and dependency injections.
   - For example:
     - `private readonly IWebHostEnvironment _environment;`
     - What does `private` mean?
     - What does `readonly` mean?
     - What is `IWebHostEnvironment`?
     - What is `_environment` used for?
   - Explain similar unfamiliar code found in the implementation.
   - Include simple examples when necessary.

4. **Explain the Repository Layer**
   - Explain why the Repository Layer exists.
   - Explain its responsibility in this implementation.
   - Walk me through the repository interfaces and their implementations.
   - Explain why specific methods were created and what data they retrieve, save, update, or delete.
   - Explain how the repository communicates with the service/application layer and database.
   - Explain why we use a repository instead of directly accessing DbContext everywhere.

5. **Explain architectural decisions**
   - Explain why the implementation uses specific design patterns, interfaces, abstractions, and dependencies.
   - Explain how the implementation fits into the existing project architecture.
   - Mention alternatives when useful, and explain why the current approach was chosen.

**Important instructions:**
- Base everything on the actual source code. Do not invent classes, methods, or implementations.
- Use actual file names, class names, and method names from the project.
- Don't skip unfamiliar syntax just because it looks basic.
- Use beginner-friendly but technically accurate explanations.
- Use practical examples and simple analogies when they help.
- Explain the purpose of the code, not just translate the syntax.
- Avoid overly generic explanations.
- If something is unclear or missing in the implementation, identify it instead of making assumptions.

**Documentation structure:**
1. Overview
2. JWT Authentication and Token Rotation Flow
3. Project Structure and Important Files
4. Step-by-Step Code Explanation
5. C# Syntax and Concepts Used
6. Repository Layer Explained
7. Service/Application Layer Explained
8. Database Interaction
9. Architectural Decisions and Design Patterns
10. Security Considerations
11. Summary: What I Should Understand After Reading This

Create the actual `.md` file in the project. Do not modify the existing implementation. Your task is documentation and teaching only.
Job Hunt uses two credentials after login:

| Credential | Purpose | Where it goes | Typical lifetime in current configuration |
| --- | --- | --- | --- |
| Access token | Proves the user and session for protected API calls | `Authorization: Bearer <token>`; the frontend currently keeps it in `localStorage` | 60 minutes |
| Refresh token | Obtains a new access token without asking for a password again | Browser cookie named `jobhunt_refresh`, marked `HttpOnly`; only its SHA-256 hash is stored in SQL Server | Up to 7 days per token |

A login creates an `AuthSession`. Its absolute expiry is 30 days in the current `Jwt` settings. Refreshing replaces the refresh token, but **does not extend that absolute session expiry**. Each login creates a separate session, so one user can have sessions on multiple devices.

Think of the access token as a short-lived entry pass and the refresh token as a single-use pass-renewal ticket. The database remembers the ticket's fingerprint (hash), not the ticket itself. After renewal, the old ticket is marked consumed; presenting it again revokes that session.

## 2. JWT Authentication and Token Rotation Flow

```text
Browser                 AuthController / AuthService          RefreshSessionStore / SQL
   | POST /api/auth/login (email, password)                         |
   |-------------------------->| verify user/password              |
   |                           | create session + token hash ----->|
   |<-- access token in JSON; refresh token in HttpOnly cookie -----|
   | GET protected API with Bearer access token                      |
   |-------------------------->| JWT signature/expiry + sid check->|
   |<-- response ----------------------------------------------------|
   | access token expires / page reloads                             |
   | POST /api/auth/refresh with cookie                              |
   |-------------------------->| hash cookie token; rotate ------->|
   |<-- new access token + replacement refresh cookie --------------|
   | POST /api/auth/logout with cookie                               |
   |-------------------------->| revoke this session ------------->|
```

1. `POST /api/auth/login` receives `LoginRequest(Email, Password)`. `AuthService.LoginAsync` finds the user through `IUserRepository`, checks `IsActive`, and verifies the password hash with `IPasswordHasher<User>`.
2. The service generates 64 cryptographically random bytes, Base64-encodes them as the refresh token, and computes its SHA-256 hash. `IRefreshSessionStore.CreateAsync` persists a new session and the hash. Each login gets a new session ID.
3. `GenerateAccessToken` signs a JWT containing user claims and a `sid` (session ID) claim. `AuthController.Login` sends the `LoginResponse` JSON and sets the refresh token as an `HttpOnly` cookie. The raw refresh token is **not** in the JSON response or database.
4. For an `[Authorize]` request, JWT Bearer middleware checks the signature, issuer, audience, and expiry. Its `OnTokenValidated` callback reads `sid` and asks `IRefreshSessionStore.IsActiveAsync` whether that session exists, has not been revoked, and has not reached its absolute expiry. Thus revocation affects an already-issued access token.
5. `POST /api/auth/refresh` has no `[Authorize]` attribute, so an expired access token does not prevent renewal. The controller reads the cookie and calls `AuthService.RefreshAsync`. The service hashes it, asks the store to rotate it, loads the associated active user, creates a new JWT, and sets the new refresh cookie.
6. The store marks the old token consumed and inserts a successor inside a database transaction. A conditional update (`ConsumedAt == null`) lets only one request claim the old token. If a consumed token appears again, the store revokes its session and its tokens. An invalid, expired, or revoked token is rejected.
7. `POST /api/auth/logout` uses the cookie to find and revoke the current session, then deletes the cookie. A different device's session is not selected by that cookie.
8. If the refresh token or absolute session has expired, refresh fails and the user must sign in again. Refresh can extend the current token's rolling expiry only up to the session's fixed `ExpiresAt`.

The frontend participates in this flow: `frontend/src/lib/axios.ts` sends cookies with requests, shares one in-flight refresh attempt, retries a 401 once with the new access token, and coordinates refreshes across tabs when the Web Locks API is available. `frontend/src/components/context/AuthContext.tsx` tries refresh when the app starts and calls backend logout. The frontend code stores the access token in `localStorage`; JavaScript cannot read the `HttpOnly` refresh cookie.

## 3. Project Structure and Important Files

| Layer | Actual file | Responsibility |
| --- | --- | --- |
| HTTP | `JobHunting/Controllers/AuthController.cs` | Login, refresh, logout, current-user routes; cookie and Origin handling |
| HTTP startup | `JobHunting/Program.cs` | DI, JWT validation, session check, CORS, middleware order |
| Application | `JobHunting.Application/Services/Service/AuthService.cs` | Password validation, token creation, refresh and logout orchestration |
| Application contracts | `JobHunting.Application/Services/Interface/IAuthService.cs`, `IRefreshSessionStore.cs` | Methods the controller/service depend on |
| DTOs | `JobHunting.Application/Dtos/Request/LoginRequest.cs`, `Dtos/Responses/AuthTokens.cs`, `LoginResponse.cs` | Input, internal token bundle, public response |
| Domain | `JobHunting.Domain/Entities/User.cs`, `AuthSession.cs`, `RefreshToken.cs` | User, session, and refresh-token state |
| User data access | `JobHunting.Domain/Repositories/IUserRepository.cs`, `JobHunting.Infrastructure/Persistence/Repositories/UserRepository.cs` | Find a user by email or ID |
| Session data access | `JobHunting.Infrastructure/Persistence/Repositories/RefreshSessionStore.cs` | Create, rotate, check, and revoke persisted sessions/tokens |
| EF Core | `JobHunting.Infrastructure/Persistence/AppDbContext.cs`, `Configurations/AuthSessionConfiguration.cs`, `Configurations/RefreshTokenConfiguration.cs` | DbSets, tables, keys, relationships, indexes |
| Migration | `JobHunting.Infrastructure/Migrations/20261205053104_AuthRefreshSessions.cs` | Create session/token tables and drop legacy raw-token columns on `tblUser` |
| Configuration | `JobHunting.Application/Settings/JwtSettings.cs`, `JobHunting/appsettings.json` | Token lifetimes, issuer, audience, signing key, allowed browser origins |

`JobHunting.Infrastructure/DependencyInjection.cs` connects `IRefreshSessionStore` to `RefreshSessionStore` and `IUserRepository` to `UserRepository`. `Program.cs` connects `IAuthService` to `AuthService`.

## 4. Step-by-Step Code Explanation

### Login and token creation

`AuthService.LoginAsync` returns `Task<Result<AuthTokens>>`. `Result` represents success or an application error without putting HTTP response details into the service. The method rejects missing credentials, looks up the user, checks activity, and verifies the supplied password against `PasswordHash`. It creates a random refresh token and calls `Hash(refreshToken)` before persistence. `Min(now.AddDays(RefreshTokenExpiryDays), absoluteExpiry)` ensures the first token cannot outlive the session.

`GenerateAccessToken(user, sessionId)` creates claims (`sub`, email, given name, family name, `jti`, and `sid`), signs them with HMAC SHA-256, and sets the access-token expiry. `jti` distinguishes individual JWTs; `sid` ties every JWT from this login to one revocable session. `AuthController.Login` returns only `AuthTokens.Access` as JSON and writes `AuthTokens.RefreshToken` into the cookie.

### Refresh and reuse

`AuthService.RefreshAsync` does not validate an expired access JWT. It receives the cookie value from the controller, hashes it, generates a candidate successor, and calls `RotateAsync`. If rotation fails it returns an unauthorized result. On success it reloads the user; a missing or deactivated user causes the new session token to be revoked. Then it signs a new access JWT with the **same** session ID and returns a replacement cookie token.

In `RefreshSessionStore.RotateAsync`, `SingleOrDefaultAsync(x => x.TokenHash == oldHash)` locates the stored token; `Include(x => x.Session)` also loads its parent session. `AsNoTracking()` says EF will only read this object; the actual claim is made by `ExecuteUpdateAsync`. A consumed token triggers `RevokeSessionAsync`. A revoked or expired token/session is rejected. The conditional SQL update marks the old token consumed and records `ReplacedByTokenId` only if it is still unconsumed. In the same transaction the store inserts the successor, calls `SaveChangesAsync`, and commits. If the conditional update changes zero rows, it treats that as reuse and revokes the session. This conditional database operation is important because two HTTP requests can run on different server threads or servers; a C# `lock` would not protect both.

### Protected requests and logout

`Program.cs` configures JWT Bearer validation with `ValidateIssuer`, `ValidateAudience`, `ValidateLifetime`, `ValidateIssuerSigningKey`, and zero `ClockSkew`. `OnTokenValidated` then calls `IsActiveAsync` using the JWT's `sid`. `AuthController.GetMe` has `[Authorize]` and calls `AuthService.GetCurrentUser`, which reads the authenticated user ID through `ICurrentUserService` and loads the user by ID.

`AuthController.Logout` reads the refresh cookie, calls `AuthService.LogoutAsync`, and clears the cookie. The service hashes the cookie token before calling `RevokeAsync`. The store locates that token's session and sets `RevokedAt` on the session and its tokens. The JWT session check then rejects access tokens from that session, even if their JWT expiry time has not arrived.

## 5. C# Syntax and Concepts Used

Consider the real field `private readonly IWebHostEnvironment _environment;` in `AuthController`:

| Part | Meaning | Why it is here |
| --- | --- | --- |
| `private` | Only code inside `AuthController` can access this field directly. | Keeps the dependency internal to the controller. |
| `readonly` | The field can be assigned during initialization or in the constructor, then cannot be reassigned. | Prevents accidentally swapping the environment dependency later. |
| `IWebHostEnvironment` | ASP.NET Core interface exposing hosting environment information. The `I` prefix is the common C# interface naming convention. | `CookieOptions` checks `IsDevelopment()` and `Request.IsHttps` when setting `Secure`. |
| `_environment` | The instance field name; `_` is this project's private-field convention. | Used by controller methods after constructor injection. |

The constructor `AuthController(IAuthService service, IConfiguration configuration, IWebHostEnvironment environment)` receives dependencies from ASP.NET Core's dependency-injection container. `Program.cs` registers application services; the framework supplies built-in services such as `IConfiguration` and `IWebHostEnvironment`. `AddScoped` creates one service instance per request scope. This lets the service use a scoped EF `AppDbContext` safely.

Other syntax worth recognizing:

- `interface`: a contract listing operations. `IRefreshSessionStore` says what session persistence must do; `RefreshSessionStore` supplies the EF Core implementation. `AuthService` depends on the contract so tests can supply a fake store.
- `Task<T>` and `async`/`await`: a method can wait for database I/O without occupying a thread while SQL Server responds. For example, `await _db.SaveChangesAsync(ct)` waits for persistence and returns control afterward.
- `CancellationToken ct = default`: an optional cancellation signal. The controller passes the request's token through service and repository calls, allowing work to stop if the request is cancelled.
- `string?`, `DateTime?`, and `(Guid UserId, Guid SessionId)?`: `?` means a value may be absent. A nullable tuple lets `RotateAsync` return both IDs on success or `null` on failure. `session.Value.UserId` accesses the tuple after the null check.
- `record`: `LoginRequest`, `LoginResponse`, and `AuthTokens` are concise data carriers. Their primary-constructor parameters become properties; for example, `new LoginRequest(email, password)`.
- `private set`: `AuthSession.Id` can be read publicly but set only inside the class. Factory methods such as `AuthSession.Create` establish valid initial values; EF Core can also materialize entities through their private constructors.
- `=>`: expression-bodied member syntax. `private static string Hash(string token) => ...` is a short method returning the expression's value.
- `new()` with an object initializer: `new() { HttpOnly = true, ... }` constructs a `CookieOptions` object when the target type is already known.
- `await using`: disposes the database transaction asynchronously when `RotateAsync` exits, including error paths. `CommitAsync` makes successful changes durable; without it, disposal rolls back.
- Lambda expressions: `x => x.TokenHash == oldHash` is a function passed to EF Core. EF translates supported query expressions into SQL. The `setters => setters.SetProperty(...)` lambda describes a direct SQL update.
- `!` after a value, as in `result.Value!`: the null-forgiving operator tells the compiler the programmer expects a non-null value. It does **not** perform a runtime check; the preceding `IsFailure` check is what makes the controller's use reasonable.
- `Guid`: a 128-bit identifier used for users, sessions, and token rows. `UserId` is a domain value object wrapping a `Guid`, so EF's `HasConversion` maps it to SQL Server's `uniqueidentifier` column.

## 6. Repository Layer Explained

The service needs user and session data, but it does not issue EF queries directly. `IUserRepository.GetByEmailAsync` supports login lookup; inherited `GetByIdAsync` supports refresh and current-user lookup. `UserRepository` implements the email query with EF's `FirstOrDefaultAsync`.

`IRefreshSessionStore` is the session-specific data-access contract. Its implementation is `RefreshSessionStore`, which receives `AppDbContext` through its constructor:

| Method | Database responsibility |
| --- | --- |
| `CreateAsync` | Insert one `AuthSession` and its first hashed `RefreshToken`, then save. Returns the new session ID. |
| `RotateAsync` | Read token/session; reject invalid state; atomically consume old token and insert successor in a transaction; revoke session on detected reuse. Returns user and session IDs. |
| `GetSessionExpiryAsync` | Read the successor token's `ExpiresAt` by hash. Despite its name, the query selects the **token** expiry, already capped by the session expiry. |
| `IsActiveAsync` | Ask whether a session ID exists with no `RevokedAt` and a future `ExpiresAt`; used during JWT validation. |
| `RevokeAsync` | Find the token's session and mark that session and its tokens revoked. |

`RevokeSessionAsync` is private because callers should revoke through the public store operations. It uses EF `ExecuteUpdateAsync` to update matching rows directly. `AuthSession.Revoke(DateTime)` also exists as a domain method, but this repository path currently uses direct EF updates rather than loading and calling that method.

Why have this layer? Rotation needs several coordinated database operations. Keeping them in one store prevents controllers or `AuthService` from duplicating transaction and EF details, while the service can state the business flow in terms of `CreateAsync`, `RotateAsync`, and `RevokeAsync`. An alternative is injecting `AppDbContext` into `AuthService`; that would couple application logic to EF Core and make substitution in service tests harder. The current store is deliberately specialized because a generic CRUD repository does not express atomic token rotation well.

## 7. Service/Application Layer Explained

`IAuthService` exposes `LoginAsync`, `RefreshAsync`, `LogoutAsync`, and `GetCurrentUser`. `AuthService` implements credential and token rules. It delegates user queries to `IUserRepository` and transaction details to `IRefreshSessionStore`; it does not create cookies or HTTP status codes.

`AuthTokens` is an internal response bundle containing the public `LoginResponse`, raw refresh token, and cookie expiry. This separation matters: the service must pass the raw token to the HTTP boundary once, but `AuthController` sends only `Access` in the JSON body. The controller owns cookie formatting because cookies are an HTTP concern.

`Result<T>` carries either a value or an `Error` from the application layer. The controller's `ToActionResult` mapping converts failures into API responses. This keeps validation and authorization outcomes out of exception-driven normal flow. `IOptions<JwtSettings>` provides typed configuration; `Program.cs` binds the `Jwt` section and validates that all configured lifetimes are positive at startup.

## 8. Database Interaction

`AppDbContext` declares `DbSet<AuthSession>` and `DbSet<RefreshToken>`. `ApplyConfigurationsFromAssembly` discovers the two EF configuration classes. The configurations map tables `tblAuthSession` and `tblRefreshToken`, their primary keys, user/session foreign keys, cascade delete relationships, indexes on `UserId` and `SessionId`, and a **unique** index on `TokenHash`. The `UserId` value object is converted to/from `Guid` for the database.

Migration `20261205053104_AuthRefreshSessions` creates these tables and drops the old `RefreshToken` and `RefreshTokenExpiry` columns from `tblUser`. Those old columns held a single raw token per user; they are not migrated into the new hashed-token model. Existing legacy refresh tokens therefore do not become new sessions, and users may need to log in again. The migration's `Down` method reverses the schema but cannot restore deleted legacy token values.

The important concurrency boundary is `RotateAsync`: its transaction groups the conditional consume and successor insert. The condition `ConsumedAt == null` and `updated == 1` are the decisive checks. An ordinary “read old token, then insert new token” sequence without the conditional database update could issue two valid successors under simultaneous requests.

**Operational status at the last verification:** the code and migration existed, but EF could not connect to the configured SQL Server instance, so application of this migration and real SQL rotation were not verified. `MSSQLSERVER` was stopped on that machine. Do not assume the local database has these tables until `dotnet ef database update --project JobHunting.Infrastructure --startup-project JobHunting --configuration Release` succeeds against the intended database. Restart the API after applying it.

## 9. Architectural Decisions and Design Patterns

- **Layering:** `AuthController` handles HTTP; `AuthService` handles authentication decisions; repository contracts describe persistence; infrastructure implements EF Core queries; domain entities represent session/token state.
- **Dependency inversion:** the application layer knows `IRefreshSessionStore`, not `RefreshSessionStore` or `AppDbContext`. `DependencyInjection.AddInfrastructure` supplies the concrete implementation at runtime.
- **One session per login:** a user can have multiple `AuthSession` rows. Refresh and logout identify a session through its token instead of revoking every device.
- **Persist token history:** each refresh creates a new `RefreshToken` row; consumed rows remain to detect reuse. Keeping only the current hash on `User` would lose that history.
- **JWT plus database session check:** JWT signature verification is fast and self-contained, while `IsActiveAsync` adds immediate session revocation. The tradeoff is a database query on protected requests.
- **Atomic rotation in the repository:** EF's transaction and conditional update are kept close to the database operations. A process-local lock would not be sufficient across multiple API instances.

## 10. Security Considerations

- Refresh tokens come from `RandomNumberGenerator.GetBytes(64)`. Only their SHA-256 hashes are saved in `TokenHash`; the cookie contains the raw value needed for the next refresh. Do not log it.
- The cookie is `HttpOnly`, `SameSite=Strict`, scoped to `/api/auth`, and `Secure` in production (also in development when the request is HTTPS). Development HTTP requests use a non-`Secure` cookie in the current code; production should run behind correctly configured HTTPS.
- `TrustedOrigin()` rejects a browser `Origin` not in `Auth:AllowedOrigins` for refresh and logout. Requests with **no** `Origin` header are currently allowed, so this is an Origin check plus SameSite protection, not a general-purpose CSRF-token implementation. CORS allows configured origins to send credentials.
- The access token contains `sid`. Protected endpoints check both JWT validity and the current session row. A revoked or expired session fails even if the JWT itself has time remaining.
- Reuse of a consumed refresh token revokes its entire session. Separate device sessions have different IDs and are not selected by that old token.
- The frontend stores access tokens in `localStorage`, which means injected JavaScript could read them. The refresh token is harder for JavaScript to obtain because it is `HttpOnly`. Preventing cross-site scripting remains important.
- The JWT signing key is currently configured in `JobHunting/appsettings.json`. A deployed environment should supply a private key through secure configuration rather than relying on a source-controlled value.
- `AuthRefreshServiceTests` checks token hashing, rotation response, `sid` claim, invalid token rejection, and logout through a fake session store. It does **not** prove SQL transaction behavior, concurrent rotation, cookie behavior, or a full browser flow. Those need integration tests against an available database and running API.

## 11. Summary: What I Should Understand After Reading This

1. A JWT is a signed, short-lived access credential; the database-backed session is what allows immediate revocation.
2. A refresh token is single-use. The browser holds it in an `HttpOnly` cookie; SQL Server holds only its hash and history.
3. Login creates a session, refresh consumes one token and inserts another, and logout revokes only the session identified by its cookie.
4. The controller handles HTTP and cookies, the service handles authentication rules, and the repository handles EF Core queries and atomic updates.
5. C# interfaces, DI, `Task`/`await`, nullable values, records, and EF LINQ queries are the tools that connect those layers.
6. The 30-day absolute session limit eventually requires a new login, even if refreshes have succeeded in between.
7. The migration must be applied to the intended database before this implementation can work at runtime; service-unit tests alone cannot verify that deployment step.
