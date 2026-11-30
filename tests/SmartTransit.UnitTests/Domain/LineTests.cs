using SmartTransit.Domain.Common;
using SmartTransit.Domain.Lines;

namespace SmartTransit.UnitTests.Domain;

public class LineTests
{
    private static Line LineWith(params long[] stops)
    {
        var line = new Line("101", "Centro / Bairro");
        line.SetStops(stops);
        return line;
    }

    private static long[] Order(Line line) => line.Stops.Select(s => s.StopId).ToArray();

    [Fact]
    public void Itinerario_mantem_a_ordem_recebida()
    {
        var line = LineWith(30, 10, 20);

        Assert.Equal([30, 10, 20], Order(line));
        Assert.Equal([1, 2, 3], line.Stops.Select(s => s.Sequence));
    }

    [Fact]
    public void Itinerario_nao_aceita_parada_repetida()
    {
        var ex = Assert.Throws<DomainException>(() => LineWith(1, 2, 1));
        Assert.Contains("1", ex.Message);
    }

    [Fact]
    public void Adiciona_parada_na_posicao_pedida_e_renumera()
    {
        var line = LineWith(1, 2, 3);

        line.AddStop(9, position: 2);

        Assert.Equal([1, 9, 2, 3], Order(line));
        Assert.Equal([1, 2, 3, 4], line.Stops.Select(s => s.Sequence));
    }

    [Fact]
    public void Adiciona_no_final_quando_posicao_nao_informada_ou_maior_que_o_itinerario()
    {
        var line = LineWith(1, 2);

        line.AddStop(3);
        line.AddStop(4, position: 99);

        Assert.Equal([1, 2, 3, 4], Order(line));
    }

    [Fact]
    public void Nao_adiciona_parada_que_ja_esta_na_linha()
    {
        var line = LineWith(1, 2);

        Assert.Throws<DomainException>(() => line.AddStop(2));
    }

    [Fact]
    public void Remove_parada_e_fecha_o_buraco_na_sequencia()
    {
        var line = LineWith(1, 2, 3);

        line.RemoveStop(2);

        Assert.Equal([1, 3], Order(line));
        Assert.Equal([1, 2], line.Stops.Select(s => s.Sequence));
    }

    [Fact]
    public void Remover_parada_que_nao_esta_na_linha_falha()
    {
        Assert.Throws<DomainException>(() => LineWith(1).RemoveStop(7));
    }

    [Theory]
    [InlineData("#1e88e5", "1E88E5")]
    [InlineData("43a047", "43A047")]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void Normaliza_a_cor(string? input, string? expected)
    {
        Assert.Equal(expected, new Line("1", "Linha", input).Color);
    }

    [Theory]
    [InlineData("azul")]
    [InlineData("#12345")]
    [InlineData("GGGGGG")]
    public void Rejeita_cor_invalida(string color)
    {
        Assert.Throws<DomainException>(() => new Line("1", "Linha", color));
    }

    [Fact]
    public void Codigo_e_nome_sao_obrigatorios()
    {
        Assert.Throws<DomainException>(() => new Line(" ", "Linha"));
        Assert.Throws<DomainException>(() => new Line("1", ""));
    }
}
