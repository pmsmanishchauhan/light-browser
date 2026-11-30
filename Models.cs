using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media;
using Microsoft.Web.WebView2.Wpf;

namespace LightBrowser;

public class Profile : INotifyPropertyChanged
{
    string _name = "";
    string _color = "#4F8EF7";
    string _group = "";
    string _notes = "";
    string _proxy = "";
    DateTime? _lastUsed;

    public Profile() => Tabs.CollectionChanged += (_, _) => Changed(nameof(IsOpen));

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    public string Name
    {
        get => _name;
        set { _name = value; Changed(nameof(Name)); Changed(nameof(Initial)); }
    }

    // First letter, shown in the coloured avatar in the profile list.
    [JsonIgnore]
    public string Initial => Name.Trim().Length > 0 ? char.ToUpperInvariant(Name.Trim()[0]).ToString() : "?";

    public string Color
    {
        get => _color;
        set { _color = value; Changed(nameof(Color)); Changed(nameof(Brush)); }
    }

    public List<string> HomeUrls { get; set; } = new();

    // Tabs that were open when the app last closed; restored the next time the profile is opened.
    public List<string> OpenUrls { get; set; } = new();

    // How many of the first OpenUrls were pinned tabs (pinned tabs are always the first ones).
    public int PinnedCount { get; set; }

    public string Group
    {
        get => _group;
        set { _group = value; Changed(nameof(Group)); Changed(nameof(GroupName)); }
    }

    public string Notes
    {
        get => _notes;
        set { _notes = value; Changed(nameof(Notes)); Changed(nameof(Tip)); }
    }

    // UTC time the profile was last opened.
    public DateTime? LastUsed
    {
        get => _lastUsed;
        set { _lastUsed = value; Changed(nameof(LastUsed)); Changed(nameof(Tip)); }
    }

    // In Trash: hidden from the profile list, logins kept until "Delete forever".
    public bool IsDeleted { get; set; }

    // This profile's own search engine (an id from SearchEngines.All), or empty to use the app default.
    public string SearchEngine { get; set; } = "";

    // Optional proxy this profile's traffic goes through (see ProxySpec), with its sign-in details.
    // The password is stored encrypted; ProxyPassword reads and writes it as plain text in memory only.
    public string Proxy
    {
        get => _proxy;
        set { _proxy = value ?? ""; Changed(nameof(Proxy)); Changed(nameof(Tip)); }
    }

    public string ProxyUser { get; set; } = "";

    public string ProxyPasswordProtected { get; set; } = "";

    [JsonIgnore]
    public string ProxyPassword
    {
        get => ProxySecret.Unprotect(Id, ProxyPasswordProtected);
        set => ProxyPasswordProtected = ProxySecret.Protect(Id, value);
    }

    // The parsed proxy, or null when the profile connects directly (or the saved text is unusable).
    [JsonIgnore]
    public ProxySpec? ProxySpec => ProxySpec.Parse(Proxy);

    [JsonIgnore]
    public string GroupName => string.IsNullOrWhiteSpace(Group) ? "Ungrouped" : Group;

    // Hover text in the profile list: notes plus when it was last used. Null when there is neither.
    [JsonIgnore]
    public string? Tip
    {
        get
        {
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(Notes)) lines.Add(Notes.Trim());
            if (ProxySpec is { } px) lines.Add($"Proxy: {px.Host}:{px.Port}");
            if (LastUsed is { } t) lines.Add($"Last used {t.ToLocalTime():d MMM yyyy, HH:mm}");
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }
    }

    // True once the profile has been opened this run (it has tabs); drives the green dot.
    [JsonIgnore]
    public bool IsOpen => Tabs.Count > 0;

    [JsonIgnore]
    public Brush Brush => new BrushConverter().ConvertFromString(Color) as Brush ?? Brushes.Gray;

    // WebView2 profile names allow limited characters, so use the id rather than the display name.
    [JsonIgnore]
    public string WebViewProfileName => "p" + Id;

    [JsonIgnore]
    public ObservableCollection<BrowserTab> Tabs { get; } = new();

    [JsonIgnore]
    public BrowserTab? Active { get; set; }

    // A new profile with the same name, group, colour, notes and home pages. Logins and site data
    // are deliberately not copied: the copy starts signed out, with its own isolated storage.
    // The copy is named "<name> (copy)", then "(copy 2)", "(copy 3)"... avoiding names already in use.
    public Profile Duplicate(IEnumerable<string>? existingNames = null)
    {
        var baseName = Name.Trim();
        while (System.Text.RegularExpressions.Regex.IsMatch(baseName, @" \(copy(?: \d+)?\)$"))
            baseName = System.Text.RegularExpressions.Regex.Replace(baseName, @" \(copy(?: \d+)?\)$", "");
        var taken = new HashSet<string>(existingNames ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        var name = baseName + " (copy)";
        for (var n = 2; taken.Contains(name); n++) name = $"{baseName} (copy {n})";
        return new Profile
        {
            Name = name, Color = Color, Group = Group, Notes = Notes, HomeUrls = new List<string>(HomeUrls), SearchEngine = SearchEngine,
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class BrowserTab : INotifyPropertyChanged
{
    string _title = "New tab";
    WebView2? _view;
    bool _isLoading, _isPinned, _isPlayingAudio, _isMuted;

    void Changed(params string[] names)
    {
        foreach (var n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    // View is null for a restored tab that has not been opened yet, or one unloaded to save memory; it costs no memory
    // until selected.
    public WebView2? View
    {
        get => _view;
        set { _view = value; Changed(nameof(IsSleeping)); }
    }

    // True while the tab's page is not loaded (shown dimmed, as in Brave).
    public bool IsSleeping => _view == null;

    // Pinned tabs sit at the start of the strip as small icons and have no close button.
    public bool IsPinned
    {
        get => _isPinned;
        set { _isPinned = value; Changed(nameof(IsPinned)); }
    }

    // The tab this one was opened from (a link, popup or "open in new tab"); a new tab is placed next to it.
    public BrowserTab? OpenedBy { get; set; }

    public bool IsPlayingAudio
    {
        get => _isPlayingAudio;
        set { _isPlayingAudio = value; Changed(nameof(IsPlayingAudio), nameof(ShowAudio)); }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set { _isMuted = value; Changed(nameof(IsMuted), nameof(ShowAudio)); }
    }

    // The speaker icon is shown while the tab plays sound or is muted.
    public bool ShowAudio => _isPlayingAudio || _isMuted;

    // What a screen reader (and the UI tests) call the tab.
    public override string ToString() => _title;

    public string? PendingUrl { get; set; }

    // Id of the YouTube ad script registered for this tab's current page engine, so the Blocking button can remove it.
    public string? AdScriptId { get; set; }

    // The site's icon, shown on the tab. Kept while the tab is unloaded.
    ImageSource? _favicon;
    public ImageSource? Favicon
    {
        get => _favicon;
        set { _favicon = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Favicon))); }
    }

    // Last known address, kept so the tab can be restored even if its WebView2 died.
    public string? LastUrl { get; set; }

    public bool IsLoading
    {
        get => _isLoading;
        set { if (_isLoading == value) return; _isLoading = value; Changed(nameof(IsLoading)); }
    }

    // A tab opened in the background (Ctrl/middle-click) is not unloaded before it has had time to start loading.
    public DateTime ProtectedUntil { get; set; }

    // Consecutive renderer crashes without a successful load; stops endless auto-reload.
    public int Crashes { get; set; }

    // Last time this tab was on screen; the memory trimmer unloads the oldest first.
    public DateTime LastShown { get; set; } = DateTime.UtcNow;

    public string Title
    {
        get => _title;
        set { _title = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public class ProfileStore
{
    // Data folder. LIGHTBROWSER_HOME overrides it (portable use, and isolated test runs).
    public static string Root =>
        Environment.GetEnvironmentVariable("LIGHTBROWSER_HOME") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LightBrowser");

    // One shared WebView2 environment: all profiles live under it and share browser processes.
    public static string DataDir => Path.Combine(Root, "WebView2Data");

    // Profiles that use a proxy run in their own engine and data folder (see ProxySpec.FolderName).
    public static string DataDirFor(ProxySpec? proxy) => proxy == null ? DataDir : Path.Combine(Root, proxy.FolderName);

    public static string FilePath => Path.Combine(Root, "profiles.json");

    public ObservableCollection<Profile> Profiles { get; } = new();

    // An unreadable profiles.json is moved aside and the backup used; the original is never overwritten
    // by an empty list, so a bad file cannot wipe your profiles.
    public static ProfileStore Load()
    {
        var store = new ProfileStore();
        var list = SafeFile.Read(FilePath, json => JsonSerializer.Deserialize<List<Profile>>(json));
        foreach (var p in list ?? new List<Profile>()) store.Profiles.Add(p);
        return store;
    }

    // False if the disk write failed (full disk, locked file); the in-memory profiles are unaffected.
    public bool Save()
    {
        try
        {
            SafeFile.Write(FilePath, JsonSerializer.Serialize(Profiles, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
