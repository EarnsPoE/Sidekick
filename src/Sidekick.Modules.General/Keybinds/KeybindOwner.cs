namespace Sidekick.Modules.General.Keybinds;

/// <summary>
/// The keybind part of list settings like chat commands and regex hotkeys, read without referencing their modules.
/// </summary>
public class KeybindOwner
{
    /// <summary>
    /// The keybind of the entry.
    /// </summary>
    public string? Key { get; set; }
}
