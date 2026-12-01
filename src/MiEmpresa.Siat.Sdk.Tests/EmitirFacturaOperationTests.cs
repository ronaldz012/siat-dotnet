using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MiEmpresa.Siat.Sdk.Clients;
using MiEmpresa.Siat.Sdk.Hashing;
using MiEmpresa.Siat.Sdk.Models;
using MiEmpresa.Siat.Sdk.Models.Requests;
using MiEmpresa.Siat.Sdk.Operations;
using MiEmpresa.Siat.Sdk.Options;
using Xunit;

namespace MiEmpresa.Siat.Sdk.Tests;

public class EmitirFacturaOperationTests
{
    [Fact]
    public async Task Emitir_ArmaElBodyYElDocumentoDelSin()
    {
        var (operation, handler) = Crear(Respuesta());

        var resultado = await operation.EjecutarAsync(Solicitud(), "token", CancellationToken.None);

        Assert.True(resultado.Transaccion);
        Assert.Equal("R-1", resultado.CodigoRecepcion);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Cuf));

        // El body SOAP: recepcionFactura > SolicitudServicioRecepcionFactura (plano).
        Assert.Contains("recepcionFactura", handler.LastRequestBody);
        Assert.Contains("SolicitudServicioRecepcionFactura", handler.LastRequestBody);

        var cuerpo = XDocument.Parse(handler.LastRequestBody!);
        var archivo = cuerpo.Descendants().First(e => e.Name.LocalName == "archivo").Value;
        var xml = Encoding.UTF8.GetString(
            HashCalculator.DescomprimirGzip(Convert.FromBase64String(archivo)));

        // Documento: raíz del XSD sin namespace, CUF, y detalle con unidadMedida.
        Assert.Contains("<?xml version=\"1.0\" encoding=\"utf-8\"?>", xml);
        Assert.Contains("<facturaComputarizadaCompraVenta", xml);
        Assert.Contains("xmlns:xsi", xml);
        Assert.Contains("xsi:noNamespaceSchemaLocation", xml);
        Assert.Contains("<cuf>", xml);
        Assert.Contains("<unidadMedida>58</unidadMedida>", xml);
        Assert.Contains("<codigoDocumentoSector>1</codigoDocumentoSector>", xml);

        // El XSD exige los elementos opcionales presentes (aunque nulos) y en orden.
        Assert.Contains("<complemento xsi:nil=\"true\"", xml);
        Assert.Contains("<numeroTarjeta xsi:nil=\"true\"", xml);
        Assert.Contains("<numeroSerie xsi:nil=\"true\"", xml);
        Assert.Contains("<numeroImei xsi:nil=\"true\"", xml);

        // fechaEnvio es el mismo instante local que la emisión (el SIN compara con hora de Bolivia).
        var fechaEmision = XDocument.Parse(xml)
            .Descendants().First(e => e.Name.LocalName == "fechaEmision").Value;
        var fechaEnvio = cuerpo.Descendants().First(e => e.Name.LocalName == "fechaEnvio").Value;
        Assert.Equal(fechaEmision, fechaEnvio);
        Assert.Equal(
            "https://pilotosiatservicios.impuestos.gob.bo/v2/ServicioFacturacionCompraVenta",
            handler.LastRequestUri!.ToString());
    }

    private static string Respuesta() => """
        <?xml version="1.0" encoding="utf-8"?>
        <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
          <soap:Body>
            <ns2:recepcionFacturaResponse xmlns:ns2="https://siat.impuestos.gob.bo/">
              <RespuestaServicioFacturacion>
                <codigoDescripcion>VALIDADA</codigoDescripcion>
                <codigoEstado>908</codigoEstado>
                <codigoRecepcion>R-1</codigoRecepcion>
                <mensajesList>
                  <codigo>908</codigo>
                  <descripcion>VALIDADA</descripcion>
                </mensajesList>
                <transaccion>true</transaccion>
              </RespuestaServicioFacturacion>
            </ns2:recepcionFacturaResponse>
          </soap:Body>
        </soap:Envelope>
        """;

    private static FacturaRequest Solicitud() => new()
    {
        Cabecera = new FacturaCabeceraRequest
        {
            NitEmisor = 7388296012,
            RazonSocialEmisor = "MI EMPRESA SRL",
            Municipio = "Cochabamba",
            Telefono = "70123456",
            NumeroFactura = 1,
            Cufd = "CUFD-TEST",
            CufdCodigoControl = "AB12CD34",
            Cuis = "CUIS-TEST",
            CodigoSistema = "228EFE45B102FC1060B2F",
            Ambiente = Ambiente.Pruebas,
            Modalidad = Modalidad.ComputarizadaEnLinea,
            CodigoSucursal = 0,
            CodigoPuntoVenta = 0,
            FechaEmision = new DateTime(2026, 12, 1, 10, 30, 15, 123, DateTimeKind.Utc),
            NombreRazonSocialCliente = "CLIENTE",
            CodigoTipoDocumentoIdentidad = TipoDocumentoIdentidad.CarnetIdentidad,
            NumeroDocumentoCliente = "7654321",
            CodigoCliente = "C-1",
            CodigoMetodoPago = CodigoMetodoPago.Efectivo,
            MontoTotal = 70m,
            CodigoMoneda = CodigoMoneda.Boliviano,
            TipoCambio = 1m,
            MontoTotalMoneda = 70m,
            MontoTotalSujetoIva = 70m,
            CodigoDocumentoSector = 1,
            TipoFacturaDocumento = TipoFacturaDocumento.ConDerechoCreditoFiscal,
            CodigoEmision = TipoEmision.Online,
            Leyenda = "Ley Nro 453",
            Usuario = "FacturaZ",
            Direccion = "Av. Principal 123",
        },
        Detalles =
        [
            new FacturaDetalleRequest
            {
                ActividadEconomica = 620100,
                CodigoProductoSin = 1000872,
                CodigoUnidadMedida = 58,
                Cantidad = 2m,
                CodigoProducto = "G-01",
                Descripcion = "GUANTES",
                PrecioUnitario = 35m,
                MontoDescuento = 0m,
                SubTotal = 70m,
            }
        ],
        CertificadoFirma = null,
    };

    private static (EmitirFacturaComputarizadaOperation Operation, MockHttpMessageHandler Handler) Crear(
        string responseXml)
    {
        var handler = new MockHttpMessageHandler(responseXml);
        var httpClient = new HttpClient(handler);
        var options = Microsoft.Extensions.Options.Options.Create(new SiatOptions { TimeoutSeconds = 30 });
        var client = new SiatHttpClient(httpClient, options, NullLogger<SiatHttpClient>.Instance);
        return (new EmitirFacturaComputarizadaOperation(client), handler);
    }
}
