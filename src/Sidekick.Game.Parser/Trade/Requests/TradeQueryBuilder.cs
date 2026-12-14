using System.Text.Json;
using System.Text.Json.Serialization;
using Sidekick.Game.ItemDefinitions;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Trade.Requests.Models;
namespace Sidekick.Game.Parser.Trade.Requests;

/// <summary>
/// Builds the body of a trade search request from an item and its filters, without any network access, so the
/// request can be checked by tests.
/// </summary>
public static class TradeQueryBuilder
{
    /// <summary>
    /// The serializer options the trade API expects: camel case names, no null values, enums as camel case strings.
    /// </summary>
    public static JsonSerializerOptions JsonSerializerOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase),
        },
    };

    /// <summary>
    /// Creates the search request for the item, with every filter applied in order.
    /// </summary>
    public static QueryRequest Build(Item item, IEnumerable<TradeFilter>? filters)
    {
        var query = GetQueryFromDefinition(item.TradeItem);

        foreach (var filter in filters ?? [])
        {
            filter.PrepareTradeRequest(query, item);
        }

        return new QueryRequest()
        {
            Query = query,
        };
    }

    /// <summary>
    /// Serializes the request the way it is sent to the trade API.
    /// </summary>
    public static string Serialize(QueryRequest request, bool indented = false)
    {
        if (!indented) return JsonSerializer.Serialize(request, JsonSerializerOptions);

        var options = new JsonSerializerOptions(JsonSerializerOptions)
        {
            WriteIndented = true,
        };
        return JsonSerializer.Serialize(request, options);
    }

    private static Query GetQueryFromDefinition(TradeItem? tradeItem)
    {
        var query = new Query();

        if (!string.IsNullOrEmpty(tradeItem?.Discriminator))
        {
            query.Type = new TypeDiscriminator()
            {
                Option = tradeItem.Type,
                Discriminator = tradeItem.Discriminator,
            };
        }
        else
        {
            query.Type = tradeItem?.Type;
        }

        if (tradeItem?.Category == "monster" && !string.IsNullOrEmpty(tradeItem.Name))
        {
            query.Term = tradeItem.Name;
            query.Type = null;
        }
        else if (!string.IsNullOrEmpty(tradeItem?.Name))
        {
            query.Name = tradeItem.Name;
        }

        return query;
    }
}
