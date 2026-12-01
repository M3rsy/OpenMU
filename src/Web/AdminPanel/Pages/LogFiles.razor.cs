// <copyright file="LogFiles.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.IO;
using System.Threading;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using static MUnique.OpenMU.Web.AdminPanel.Services.LogLineParser;

/// <summary>
/// The page which shows the log files of the server and tails the selected one.
/// </summary>
public partial class LogFiles : IAsyncDisposable
{
    private const int MaxLogLinesToRead = 300;
    private const long LogReadBufferSizeBytes = 102400; // 100 KB
    private const int LiveUpdateIntervalMs = 2000;
    private const string TerminalElementId = "log-terminal";
    private const string JsModulePath = "./_content/MUnique.OpenMU.Web.AdminPanel/Pages/LogFiles.razor.js";

    private static readonly TimeSpan LastHour = TimeSpan.FromHours(1);

    private readonly List<FileInfo> _files = new();
    private FileInfo? _selectedFile;
    private long _lastFileLength;
    private DateTime _lastFileWriteTime;
    private List<LogLine> _logLines = new();
    private List<LogLine> _filteredLines = new();
    private LogLevelCounts _lastHourCounts;
    private int _linesPerMinute;
    private string _searchText = string.Empty;
    private LogLevelFilter _levelFilter = LogLevelFilter.All;
    private bool _liveUpdate = true;
    private Timer? _timer;
    private bool _shouldScrollToBottom;
    private bool _disposed;
    private IJSObjectReference? _jsModule;

    /// <summary>
    /// Gets or sets the directory of the log files. By default, it's the <c>logs</c> directory
    /// in the current directory, which is also served under <c>/logs</c> for the downloads.
    /// </summary>
    [Parameter]
    public string LogsDirectory { get; set; } = Path.Combine(Directory.GetCurrentDirectory(), "logs");

    /// <summary>
    /// Gets or sets the time provider, which is used to count the entries of the last hour and minute.
    /// </summary>
    [Parameter]
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    [Inject]
    private ILogger<LogFiles> Logger { get; set; } = null!;

    private int VisibleEntryCount => this._filteredLines.Count(line => !line.IsContinuation);

    private IEnumerable<(LogLevelFilter Filter, string Caption)> LevelFilters =>
    [
        (LogLevelFilter.All, Resources.All),
        (LogLevelFilter.Information, Resources.LogViewerLevelInfo),
        (LogLevelFilter.Warning, Resources.LogViewerLevelWarning),
        (LogLevelFilter.Error, Resources.LogViewerLevelError),
    ];

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        this._disposed = true;
        this._timer?.Dispose();
        if (this._jsModule != null)
        {
            try
            {
                await this._jsModule.DisposeAsync().ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
                // The circuit is already gone, so the module is disposed anyway.
            }
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        this.RefreshFileList();
        if (this._files.MaxBy(f => f.LastWriteTimeUtc) is { } newestFile)
        {
            this.SelectFile(newestFile);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                this._jsModule = await this.JSRuntime.InvokeAsync<IJSObjectReference>("import", JsModulePath).ConfigureAwait(true);
            }
            catch (JSException ex)
            {
                // Without the module, the viewer still works - only the automatic scrolling is unavailable.
                this.Logger.LogWarning(ex, "Could not load the log viewer javascript module.");
            }
            catch (JSDisconnectedException)
            {
                // The circuit is gone; nothing to do.
            }
        }

        if (this._shouldScrollToBottom)
        {
            this._shouldScrollToBottom = false;
            await this.ScrollToBottomAsync().ConfigureAwait(true);
        }
    }

    private static string FormatFileSize(long size)
    {
        return size switch
        {
            (< 1024) => $"{size} bytes",
            (< 1024 * 1024) => $"{Math.Round(size / 1024D, 2)} KiB",
            (< 1024L * 1024 * 1024) => $"{Math.Round(size / (1024D * 1024D), 2)} MiB",
            _ => $"{Math.Round(size / (1024D * 1024D * 1024D), 2)} GiB",
        };
    }

    private static List<string> ReadLastLines(string path, int maxLines)
    {
        var lines = new List<string>();
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            long offset = Math.Max(0, fs.Length - LogReadBufferSizeBytes);
            fs.Seek(offset, SeekOrigin.Begin);
            using var reader = new StreamReader(fs, System.Text.Encoding.UTF8);

            if (offset > 0)
            {
                // Discard partial line
                reader.ReadLine();
            }

            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                lines.Add(line);
            }

            if (lines.Count > maxLines)
            {
                lines = lines.Skip(lines.Count - maxLines).ToList();
            }
        }
        catch (Exception ex)
        {
            lines.Add(string.Format(Resources.LogReadError, ex.Message));
        }

        return lines;
    }

    private static string GetLevelCssClass(LogLine line) => line.Level switch
    {
        LogLevel.Trace or LogLevel.Debug => "log-debug",
        LogLevel.Information => "log-info",
        LogLevel.Warning => "log-warning",
        LogLevel.Error or LogLevel.Critical => "log-error",
        _ => "log-unknown",
    };

    private static string GetShortSource(string source)
    {
        var index = source.LastIndexOf('.');
        return index >= 0 && index < source.Length - 1 ? source[(index + 1)..] : source;
    }

    private void RefreshFileList()
    {
        this._files.Clear();
        if (Directory.Exists(this.LogsDirectory))
        {
            foreach (var filePath in Directory.GetFiles(this.LogsDirectory))
            {
                this._files.Add(new FileInfo(filePath));
            }
        }
    }

    private void SelectFile(FileInfo file)
    {
        this._selectedFile = file;
        this._searchText = string.Empty;
        this._lastFileLength = -1;
        this.RefreshLogLines();
        this._shouldScrollToBottom = true;
        this.SetupTimer();
    }

    private void ClearSearch()
    {
        this._searchText = string.Empty;
        this.UpdateFilteredLines();
    }

    private void OnSearchInput(ChangeEventArgs e)
    {
        this._searchText = e.Value?.ToString() ?? string.Empty;
        this.UpdateFilteredLines();
    }

    private void SetLevelFilter(LogLevelFilter filter)
    {
        this._levelFilter = filter;
        this.UpdateFilteredLines();
    }

    private void ToggleLiveUpdate()
    {
        this._liveUpdate = !this._liveUpdate;
        if (this._liveUpdate)
        {
            // Catch up with what was written while the stream was paused.
            this.RefreshLogLines();
            this._shouldScrollToBottom = true;
        }

        this.SetupTimer();
    }

    private void SetupTimer()
    {
        if (this._liveUpdate && this._selectedFile != null)
        {
            this._timer ??= new Timer(_ => this.OnTimerElapsed(), null, LiveUpdateIntervalMs, LiveUpdateIntervalMs);
        }
        else
        {
            this._timer?.Dispose();
            this._timer = null;
        }
    }

    private void OnTimerElapsed()
    {
        if (this._disposed)
        {
            return;
        }

        _ = this.InvokeAsync(async () =>
        {
            if (this._disposed || this._selectedFile == null || !this._liveUpdate)
            {
                return;
            }

            var updatedInfo = new FileInfo(this._selectedFile.FullName);
            if (updatedInfo.Length == this._lastFileLength && updatedInfo.LastWriteTimeUtc == this._lastFileWriteTime)
            {
                // Nothing new; the rate and the counts depend on the current time, though.
                this.UpdateStatistics();
                this.StateHasChanged();
                return;
            }

            // Only follow the new entries when the user didn't scroll up to read the history.
            var isFollowing = await this.IsScrolledToBottomAsync().ConfigureAwait(true);
            this.RefreshLogLines();
            this._shouldScrollToBottom = isFollowing;
            this.StateHasChanged();
        });
    }

    private void RefreshLogLines()
    {
        if (this._selectedFile == null)
        {
            return;
        }

        var fileInfo = new FileInfo(this._selectedFile.FullName);
        this._selectedFile = fileInfo;
        this._lastFileLength = fileInfo.Exists ? fileInfo.Length : 0;
        this._lastFileWriteTime = fileInfo.LastWriteTimeUtc;
        this._logLines = Parse(ReadLastLines(fileInfo.FullName, MaxLogLinesToRead));
        this.UpdateFilteredLines();
        this.UpdateStatistics();
    }

    private void UpdateFilteredLines()
    {
        this._filteredLines = Filter(this._logLines, this._levelFilter, this._searchText);
    }

    private void UpdateStatistics()
    {
        var now = this.TimeProvider.GetUtcNow();
        this._lastHourCounts = CountLevels(this._logLines, now, LastHour);
        this._linesPerMinute = CountEntriesSince(this._logLines, now - TimeSpan.FromMinutes(1));
    }

    private async Task ScrollToBottomAsync()
    {
        if (this._jsModule is null)
        {
            return;
        }

        try
        {
            await this._jsModule.InvokeVoidAsync("scrollToBottom", TerminalElementId).ConfigureAwait(true);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone; nothing to do.
        }
    }

    private async ValueTask<bool> IsScrolledToBottomAsync()
    {
        if (this._jsModule is null)
        {
            return true;
        }

        try
        {
            return await this._jsModule.InvokeAsync<bool>("isScrolledToBottom", TerminalElementId).ConfigureAwait(true);
        }
        catch (JSDisconnectedException)
        {
            return false;
        }
    }
}
