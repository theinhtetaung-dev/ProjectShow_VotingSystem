using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using VotingSystem.Shared;

namespace VotingSystem.Domain.Features.Project;

public sealed class LocalPhotoStorageService
    : IPhotoStorageService
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;
    private const string UploadRelativeFolder = "uploads/projects";
    private const string PublicUrlPrefix = "/uploads/projects/";

    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp"
        };

    private readonly IWebHostEnvironment _environment;

    public LocalPhotoStorageService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public async Task<Result<string>> SaveProjectPhotoAsync(
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        if (file == null ||
            file.Length <= 0)
        {
            return Result<string>.ValidationError("Project photo is required.");
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return Result<string>.ValidationError("Project photo must not exceed 5 MB.");
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) ||
            !AllowedExtensions.Contains(extension))
        {
            return Result<string>
                .ValidationError("Project photo must be a JPG, JPEG, PNG, or WEBP image.");
        }

        await using var inputStream = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = await ReadHeaderAsync(inputStream, header, cancellationToken);
        if (!IsValidImageHeader(header, bytesRead))
        {
            return Result<string>
                .ValidationError("Uploaded file is not a valid JPG, PNG, or WEBP image.");
        }

        var directoryPath = GetUploadDirectory();
        Directory.CreateDirectory(directoryPath);

        var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = Path.Combine(directoryPath, fileName);

        if (inputStream.CanSeek)
        {
            inputStream.Position = 0;
            await using var outputStream = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true);
            await inputStream.CopyToAsync(outputStream, cancellationToken);
        }
        else
        {
            await using var retryStream = file.OpenReadStream();
            await using var outputStream = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true);
            await retryStream.CopyToAsync(outputStream, cancellationToken);
        }

        return Result<string>.Success($"{PublicUrlPrefix}{fileName}");
    }

    public Task DeleteProjectPhotoAsync(
        string? photoUrl,
        CancellationToken cancellationToken = default)
    {
        var isValidPrefix = !string.IsNullOrWhiteSpace(photoUrl) &&
            photoUrl.StartsWith(PublicUrlPrefix, StringComparison.OrdinalIgnoreCase);
        if (!isValidPrefix)
        {
            return Task.CompletedTask;
        }

        var fileName = Path.GetFileName(photoUrl);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Task.CompletedTask;
        }

        var directoryFullPath = Path.GetFullPath(GetUploadDirectory());
        var targetFullPath = Path.GetFullPath(Path.Combine(directoryFullPath, fileName));
        var isInsideDirectory = targetFullPath.StartsWith(
            directoryFullPath + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
        if (!isInsideDirectory)
        {
            return Task.CompletedTask;
        }

        if (File.Exists(targetFullPath))
        {
            File.Delete(targetFullPath);
        }

        return Task.CompletedTask;
    }

    private string GetUploadDirectory()
    {
        var webRoot = string.IsNullOrWhiteSpace(_environment.WebRootPath)
            ? Path.Combine(_environment.ContentRootPath, "wwwroot")
            : _environment.WebRootPath;

        return Path.Combine(
            webRoot,
            UploadRelativeFolder.Replace('/', Path.DirectorySeparatorChar));
    }

    private static async Task<int> ReadHeaderAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(
                buffer.AsMemory(totalRead, buffer.Length - totalRead),
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return totalRead;
    }

    private static bool IsValidImageHeader(byte[] header, int length)
    {
        var isJpeg = length >= 3 &&
            header[0] == 0xFF &&
            header[1] == 0xD8 &&
            header[2] == 0xFF;

        var isPng = length >= 8 &&
            header[0] == 0x89 &&
            header[1] == 0x50 &&
            header[2] == 0x4E &&
            header[3] == 0x47 &&
            header[4] == 0x0D &&
            header[5] == 0x0A &&
            header[6] == 0x1A &&
            header[7] == 0x0A;

        var isWebp = length >= 12 &&
            header[0] == (byte)'R' &&
            header[1] == (byte)'I' &&
            header[2] == (byte)'F' &&
            header[3] == (byte)'F' &&
            header[8] == (byte)'W' &&
            header[9] == (byte)'E' &&
            header[10] == (byte)'B' &&
            header[11] == (byte)'P';

        return isJpeg ||
            isPng ||
            isWebp;
    }
}
