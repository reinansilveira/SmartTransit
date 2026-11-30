using System.Globalization;
using Microsoft.AspNetCore.SignalR;
using SmartTransit.Application.Tracking;

namespace SmartTransit.Api.Realtime;

public interface ITrackingClient
{
    Task Positions(IReadOnlyList<LivePositionResponse> positions);
}

public sealed class TrackingHub : Hub<ITrackingClient>
{
    public const string Path = "/hubs/tracking";
    public const string AllGroup = "fleet";

    public static string LineGroup(long lineId) => "line:" + lineId.ToString(CultureInfo.InvariantCulture);

    public Task SubscribeToLine(long lineId) => Groups.AddToGroupAsync(Context.ConnectionId, LineGroup(lineId));

    public Task UnsubscribeFromLine(long lineId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, LineGroup(lineId));

    public Task SubscribeToFleet() => Groups.AddToGroupAsync(Context.ConnectionId, AllGroup);

    public Task UnsubscribeFromFleet() => Groups.RemoveFromGroupAsync(Context.ConnectionId, AllGroup);
}
