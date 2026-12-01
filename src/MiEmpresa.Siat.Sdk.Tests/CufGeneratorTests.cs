using MiEmpresa.Siat.Sdk.Cuf;
using Xunit;

namespace MiEmpresa.Siat.Sdk.Tests;

public class CufGeneratorTests
{
    [Fact]
    public void Generar_VectorStandard()
    {
        var cuf = CufGenerator.Generar(
            nit: 123456789,
            fechaEmision: new DateTime(2023, 10, 27, 10, 30, 0, DateTimeKind.Utc),
            codigoSucursal: 0,
            codigoModalidad: 1,
            codigoEmision: 1,
            tipoFacturaDocumento: 1,
            codigoDocumentoSector: 1,
            numeroFactura: 1,
            codigoPuntoVenta: 0,
            cufdCodigoControl: "ABCDE12345");

        Assert.Equal("8727F63A17E51334BEF276B0278B1DB6CF39E06A0ABCDE12345", cuf);
    }

    [Fact]
    public void Generar_ComputarizadaPv0()
    {
        var cuf = CufGenerator.Generar(
            nit: 7388296012,
            fechaEmision: new DateTime(2026, 12, 1, 10, 30, 15, 123, DateTimeKind.Utc),
            codigoSucursal: 0,
            codigoModalidad: 2,
            codigoEmision: 1,
            tipoFacturaDocumento: 1,
            codigoDocumentoSector: 1,
            numeroFactura: 1,
            codigoPuntoVenta: 0,
            cufdCodigoControl: "AB12CD34");

        Assert.Equal("1F987192388C051C27D4322AB35217FE2DB708606A5AB12CD34", cuf);
    }

    [Fact]
    public void Generar_DocumentoAjustePv2()
    {
        var cuf = CufGenerator.Generar(
            nit: 7388296012,
            fechaEmision: new DateTime(2026, 12, 1, 10, 30, 15, 123, DateTimeKind.Utc),
            codigoSucursal: 0,
            codigoModalidad: 2,
            codigoEmision: 1,
            tipoFacturaDocumento: 3,
            codigoDocumentoSector: 24,
            numeroFactura: 42,
            codigoPuntoVenta: 2,
            cufdCodigoControl: "AB12CD34");

        Assert.Equal("1F987192388C051C27D4322AB352498242CF9AE1655AB12CD34", cuf);
    }
}
