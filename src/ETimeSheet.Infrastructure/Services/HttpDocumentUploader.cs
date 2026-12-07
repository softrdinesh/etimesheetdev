using System.Net.Http.Headers;
using System.Text.Json;
using ETimeSheet.Application.Interfaces.Services;
using ETimeSheet.Shared.Configuration;
using ETimeSheet.Shared.Constants;
using ETimeSheet.Shared.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETimeSheet.Infrastructure.Services;

/// <summary>
/// <see cref="IDocumentUploader"/> over the external service's
/// <see cref="ExternalServiceEndpoints.Upload.UpdateDocument"/> endpoint. A
/// typed <see cref="HttpClient"/> whose <c>BaseAddress</c> is
/// <see cref="EmailServiceSettings.BaseUrl"/>, so handlers are pooled by
/// <c>IHttpClientFactory</c>.
/// </summary>
public class HttpDocumentUploader : IDocumentUploader
{
    /// <summary>
    /// The multipart part name the service reads the file from - per its
    /// published OpenAPI document.
    /// </summary>
    private const string FilePartName = "file";

    /// <summary>
    /// The service answers <c>{ "success", "message", "path" }</c>, in camel
    /// case; read case-insensitively so a change of casing on its side does not
    /// lose the path.
    /// </summary>
    private static readonly JsonSerializerOptions ResponseOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _httpClient;
    private readonly EmailServiceSettings _settings;
    private readonly ILogger<HttpDocumentUploader> _logger;

    public HttpDocumentUploader(
        HttpClient httpClient,
        IOptions<EmailServiceSettings> settings,
        ILogger<HttpDocumentUploader> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<string> UploadAsync(
        string projectCode,
        Stream content,
        string fileName,
        string? contentType,
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        using var file = new StreamContent(content);

        if (!string.IsNullOrWhiteSpace(contentType)
            && MediaTypeHeaderValue.TryParse(contentType, out var mediaType))
        {
            file.Headers.ContentType = mediaType;
        }

        form.Add(file, FilePartName, fileName);

        string body;

        try
        {
            using var response = await _httpClient.PostAsync(
                ExternalServiceEndpoints.Upload.UpdateDocumentFor(projectCode),
                form,
                cancellationToken);

            body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                // The body goes to the log, not to the caller: it is the
                // service's, and may describe its internals.
                _logger.LogWarning(
                    "Document upload for project {ProjectCode} failed: {StatusCode} {Reason}. Body: {Body}",
                    projectCode,
                    (int)response.StatusCode,
                    response.ReasonPhrase,
                    body);

                throw new ExternalServiceException(
                    $"The document service refused the upload ({(int)response.StatusCode} {response.ReasonPhrase}).");
            }
        }
        catch (HttpRequestException exception)
        {
            throw new ExternalServiceException("The document service could not be reached.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports its own timeout as a cancellation; only a
            // cancellation the caller asked for is allowed to propagate.
            throw new ExternalServiceException(
                $"The document service did not answer within {_settings.TimeoutSeconds} seconds.",
                exception);
        }

        UploadResponse? answer;

        try
        {
            answer = JsonSerializer.Deserialize<UploadResponse>(body, ResponseOptions);
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(
                "Document upload for project {ProjectCode} answered with a body that is not JSON: {Body}",
                projectCode,
                body);

            throw new ExternalServiceException("The document service answered in a format this API does not understand.", exception);
        }

        // A 200 that says success: false, or that carries no path, is still a
        // failed upload - there is nothing to store.
        if (answer is not { Success: true } || string.IsNullOrWhiteSpace(answer.Path))
        {
            _logger.LogWarning(
                "Document upload for project {ProjectCode} did not succeed: success {Success}, message {Message}.",
                projectCode,
                answer?.Success,
                answer?.Message);

            throw new ExternalServiceException(
                "The document service did not accept the upload, or did not say where the file was stored.");
        }

        return answer.Path.Trim();
    }

    public async Task<string> UploadUserPictureAsync(
        int projectId,
        Stream content,
        string fileName,
        string? contentType,
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        using var file = new StreamContent(content);

        if (!string.IsNullOrWhiteSpace(contentType)
            && MediaTypeHeaderValue.TryParse(contentType, out var mediaType))
        {
            file.Headers.ContentType = mediaType;
        }

        form.Add(file, FilePartName, fileName);

        string body;

        try
        {
            using var response = await _httpClient.PostAsync(
                ExternalServiceEndpoints.Upload.UploadUserPictureFor(projectId),
                form,
                cancellationToken);

            body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                // The body goes to the log, not to the caller: it is the
                // service's, and may describe its internals.
                _logger.LogWarning(
                    "User picture upload for project {ProjectId} failed: {StatusCode} {Reason}. Body: {Body}",
                    projectId,
                    (int)response.StatusCode,
                    response.ReasonPhrase,
                    body);

                throw new ExternalServiceException(
                    $"The document service refused the picture ({(int)response.StatusCode} {response.ReasonPhrase}).");
            }
        }
        catch (HttpRequestException exception)
        {
            throw new ExternalServiceException("The document service could not be reached.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports its own timeout as a cancellation; only a
            // cancellation the caller asked for is allowed to propagate.
            throw new ExternalServiceException(
                $"The document service did not answer within {_settings.TimeoutSeconds} seconds.",
                exception);
        }

        UploadResponse? answer;

        try
        {
            answer = JsonSerializer.Deserialize<UploadResponse>(body, ResponseOptions);
        }
        catch (JsonException exception)
        {
            // The body is not logged here: a successful answer carries a
            // pre-signed URL, which grants access to the file until it expires.
            _logger.LogWarning(
                "User picture upload for project {ProjectId} answered with a body that is not JSON ({Length} characters).",
                projectId,
                body.Length);

            throw new ExternalServiceException("The document service answered in a format this API does not understand.", exception);
        }

        // A 200 that says success: false, or that carries no path, is still a
        // failed upload - there is nothing to store.
        if (answer is not { Success: true } || string.IsNullOrWhiteSpace(answer.Path))
        {
            _logger.LogWarning(
                "User picture upload for project {ProjectId} did not succeed: success {Success}, message {Message}.",
                projectId,
                answer?.Success,
                answer?.Message);

            throw new ExternalServiceException(
                "The document service did not accept the picture, or did not say where it was stored.");
        }

        return answer.Path.Trim();
    }

    /// <summary>The service's answer to an upload.</summary>
    private sealed class UploadResponse
    {
        public bool Success { get; set; }

        public string? Message { get; set; }

        /// <summary>Where the file was stored - the value saved as the client's avatar.</summary>
        public string? Path { get; set; }
    }
}

/// <summary>
/// <see cref="IPdfRenderer"/> over PuppeteerSharp: a headless Chromium loads the
/// HTML and prints it, exactly as the browser's own "Save as PDF" would.
/// <para>
/// A singleton. Starting Chromium takes a second or two, so one browser is
/// launched on the first report and kept; every report opens its own page
/// (tab) in it and closes it afterwards, so reports printed at the same time do
/// not share state. If the browser dies it is launched again on the next report.
/// </para>
/// </summary>
public sealed class PuppeteerPdfRenderer : IPdfRenderer, IAsyncDisposable
{
    private readonly PdfSettings _settings;
    private readonly ILogger<PuppeteerPdfRenderer> _logger;
    private readonly SemaphoreSlim _launchLock = new(1, 1);

    private PuppeteerSharp.IBrowser? _browser;

    public PuppeteerPdfRenderer(IOptions<PdfSettings> settings, ILogger<PuppeteerPdfRenderer> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<byte[]> RenderAsync(
        string html,
        string headerTemplate,
        string footerTemplate,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var browser = await GetBrowserAsync(cancellationToken);
        var timeoutMilliseconds = _settings.TimeoutSeconds * 1000;

        await using var page = await browser.NewPageAsync();
        page.DefaultTimeout = timeoutMilliseconds;

        // The report is one self-contained document - inline CSS and SVG, no
        // external files - so "load" is all there is to wait for.
        await page.SetContentAsync(html, new PuppeteerSharp.NavigationOptions
        {
            WaitUntil = new[] { PuppeteerSharp.WaitUntilNavigation.Load },
            Timeout = timeoutMilliseconds,
        });

        cancellationToken.ThrowIfCancellationRequested();

        return await page.PdfDataAsync(new PuppeteerSharp.PdfOptions
        {
            Format = PuppeteerSharp.Media.PaperFormat.A4,
            PrintBackground = true,
            DisplayHeaderFooter = true,
            HeaderTemplate = headerTemplate,
            FooterTemplate = footerTemplate,
            MarginOptions = new PuppeteerSharp.Media.MarginOptions
            {
                Top = "16mm",
                Bottom = "16mm",
                Left = "14mm",
                Right = "14mm",
            },
        });
    }

    private async Task<PuppeteerSharp.IBrowser> GetBrowserAsync(CancellationToken cancellationToken)
    {
        if (_browser is { IsClosed: false, IsConnected: true } running)
        {
            return running;
        }

        await _launchLock.WaitAsync(cancellationToken);

        try
        {
            if (_browser is { IsClosed: false, IsConnected: true } launchedMeanwhile)
            {
                return launchedMeanwhile;
            }

            if (_browser is not null)
            {
                _logger.LogWarning("The PDF browser was no longer running; launching it again.");
                await DisposeBrowserAsync();
            }

            var executablePath = await ResolveExecutablePathAsync();

            _browser = await PuppeteerSharp.Puppeteer.LaunchAsync(new PuppeteerSharp.LaunchOptions
            {
                Headless = true,
                ExecutablePath = executablePath,
                Args = _settings.BrowserArgs,
                Timeout = _settings.TimeoutSeconds * 1000,
            });

            _logger.LogInformation("PDF browser launched from {ExecutablePath}.", executablePath);

            return _browser;
        }
        finally
        {
            _launchLock.Release();
        }
    }

    private async Task<string> ResolveExecutablePathAsync()
    {
        if (!string.IsNullOrWhiteSpace(_settings.ExecutablePath))
        {
            return _settings.ExecutablePath;
        }

        var downloadPath = Path.IsPathRooted(_settings.DownloadPath)
            ? _settings.DownloadPath
            : Path.Combine(AppContext.BaseDirectory, _settings.DownloadPath);

        Directory.CreateDirectory(downloadPath);

        // Downloads only when the folder does not already hold this build, so
        // only the very first report on a machine pays for it.
        var fetcher = new PuppeteerSharp.BrowserFetcher(new PuppeteerSharp.BrowserFetcherOptions { Path = downloadPath });

        _logger.LogInformation("Making sure a Chromium build is available in {DownloadPath}.", downloadPath);

        var installed = await fetcher.DownloadAsync();

        return installed.GetExecutablePath();
    }

    private async Task DisposeBrowserAsync()
    {
        var browser = _browser;
        _browser = null;

        if (browser is null)
        {
            return;
        }

        try
        {
            await browser.CloseAsync();
        }
        catch (Exception exception)
        {
            // Closing a browser that has already crashed can throw; it is gone
            // either way.
            _logger.LogDebug(exception, "Ignoring an error while closing the PDF browser.");
        }

        browser.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeBrowserAsync();
        _launchLock.Dispose();
    }
}
