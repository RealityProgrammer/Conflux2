// ReSharper disable AccessToDisposedClosure
// ReSharper disable VariableHidesOuterVariable

using Conflux.Domain;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Conflux.Application.Features.Server;
using Conflux.Application.FileFormats;
using Conflux.Application.Options;
using Conflux.Application.Pipelines;
using Conflux.Application.Services;
using Conflux.Domain.Converters;
using Conflux.Domain.Entities;
using Conflux.Infrastructure;
using Conflux.WebApi;
using Conflux.WebApi.Extensions;
using Conflux.WebApi.Filters;
using Conflux.WebApi.Helpers;
using Conflux.WebApi.Workers;
using Conflux.WebApi.Miscs;
using Conflux.WebApi.Notifications.Conversation;
using Conflux.WebApi.Schema;
using Conflux.WebApi.Services;
using Conflux.WebApi.Services.Implementations;
using Conflux.WebApi.SignalR;
using FileSignatures;
using FileSignatures.Formats;
using HotChocolate.Execution;
using Mapster;
using Microsoft.AspNetCore.SignalR;
using RedLockNet;
using RedLockNet.SERedis;
using RedLockNet.SERedis.Configuration;
using StackExchange.Redis;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using UAParser.Extensions;
using IOptional = Conflux.Domain.IOptional;

DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

bool isDevelopment = builder.Environment.IsDevelopment();

// keys and stuffs
builder.Configuration.AddKeyPerFile("/run/secrets", true);

// options
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"))
    .Configure<JwtOptions>(builder.Configuration.GetSection("JWT"))
    .Configure<FrontendOptions>(builder.Configuration.GetSection("Frontend"))
    .Configure<MailOptions>(builder.Configuration.GetSection("Mail"))
    .Configure<MediaOptions>(builder.Configuration.GetSection("Media"))
    .Configure<S3Options>(builder.Configuration.GetSection("S3"));

// Authenticate & Authorization.
var passwordHashBuilder = builder.Services.UpgradePasswordSecurity();
passwordHashBuilder.UseArgon2<ApplicationUser>();
passwordHashBuilder.UseArgon2<object>();

builder.Services
    .AddIdentityCore<ApplicationUser>(options => {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
        options.ClaimsIdentity.RoleClaimType = "role";
        options.Password.RequiredLength = 8;
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddRoleManager<RoleManager<IdentityRole<Guid>>>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.Configure<DataProtectionTokenProviderOptions>(options => {
    options.TokenLifespan = TimeSpan.FromMinutes(30);
});

ServiceSetupHelpers.SetupAuthentication(builder);
ServiceSetupHelpers.SetupAuthorization(builder);

builder.Services.AddAntiforgery(options => {
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

ServiceSetupHelpers.SetupCors(builder);
ServiceSetupHelpers.SetupRateLimiters(builder);

// cache related services
var redisConnectionString = builder.Configuration.GetConnectionString("Valkey") ?? 
                            throw new InvalidOperationException("Missing Valkey connection string.");

await using ConnectionMultiplexer multiplexer = await ConnectionMultiplexer.ConnectAsync(redisConnectionString);

builder.Services.AddSingleton<IConnectionMultiplexer>(multiplexer);

builder.Services
    .AddStackExchangeRedisCache(options => {
        options.ConnectionMultiplexerFactory = () => Task.FromResult<IConnectionMultiplexer>(multiplexer);
    });

using var redLockFactory = RedLockFactory.Create(new List<RedLockMultiplexer> {
    new(multiplexer),
});

builder.Services.AddSingleton<IDistributedLockFactory>(redLockFactory);

ServiceSetupHelpers.SetupGraphQL(builder);

// general services needed
TypeAdapterConfig.GlobalSettings.Scan(
    Assembly.GetAssembly(typeof(Conflux.Domain.MappingConfiguration))!,
    Assembly.GetAssembly(typeof(Conflux.Application.MappingConfiguration))!,
    Assembly.GetAssembly(typeof(Conflux.WebApi.MappingConfiguration))!
);

builder.Services.AddUserAgentParser();
builder.Services.AddSingleton<IFileFormatInspector>(new FileFormatInspector(
    [
        new Png(),
        new Gif(),
        new Jpeg(),
        new Mpeg3(),
        new Ogg(),
        new Webp(),
        new Mpeg4Iso4(),
        new MP4(),
        new MP4V1(),
        new Wav(),
    ]
));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMediator(options => {
    options.Assemblies = [
        typeof(CreateServerCommand),
        typeof(MessageReceivedNotificationHandler),
    ];
    options.PipelineBehaviors = [
        typeof(ValidationBehavior<,>),
        
        typeof(RequiresNonDeletingAccountBehavior<,>),
        typeof(ServerAuthorizationBehaviour<,>),
        typeof(ServerMemberInteractAuthorizationBehaviour<,>),
        
        typeof(EnsureConversationParticipantBehavior<,>),
    ];
    options.ServiceLifetime = ServiceLifetime.Scoped;
});

builder.Services.AddValidators();

builder.Services.AddSignalR()
    .AddJsonProtocol(options => {
        options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.PayloadSerializerOptions.Converters.Add(new OptionalConverterFactory());
        
        options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.PayloadSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
        
        // resolver and stuffs for Optional to not serialize property if has no value
        var existingResolver = options.PayloadSerializerOptions.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver();
        options.PayloadSerializerOptions.TypeInfoResolver = existingResolver.WithAddedModifier(static typeInfo => {
            if (typeInfo.Kind != JsonTypeInfoKind.Object) return;

            foreach (var prop in typeInfo.Properties) {
                Type propType = prop.PropertyType;
            
                if (propType.IsGenericType && propType.GetGenericTypeDefinition() == typeof(Conflux.Domain.Optional<>)) {
                    prop.ShouldSerialize = static (_, value) => value is IOptional { HasValue: true };
                }
            }
        });
    });

ServiceSetupHelpers.SetupHangfire(builder);
ServiceSetupHelpers.SetupDatabase(builder);
ServiceSetupHelpers.SetupConfluxServices(builder);
ServiceSetupHelpers.SetupMediaServices(builder);

// only AddControllersWithViews support for antiforgery for some reason.
// https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0#antiforgery-with-addcontrollers
builder.Services.AddControllersWithViews(options => {
    options.Filters.Add<AutoValidateAntiforgeryTokenAttribute>();
    options.Filters.Add<AntiforgeryResponseFilter>(order: -2001);   // IOrderedFilter doesn't work for some reason
    options.ModelBinderProviders.Insert(0, new OptionalModelBinderProvider());
    options.ModelMetadataDetailsProviders.Add(new OptionalValidationMetadataProvider());
}).AddJsonOptions(options => {
    // converters
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.JsonSerializerOptions.Converters.Add(new OptionalConverterFactory());
    
    // naming stuffs
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
    
    // resolver and stuffs for Optional to not serialize property if has no value
    var existingResolver = options.JsonSerializerOptions.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver();
    options.JsonSerializerOptions.TypeInfoResolver = existingResolver.WithAddedModifier(static typeInfo => {
        if (typeInfo.Kind != JsonTypeInfoKind.Object) return;

        foreach (var prop in typeInfo.Properties) {
            Type propType = prop.PropertyType;
            
            if (propType.IsGenericType && propType.GetGenericTypeDefinition() == typeof(Conflux.Domain.Optional<>)) {
                prop.ShouldSerialize = static (_, value) => value is IOptional { HasValue: true };
            }
        }
    });
}).ConfigureApiBehaviorOptions(options => {
    options.InvalidModelStateResponseFactory = context => {
        var validationErrors = context.ModelState
            .Where(ms => ms.Value!.Errors.Count > 0)
            .ToDictionary(
                kvp => JsonNamingPolicy.CamelCase.ConvertName(kvp.Key), // also camel-case
                kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
            );

        ApiResponse<Dictionary<string, string[]>> response = 
            new(null, Errors.ValidationErrorsOccurred(validationErrors));

        return new BadRequestObjectResult(response);
    };
});

ServiceSetupHelpers.SetupOpenApiAndSwagger(builder);

// enable http logging in dev environment.
if (isDevelopment) {
    builder.Services.AddHttpLogging(options => {
        options.LoggingFields = HttpLoggingFields.Request | HttpLoggingFields.Response;
    });
}

// jobs/workers
builder.Services.AddScoped<DailyPurgeJob>();

builder.Services
    .AddHostedService<CallCleanupWorker>()
    .AddHostedService<ConnectionCleanupWorker>()
    .AddHostedService<MessageReactionSynchronizeWorker>();

var app = builder.Build();

// actions for development environment only
if (app.Environment.IsDevelopment()) {
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    
    // export the graphql schema into file at project root.
    var executorManager = services.GetRequiredService<IRequestExecutorManager>();
    var executor = await executorManager.GetExecutorAsync();
    var schemaText = executor.Schema.ToString();
    var schemaPath = System.IO.Path.Combine(app.Environment.ContentRootPath, "schema.graphql");
    
    await File.WriteAllTextAsync(schemaPath, schemaText);
}

app.UseHttpsRedirection();

app.UseCors("FrontendPolicy");
app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

// Configure some helper services in development environment.
if (app.Environment.IsDevelopment()) {
    // swagger
    app.UseSwagger();
    app.UseSwaggerUI(options => {
        options.ConfigObject.AdditionalItems["withCredentials"] = true;
    });
    app.MapOpenApi();
    
    // http logging to print incoming requests and outcoming responses.
    app.UseHttpLogging();
}

app.MapControllers();
app.MapGraphQL();
app.MapNitroApp().WithOptions(options => {
    options.Enable = app.Environment.IsDevelopment();
});
app.MapHub<GatewayHub>("/hub");

await ExecuteDatabaseMigration();

ApplicationSetupHelpers.AddRecurringJobs(app);

app.Run();
return;

async Task ExecuteDatabaseMigration() {
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;

    var context = services.GetRequiredService<ApplicationDbContext>();

    if (context.Database.GetPendingMigrations().Any()) {
        await context.Database.MigrateAsync();
    }
}
