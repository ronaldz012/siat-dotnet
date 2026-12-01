namespace MiEmpresa.Siat.Sdk.Options;

using MiEmpresa.Siat.Sdk.Models;

public sealed class SiatOptions
{
    public const string SectionName = "Siat";

    public string BaseUrlPruebas { get; set; } = "https://pilotosiatservicios.impuestos.gob.bo/v2";

    /// <summary>Base v3 en piloto (`/sfd`). En producción solo existe v2.</summary>
    public string BaseUrlPruebasV3 { get; set; } = "https://pilotosiatservicios.impuestos.gob.bo/sfd";

    public string BaseUrlProduccion { get; set; } = "https://siatrest.impuestos.gob.bo/v2";

    public int TimeoutSeconds { get; set; } = 30;

    public int MaxRetryAttempts { get; set; } = 3;
    public int RetryDelaySeconds { get; set; } = 2;

    public string UserAgent { get; set; } = "MiEmpresa.Siat.Sdk/1.0";

    public bool ValidateXmlAgainstXsd { get; set; } = true;

    /// <summary>Base por ambiente y versión. Producción siempre v2 (no expone `/sfd`).</summary>
    internal string GetBaseUrl(Ambiente ambiente, SiatVersion version) =>
        ambiente == Ambiente.Produccion
            ? BaseUrlProduccion
            : version == SiatVersion.V3 ? BaseUrlPruebasV3 : BaseUrlPruebas;
}
