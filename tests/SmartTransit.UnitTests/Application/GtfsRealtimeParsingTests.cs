using SmartTransit.Infrastructure.Tracking.Realtime;
using Google.Protobuf;
using TransitRealtime;

namespace SmartTransit.UnitTests.Application;

public class GtfsRealtimeParsingTests
{
    [Fact]
    public void Converte_o_protobuf_do_GTFS_Realtime()
    {
        var feed = new FeedMessage { Header = new FeedHeader { GtfsRealtimeVersion = "2.0", Timestamp = 1_796_000_000 } };
        feed.Entity.Add(new FeedEntity
        {
            Id = "e1",
            Vehicle = new VehiclePosition
            {
                Vehicle = new VehicleDescriptor { Id = "21303" },
                Trip = new TripDescriptor { RouteId = "8551" },
                Position = new Position { Latitude = -19.8689f, Longitude = -43.9387f, Speed = 10, Bearing = 180 },
                Timestamp = 1_796_000_100,
            },
        });
        feed.Entity.Add(new FeedEntity
        {
            Id = "e2",
            Vehicle = new VehiclePosition { Vehicle = new VehicleDescriptor { Label = "SEM-ID" }, Position = new Position { Latitude = -19.9f, Longitude = -43.9f } },
        });
        feed.Entity.Add(new FeedEntity { Id = "e3", Vehicle = new VehiclePosition { Vehicle = new VehicleDescriptor { Id = "SEM-POSICAO" } } });

        var readings = GtfsRealtimeVehicleFeed.Parse(FeedMessage.Parser.ParseFrom(feed.ToByteArray()));

        Assert.Equal(2, readings.Count);
        var first = readings[0];
        Assert.Equal(("21303", "8551"), (first.VehicleId, first.RouteId));
        Assert.Equal(36, first.SpeedKmh!.Value, tolerance: 0.001);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1_796_000_100), first.RecordedAt);
        Assert.Equal(("SEM-ID", null, DateTimeOffset.FromUnixTimeSeconds(1_796_000_000)), (readings[1].VehicleId, readings[1].RouteId, readings[1].RecordedAt));
    }
}
