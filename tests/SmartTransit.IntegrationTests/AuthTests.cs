using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SmartTransit.Application.Auth;
using SmartTransit.Application.Stops;
using SmartTransit.Domain.Users;

namespace SmartTransit.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory api)
{
    [Fact]
    public async Task Cadastro_login_e_dados_do_usuario()
    {
        var client = api.CreateClient();
        var email = $"{Guid.NewGuid():N}@exemplo.com";

        var register = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Ana", email, "senha-forte-123"));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var authenticated = await api.CreateClientAsync(email, "senha-forte-123");
        var me = await authenticated.GetFromJsonAsync<UserResponse>("/api/auth/me");

        Assert.Equal(email, me!.Email);
        Assert.Equal(UserRole.Passenger, me.Role);
    }

    [Fact]
    public async Task Senha_curta_e_email_invalido_voltam_400_com_os_campos()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Ana", "nao-e-email", "123"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Email", body);
        Assert.Contains("Password", body);
    }

    [Fact]
    public async Task Login_errado_volta_401_em_problem_details()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest(ApiFactory.AdminEmail, "senha-errada"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Refresh_token_so_pode_ser_usado_uma_vez()
    {
        var client = api.CreateClient();
        var login = await (await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword))).Content.ReadFromJsonAsync<AuthResponse>();

        var first = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(login!.RefreshToken));
        var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(login.RefreshToken));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
    }

    [Fact]
    public async Task Passageiro_nao_pode_cadastrar_parada_nem_enviar_posicao()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.com";
        await api.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest("Bia", email, "senha-forte-123"));
        var passenger = await api.CreateClientAsync(email, "senha-forte-123");

        var stop = await passenger.PostAsJsonAsync("/api/stops", new StopRequest("X", -10, -37));
        var position = await passenger.PostAsJsonAsync("/api/positions", new { vehicleId = 1, latitude = -10, longitude = -37 });
        var anonymous = await api.CreateClient().PostAsJsonAsync("/api/stops", new StopRequest("X", -10, -37));

        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, position.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Token_adulterado_e_recusado()
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.e30.assinatura-falsa");

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
