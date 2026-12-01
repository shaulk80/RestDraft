using System.Globalization;
using RestDraft.Application.Abstractions;
using RestDraft.Domain.Results;

namespace RestDraft.Application.Settings;

// Maps AppSettings to keys of the settings table. A missing or unreadable value falls back to the default,
// so one bad row cannot stop requests from being sent.
public sealed class AppSettingsStorage
{
    private const string TimeoutKey = "http.timeoutSeconds";
    private const string FollowRedirectsKey = "http.followRedirects";
    private const string MaxRedirectsKey = "http.maxRedirects";
    private const string VerifySslKey = "http.verifySsl";
    private const string ProxyUrlKey = "http.proxyUrl";
    private const string OpenOnSingleClickKey = "ui.openOnSingleClick";
    private const string ThemeKey = "ui.theme";
    private const string SidebarWidthKey = "ui.sidebarWidth";
    private const string ResponseWidthKey = "ui.responseWidth";
    private const string SidebarVisibleKey = "ui.sidebarVisible";
    private const string ResponseVisibleKey = "ui.responseVisible";
    private const string TopBarVisibleKey = "ui.topBarVisible";
    private const string TrackActiveRequestKey = "ui.trackActiveRequest";
    private const string WindowWidthKey = "ui.windowWidth";
    private const string WindowHeightKey = "ui.windowHeight";
    private const string WindowMaximizedKey = "ui.windowMaximized";
    private const string LastImportUrlKey = "import.lastUrl";
    private const string LastImportBaseUrlKey = "import.lastBaseUrl";
    private const string SingleCollectionTreeKey = "ui.singleCollectionTree";
    private const string ShownCollectionIdKey = "ui.shownCollectionId";

    private readonly ISettingsStore _store;

    public AppSettingsStorage(ISettingsStore store)
    {
        _store = store;
    }

    public async Task<Result<AppSettings>> LoadAsync(CancellationToken cancellationToken)
    {
        var defaults = AppSettings.Default;
        var timeout = await ReadAsync(TimeoutKey, cancellationToken);
        var follow = await ReadAsync(FollowRedirectsKey, cancellationToken);
        var maxRedirects = await ReadAsync(MaxRedirectsKey, cancellationToken);
        var verify = await ReadAsync(VerifySslKey, cancellationToken);
        var proxy = await ReadAsync(ProxyUrlKey, cancellationToken);
        var singleClick = await ReadAsync(OpenOnSingleClickKey, cancellationToken);
        var theme = await ReadAsync(ThemeKey, cancellationToken);
        var sidebarWidth = await ReadAsync(SidebarWidthKey, cancellationToken);
        var responseWidth = await ReadAsync(ResponseWidthKey, cancellationToken);
        var sidebarVisible = await ReadAsync(SidebarVisibleKey, cancellationToken);
        var responseVisible = await ReadAsync(ResponseVisibleKey, cancellationToken);
        var topBarVisible = await ReadAsync(TopBarVisibleKey, cancellationToken);
        var trackActiveRequest = await ReadAsync(TrackActiveRequestKey, cancellationToken);
        var windowWidth = await ReadAsync(WindowWidthKey, cancellationToken);
        var windowHeight = await ReadAsync(WindowHeightKey, cancellationToken);
        var windowMaximized = await ReadAsync(WindowMaximizedKey, cancellationToken);
        var lastImportUrl = await ReadAsync(LastImportUrlKey, cancellationToken);
        var lastImportBaseUrl = await ReadAsync(LastImportBaseUrlKey, cancellationToken);
        var singleCollectionTree = await ReadAsync(SingleCollectionTreeKey, cancellationToken);
        var shownCollectionId = await ReadAsync(ShownCollectionIdKey, cancellationToken);

        var reads = new[]
        {
            timeout, follow, maxRedirects, verify, proxy, singleClick, theme, sidebarWidth, responseWidth,
            sidebarVisible, responseVisible, topBarVisible, trackActiveRequest, windowWidth, windowHeight, windowMaximized,
            lastImportUrl, lastImportBaseUrl, singleCollectionTree, shownCollectionId,
        };
        var failed = reads.FirstOrDefault(read => !read.IsSuccess);
        if (failed is not null)
        {
            return Result<AppSettings>.Failure(failed.Error!);
        }

        return Result<AppSettings>.Success(new AppSettings
        {
            TimeoutSeconds = ParseInt(timeout.Value, defaults.TimeoutSeconds),
            FollowRedirects = ParseBool(follow.Value, defaults.FollowRedirects),
            MaxRedirects = ParseInt(maxRedirects.Value, defaults.MaxRedirects),
            VerifySsl = ParseBool(verify.Value, defaults.VerifySsl),
            ProxyUrl = proxy.Value ?? defaults.ProxyUrl,
            OpenOnSingleClick = ParseBool(singleClick.Value, defaults.OpenOnSingleClick),
            Theme = ParseTheme(theme.Value, defaults.Theme),
            SidebarWidth = ParseInt(sidebarWidth.Value, defaults.SidebarWidth),
            ResponseWidth = ParseInt(responseWidth.Value, defaults.ResponseWidth),
            SidebarVisible = ParseBool(sidebarVisible.Value, defaults.SidebarVisible),
            ResponseVisible = ParseBool(responseVisible.Value, defaults.ResponseVisible),
            TopBarVisible = ParseBool(topBarVisible.Value, defaults.TopBarVisible),
            TrackActiveRequest = ParseBool(trackActiveRequest.Value, defaults.TrackActiveRequest),
            WindowWidth = ParseInt(windowWidth.Value, defaults.WindowWidth),
            WindowHeight = ParseInt(windowHeight.Value, defaults.WindowHeight),
            WindowMaximized = ParseBool(windowMaximized.Value, defaults.WindowMaximized),
            LastImportUrl = lastImportUrl.Value ?? defaults.LastImportUrl,
            LastImportBaseUrl = lastImportBaseUrl.Value ?? defaults.LastImportBaseUrl,
            ShowSingleCollection = ParseBool(singleCollectionTree.Value, defaults.ShowSingleCollection),
            ShownCollectionId = ParseId(shownCollectionId.Value),
        });
    }

    public async Task<Result> SaveAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>
        {
            [TimeoutKey] = settings.TimeoutSeconds.ToString(CultureInfo.InvariantCulture),
            [FollowRedirectsKey] = settings.FollowRedirects.ToString(CultureInfo.InvariantCulture),
            [MaxRedirectsKey] = settings.MaxRedirects.ToString(CultureInfo.InvariantCulture),
            [VerifySslKey] = settings.VerifySsl.ToString(CultureInfo.InvariantCulture),
            [ProxyUrlKey] = settings.ProxyUrl,
            [OpenOnSingleClickKey] = settings.OpenOnSingleClick.ToString(CultureInfo.InvariantCulture),
            [ThemeKey] = settings.Theme.ToString(),
            [SidebarWidthKey] = settings.SidebarWidth.ToString(CultureInfo.InvariantCulture),
            [ResponseWidthKey] = settings.ResponseWidth.ToString(CultureInfo.InvariantCulture),
            [SidebarVisibleKey] = settings.SidebarVisible.ToString(CultureInfo.InvariantCulture),
            [ResponseVisibleKey] = settings.ResponseVisible.ToString(CultureInfo.InvariantCulture),
            [TopBarVisibleKey] = settings.TopBarVisible.ToString(CultureInfo.InvariantCulture),
            [TrackActiveRequestKey] = settings.TrackActiveRequest.ToString(CultureInfo.InvariantCulture),
            [WindowWidthKey] = settings.WindowWidth.ToString(CultureInfo.InvariantCulture),
            [WindowHeightKey] = settings.WindowHeight.ToString(CultureInfo.InvariantCulture),
            [WindowMaximizedKey] = settings.WindowMaximized.ToString(CultureInfo.InvariantCulture),
            [LastImportUrlKey] = settings.LastImportUrl,
            [LastImportBaseUrlKey] = settings.LastImportBaseUrl,
            [SingleCollectionTreeKey] = settings.ShowSingleCollection.ToString(CultureInfo.InvariantCulture),
            [ShownCollectionIdKey] = settings.ShownCollectionId?.ToString() ?? string.Empty,
        };

        foreach (var (key, value) in values)
        {
            var saved = await _store.SetAsync(key, value, cancellationToken);
            if (!saved.IsSuccess)
            {
                return saved;
            }
        }

        return Result.Success();
    }

    private static int ParseInt(string? text, int fallback)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    }

    private static ThemePreference ParseTheme(string? text, ThemePreference fallback)
    {
        return Enum.TryParse<ThemePreference>(text, out var value) && Enum.IsDefined(value) ? value : fallback;
    }

    private static Guid? ParseId(string? text)
    {
        return Guid.TryParse(text, out var value) ? value : null;
    }

    private static bool ParseBool(string? text, bool fallback)
    {
        return bool.TryParse(text, out var value) ? value : fallback;
    }

    private Task<Result<string?>> ReadAsync(string key, CancellationToken cancellationToken)
    {
        return _store.GetAsync(key, cancellationToken);
    }
}
