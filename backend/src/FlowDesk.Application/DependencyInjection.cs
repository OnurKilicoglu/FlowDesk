using FlowDesk.Application.Auth;
using FlowDesk.Application.Profile;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FlowDesk.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();
        services.AddScoped<SessionIssuer>();
        services.AddScoped<AuthService>();
        services.AddScoped<ProfileService>();
        return services;
    }
}
