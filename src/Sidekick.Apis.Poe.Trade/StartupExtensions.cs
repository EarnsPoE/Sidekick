using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sidekick.Apis.Poe.Trade.Authentication;
using Sidekick.Apis.Poe.Trade.Clients;

namespace Sidekick.Apis.Poe.Trade;

public static class StartupExtensions
{
    public static IServiceCollection AddSidekickPoeTradeApi(this IServiceCollection services)
    {
        services.TryAddTransient<TradeApiHandler>();

        services.AddHttpClient(TradeApiHandler.ClientName)
            // The cookies saved from the login window are set on each request. The handler must not add the cookies it
            // receives, such as the session the website starts for a request it considers signed out.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false })
            .AddHttpMessageHandler<TradeApiHandler>();

        services.TryAddSingleton<IItemTradeService, ItemTradeService>();
        services.TryAddSingleton<IAuthenticationService, AuthenticationService>();

        return services;
    }
}
