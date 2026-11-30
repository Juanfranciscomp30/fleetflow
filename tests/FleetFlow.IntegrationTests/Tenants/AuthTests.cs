using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using FleetFlow.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FleetFlow.IntegrationTests.Tenants;

/// <summary>Spec 01 · CA-05 a CA-09: login, token y perfil.</summary>
public sealed class AuthTests(FleetFlowApiFactory factory) : IClassFixture<FleetFlowApiFactory>
{
    [Fact]
    public async Task CA05_login_correcto_devuelve_jwt_con_sub_tenant_id_y_role_que_caduca_en_60_minutos()
    {
        var client = factory.CreateClient();
        var email = TestData.UniqueEmail("admin");
        var tenant = await client.RegisterTenantAsync(email);

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = TestData.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        var jwt = new JsonWebToken(login.AccessToken);
        Assert.Equal(tenant.AdminUserId.ToString(), jwt.GetClaim("sub").Value);
        Assert.Equal(tenant.TenantId.ToString(), jwt.GetClaim("tenant_id").Value);
        Assert.Equal("Admin", jwt.GetClaim("role").Value);
        Assert.Equal(TimeSpan.FromMinutes(60), jwt.ValidTo - jwt.IssuedAt);
        Assert.Equal(jwt.ValidTo, login.ExpiresAt.UtcDateTime, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CA06_credenciales_erroneas_devuelven_401_con_el_mismo_mensaje()
    {
        var client = factory.CreateClient();
        var email = TestData.UniqueEmail("admin");
        await client.RegisterTenantAsync(email);

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Incorrecta123" });
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/login", new { email = TestData.UniqueEmail("nadie"), password = TestData.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        var p1 = await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>();
        var p2 = await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.False(string.IsNullOrWhiteSpace(p1!.Detail));
        Assert.Equal(p1.Title, p2!.Title);
        Assert.Equal(p1.Detail, p2.Detail);
    }

    [Fact]
    public async Task CA07_sin_token_devuelve_401()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CA08_token_caducado_devuelve_401()
    {
        var client = factory.CreateClient();
        var email = TestData.UniqueEmail("admin");
        var tenant = await client.RegisterTenantAsync(email);
        var expired = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = FleetFlowApiFactory.Issuer,
            Audience = FleetFlowApiFactory.Audience,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", tenant.AdminUserId.ToString()),
                new Claim("tenant_id", tenant.TenantId.ToString()),
                new Claim("role", "Admin"),
            ]),
            NotBefore = DateTime.UtcNow.AddHours(-2),
            IssuedAt = DateTime.UtcNow.AddHours(-2),
            Expires = DateTime.UtcNow.AddMinutes(-60),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(FleetFlowApiFactory.SigningKey)), SecurityAlgorithms.HmacSha256),
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expired);

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CA08_token_con_firma_alterada_devuelve_401()
    {
        var client = factory.CreateClient();
        var email = TestData.UniqueEmail("admin");
        await client.RegisterTenantAsync(email);
        var login = await client.LoginAsync(email);
        var parts = login.AccessToken.Split('.');
        var signature = parts[2];
        var tamperedSignature = (signature[0] == 'A' ? "B" : "A") + signature[1..];
        var tampered = $"{parts[0]}.{parts[1]}.{tamperedSignature}";
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tampered);

        var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CA09_perfil_propio_devuelve_los_datos_y_el_nombre_de_la_empresa()
    {
        var client = factory.CreateClient();
        var email = TestData.UniqueEmail("admin");
        var companyName = TestData.UniqueCompanyName();
        var tenant = await client.RegisterTenantAsync(email, companyName);
        await client.AuthenticateAsync(email);

        var me = await client.GetFromJsonAsync<MeResponse>("/api/me");

        Assert.Equal(tenant.AdminUserId, me!.UserId);
        Assert.Equal(email, me.Email);
        Assert.Equal("Admin Test", me.FullName);
        Assert.Equal("Admin", me.Role);
        Assert.Equal(tenant.TenantId, me.TenantId);
        Assert.Equal(companyName, me.CompanyName);
    }
}
