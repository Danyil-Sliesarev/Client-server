using System.Net;
using System.Net.Http.Headers;
using Booking.Api;

namespace Booking.Services;

public sealed class PhotoStorage(IConfiguration config, IHttpClientFactory clients)
{
    public const int Limit = 2 * 1024 * 1024;
    private readonly string local = Path.GetFullPath(config["Storage:Path"] ?? "runtime/photos");

    public async Task<string> UploadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is < 12 or > Limit) throw DomainError.Invalid("Фото має бути розміром до 2 МБ.");
        await using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        var extension = Detect(bytes) ?? throw DomainError.Invalid("Дозволено JPEG, PNG і WebP.");
        var mime = Mime(extension);
        if (!string.IsNullOrEmpty(file.ContentType) && file.ContentType != "application/octet-stream"
            && !string.Equals(file.ContentType, mime, StringComparison.OrdinalIgnoreCase))
            throw DomainError.Invalid("Тип файлу не відповідає вмісту.");

        var key = $"{Guid.NewGuid():N}.{extension}";
        if (CloudUri(key) is { } uri)
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, uri) { Content = new ByteArrayContent(bytes) };
            request.Headers.Add("x-ms-blob-type", "BlockBlob");
            request.Headers.Add("x-ms-version", "2023-11-03");
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(mime);
            using var response = await SendCloudAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new DomainError(503, "Сховище фото недоступне.");
        }
        else
        {
            Directory.CreateDirectory(local);
            await File.WriteAllBytesAsync(Path.Combine(local, key), bytes, ct);
        }
        return key;
    }

    public async Task<(byte[] Bytes, string Type)> ReadAsync(string key, CancellationToken ct)
    {
        var prefix = Path.GetFileNameWithoutExtension(key);
        if (Path.GetFileName(key) != key || !Guid.TryParseExact(prefix, "N", out _))
            throw DomainError.Missing("Фото не знайдено.");
        var mime = Mime(Path.GetExtension(key).TrimStart('.'));
        if (CloudUri(key) is { } uri)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await SendCloudAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) throw DomainError.Missing("Фото не знайдено.");
            if (!response.IsSuccessStatusCode) throw new DomainError(503, "Сховище фото недоступне.");
            return (await response.Content.ReadAsByteArrayAsync(ct), mime);
        }

        try { return (await File.ReadAllBytesAsync(Path.Combine(local, key), ct), mime); }
        catch (FileNotFoundException) { throw DomainError.Missing("Фото не знайдено."); }
        catch (DirectoryNotFoundException) { throw DomainError.Missing("Фото не знайдено."); }
    }

    private async Task<HttpResponseMessage> SendCloudAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try { return await clients.CreateClient("blob").SendAsync(request, ct); }
        catch (HttpRequestException) { throw new DomainError(503, "Сховище фото недоступне."); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new DomainError(503, "Сховище фото не відповіло вчасно."); }
    }

    private Uri? CloudUri(string key)
    {
        var container = config["Storage:AzureContainer"];
        if (string.IsNullOrWhiteSpace(container)) return null;
        if (!Uri.TryCreate(container, UriKind.Absolute, out var address) || address.Scheme != "https"
            || address.Query.Length != 0 || !address.Host.EndsWith(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Storage:AzureContainer must be an HTTPS Azure Blob container URL.");
        var sas = config["Storage:AzureSas"];
        if (string.IsNullOrWhiteSpace(sas)) throw new InvalidOperationException("Storage:AzureSas is required.");
        return new(address.AbsoluteUri.TrimEnd('/') + "/" + key + "?" + sas.TrimStart('?'));
    }

    private static string? Detect(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            && bytes.Length >= 33 && bytes.Slice(12, 4).SequenceEqual("IHDR"u8)) return "png";
        if (bytes.StartsWith(new byte[] { 0xff, 0xd8, 0xff })
            && bytes.EndsWith(new byte[] { 0xff, 0xd9 })) return "jpg";
        if (bytes.StartsWith("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8)) return "webp";
        return null;
    }

    private static string Mime(string extension) => extension switch
    {
        "png" => "image/png",
        "jpg" => "image/jpeg",
        "webp" => "image/webp",
        _ => throw DomainError.Missing("Фото не знайдено.")
    };
}
