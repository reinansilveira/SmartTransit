using SmartTransit.Domain.Common;
using SmartTransit.Domain.Geo;

namespace SmartTransit.UnitTests.Domain;

public class GeoCoordinateTests
{
    [Theory]
    [InlineData(-90.1, 0)]
    [InlineData(90.1, 0)]
    [InlineData(0, -180.1)]
    [InlineData(0, 180.1)]
    [InlineData(double.NaN, 0)]
    public void Rejeita_coordenadas_fora_do_intervalo(double lat, double lon)
    {
        Assert.Throws<DomainException>(() => new GeoCoordinate(lat, lon));
    }

    [Fact]
    public void Um_grau_de_latitude_tem_cerca_de_111_km()
    {
        var distance = new GeoCoordinate(0, 0).DistanceTo(new GeoCoordinate(1, 0));

        Assert.InRange(distance, 111_150, 111_250);
    }

    [Fact]
    public void Distancia_entre_dois_pontos_de_Aracaju_bate_com_o_PostGIS()
    {
        // Mesmos pontos do teste de integração de paradas próximas; o PostGIS (elipsoide) dá ~555,9 m.
        var distance = new GeoCoordinate(-10.9115, -37.0515).DistanceTo(new GeoCoordinate(-10.9068, -37.0497));

        Assert.InRange(distance, 550, 562);
    }
}
