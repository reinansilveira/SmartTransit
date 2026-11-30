using SmartTransit.Domain.Common;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.UnitTests.Domain;

public class VehiclePositionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly GeoCoordinate Somewhere = new(-10.91, -37.05);

    private static VehiclePosition Create(double speed = 30, double? heading = 90, DateTimeOffset? recordedAt = null) =>
        VehiclePosition.Create(1, 10, Somewhere, speed, heading, recordedAt ?? Now, Now);

    [Fact]
    public void Cria_posicao_valida_em_UTC()
    {
        var local = new DateTimeOffset(2026, 11, 30, 8, 59, 0, TimeSpan.FromHours(-3));

        var position = Create(recordedAt: local);

        Assert.Equal(TimeSpan.Zero, position.RecordedAt.Offset);
        Assert.Equal(local, position.RecordedAt);
        Assert.Equal(10, position.LineId);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(151)]
    [InlineData(double.NaN)]
    public void Rejeita_velocidade_impossivel(double speed)
    {
        Assert.Throws<DomainException>(() => Create(speed: speed));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(360)]
    public void Rejeita_direcao_fora_de_0_a_359(double heading)
    {
        Assert.Throws<DomainException>(() => Create(heading: heading));
    }

    [Fact]
    public void Aceita_relogio_do_gps_um_pouco_adiantado_mas_nao_no_futuro()
    {
        Create(recordedAt: Now.AddMinutes(1));

        Assert.Throws<DomainException>(() => Create(recordedAt: Now.AddMinutes(5)));
    }

    [Fact]
    public void Rejeita_leitura_antiga_demais()
    {
        Assert.Throws<DomainException>(() => Create(recordedAt: Now.AddDays(-2)));
    }
}
