using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade.Clients;
using Sidekick.Apis.Poe.Trade.Clients.Models;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Providers;
using Sidekick.Game.Providers.Languages;
namespace Sidekick.Apis.Poe.Trade;

public class ItemTradeService
(
    ILogger<ItemTradeService> logger,
    ICurrentGameLanguage currentGameLanguage,
    IHttpClientFactory httpClientFactory,
    LeagueProvider leagueProvider
) : IItemTradeService
{
    private static JsonSerializerOptions JsonSerializerOptions => TradeQueryBuilder.JsonSerializerOptions;

    public async Task<TradeSearchResult> Search(Item item, List<TradeFilter>? filters = null)
    {
        try
        {
            logger.LogInformation("[Trade API] Querying Trade API.");

            var request = TradeQueryBuilder.Build(item, filters);
            var uri = new Uri($"{currentGameLanguage.Language.GetTradeApiBaseUrl(item.Game)}search/{GetTradeLeagueSegment(item.Game)}");
            var json = TradeQueryBuilder.Serialize(request);

            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            using var httpClient = httpClientFactory.CreateClient(TradeApiHandler.ClientName);
            var response = await httpClient.PostAsync(uri, body);

            var content = await response.Content.ReadAsStreamAsync();
            var result = await JsonSerializer.DeserializeAsync<TradeSearchResult?>(content, JsonSerializerOptions);
            if (result != null) return result;
        }
        catch (SidekickException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[Trade API] Exception thrown while querying trade api.");
        }

        throw new ApiErrorException();
    }

    public async Task<List<TradeResult>> GetResults(GameType game, string queryId, List<string> ids)
    {
        try
        {
            logger.LogInformation($"[Trade API] Fetching Trade API Listings from Query {queryId}.");

            using var httpClient = httpClientFactory.CreateClient(TradeApiHandler.ClientName);
            var response = await httpClient.GetAsync(currentGameLanguage.Language.GetTradeApiBaseUrl(game) + "fetch/" + string.Join(",", ids) + "?query=" + queryId);
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var content = await response.Content.ReadAsStreamAsync();
            var result = await JsonSerializer.DeserializeAsync<FetchResult<TradeResult?>>(content, JsonSerializerOptions);
            if (result == null)
            {
                return [];
            }

            return result.Result.Where(x => x != null).ToList()!;
        }
        catch (SidekickException ex) when (ex is not ApiErrorException)
        {
            // Has a specific message, such as the time left in a lockout.
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, $"[Trade API] Exception thrown when fetching trade API listings from Query {queryId}.");
            throw new SidekickException("Sidekick could not fetch the listings from the trade API.");
        }
    }

    public async Task<Uri> GetTradeUri(GameType game, string queryId)
    {
        var baseUri = new Uri(currentGameLanguage.Language.GetTradeBaseUrl(game) + "search/");
        return new Uri(baseUri, $"{GetTradeLeagueSegment(game)}/{queryId}");
    }

    private string GetTradeLeagueSegment(GameType game)
    {
        var league = leagueProvider.Current;
        if (game != GameType.Poe2 || !currentGameLanguage.IsChinese())
        {
            return Uri.EscapeDataString(league.Id);
        }

        var taiwanTradeId = league.TaiwanTradeId;
        if (string.IsNullOrWhiteSpace(taiwanTradeId))
        {
            logger.LogWarning("[Trade API] Missing Taiwan trade league ID for {LeagueId}.", league.Id);
            throw new ApiErrorException();
        }

        return Uri.EscapeDataString(taiwanTradeId);
    }
}
