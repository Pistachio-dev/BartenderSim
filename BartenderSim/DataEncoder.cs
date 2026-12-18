using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace BartenderSim;

public static class DataEncoder
{
    public static string Encode<T>(T value)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(value);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            gzip.Write(json);
        }

        return Convert.ToBase64String(output.ToArray());
    }

    public static T? Decode<T>(string encoded)
    {
        var bytes = Convert.FromBase64String(encoded.Trim());
        using var input = new MemoryStream(bytes);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var json = new MemoryStream();
        gzip.CopyTo(json);
        return JsonSerializer.Deserialize<T>(Encoding.UTF8.GetString(json.ToArray()));
    }
}
