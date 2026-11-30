using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SmartTransit.Application.Gtfs;

namespace SmartTransit.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PlatformTests(ApiFactory api)
{
    [Fact]
    public async Task Reimportar_o_mesmo_GTFS_atualiza_sem_duplicar()
    {
        var admin = await api.CreateAdminClientAsync();
        using var zip = new MemoryStream();
        await ZipFile.CreateFromDirectoryAsync(ApiFactory.SampleFeed, zip, CompressionLevel.Fastest, includeBaseDirectory: false);
        zip.Position = 0;

        using var form = new MultipartFormDataContent();
        var file = new StreamContent(zip);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        form.Add(file, "feed", "gtfs.zip");

        var response = await admin.PostAsync("/api/gtfs/import", form);
        var result = await response.Content.ReadFromJsonAsync<GtfsImportResult>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((0, 11, 0, 3), (result!.StopsCreated, result.StopsUpdated, result.LinesCreated, result.LinesUpdated));
    }

    [Fact]
    public async Task Health_check_confere_Postgres_e_Redis()
    {
        var response = await api.CreateClient().GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Documento_OpenAPI_e_publicado()
    {
        var json = await api.CreateClient().GetStringAsync("/openapi/v1.json");

        Assert.Contains("/api/stops/{id}/arrivals", json);
        Assert.Contains("\"bearer\"", json);
    }
}
