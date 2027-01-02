namespace Sidekick.Common.Settings;

public static class SettingKeys
{
    public const string Version = nameof(Version);

    public const string OpenHomeOnLaunch = nameof(OpenHomeOnLaunch);
    public const string SilentStart = nameof(SilentStart);
    public const string Zoom = nameof(Zoom);

    // Cloudflare settings
    public const string CloudflareUserAgent = nameof(CloudflareUserAgent);

    public const string LanguageParser = nameof(LanguageParser);
    public const string LanguageUi = nameof(LanguageUi);
    public const string LeagueId = nameof(LeagueId);
    public const string LeaguesHash = nameof(LeaguesHash);

    public const string KeyClose = nameof(KeyClose);
    public const string KeyFindItems = nameof(KeyFindItems);
    public const string KeyOpenPriceCheck = nameof(KeyOpenPriceCheck);
    public const string KeyOpenWiki = nameof(KeyOpenWiki);
    public const string KeyOpenInCraftOfExile = nameof(KeyOpenInCraftOfExile);

    /// <summary>
    /// Opens the poe2db modifier page of the hovered item's class.
    /// </summary>
    public const string KeyOpenPoeDbModifiers = nameof(KeyOpenPoeDbModifiers);

    public const string MouseWheelNavigateStash = nameof(MouseWheelNavigateStash);
    public const string MouseWheelNavigateStashReverse = nameof(MouseWheelNavigateStashReverse);

    public const string EscapeClosesOverlays = nameof(EscapeClosesOverlays);
    public const string RetainClipboard = nameof(RetainClipboard);
    public const string ChatCommands = nameof(ChatCommands);
    public const string PreferredWiki = nameof(PreferredWiki);
    public const string RegexHotkeys = nameof(RegexHotkeys);

    public const string OverlayCloseWithMouse = nameof(OverlayCloseWithMouse);

    public const string PriceCheckPredictionEnabled = nameof(PriceCheckPredictionEnabled);
    public const string PriceCheckCompactMode = nameof(PriceCheckCompactMode);

    /// <summary>
    /// Whether the price check copies the item with Ctrl+Alt+C, which adds the prefix/suffix and corruption headers the
    /// open affix and corruption filters need.
    /// </summary>
    public const string PriceCheckAdvancedCopy = nameof(PriceCheckAdvancedCopy);

    /// <summary>
    /// Whether trade requests go through the rate limit governor of PoE Pricing Genie while it is running.
    /// </summary>
    public const string TradeShareLimitsWithGenie = nameof(TradeShareLimitsWithGenie);

    /// <summary>
    /// The time until which the trade website refuses requests, so a restart does not forget a lockout.
    /// </summary>
    public const string TradeBlockedUntil = nameof(TradeBlockedUntil);

    public const string SaveWindowPositions = nameof(SaveWindowPositions);

    public const string WealthItemTotalMinimum = nameof(WealthItemTotalMinimum);
}
