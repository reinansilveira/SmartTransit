using Npgsql;
using SmartTransit.Infrastructure.Persistence;

namespace SmartTransit.UnitTests.Application;

public class PostgresConnectionStringTests
{
    [Fact]
    public void Converte_a_url_do_Neon_e_do_Render_para_o_formato_do_Npgsql()
    {
        var normalized = PostgresConnectionString.Normalize(
            "postgresql://usuario:s%40nha@ep-exemplo.us-east-1.aws.neon.tech/smarttransit?sslmode=require&channel_binding=require");

        var builder = new NpgsqlConnectionStringBuilder(normalized);
        Assert.Equal(("ep-exemplo.us-east-1.aws.neon.tech", 5432, "smarttransit"), (builder.Host, builder.Port, builder.Database));
        Assert.Equal(("usuario", "s@nha"), (builder.Username, builder.Password));
        Assert.Equal(SslMode.Require, builder.SslMode);
        Assert.Equal(ChannelBinding.Require, builder.ChannelBinding);
    }

    [Fact]
    public void Mantem_a_connection_string_que_ja_esta_no_formato_do_Npgsql()
    {
        const string connectionString = "Host=localhost;Port=5433;Database=smarttransit";

        Assert.Equal(connectionString, PostgresConnectionString.Normalize(connectionString));
    }
}
