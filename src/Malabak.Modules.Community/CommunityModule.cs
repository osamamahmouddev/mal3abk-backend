using Malabak.Modules.Community.Application;
using Malabak.Modules.Community.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Malabak.Modules.Community;

public static class CommunityModule
{
    public const string Schema = "community";

    public static IServiceCollection AddCommunityModule(
        this IServiceCollection services,
        ChatOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.AddSingleton(options);
        services.AddScoped<IChatRealtimeBroadcaster, NoopChatRealtimeBroadcaster>();
        services.AddScoped<Infrastructure.Services.ChatService>();
        services.AddScoped<Infrastructure.Jobs.ChatMessageRetentionJob>();

        return services;
    }
}
