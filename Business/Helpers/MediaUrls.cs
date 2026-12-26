using System.IO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Business.Helpers;

/// <summary>Where uploaded files are stored and the URL they are served from.</summary>
public class MediaUrls(IWebHostEnvironment environment, IHttpContextAccessor accessor)
{
    public string Folder => Path.Combine(environment.WebRootPath, "media");

    public string For(string fileName)
    {
        var request = accessor.HttpContext?.Request;
        return string.IsNullOrEmpty(fileName) ? null : $"{request?.Scheme}://{request?.Host.Value}/media/{fileName}";
    }
}
