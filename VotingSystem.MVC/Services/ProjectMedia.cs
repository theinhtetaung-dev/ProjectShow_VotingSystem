using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;

namespace VotingSystem.MVC.Services;

public static class ProjectMedia
{
    private const string LocalUploadPrefix = "/uploads/projects/";
    private const string ProxyPrefix = "/media/projects/";

    public static string? ResolvePhotoUrl(string? photoUrl)
    {
        if (string.IsNullOrWhiteSpace(photoUrl))
        {
            return null;
        }

        var isExternalUrl = photoUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            photoUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (isExternalUrl)
        {
            return photoUrl;
        }

        var isLocalUpload = photoUrl.StartsWith(LocalUploadPrefix, StringComparison.OrdinalIgnoreCase);
        if (isLocalUpload)
        {
            var fileName = Path.GetFileName(photoUrl);
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                return $"{ProxyPrefix}{Uri.EscapeDataString(fileName)}";
            }
        }

        return photoUrl;
    }

    public static MultipartFormDataContent BuildProjectFormContent(
        long? id,
        long? expectedEventId,
        long eventId,
        int projectTypeId,
        string name,
        string teamName,
        string? description,
        IFormFile? photoFile)
    {
        var formData = new MultipartFormDataContent();

        if (id.HasValue)
        {
            formData.Add(new StringContent(id.Value.ToString()), "Id");
        }

        if (expectedEventId.HasValue)
        {
            formData.Add(new StringContent(expectedEventId.Value.ToString()), "ExpectedEventId");
        }

        formData.Add(new StringContent(eventId.ToString()), "EventId");
        formData.Add(new StringContent(projectTypeId.ToString()), "ProjectTypeId");
        formData.Add(new StringContent(name ?? string.Empty), "Name");
        formData.Add(new StringContent(teamName ?? string.Empty), "TeamName");
        formData.Add(new StringContent(description ?? string.Empty), "Description");

        if (photoFile != null &&
            photoFile.Length > 0)
        {
            var fileContent = new StreamContent(photoFile.OpenReadStream());
            var mediaType = string.IsNullOrWhiteSpace(photoFile.ContentType)
                ? "application/octet-stream"
                : photoFile.ContentType;
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(mediaType);
            formData.Add(
                fileContent,
                "PhotoFile",
                Path.GetFileName(photoFile.FileName));
        }

        return formData;
    }
}
