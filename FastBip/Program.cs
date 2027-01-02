using FastBip.Data;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Observability;
using FastBip.Serialization;
using FastBip.Services;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;                                 // ← OpenApi 2.x root namespace
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using FastBip.Services.WebPush;

namespace FastBip
{
    public class Program
    {
        /// <summary>
        /// Only the direct reverse proxy (Caddy or nginx) is trusted for
        /// X-Forwarded-*. ForwardLimit = 1 makes the middleware read the value
        /// added by that proxy (the right-most entry), not a value the client
        /// may have sent itself, so rate-limit keys cannot be spoofed.
        /// </summary>
        internal static void ConfigureForwardedHeaders(ForwardedHeadersOptions options)
        {
            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        }

        /// <summary>The push diagnostics page is served only when demo mode is on.</summary>
        internal static bool IsBlockedDiagnosticsPath(PathString path) =>
            path.StartsWithSegments("/push-test.html");

        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

            // Demo builds (the portfolio Docker image) use SQLite so the container
            // is self-contained; normal deployments use PostgreSQL. The model is
            // provider-agnostic, which is why the integration tests already run
            // the whole schema on SQLite.
            var databaseProvider = builder.Configuration["Database:Provider"] ?? "Postgres";
            var useSqlite = databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase);
            var demoMode = builder.Configuration.GetValue("Demo:Enabled", false);

            // Demo: push notifications work out of the box. The key pair lives only
            // for this boot; a device that subscribed to an older key notices the
            // change and re-subscribes, so the sample keeps working either way.
            if (demoMode && string.IsNullOrWhiteSpace(builder.Configuration["WebPush:PublicKey"]))
            {
                var (publicKey, privateKey) = VapidKeyGenerator.Generate();

                builder.Configuration["WebPush:PublicKey"] = publicKey;
                builder.Configuration["WebPush:PrivateKey"] = privateKey;
                builder.Configuration["WebPush:Subject"] = "mailto:demo@fastbip.dev";

                Console.WriteLine("[demo] Generated VAPID keys for push notifications.");
            }

            // ── Controllers ──────────────────────────────────────────────
            // The custom DateTime converter keeps every timestamp UTC-tagged.
            builder.Services
                .AddControllers()
                .AddJsonOptions(options => options.JsonSerializerOptions.Converters
                    .Add(new UtcDateTimeJsonConverter()));

            // RFC 7807 helpers; the exception middleware writes these bodies.
            builder.Services.AddProblemDetails();

            // ── Swagger + JWT security definition (OpenApi 2.x) ──────────
            builder.Services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "FastBip API",
                    Version = "v1"
                });

                options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Paste your JWT only (no 'Bearer ' prefix)."
                });

                // ⚠️ OpenApi 2.x syntax — takes a Func<OpenApiDocument, ...>
                options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                });
            });

            // ── Database ─────────────────────────────────────────────────
            builder.Services.AddDbContext<ApplicationDbContext>(options =>
            {
                if (useSqlite)
                    options.UseSqlite(connectionString);
                else
                    options.UseNpgsql(connectionString);
            });

            // ── App services ─────────────────────────────────────────────
            builder.Services.AddScoped<IJWTService, JWTService>();
            builder.Services.AddScoped<IAuthService, AuthService>();
            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddScoped<ITenantService, TenantService>();
            builder.Services.AddScoped<IStoreService, StoreService>();   // ← add
            builder.Services.AddScoped<IOrderService, OrderService>();
            // Same process-wide bus for every request: staff pages listen for
            // order changes at a store and reload without waiting for a poll.
            builder.Services.AddSingleton<IStoreEventBus, StoreEventBus>();
            builder.Services.AddScoped<IDashboardService, DashboardService>();
            builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
            builder.Services.AddScoped<IPushNotificationService, PushNotificationService>();
            builder.Services.AddScoped<IEmailService, EmailService>();

            // Order requests only enqueue; this worker does the actual push delivery.
            builder.Services.AddSingleton<PushNotificationQueue>();
            builder.Services.AddSingleton<IPushNotificationQueue>(
                provider => provider.GetRequiredService<PushNotificationQueue>());
            builder.Services.AddHostedService(
                provider => provider.GetRequiredService<PushNotificationQueue>());
            // Deletes orders once they are older than Orders:RetentionHours (24h).
            builder.Services.AddHostedService<OrderRetentionService>();
            // MUST be singleton so all requests share the same cache
            builder.Services.AddSingleton<ITokenBlacklistService, InMemoryTokenBlacklistService>();

            // ── Identity ─────────────────────────────────────────────────
            builder.Services
                .AddIdentity<AppUser, IdentityRole>(options =>
                {
                    options.Password.RequireDigit = true;
                    options.Password.RequiredLength = 12;
                    options.Password.RequireNonAlphanumeric = true;

                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                    options.Lockout.MaxFailedAccessAttempts = 5;

                    options.User.RequireUniqueEmail = true;
                    options.User.AllowedUserNameCharacters =
                        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
                })
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddDefaultTokenProviders();

            // Password reset links (and other Identity tokens) last one hour.
            builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
                options.TokenLifespan = TimeSpan.FromHours(1));

            // ── JWT config ───────────────────────────────────────────────
            var jwtSecret = builder.Configuration["Jwt:SecretKey"];

            if (string.IsNullOrWhiteSpace(jwtSecret))
            {
                // The demo image must boot with no secrets baked in, so it mints a
                // throwaway signing key each start (sessions simply end on restart).
                // Every other environment keeps the hard requirement.
                if (!demoMode)
                    throw new InvalidOperationException("JWT SecretKey is missing.");

                jwtSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

                // Services read the key from configuration, not from this local, so
                // write it back for the whole application.
                builder.Configuration["Jwt:SecretKey"] = jwtSecret;

                Console.WriteLine(
                    "[demo] Jwt:SecretKey was not configured; using a per-boot signing key.");
            }

            var jwtIssuer = builder.Configuration["Jwt:Issuer"]
                ?? throw new InvalidOperationException("JWT Issuer is missing.");

            var jwtAudience = builder.Configuration["Jwt:Audience"]
                ?? throw new InvalidOperationException("JWT Audience is missing.");

            builder.Services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
                })
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = jwtIssuer,
                        ValidateAudience = true,
                        ValidAudience = jwtAudience,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(jwtSecret)),
                        // Only accept the algorithm this server signs with.
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        ClockSkew = TimeSpan.Zero
                    };

                    // Reject tokens that were blacklisted via /logout, and tokens
                    // issued before a user-level revocation: password reset,
                    // password change or account deactivation.
                    options.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = async ctx =>
                        {
                            var principal = ctx.Principal;
                            var jti = principal?
                                .FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

                            var blacklist = ctx.HttpContext.RequestServices
                                .GetRequiredService<ITokenBlacklistService>();

                            if (string.IsNullOrEmpty(jti) || blacklist.IsBlacklisted(jti))
                            {
                                ctx.Fail("Token has been revoked.");
                                return;
                            }

                            // The account keeps a version number. Password reset,
                            // password change and deactivation bump it, so every
                            // access token from before stops working on its next
                            // request, across restarts. A deactivated account is
                            // refused as well.
                            var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                            var versionValue = principal?
                                .FindFirst(JWTService.AccessTokenVersionClaim)?.Value;

                            if (string.IsNullOrEmpty(userId)
                                || !int.TryParse(versionValue, out var tokenVersion))
                            {
                                ctx.Fail("Token has been revoked.");
                                return;
                            }

                            var db = ctx.HttpContext.RequestServices
                                .GetRequiredService<ApplicationDbContext>();

                            var account = await db.Users
                                .AsNoTracking()
                                .Where(user => user.Id == userId)
                                .Select(user => new { user.AccessTokenVersion, user.IsDeactivated })
                                .FirstOrDefaultAsync();

                            if (account is null
                                || account.IsDeactivated
                                || account.AccessTokenVersion != tokenVersion)
                                ctx.Fail("Token has been revoked.");
                        }
                    };
                });

            // ── CORS ─────────────────────────────────────────────────────
            // Configurable so a tunnel or LAN origin can be used when testing the
            // PWA on a phone (push needs HTTPS, which localhost does not provide).
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("FrontendPolicy", policy =>
                {
                    var allowedOrigins = builder.Configuration
                        .GetSection("Cors:AllowedOrigins")
                        .Get<string[]>();

                    policy
                        .WithOrigins(allowedOrigins ?? Array.Empty<string>())
                        .AllowAnyHeader()
                        .AllowAnyMethod();
                });
            });

            builder.Services.AddAuthorization();

            // ── Proxy headers + rate limiting ────────────────────────────
            // Caddy (or nginx) sits in front of the app in production, so the
            // real client IP and scheme arrive in X-Forwarded-* headers. Only
            // the direct proxy is trusted; see ConfigureForwardedHeaders.
            builder.Services.Configure<ForwardedHeadersOptions>(
                ConfigureForwardedHeaders);

            // Public pages poll every 3 s and several customers can share one IP
            // (restaurant Wi-Fi, mobile carrier NAT). The limit is configurable so
            // a busy store is not blocked; the default allows many customers at once.
            const int DefaultPublicPermitLimit = 600;
            const int DefaultPublicWindowSeconds = 60;
            const int AuthPermitLimit = 10;
            const int AuthWindowSeconds = 60;
            var publicPermitLimit = builder.Configuration.GetValue(
                "RateLimiting:Public:PermitLimit", DefaultPublicPermitLimit);
            var publicWindowSeconds = builder.Configuration.GetValue(
                "RateLimiting:Public:WindowSeconds", DefaultPublicWindowSeconds);

            // Any value of 1 or more is accepted, so intentional tuning works.
            if (publicPermitLimit < 1)
            {
                throw new InvalidOperationException(
                    "RateLimiting:Public:PermitLimit must be at least 1.");
            }

            if (publicWindowSeconds < 1)
            {
                throw new InvalidOperationException(
                    "RateLimiting:Public:WindowSeconds must be at least 1.");
            }

            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Same body shape as every other API failure (ProblemDetails + message).
                options.OnRejected = async (context, cancellationToken) =>
                {
                    var endpoint = context.HttpContext.GetEndpoint();
                    var policy = endpoint?
                        .Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName
                        ?? "unknown";

                    // Each policy has its own window: the fallback wait must use
                    // that policy's window, not always the public one.
                    var windowSeconds = policy switch
                    {
                        "public" => publicWindowSeconds,
                        "auth" => AuthWindowSeconds,
                        _ => DefaultPublicWindowSeconds
                    };
                    var retryAfterSeconds = windowSeconds;

                    if (context.Lease.TryGetMetadata(
                            MetadataName.RetryAfter,
                            out var retryAfter)
                        && retryAfter.TotalSeconds > 0)
                    {
                        retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                    }

                    var path = RequestContextMiddleware.SafePath(
                        context.HttpContext.Request.Path.Value);
                    var clientIp =
                        context.HttpContext.Connection.RemoteIpAddress?.ToString()
                        ?? "unknown";
                    var route = (endpoint as RouteEndpoint)?.RoutePattern.RawText;

                    // Monitoring: count every 429 and write one warning line.
                    RateLimitMetrics.Record(policy, route);

                    context.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger("FastBip.RateLimit")
                        .LogWarning(
                            "Rate limit {Policy} rejected {Method} {Path} from {ClientIp}; retry after {RetryAfterSeconds}s.",
                            policy,
                            context.HttpContext.Request.Method,
                            path,
                            clientIp,
                            retryAfterSeconds);

                    var message = retryAfterSeconds >= 60
                        ? $"Too many requests. Wait {FormatWaitTime(retryAfterSeconds)} and try again."
                        : $"Too many requests. Wait {retryAfterSeconds} {(retryAfterSeconds == 1 ? "second" : "seconds")} and try again.";

                    context.HttpContext.Response.Headers.RetryAfter =
                        retryAfterSeconds.ToString();
                    context.HttpContext.Response.ContentType =
                        "application/problem+json";

                    var problem = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too Many Requests",
                        Detail = message,
                        Instance = context.HttpContext.Request.Path
                    };
                    problem.Extensions["message"] = message;
                    problem.Extensions["policy"] = policy;

                    await context.HttpContext.Response.WriteAsJsonAsync(
                        problem,
                        options: null,
                        contentType: "application/problem+json",
                        cancellationToken: cancellationToken);
                };

                static string ClientKey(HttpContext context) =>
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                static string FormatWaitTime(int seconds)
                {
                    var minutes = (int)Math.Ceiling(seconds / 60.0);
                    return $"{minutes} {(minutes == 1 ? "minute" : "minutes")}";
                }

                // Sign-in, sign-up and token refresh: 10 requests per minute per IP.
                options.AddPolicy("auth", context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        ClientKey(context),
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = AuthPermitLimit,
                            Window = TimeSpan.FromSeconds(AuthWindowSeconds),
                            QueueLimit = 0
                        }));

                // Public order pages, QR lookup, subscribe and acknowledge.
                // Default: 600 requests per minute per IP (configurable).
                options.AddPolicy("public", context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        ClientKey(context),
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = publicPermitLimit,
                            Window = TimeSpan.FromSeconds(publicWindowSeconds),
                            QueueLimit = 0
                        }));
            });

            // GET /health answers for load balancers and uptime monitors.
            builder.Services
                .AddHealthChecks()
                .AddCheck<DatabaseHealthCheck>("database");

            var app = builder.Build();

            // ── Migrate + seed ───────────────────────────────────────────
            // Integration tests swap the database for an in-memory provider and
            // build the schema from the model, so they must not run migrations.
            if (!app.Environment.IsEnvironment("Test"))
            {
                using (var scope = app.Services.CreateScope())
                {
                    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                    if (useSqlite)
                    {
                        // PostgreSQL ships migrations; SQLite is the demo database
                        // and builds its schema from the model instead.
                        if (app.Configuration.GetValue("Demo:ResetOnStartup", false))
                            await dbContext.Database.EnsureDeletedAsync();

                        await dbContext.Database.EnsureCreatedAsync();
                    }
                    else
                    {
                        await dbContext.Database.MigrateAsync();
                    }

                    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                    await IdentitySeeder.SeedRolesAsync(roleManager);

                    // Roles must exist before the demo owner and staff are created.
                    if (demoMode)
                        await DemoDataSeeder.SeedAsync(scope.ServiceProvider, app.Logger);
                }
            }

            // ── Pipeline ─────────────────────────────────────────────────
            // Must run before rate limiting so the limiter sees the real IP.
            app.UseForwardedHeaders();

            // Old printed QR codes on a legacy domain land on the current one.
            app.UseMiddleware<FastBip.Middleware.LegacyHostRedirectMiddleware>();

            // Baseline browser hardening for the SPA and the API. Only Swagger
            // UI uses inline script; every other path, including diagnostic
            // pages, keeps the CSP.
            app.Use(async (context, next) =>
            {
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.Headers;
                    headers["X-Content-Type-Options"] = "nosniff";
                    headers["X-Frame-Options"] = "DENY";
                    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                    headers["Permissions-Policy"] =
                        "camera=(), microphone=(), geolocation=(), payment=()";

                    if (context.Request.IsHttps)
                    {
                        headers["Strict-Transport-Security"] =
                            "max-age=31536000; includeSubDomains";
                    }

                    var path = context.Request.Path;
                    if (!path.StartsWithSegments("/swagger"))
                    {
                        headers["Content-Security-Policy"] =
                            "default-src 'self'; script-src 'self'; " +
                            "style-src 'self' 'unsafe-inline'; " +
                            "img-src 'self' data: blob:; font-src 'self'; " +
                            "connect-src 'self'; manifest-src 'self'; " +
                            "worker-src 'self'; frame-ancestors 'none'; " +
                            "base-uri 'self'; form-action 'self'";
                    }

                    return Task.CompletedTask;
                });

                await next();
            });

            // Off in the test host so the integration suite can sign in freely.
            if (!app.Environment.IsEnvironment("Test"))
                app.UseRateLimiter();

            // The demo exposes Swagger on purpose: it is part of what the
            // portfolio is showing. Normal production builds stay locked down.
            if (app.Environment.IsDevelopment() || demoMode)
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }


            app.UseCors("FrontendPolicy");

            // The push diagnostics page is for the demo only: production answers 404.
            if (!demoMode)
            {
                app.Use(async (context, next) =>
                {
                    if (IsBlockedDiagnosticsPath(context.Request.Path))
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return;
                    }

                    await next();
                });
            }

            // In the container the built SPA is copied into wwwroot and served from
            // here, so the image exposes one origin and needs no CORS at all.
            var spaIndex = Path.Combine(
                app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
                "index.html");
            var serveSpa = File.Exists(spaIndex);

            if (serveSpa)
            {
                app.UseDefaultFiles();
                app.UseStaticFiles();
            }

            // Inside CORS so error responses keep their CORS headers, and outside
            // the rest of the pipeline so every failure is covered.
            app.UseMiddleware<ApiExceptionMiddleware>();

            app.UseAuthentication();
            app.UseAuthorization();

            // After authentication, so the user id is available to the log scope.
            app.UseMiddleware<RequestContextMiddleware>();

            app.MapControllers();
            app.MapHealthChecks("/health");

            if (serveSpa)
            {
                // TanStack Router owns paths like /orders and /order/{token}, so an
                // unknown path must return the shell. API/health/swagger keep their
                // real 404s instead of answering with HTML.
                app.MapFallback(async context =>
                {
                    var path = context.Request.Path;

                    if (path.StartsWithSegments("/api")
                        || path.StartsWithSegments("/health")
                        || path.StartsWithSegments("/swagger"))
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return;
                    }

                    context.Response.ContentType = "text/html; charset=utf-8";
                    await context.Response.SendFileAsync(spaIndex);
                });
            }

            await app.RunAsync();
        }
    }
}