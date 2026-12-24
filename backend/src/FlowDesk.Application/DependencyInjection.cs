using FlowDesk.Application.Activity;
using FlowDesk.Application.Auth;
using FlowDesk.Application.Customers;
using FlowDesk.Application.Dashboard;
using FlowDesk.Application.Notifications;
using FlowDesk.Application.Profile;
using FlowDesk.Application.Projects;
using FlowDesk.Application.Tasks;
using FlowDesk.Application.Workspaces;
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
        services.AddScoped<WorkspaceService>();
        services.AddScoped<MemberService>();
        services.AddScoped<InvitationService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<ProjectService>();
        services.AddScoped<TaskService>();
        services.AddScoped<ActivityRecorder>();
        services.AddScoped<ActivityService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<DashboardService>();
        return services;
    }
}
