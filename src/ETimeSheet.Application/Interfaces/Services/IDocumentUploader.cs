namespace ETimeSheet.Application.Interfaces.Services;

/// <summary>
/// Uploads a document to the external document service and returns the
/// reference it was stored under.
/// <para>
/// Deliberately free of <c>IFormFile</c>: the caller hands over a stream, so
/// the implementation does not care whether the bytes came from a form.
/// </para>
/// </summary>
public interface IDocumentUploader
{
    /// <summary>
    /// Uploads <paramref name="content"/> under <paramref name="projectCode"/>.
    /// </summary>
    /// <returns>
    /// The reference the service returned for the stored file - what the
    /// caller saves so the file can be found again.
    /// </returns>
    /// <exception cref="ETimeSheet.Shared.Exceptions.ExternalServiceException">
    /// The service could not be reached, did not answer in time, answered with
    /// an error, or answered without a usable reference.
    /// </exception>
    Task<string> UploadAsync(
        string projectCode,
        Stream content,
        string fileName,
        string? contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads a user's picture - a selfie - to the service's
    /// <c>Uploaduserpic</c> endpoint, filed under <paramref name="projectId"/>.
    /// </summary>
    /// <returns>
    /// The <c>path</c> the service returned: a pre-signed URL to the stored
    /// file, which is what the caller saves.
    /// </returns>
    /// <exception cref="ETimeSheet.Shared.Exceptions.ExternalServiceException">
    /// The service could not be reached, did not answer in time, answered with
    /// an error, or answered without a usable path.
    /// </exception>
    Task<string> UploadUserPictureAsync(
        int projectId,
        Stream content,
        string fileName,
        string? contentType,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Prints an HTML document to an A4 PDF.
/// <para>
/// The header and footer templates are repeated on every page by the browser;
/// inside them an element with class <c>pageNumber</c> or <c>totalPages</c> is
/// filled in with the page number and page count. They are rendered outside the
/// document, so they carry their own inline styles.
/// </para>
/// </summary>
public interface IPdfRenderer
{
    Task<byte[]> RenderAsync(
        string html,
        string headerTemplate,
        string footerTemplate,
        CancellationToken cancellationToken = default);
}
