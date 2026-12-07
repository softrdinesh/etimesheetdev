using System.ComponentModel.DataAnnotations;

namespace ETimeSheet.Shared.Configuration;

/// <summary>
/// The external email service the <c>SendEmail</c> job posts each queued email
/// to, and how hard it tries.
/// </summary>
public class EmailServiceSettings
{
    public const string SectionName = "EmailService";

    /// <summary>
    /// The endpoint that sends one email - it takes
    /// <c>{ "emailaddress", "bodyContent", "subject" }</c>.
    /// </summary>
    /// <summary>
    /// The service's root - <c>https://ppmuatemailservice.projectpulse360.com</c>.
    /// Every relative path in
    /// <see cref="ETimeSheet.Shared.Constants.ExternalServiceEndpoints"/> is
    /// resolved against it, so moving the service between environments is a
    /// change to this one value.
    /// </summary>
    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    [Required]
    [Url]
    public string SendEmailUrl { get; set; } = string.Empty;

    /// <summary>
    /// How many attempts an email gets. One that has failed this many times is
    /// left in the queue as <c>Error</c> and never tried again.
    /// </summary>
    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 3;

    /// <summary>How long one call to the email service may take, in seconds.</summary>
    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 60;
}

/// <summary>
/// How PDFs are printed: PuppeteerSharp drives a headless Chromium that turns
/// the report HTML into a PDF.
/// <para>
/// Chromium comes from one of two places. When <see cref="ExecutablePath"/> is
/// set, that browser is used as it is - the choice for a server where Chrome or
/// Chromium is already installed. When it is empty, the first report downloads
/// a Chromium build into <see cref="DownloadPath"/> (a few hundred MB, once) and
/// every later report reuses it.
/// </para>
/// </summary>
public class PdfSettings
{
    public const string SectionName = "Pdf";

    /// <summary>
    /// Full path of an installed Chrome or Chromium executable. Empty means
    /// "download one into <see cref="DownloadPath"/>".
    /// </summary>
    public string? ExecutablePath { get; set; }

    /// <summary>
    /// Folder the Chromium download is kept in when <see cref="ExecutablePath"/>
    /// is empty. Relative paths are taken from the application's base directory.
    /// </summary>
    public string DownloadPath { get; set; } = "chromium";

    /// <summary>How long one report may take to print before it is abandoned.</summary>
    [Range(5, 600, ErrorMessage = "Pdf:TimeoutSeconds must be between 5 and 600.")]
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Extra Chromium command-line switches. <c>--no-sandbox</c> is needed when
    /// the API runs as root, which is usual in a Linux container.
    /// </summary>
    public string[] BrowserArgs { get; set; } = { "--no-sandbox", "--disable-dev-shm-usage" };
}
