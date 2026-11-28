using System.Globalization;

namespace NxPlex;

internal sealed class ReaperConnection
{
    private readonly string directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NX-PLEX", "REAPER");

    private string? request;
    private DateTimeOffset deadline;

    public bool IsPending => request is not null;

    public bool IsConnected
    {
        get
        {
            try
            {
                var heartbeat = File.ReadAllText(Path.Combine(directory, "heartbeat"));
                return long.TryParse(heartbeat, CultureInfo.InvariantCulture, out var timestamp)
                    && Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (double)timestamp) <= 4;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    public string? ReadSelectedTrack()
    {
        try
        {
            var track = File.ReadAllText(Path.Combine(directory, "track"));
            return track.Length == 0 ? null : track;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public string[] ReadCatalog()
    {
        try { return File.ReadAllLines(Path.Combine(directory, "catalog")); }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    public void RequestInsert(string? plugin = null)
    {
        if (IsPending || !IsConnected)
            return;

        var path = Path.Combine(directory, Guid.NewGuid().ToString("N"));
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                .ToString(CultureInfo.InvariantCulture) + "\n" + plugin);
            File.Move(temporary, path + ".request");
            request = path;
            deadline = DateTimeOffset.UtcNow.AddSeconds(7);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public string? ReadResult()
    {
        if (request is not { } path)
            return null;

        try
        {
            var response = path + ".response";
            var result = File.ReadAllText(response);
            File.Delete(response);
            request = null;
            return result.Trim();
        }
        catch (IOException) when (DateTimeOffset.UtcNow < deadline)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            request = null;
            return "access_denied";
        }
        catch (IOException)
        {
            request = null;
            try { File.Delete(path + ".request"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return "timeout";
        }
    }
}
