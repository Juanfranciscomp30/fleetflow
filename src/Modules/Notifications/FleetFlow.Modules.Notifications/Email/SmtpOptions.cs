namespace FleetFlow.Modules.Notifications.Email;

/// <summary>Configuración SMTP (sección <c>Smtp</c>). En local apunta a Mailpit (localhost:1025, sin TLS ni usuario).</summary>
internal sealed class SmtpOptions
{
    public const string Section = "Smtp";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 1025;

    public bool EnableSsl { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string From { get; set; } = "facturacion@fleetflow.local";
}
