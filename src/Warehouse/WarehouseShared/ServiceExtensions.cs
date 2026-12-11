using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace WarehouseShared;

public static class ServiceExtensions
{
    /// <summary>Logging, JWT-Authentisierung/-Autorisierung, Swagger und Event-Publisher.</summary>
    public static WebApplicationBuilder AddWarehouse(this WebApplicationBuilder builder, string serviceName)
    {
        builder.Logging.AddSimpleConsole(o =>
        {
            o.IncludeScopes = true;   // zeigt die Correlation-ID in jeder Logzeile
            o.SingleLine = true;
            o.TimestampFormat = "HH:mm:ss ";
        });

        // Konfiguration wird erst bei Bedarf gelesen (wichtig für Tests und fehlende Secrets)
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration>((o, cfg) =>
            {
                var secret = cfg["JwtSettings:Secret"];
                if (string.IsNullOrEmpty(secret) || secret.Length < 32)
                    throw new InvalidOperationException("JwtSettings:Secret fehlt oder ist kürzer als 32 Zeichen");
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    IssuerSigningKey = JwtTokens.Key(secret),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });
        builder.Services.AddAuthorization(o =>
        {
            o.AddPolicy("staff", p => p.RequireRole("staff"));
            o.AddPolicy("customer", p => p.RequireRole("customer"));
        });

        builder.Services.AddSingleton<IEventPublisher>(sp =>
            new MqSender(sp.GetRequiredService<IConfiguration>(),
                         sp.GetRequiredService<ILoggerFactory>().CreateLogger("MqSender"),
                         serviceName));

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = serviceName, Version = "v1" });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header
            });
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                    },
                    Array.Empty<string>()
                }
            });
        });
        return builder;
    }

    /// <summary>Correlation-ID, Swagger (auch hinter dem Gateway), Authentisierung und /health.</summary>
    public static WebApplication UseWarehouse(this WebApplication app)
    {
        var reqLog = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Request");

        app.Use(async (ctx, next) =>
        {
            var id = ctx.Request.Headers["X-Correlation-ID"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(id)) id = Guid.NewGuid().ToString("N");
            using (reqLog.BeginScope("CorrelationId={CorrelationId}", id))
            {
                reqLog.LogInformation("{Method} {Path}", ctx.Request.Method, ctx.Request.Path);
                await next();
                reqLog.LogInformation("-> {StatusCode}", ctx.Response.StatusCode);
            }
        });

        // Hinter dem Gateway liefert nginx den Header X-Forwarded-Prefix (z. B. /api/ArticleService).
        // Damit ruft "Try it out" im Swagger die Adressen mit Prefix auf.
        app.UseSwagger(c => c.PreSerializeFilters.Add((doc, req) =>
        {
            var prefix = req.Headers["X-Forwarded-Prefix"].FirstOrDefault();
            doc.Servers = new List<OpenApiServer> { new() { Url = string.IsNullOrEmpty(prefix) ? "/" : prefix } };
        }));
        app.UseSwaggerUI(c => c.SwaggerEndpoint("v1/swagger.json", "API v1"));

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
           .AllowAnonymous()
           .WithTags("Health");
        return app;
    }
}
