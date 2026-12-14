using Sidekick.Apis.PoeDb;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Settings.Input;
using Sidekick.Game.Parser;
namespace Sidekick.Modules.General.Keybinds;

/// <summary>
/// Opens the poe2db modifier page (with the modifier calculator) of the hovered item's class.
/// </summary>
public class OpenPoeDbModifiersKeybindHandler(
    IClipboardProvider clipboardProvider,
    ISettingsService settingsService,
    IProcessProvider processProvider,
    ItemParser itemParser,
    IInputProvider input,
    IPoeDbClient poeDbClient) : KeybindHandler(settingsService, SettingKeys.KeyOpenPoeDbModifiers)
{
    /// <summary>
    /// The default keybind, as in the Awakened PoE Trade fork.
    /// </summary>
    public const string DefaultKeybind = "Alt+M";

    /// <summary>
    /// Keybind settings that hold a single keybind.
    /// </summary>
    private static readonly string[] OtherKeybindSettings =
    [
        SettingKeys.KeyClose,
        SettingKeys.KeyFindItems,
        SettingKeys.KeyOpenPriceCheck,
        SettingKeys.KeyOpenWiki,
        SettingKeys.KeyOpenInCraftOfExile,
    ];

    /// <summary>
    /// Keybind settings that hold a list of entries with a Key, like chat commands.
    /// </summary>
    private static readonly string[] OtherKeybindListSettings =
    [
        SettingKeys.ChatCommands,
        SettingKeys.RegexHotkeys,
    ];

    private readonly ISettingsService settingsService = settingsService;

    /// <summary>
    /// The default only applies when no other keybind already uses it, so an update doesn't take over a key someone
    /// already set up (for example a chat command on Alt+M). A keybind the user chose here always applies.
    /// </summary>
    protected override async Task<List<string?>> GetKeybinds()
    {
        var keybind = await settingsService.GetStringAsync(SettingKeys.KeyOpenPoeDbModifiers);
        if (string.IsNullOrEmpty(keybind)) return [];

        var isDefault = !await settingsService.IsSettingModifiedAsync(SettingKeys.KeyOpenPoeDbModifiers);
        if (isDefault && await IsUsedElsewhere(keybind)) return [];

        return [keybind];
    }

    private async Task<bool> IsUsedElsewhere(string keybind)
    {
        foreach (var key in OtherKeybindSettings)
        {
            if (string.Equals(await settingsService.GetStringAsync(key), keybind, StringComparison.OrdinalIgnoreCase)) return true;
        }

        foreach (var key in OtherKeybindListSettings)
        {
            var entries = await settingsService.GetObjectAsync<List<KeybindOwner>>(key) ?? [];
            if (entries.Any(x => string.Equals(x.Key, keybind, StringComparison.OrdinalIgnoreCase))) return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public override bool IsValid(string _) => processProvider.IsPathOfExileInFocus;

    /// <inheritdoc/>
    public override async Task Execute(string keybind)
    {
        var text = await clipboardProvider.Copy();
        if (text == null)
        {
            await input.PressKey(keybind);
            return;
        }

        var item = itemParser.ParseItem(text);
        poeDbClient.OpenModifiers(item);
    }
}
