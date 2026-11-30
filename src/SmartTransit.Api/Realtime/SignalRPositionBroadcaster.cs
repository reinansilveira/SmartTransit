using Microsoft.AspNetCore.SignalR;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Tracking;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Api.Realtime;

internal sealed class SignalRPositionBroadcaster(IHubContext<TrackingHub, ITrackingClient> hub) : IPositionBroadcaster
{
    public async Task BroadcastAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default)
    {
        var payload = positions.Select(LivePositionResponse.From).ToList();
        var sends = new List<Task> { hub.Clients.Group(TrackingHub.AllGroup).Positions(payload) };

        foreach (var byLine in payload.Where(p => p.LineId is not null).GroupBy(p => p.LineId!.Value))
            sends.Add(hub.Clients.Group(TrackingHub.LineGroup(byLine.Key)).Positions(byLine.ToList()));

        await Task.WhenAll(sends);
    }
}
