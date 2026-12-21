using Conflux.Application.Features.Server;
using FluentValidation;
using ServiceScan.SourceGenerator;

namespace Conflux.WebApi.Extensions;

internal static partial class ServiceExtensions {
    [GenerateServiceRegistrations(AssignableTo = typeof(IValidator<>), FromAssemblyOf = typeof(KickServerMemberCommandValidator), Lifetime = ServiceLifetime.Singleton)]
    public static partial IServiceCollection AddValidators(this IServiceCollection services);
}