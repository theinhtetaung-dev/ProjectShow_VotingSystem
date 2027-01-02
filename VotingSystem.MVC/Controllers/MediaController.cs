using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VotingSystem.MVC.Controllers;

[AllowAnonymous]
public class MediaController : Controller
{
    private readonly HttpClient _httpClient;

    public MediaController(IHttpClientFactory httpClientFactory)
    {
        _httpClient = httpClientFactory.CreateClient("VotingSystemAuthApi");
    }

    [HttpGet("media/projects/{fileName}")]
    public async Task<IActionResult> ProjectPhoto(
        string fileName,
        CancellationToken cancellationToken)
    {
        var safeFileName = Path.GetFileName(fileName);
        var isMatchingFileName = string.Equals(safeFileName, fileName, StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(safeFileName) ||
            !isMatchingFileName)
        {
            return NotFound();
        }

        HttpResponseMessage? response = null;
        try
        {
            response = await _httpClient.GetAsync(
                $"uploads/projects/{Uri.EscapeDataString(safeFileName)}",
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                response.Dispose();
                return NotFound();
            }

            var contentType = response.Content.Headers.ContentType?.MediaType ??
                "application/octet-stream";
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            Response.RegisterForDispose(response);
            Response.Headers.CacheControl = "public, max-age=86400";
            return File(stream, contentType);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            response?.Dispose();
            return NotFound();
        }
    }
}
