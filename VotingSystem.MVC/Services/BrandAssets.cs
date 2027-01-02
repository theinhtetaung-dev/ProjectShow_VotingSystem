using Microsoft.AspNetCore.Hosting;

namespace VotingSystem.MVC.Services;

/// <summary>
/// Resolves project logo, favicon, and building background paths,
/// preferring user-supplied images over built-in fallbacks.
/// </summary>
public static class BrandAssets
{
    private static readonly string[] LogoCandidates =
    [
        "images/miit-logo.jpg",
        "images/image_18f21c.jpg",
        "images/image_18f21c.jpeg",
        "images/image_18f21c.png",
        "images/image_18f21c.webp",
        "images/image_18f21c.svg",
        "images/logo.jpg",
        "images/logo.jpeg",
        "images/logo.png",
        "images/logo.webp",
        "images/logo.svg",
        "image_18f21c.jpg",
        "image_18f21c.png",
        "logo.jpg",
        "logo.png"
    ];

    private static readonly string[] BackgroundCandidates =
    [
        "images/miit-campus.jpg",
        "images/miit-campus.jpeg",
        "images/miit-campus.webp",
        "images/miit-campus.png",
        "images/image_18ef6f.jpg",
        "images/image_18ef6f.jpeg",
        "images/image_18ef6f.png",
        "images/image_18ef6f.webp",
        "images/image_18ef6f.svg",
        "images/building.jpg",
        "images/building.jpeg",
        "images/building.png",
        "images/building.webp",
        "images/building.svg",
        "images/building-bg.jpg",
        "images/building-bg.png",
        "image_18ef6f.jpg",
        "image_18ef6f.png",
        "building.jpg",
        "building.png"
    ];

    public static (
        string LogoPath,
        string LogoMimeType,
        string BackgroundPath,
        bool HasCustomLogo,
        bool HasCustomBackground) Resolve(IWebHostEnvironment env)
    {
        var webRoot = env.WebRootPath ?? string.Empty;
        var customLogo = FindFirstExistingAsset(webRoot, LogoCandidates);
        var customBg = FindFirstExistingAsset(webRoot, BackgroundCandidates);

        var logoRel = customLogo ?? "images/rway-hkyaal-logo.svg";
        var bgRel = customBg ?? "images/building-bg.svg";

        return (
            "~/" + logoRel,
            GetMimeType(logoRel),
            "~/" + bgRel,
            customLogo is not null,
            customBg is not null);
    }

    private static string? FindFirstExistingAsset(
        string webRoot,
        string[] candidates)
    {
        foreach (var path in candidates)
        {
            var normalizedPath = path.Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.Combine(webRoot, normalizedPath);
            if (File.Exists(fullPath))
            {
                return path;
            }
        }

        return null;
    }

    private static string GetMimeType(string path)
    {
        var extension = Path.GetExtension(path)
            .ToLowerInvariant();
        switch (extension)
        {
            case ".jpg":
            case ".jpeg":
                return "image/jpeg";
            case ".png":
                return "image/png";
            case ".webp":
                return "image/webp";
            case ".ico":
                return "image/x-icon";
            default:
                return "image/svg+xml";
        }
    }
}
