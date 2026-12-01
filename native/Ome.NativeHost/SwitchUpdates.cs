using System.Text.Json;

namespace Ome.NativeHost;

internal static class SwitchUpdates
{
    private const string Api = "https://api.github.com/repos/TomorrowX6/EushullyHub";

    internal static (int Status, string Tag) Check(string commit, Func<string, (int Code, byte[] Body)> fetch)
    {
        if (commit.Length != 40 || !commit.All(char.IsAsciiHexDigit))
            return (-1, "");
        var (code, body) = fetch(Api + "/releases/latest");
        if (code == -2)
            return (-2, "");
        if (code == 404)
            return (0, "");
        if (code != 200)
            return (-1, "");
        string? tag = ReadProperty(body, "tag_name");
        if (tag is null || tag.Length is < 1 or > 64 || tag == "." || tag.Contains("..") ||
            !tag.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
            return (-1, "");
        var comparison = fetch(Api + "/compare/" + tag + "..." + commit + "?per_page=1");
        if (comparison.Code == -2)
            return (-2, "");
        if (comparison.Code != 200)
            return (-1, "");
        return ReadProperty(comparison.Body, "status") switch
        {
            "behind" => (1, tag),
            "ahead" or "identical" => (0, tag),
            "diverged" => (2, tag),
            _ => (-1, ""),
        };
    }

    private static string? ReadProperty(byte[] body, string property)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty(property, out var value) &&
                value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
