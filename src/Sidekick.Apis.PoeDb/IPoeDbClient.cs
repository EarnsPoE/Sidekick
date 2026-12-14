using Sidekick.Game.Parser.Items;
namespace Sidekick.Apis.PoeDb;

public interface IPoeDbClient
{
    void OpenWebsite(Item item);

    /// <summary>
    /// Opens the poe2db modifier page of the item's class, or the item's own page when there is none.
    /// </summary>
    void OpenModifiers(Item item);

    /// <summary>
    /// Gets the modifier page of the item's class, or null when poe2db has none for it.
    /// </summary>
    Uri? GetModifiersUri(Item item);
}
