// ReSharper disable InconsistentNaming

using Amazon.S3;
using Conflux.Application.Options;
using Conflux.Application.Services;
using Conflux.Application.Services.Implementations;
using Conflux.Domain;
using Conflux.Domain.Repositories;
using Conflux.Infrastructure;
using Conflux.Infrastructure.Repositories;
using Conflux.Infrastructure.Services;
using Conflux.WebApi.GraphQL;
using Conflux.WebApi.Miscs;
using Conflux.WebApi.Schema;
using Conflux.WebApi.Services;
using Conflux.WebApi.Services.Implementations;
using Conflux.WebApi.SignalR;
using Hangfire;
using Hangfire.PostgreSql;
using HotChocolate.Types.Descriptors;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Security.Claims;
using System.Threading.RateLimiting;

namespace Conflux.WebApi.Helpers;

internal static class ServiceSetupHelpers {
    public static void SetupAuthentication(WebApplicationBuilder builder) {
        var authBuilder = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options => {
            options.TokenValidationParameters = new() {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = builder.Configuration["Jwt:Issuer"],
                ValidAudience = builder.Configuration["Jwt:Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Secret"] ?? throw new InvalidOperationException("Missing configuration of JWT secret."))),
                ClockSkew = TimeSpan.FromSeconds(30),
            };
            
            options.MapInboundClaims = false;

            options.Events = new() {
                OnMessageReceived = context => {
                    if (context.Request.Cookies.TryGetValue("X-Access-Token", out var token)) {
                        context.Token = token;
                    }
                    
                    return Task.CompletedTask;
                },
                
                OnTokenValidated = async context => {
                    var sessionService = context.HttpContext.RequestServices.GetRequiredService<ISessionService>();
                    
                    if (!Guid.TryParse(context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId) || !Guid.TryParse(context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sid), out Guid sessionId)) {
                        context.Fail("Invalid token claims.");
                        return;
                    }
                    
                    if (!await sessionService.IsSessionValid(userId, sessionId)) {
                        context.Fail("Session has been revoked or expired.");
                    }
                },
            };
        });

        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .PostConfigure<TimeProvider>((options, timeProvider) => {
                options.TimeProvider = timeProvider;

                options.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, parameters) => {
                    var now = timeProvider.GetUtcNow().UtcDateTime;
                    var skew = parameters.ClockSkew;

                    // not yet valid
                    if (notBefore.HasValue && notBefore.Value > now + skew) {
                        return false;
                    }

                    // expired
                    if (expires.HasValue && expires.Value < now - skew) {
                        return false;
                    }

                    // valid
                    return true;
                };
            });
        
        authBuilder.AddIdentityCookies(config => {
            config.ApplicationCookie!.Configure(configOptions => {
                configOptions.LoginPath = "/auth#login";
                configOptions.LogoutPath = "/api/auth/logout";
                configOptions.AccessDeniedPath = "/denied";
            });
        });
        
        builder.Services.AddSingleton<IUserIdProvider, JwtUserIdProvider>();
    }

    public static void SetupAuthorization(WebApplicationBuilder builder) {
        builder.Services.AddAuthorization();
        
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(PolicyNames.EmailVerified, policy => {
                policy.RequireAuthenticatedUser();
                policy.RequireClaim(JwtRegisteredClaimNames.EmailVerified, bool.TrueString);
            })
            .AddPolicy(PolicyNames.UserProfileSetup, policy => {
                policy.RequireAuthenticatedUser();
                policy.RequireClaim("ProfileSetup", bool.TrueString);
            });
    }

    public static void SetupCors(WebApplicationBuilder builder) {
        builder.Services.AddCors(options => {
            options.AddPolicy("FrontendPolicy", policy => {
                var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? throw new InvalidOperationException("Missing configuration of frontend origin at Frontend:Origin.");
        
                policy.WithOrigins(frontendOrigin)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });
    }

    public static void SetupRateLimiters(WebApplicationBuilder builder) {
        builder.Services.AddRateLimiter(options => {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) => {
                context.HttpContext.Response.ContentType = "application/json";

                await context.HttpContext.Response.WriteAsJsonAsync(new ApiResponse(Errors.TooManyRequests()), cancellationToken);
            };

            options.AddPolicy(PolicyNames.CreateServerInvitationLimiter, httpContext => {
                if (httpContext.User.Identity?.IsAuthenticated != true) {
                    return RateLimitPartition.GetNoLimiter("Unauthorized");
                }

                string userId =
                    httpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ??
                    httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value!;
        
                return RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: userId,
                    factory: _ => new() {
                        // allow for 10 invitation create per hour (sliding: 2 per 12 min)
                        PermitLimit = 10,
                        SegmentsPerWindow = 5,
                        Window = TimeSpan.FromHours(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }
                );
            });
        });
    }
    
    public static void SetupGraphQL(WebApplicationBuilder builder) {
        // TODO: Implement this: https://chillicream.com/docs/hotchocolate/performance/automatic-persisted-operations
        builder.Services
            .AddGraphQLServer()
            .AddConvention<INamingConventions, CSharpEnumNamingConventions>()
            .AddWebApiTypes()
            .AddProjections()
            .AddSorting()
            .AddAuthorization()
            .AddFiltering<CustomFilterConvention>()
            .DisableIntrospection(!builder.Environment.IsDevelopment())
            .AddMutationConventions(applyToAllMutations: true)
            .AddMaxExecutionDepthRule(8)
            .AddMaxAllowedFieldCycleDepthRule(defaultCycleLimit: 3)
            .ModifyParserOptions(opt => {
                opt.MaxAllowedFields = 256;
                opt.MaxAllowedRecursionDepth = 8;
                opt.MaxAllowedDirectives = 4;
            })
            .ModifyPagingOptions(options => {
                options.MaxPageSize = 100;
                options.DefaultPageSize = 20;
            })
            .ModifyRequestOptions(options => {
                options.ExecutionTimeout = TimeSpan.FromSeconds(10);
            });
    }
    
    public static void SetupHangfire(WebApplicationBuilder builder) {
        builder.Services.AddHangfire(options => {
            options
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(opt => {
                    opt.UseNpgsqlConnection(builder.Configuration.GetConnectionString("Database"));
                });
        });

        builder.Services.AddHangfireServer(options => {
            options.WorkerCount = Environment.ProcessorCount * 2;
            options.Queues = ["default", "emails"];
        });
    }

    public static void SetupDatabase(WebApplicationBuilder builder) {
        builder.Services.AddSingleton<CreateTimestampInterceptor>();

        builder.Services.AddDbContextFactory<ApplicationDbContext>((services, options) => {
            var createTimestampInterceptor = services.GetRequiredService<CreateTimestampInterceptor>();
    
            options
                .UseNpgsql(builder.Configuration.GetConnectionString("Database"), npgsqlBuilder => {
                    npgsqlBuilder.MigrationsAssembly("Conflux.Infrastructure");
                })
                .AddInterceptors(createTimestampInterceptor);
        });
    }
    
    public static void SetupConfluxServices(WebApplicationBuilder builder) {
        builder.Services
            .AddScoped<ICurrentUserService, CurrentUserService>()
            .AddScoped<IAccountDeleteCacheService, AccountDeleteCacheService>()
            .AddScoped<IConversationAuthorizeService, ConversationAuthorizeService>()
            .AddScoped<IConversationAuthorizeStrategy, DirectConversationAuthorizeStrategy>()
            .AddScoped<IConversationAuthorizeStrategy, ServerConversationAuthorizeStrategy>()
            .AddSingleton<ISessionService, SessionService>()
            .AddScoped<IJwtProvider, JwtProvider>()
            .AddScoped<IJwtStorage, JwtStorage>()
            .AddScoped<IServerMemberAuthorizeInfoProvider, ServerMemberAuthorizeInfoProvider>()
            .AddScoped<IServerMemberAuthorizeInfoCacheService, ServerMemberAuthorizeInfoCacheService>()
            .AddScoped<IServerDefaultRoleAuthorizeProvider, ServerDefaultRoleAuthorizeProvider>()
            .AddScoped<IServerRoleVersioningService, ServerRoleVersioningService>()
            .AddScoped<IConversationMetadataProvider, ConversationMetadataProvider>()
            .AddSingleton<IEmailQueue, EmailQueue>()
            .AddSingleton<IEmailSender, EmailSender>()
            .AddSingleton<IEmailJob, EmailJob>()
            .AddScoped<IAuthMailService, AuthMailService>()
            .AddScoped<IPresenceCacheService, PresenceCacheService>()
            .AddScoped<IPresenceService, PresenceService>()
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .AddScoped<IDirectConversationProvider, DirectConversationProvider>()
            .AddScoped<IConversationParticipantsProvider, ConversationParticipantsProvider>()
            .AddScoped<IServerEmojiCacheService, ServerEmojiCacheService>()
            .AddScoped<IServerEmojiProvider, ServerEmojiProvider>()
            .AddScoped<IServerMemberRepository, ServerMemberRepository>()
            .AddScoped<IUserRepository, UserRepository>()
            .AddScoped<IFriendRequestRepository, FriendRequestRepository>()
            .AddScoped<IConversationRepository, ConversationRepository>()
            .AddScoped<IConversationParticipantRepository, ConversationParticipantRepository>()
            .AddScoped<IMessageRepository, MessageRepository>()
            .AddScoped<IMediaItemRepository, MediaItemRepository>()
            .AddScoped<ICommunityServerRepository, CommunityServerRepository>()
            .AddScoped<IChannelCategoryRepository, ChannelCategoryRepository>()
            .AddScoped<IInvitationRepository, InvitationRepository>()
            .AddScoped<ICommunityServerRoleRepository, CommunityServerRoleRepository>()
            .AddScoped<IChannelRepository, ChannelRepository>()
            .AddScoped<IServerModerationLogRepository, ServerModerationLogRepository>()
            .AddScoped<ICallingService, CallingService>()
            .AddScoped<IUserAccountDeletionRepository, UserAccountDeletionRepository>()
            .AddScoped<INotificationRepository, NotificationRepository>()
            .AddScoped<IEmojiRepository, EmojiRepository>()
            .AddScoped<IMessageReactionRepository, MessageReactionRepository>()
            .AddScoped<IMessageReactionBatcher, MessageReactionBatcher>()
            .AddSingleton<JoinTracker>()
            .AddSingleton<IConnectionTracker, ConnectionTracker>()
            .AddScoped<ITypingIndicatorService, TypingIndicatorService>();
    }

    public static void SetupMediaServices(WebApplicationBuilder builder) {
        builder.Services.AddSingleton<IAmazonS3>((services) => {
            var s3Options = services.GetRequiredService<IOptions<S3Options>>().Value;
    
            var config = new AmazonS3Config {
                ServiceURL = s3Options.Endpoint,
                ForcePathStyle = true,
                AuthenticationRegion = s3Options.Region,
                UseHttp = !s3Options.Endpoint.StartsWith("https"),
            };
    
            return new AmazonS3Client(s3Options.AccessKey, s3Options.SecretKey, config);
        });

        builder.Services.AddKeyedSingleton<IAmazonS3>("PreSignS3", (services, key) => {
            var s3Options = services.GetRequiredService<IOptions<S3Options>>().Value;
    
            var config = new AmazonS3Config {
                ServiceURL = s3Options.PreSignEndpoint,
                ForcePathStyle = true,
                AuthenticationRegion = s3Options.Region,
                UseHttp = !s3Options.PreSignEndpoint.StartsWith("https"),
            };
    
            return new AmazonS3Client(s3Options.AccessKey, s3Options.SecretKey, config);
        });

        builder.Services
            .AddSingleton<IBlobStorage, BlobStorage>()
            .AddSingleton<IUserMediaService, UserMediaService>()
            .AddSingleton<IServerMediaService, ServerMediaService>()
            .AddSingleton<IMessageMediaService, MessageMediaService>()
            .AddSingleton<IEmojiMediaService, EmojiMediaService>();
    }

    public static void SetupOpenApiAndSwagger(WebApplicationBuilder builder) {
        if (!builder.Environment.IsDevelopment()) return;
        
        builder.Services.AddOpenApi(options => {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_2;
    
            options.AddSchemaTransformer<OpenApiSchemaTransformer>();
            options.AddDocumentTransformer<OpenApiDocumentTransformer>();
        });
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options => {
            options.SchemaFilter<OptionalSchemaFilter>();
    
            options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "JWT Authorization header using the Bearer scheme.",
            });
            options.AddSecurityRequirement(document => new() {
                [new("bearer", document)] = []
            });
        });
    }
}