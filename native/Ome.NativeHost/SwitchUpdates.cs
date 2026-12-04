using System.Text.Json;

namespace Ome.NativeHost;

internal static class SwitchUpdates
{
    private const string Api = "https://api.github.com/repos/TomorrowX6/EushullyHub";

    private static bool IsCommit(string? value) => value is { Length: 40 } && value.All(char.IsAsciiHexDigit);

    internal static (int Status, string RunId) Check(string commit, Func<string, (int Code, byte[] Body)> fetch)
    {
        if (!IsCommit(commit))
            return (-1, "");
        (string Sha, long RunId)? build = null;
        for (int page = 1; page <= 3; ++page)
        {
            var (code, body) = fetch(Api + FormattableString.Invariant($"/actions/artifacts?name=EushullyHub-Switch&per_page=100&page={page}"));
            if (code != 200)
                return (code == -2 ? -2 : -1, "");
            try
            {
                using var json = JsonDocument.Parse(body);
                var artifacts = json.RootElement.GetProperty("artifacts");
                foreach (var artifact in artifacts.EnumerateArray())
                {
                    if (artifact.GetProperty("expired").GetBoolean() ||
                        artifact.GetProperty("name").GetString() != "EushullyHub-Switch" ||
                        !artifact.TryGetProperty("workflow_run", out var run) || run.ValueKind != JsonValueKind.Object ||
                        run.GetProperty("head_branch").GetString() != "main" ||
                        run.GetProperty("repository_id").GetInt64() != run.GetProperty("head_repository_id").GetInt64())
                        continue;
                    string? sha = run.GetProperty("head_sha").GetString();
                    long id = run.GetProperty("id").GetInt64();
                    if (!IsCommit(sha) || id <= 0)
                        return (-1, "");
                    if (build is null || id > build.Value.RunId)
                        build = (sha!, id);
                }
                if (build is not null || artifacts.GetArrayLength() < 100)
                    break;
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
            {
                return (-1, "");
            }
        }
        if (build is null)
            return (0, "");
        string runId = build.Value.RunId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (string.Equals(build.Value.Sha, commit, StringComparison.OrdinalIgnoreCase))
            return (0, runId);
        var comparison = fetch(Api + "/compare/" + build.Value.Sha + "..." + commit + "?per_page=1");
        if (comparison.Code == -2)
            return (-2, "");
        if (comparison.Code != 200)
            return (-1, "");
        return ReadProperty(comparison.Body, "status") switch
        {
            "behind" => (1, runId),
            "ahead" or "identical" => (0, runId),
            "diverged" => (2, runId),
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
