using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.BingeSync;

[ApiController]
[Authorize]
[Route("BingeSync/v1/Playlists")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BingePlaylistsController(PlaylistStore store, IptvStore iptv, HiddenTitlesPinStore pins) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<Snapshot>> Get([FromQuery] string? revision, CancellationToken cancellationToken)
    {
        if (UserId() is not { } userId)
        {
            return Forbid();
        }

        var snapshot = await store.GetAsync(userId, cancellationToken).ConfigureAwait(false);
        return revision is not null && string.Equals(revision, snapshot.Revision, StringComparison.Ordinal)
            ? NoContent()
            : Ok(snapshot);
    }

    [HttpPut]
    [RequestSizeLimit(PlaylistStore.MaxBytes)]
    public async Task<ActionResult<Snapshot>> Put([FromBody] PlaylistWrite write, CancellationToken cancellationToken)
    {
        if (UserId() is not { } userId)
        {
            return Forbid();
        }

        if (!PlaylistStore.IsValid(write))
        {
            return BadRequest("Invalid playlist snapshot.");
        }

        try
        {
            var snapshot = await store.PutAsync(userId, write, cancellationToken).ConfigureAwait(false);
            return snapshot is null ? Conflict() : Ok(snapshot);
        }
        catch (PlaylistSizeException)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
    }

    [HttpGet("/BingeSync/v1/IPTV")]
    public async Task<ActionResult<IptvSnapshot>> GetIptv(CancellationToken cancellationToken)
    {
        if (UserId() is not { } userId) return Forbid();
        return Ok(await iptv.ExchangeAsync(userId, null, cancellationToken).ConfigureAwait(false));
    }

    [HttpPut("/BingeSync/v1/IPTV")]
    [RequestSizeLimit(PlaylistStore.MaxBytes)]
    public async Task<ActionResult<IptvSnapshot>> PutIptv([FromBody] IptvSnapshot write, CancellationToken cancellationToken)
    {
        if (UserId() is not { } userId) return Forbid();
        if (!IptvStore.IsValid(write)) return BadRequest("Invalid IPTV snapshot.");
        var result = await iptv.ExchangeAsync(userId, write, cancellationToken).ConfigureAwait(false);
        return result is null ? Conflict() : Ok(result);
    }

    [HttpGet("/BingeSync/v1/HiddenTitlesPin")]
    public async Task<ActionResult<HiddenTitlesPinRevision>> GetHiddenTitlesPin(CancellationToken cancellationToken)
    {
        if (UserId() is not { } userId) return Forbid();
        return Ok(new HiddenTitlesPinRevision(await pins.ReadAsync(userId, cancellationToken).ConfigureAwait(false)));
    }

    [HttpPost("/BingeSync/v1/HiddenTitlesPin/Reset/{userId:guid}")]
    [Authorize(Policy = Policies.RequiresElevation)]
    public async Task<IActionResult> ResetHiddenTitlesPin(Guid userId, CancellationToken cancellationToken)
    {
        if (UserId() is null) return Forbid();
        if (userId == Guid.Empty) return BadRequest();
        await pins.ResetAsync(userId, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }

    private Guid? UserId()
    {
        // Jellyfin's auth handler sets these claims from the validated session.
        if (bool.TryParse(User.FindFirst("Jellyfin-IsApiKey")?.Value, out var isApiKey) && isApiKey)
        {
            return null;
        }

        return Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value, out var userId) && userId != Guid.Empty
            ? userId
            : null;
    }
}
