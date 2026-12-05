using System.Text.Json.Serialization;
using MediaBrowser.Common.Configuration;

namespace Jellyfin.Plugin.BingeSync;

public sealed record HiddenTitlesPinRevision([property: JsonPropertyName("revision")] Guid Revision);

public sealed class HiddenTitlesPinStore(IApplicationPaths paths)
{
    private readonly string _directory = Path.Combine(paths.DataPath, "binge-playlist-sync", "pin-resets");

    public async Task<Guid> ReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            var value = await File.ReadAllTextAsync(RevisionPath(userId), cancellationToken).ConfigureAwait(false);
            return Guid.Parse(value);
        }
        catch (FileNotFoundException)
        {
            return Guid.Empty;
        }
        catch (DirectoryNotFoundException)
        {
            return Guid.Empty;
        }
    }

    public async Task ResetAsync(Guid userId, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_directory);
        var temporary = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, Guid.NewGuid().ToString("D"), cancellationToken).ConfigureAwait(false);
            File.Move(temporary, RevisionPath(userId), overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private string RevisionPath(Guid userId) => Path.Combine(_directory, userId.ToString("N") + ".txt");
}
