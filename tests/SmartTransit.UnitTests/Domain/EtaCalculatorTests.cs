using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.UnitTests.Domain;

public class EtaCalculatorTests
{
    // Quatro paradas em linha reta no sentido norte, a ~1.112 m uma da outra (0,01° de latitude).
    private static readonly GeoCoordinate[] Route =
    [
        new(0.00, 0), new(0.01, 0), new(0.02, 0), new(0.03, 0),
    ];

    private const double Segment = 1_111.95;

    [Fact]
    public void Calcula_distancia_ate_a_parada_seguindo_o_itinerario()
    {
        var vehicle = new GeoCoordinate(0.005, 0); // meio do primeiro trecho

        var eta = EtaCalculator.Estimate(Route, vehicle, targetIndex: 3, averageSpeedKmh: 36);

        Assert.NotNull(eta);
        Assert.Equal(2.5 * Segment, eta.DistanceMeters, tolerance: 2);
        Assert.Equal(2, eta.StopsAway);
        // 36 km/h = 10 m/s
        Assert.Equal(278, eta.TravelTime.TotalSeconds, tolerance: 1);
    }

    [Fact]
    public void Projeta_no_itinerario_um_veiculo_um_pouco_fora_da_via()
    {
        var vehicle = new GeoCoordinate(0.015, 0.001); // ~110 m ao lado do segundo trecho

        var eta = EtaCalculator.Estimate(Route, vehicle, targetIndex: 2, averageSpeedKmh: 36);

        Assert.NotNull(eta);
        Assert.Equal(0.5 * Segment, eta.DistanceMeters, tolerance: 2);
        Assert.Equal(0, eta.StopsAway);
    }

    [Fact]
    public void Sem_previsao_quando_o_veiculo_ja_passou_da_parada()
    {
        var vehicle = new GeoCoordinate(0.025, 0);

        Assert.Null(EtaCalculator.Estimate(Route, vehicle, targetIndex: 1, averageSpeedKmh: 30));
    }

    [Fact]
    public void Sem_previsao_quando_o_veiculo_esta_longe_do_itinerario()
    {
        var vehicle = new GeoCoordinate(0.01, 0.01); // ~1,1 km de distância lateral

        Assert.Null(EtaCalculator.Estimate(Route, vehicle, targetIndex: 3, averageSpeedKmh: 30));
    }

    [Fact]
    public void Chegando_quando_esta_na_propria_parada()
    {
        var vehicle = new GeoCoordinate(0.0201, 0);

        var eta = EtaCalculator.Estimate(Route, vehicle, targetIndex: 2, averageSpeedKmh: 30);

        Assert.NotNull(eta);
        Assert.Equal(TimeSpan.Zero, eta.TravelTime);
    }

    [Fact]
    public void Usa_velocidade_padrao_sem_media_e_minimo_com_media_baixa()
    {
        var vehicle = new GeoCoordinate(0.00, 0);

        var semMedia = EtaCalculator.Estimate(Route, vehicle, 1, averageSpeedKmh: null)!;
        var parado = EtaCalculator.Estimate(Route, vehicle, 1, averageSpeedKmh: 1)!;

        Assert.Equal(Segment / (EtaCalculator.DefaultSpeedKmh / 3.6), semMedia.TravelTime.TotalSeconds, tolerance: 1);
        Assert.Equal(Segment / (EtaCalculator.MinSpeedKmh / 3.6), parado.TravelTime.TotalSeconds, tolerance: 1);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Indice_invalido_nao_tem_previsao(int target)
    {
        Assert.Null(EtaCalculator.Estimate(Route, Route[0], target, 30));
    }
}
