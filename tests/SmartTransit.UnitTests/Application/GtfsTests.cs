using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SmartTransit.Application.Gtfs;
using SmartTransit.Domain.Common;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class GtfsTests
{
    private static readonly string SampleFeed = Path.Combine(AppContext.BaseDirectory, "fixtures", "gtfs-minimo");

    [Fact]
    public void Leitor_csv_trata_aspas_virgulas_bom_e_crlf()
    {
        var csv = "﻿id,nome,obs\r\n1,\"Rodoviária / Riomar, via Jardins\",\"diz \"\"oi\"\"\"\r\n\r\n2,Simples,\n";

        var rows = GtfsCsvReader.Read(new StringReader(csv)).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal("Rodoviária / Riomar, via Jardins", rows[0]["nome"]);
        Assert.Equal("diz \"oi\"", rows[0]["obs"]);
        Assert.Equal("Simples", rows[1]["nome"]);
        Assert.Null(rows[1]["obs"]);
        Assert.Null(rows[1]["coluna_que_nao_existe"]);
    }

    [Fact]
    public void Parser_usa_a_viagem_de_ida_mais_completa_e_ignora_estacoes()
    {
        using var source = GtfsFeedSource.FromDirectory(SampleFeed);

        var feed = GtfsFeedParser.Parse(source);

        Assert.Equal(11, feed.Stops.Count);
        var r001 = feed.Routes.Single(r => r.Id == "R001");
        Assert.Equal("001", r001.Code);
        Assert.Equal(["S01", "S02", "S03", "S06", "S05", "S07", "S08"], r001.StopIds);
        Assert.Equal("Rodoviária / Riomar, via Jardins", feed.Routes.Single(r => r.Id == "R003").Name);
    }

    [Fact]
    public void Feed_sem_arquivo_obrigatorio_e_recusado()
    {
        var empty = Directory.CreateTempSubdirectory().FullName;
        using var source = GtfsFeedSource.FromDirectory(empty);

        var ex = Assert.Throws<DomainException>(() => GtfsFeedParser.Parse(source));
        Assert.Contains("stops.txt", ex.Message);
    }

    [Fact]
    public async Task Importacao_e_idempotente()
    {
        var stops = new FakeStopRepository();
        var lines = new FakeLineRepository();
        var service = new GtfsImportService(stops, lines, new FakeUnitOfWork(), new FakeTimeProvider(),
            NullLogger<GtfsImportService>.Instance);

        using (var source = GtfsFeedSource.FromDirectory(SampleFeed))
        {
            var first = await service.ImportAsync(source);
            Assert.Equal((11, 0, 3, 0), (first.StopsCreated, first.StopsUpdated, first.LinesCreated, first.LinesUpdated));
        }

        using (var source = GtfsFeedSource.FromDirectory(SampleFeed))
        {
            var second = await service.ImportAsync(source);
            Assert.Equal((0, 11, 0, 3), (second.StopsCreated, second.StopsUpdated, second.LinesCreated, second.LinesUpdated));
        }

        Assert.Equal(11, stops.Items.Count);
        Assert.Equal(7, lines.Items.Single(l => l.Code == "001").Stops.Count);
    }

    [Fact]
    public void Feed_de_Aracaju_gerado_do_OSM_tem_paradas_reais_e_linhas_consistentes()
    {
        using var source = GtfsFeedSource.FromDirectory(Path.Combine(AppContext.BaseDirectory, "samples", "aracaju"));

        var feed = GtfsFeedParser.Parse(source);

        Assert.Equal(0, feed.SkippedRows);
        Assert.True(feed.Stops.Count > 400);
        Assert.All(feed.Stops, s => Assert.InRange(s.Latitude, -11.2, -10.8));
        var stopIds = feed.Stops.Select(s => s.Id).ToHashSet();
        Assert.Equal(4, feed.Routes.Count);
        Assert.All(feed.Routes, r =>
        {
            Assert.True(r.StopIds.Count >= 15);
            Assert.All(r.StopIds, id => Assert.Contains(id, stopIds));
            Assert.Equal(r.StopIds.Count, r.StopIds.Distinct().Count());
        });
    }
}
