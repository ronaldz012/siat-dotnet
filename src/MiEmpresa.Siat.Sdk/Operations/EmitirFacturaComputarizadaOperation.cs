namespace MiEmpresa.Siat.Sdk.Operations;

using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

using MiEmpresa.Siat.Sdk.Clients;
using MiEmpresa.Siat.Sdk.Cuf;
using MiEmpresa.Siat.Sdk.Hashing;
using MiEmpresa.Siat.Sdk.Models;
using MiEmpresa.Siat.Sdk.Models.Requests;
using MiEmpresa.Siat.Sdk.Models.Responses;
using MiEmpresa.Siat.Sdk.Xml;

public sealed class EmitirFacturaComputarizadaOperation
{
    private readonly ISiatClient _client;

    public EmitirFacturaComputarizadaOperation(ISiatClient client)
    {
        _client = client;
    }

    public async Task<EmisionResponse> EjecutarAsync(FacturaRequest request, string token, CancellationToken ct)
    {
        var facturaXml = ConstruirFacturaXml(request, out var cufGenerado);
        var (hashArchivo, archivoBase64) = HashCalculator.ComprimirYHashear(facturaXml);

        var soapRequest = new FacturaSoapRequest
        {
            SolicitudServicioRecepcionFactura = new SolicitudServicioRecepcionFactura
            {
                CodigoAmbiente = (int)request.Cabecera.Ambiente,
                CodigoDocumentoSector = request.Cabecera.CodigoDocumentoSector,
                CodigoEmision = (int)request.Cabecera.CodigoEmision,
                CodigoModalidad = (int)request.Cabecera.Modalidad,
                CodigoPuntoVenta = request.Cabecera.CodigoPuntoVenta,
                CodigoSistema = request.Cabecera.CodigoSistema,
                CodigoSucursal = request.Cabecera.CodigoSucursal,
                Cufd = request.Cabecera.Cufd,
                Cuis = request.Cabecera.Cuis,
                Nit = request.Cabecera.NitEmisor,
                TipoFacturaDocumento = (int)request.Cabecera.TipoFacturaDocumento,
                Archivo = archivoBase64,
                // El SIN valida contra hora local de Bolivia (UTC-4) con 5 min de tolerancia:
                // el documento ya trae la fecha de emisión local y el envío es el mismo instante.
                FechaEnvio = request.Cabecera.FechaEmision.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture),
                HashArchivo = hashArchivo
            }
        };

        var serviceName = ObtenerServicioFacturacion(request.Cabecera.CodigoDocumentoSector);

        var response = await _client.PostSoapAsync<FacturaSoapRequest, FacturaSoapResponse>(
            serviceName,
            soapRequest,
            token,
            request.Cabecera.Ambiente,
            request.Cabecera.Version,
            ct);

        return MapearRespuesta(response, cufGenerado);
    }

    private static string ConstruirFacturaXml(FacturaRequest request, out string cuf)
    {
        var (cabecera, cufCalculado) = MapearCabecera(request.Cabecera);
        cuf = cufCalculado;

        var factura = new FacturaComputarizada
        {
            Cabecera = cabecera,
            Detalle = request.Detalles.Select(MapearDetalle).ToArray()
        };

        var serializer = new XmlSerializer(typeof(FacturaComputarizada));
        using var stringWriter = new Utf8StringWriter();
        using var xmlWriter = XmlWriter.Create(stringWriter, new XmlWriterSettings
        {
            Indent = true,
            OmitXmlDeclaration = false,
            Encoding = Encoding.UTF8
        });
        serializer.Serialize(xmlWriter, factura);
        return stringWriter.ToString();
    }

    /// <summary>
    /// StringWriter declara UTF-16 por defecto; el archivo se comprime como UTF-8, así que
    /// la declaración XML debe ser UTF-8 (el SIN valida el documento con ese encoding).
    /// </summary>
    private sealed class Utf8StringWriter : StringWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
    }

    private static (FacturaCabeceraXml Xml, string Cuf) MapearCabecera(FacturaCabeceraRequest c)
    {
        var cuf = CufGenerator.Generar(
            nit: c.NitEmisor,
            fechaEmision: c.FechaEmision,
            codigoSucursal: c.CodigoSucursal,
            codigoModalidad: (int)c.Modalidad,
            codigoEmision: (int)c.CodigoEmision,
            tipoFacturaDocumento: (int)c.TipoFacturaDocumento,
            codigoDocumentoSector: c.CodigoDocumentoSector,
            numeroFactura: c.NumeroFactura,
            codigoPuntoVenta: c.CodigoPuntoVenta,
            cufdCodigoControl: c.CufdCodigoControl);

        // Orden exacto del XSD (facturaComputarizadaCompraVenta).
        var xml = new FacturaCabeceraXml
        {
            NitEmisor = c.NitEmisor,
            RazonSocialEmisor = c.RazonSocialEmisor,
            Municipio = c.Municipio,
            Telefono = c.Telefono,
            NumeroFactura = c.NumeroFactura,
            Cuf = cuf,
            Cufd = c.Cufd,
            CodigoSucursal = c.CodigoSucursal,
            Direccion = c.Direccion ?? string.Empty,
            CodigoPuntoVenta = c.CodigoPuntoVenta,
            FechaEmision = c.FechaEmision.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture),
            NombreRazonSocial = c.NombreRazonSocialCliente,
            CodigoTipoDocumentoIdentidad = (int)c.CodigoTipoDocumentoIdentidad,
            NumeroDocumento = c.NumeroDocumentoCliente,
            Complemento = c.Complemento,
            CodigoCliente = c.CodigoCliente,
            CodigoMetodoPago = (int)c.CodigoMetodoPago,
            MontoTotal = c.MontoTotal,
            MontoTotalSujetoIva = c.MontoTotalSujetoIva,
            CodigoMoneda = (int)c.CodigoMoneda,
            TipoCambio = c.TipoCambio,
            MontoTotalMoneda = c.MontoTotalMoneda,
            MontoGiftCard = c.MontoGiftCard,
            DescuentoAdicional = c.DescuentoAdicional,
            CodigoExcepcion = c.CodigoExcepcion,
            Cafc = c.Ccafc,
            Leyenda = c.Leyenda ?? string.Empty,
            Usuario = c.Usuario ?? string.Empty,
            CodigoDocumentoSector = c.CodigoDocumentoSector
        };

        return (xml, cuf);
    }

    private static FacturaDetalleXml MapearDetalle(FacturaDetalleRequest d) => new()
    {
        ActividadEconomica = d.ActividadEconomica.ToString(CultureInfo.InvariantCulture),
        CodigoProductoSin = d.CodigoProductoSin,
        CodigoProducto = d.CodigoProducto,
        Descripcion = d.Descripcion,
        Cantidad = d.Cantidad,
        UnidadMedida = d.CodigoUnidadMedida,
        PrecioUnitario = d.PrecioUnitario,
        MontoDescuento = d.MontoDescuento,
        SubTotal = d.SubTotal,
        NumeroSerie = d.NumeroSerie,
        NumeroImei = d.NumeroImei
    };

    private static string ObtenerServicioFacturacion(int codigoDocumentoSector)
    {
        return codigoDocumentoSector switch
        {
            13 => "ServicioFacturacionServicioBasico",
            1 => "ServicioFacturacionCompraVenta",
            15 => "ServicioFacturacionEntidadFinanciera",
            22 => "ServicioFacturacionTelecomunicaciones",
            24 => "ServicioFacturacionDocumentoAjuste",
            _ => "ServicioFacturacionComputarizada"
        };
    }

    private static EmisionResponse MapearRespuesta(FacturaSoapResponse soapResp, string cufGenerado)
    {
        var resp = soapResp.RespuestaServicioFacturacion;
        return new EmisionResponse
        {
            Transaccion = resp.Transaccion,
            CodigoRecepcion = resp.CodigoRecepcion,
            Cuf = cufGenerado,
            Mensajes = (resp.MensajesList ?? Array.Empty<SiatMensajeSoap>())
                .Select(m => new SiatMensaje { Codigo = m.Codigo, Descripcion = m.Descripcion })
                .ToList()
        };
    }
}

/// <summary>Body de <c>recepcionFactura</c>: el payload va plano (el XSD aplana la herencia).</summary>
[XmlRoot("recepcionFactura", Namespace = SoapEnvelopeBuilder.SiatNamespace)]
public sealed class FacturaSoapRequest
{
    [XmlElement("SolicitudServicioRecepcionFactura", Namespace = "")]
    public SolicitudServicioRecepcionFactura SolicitudServicioRecepcionFactura { get; set; } = new();
}

/// <summary>Campos en el orden del WSDL (solicitudRecepcion + archivo/fechaEnvio/hashArchivo).</summary>
public sealed class SolicitudServicioRecepcionFactura
{
    [XmlElement("codigoAmbiente", Namespace = "")]
    public int CodigoAmbiente { get; set; }

    [XmlElement("codigoDocumentoSector", Namespace = "")]
    public int CodigoDocumentoSector { get; set; }

    [XmlElement("codigoEmision", Namespace = "")]
    public int CodigoEmision { get; set; }

    [XmlElement("codigoModalidad", Namespace = "")]
    public int CodigoModalidad { get; set; }

    [XmlElement("codigoPuntoVenta", Namespace = "")]
    public int CodigoPuntoVenta { get; set; }

    [XmlElement("codigoSistema", Namespace = "")]
    public string CodigoSistema { get; set; } = string.Empty;

    [XmlElement("codigoSucursal", Namespace = "")]
    public int CodigoSucursal { get; set; }

    [XmlElement("cufd", Namespace = "")]
    public string Cufd { get; set; } = string.Empty;

    [XmlElement("cuis", Namespace = "")]
    public string Cuis { get; set; } = string.Empty;

    [XmlElement("nit", Namespace = "")]
    public long Nit { get; set; }

    [XmlElement("tipoFacturaDocumento", Namespace = "")]
    public int TipoFacturaDocumento { get; set; }

    [XmlElement("archivo", Namespace = "")]
    public string Archivo { get; set; } = string.Empty;

    [XmlElement("fechaEnvio", Namespace = "")]
    public string FechaEnvio { get; set; } = string.Empty;

    [XmlElement("hashArchivo", Namespace = "")]
    public string HashArchivo { get; set; } = string.Empty;
}

[XmlRoot("recepcionFacturaResponse")]
public sealed class FacturaSoapResponse
{
    [XmlElement("RespuestaServicioFacturacion", Namespace = "")]
    public RespuestaServicioFacturacionSoap RespuestaServicioFacturacion { get; set; } = new();
}

/// <summary>Respuesta de recepción (respuestaRecepcion del WSDL).</summary>
public sealed class RespuestaServicioFacturacionSoap
{
    [XmlElement("codigoDescripcion", Namespace = "")]
    public string? CodigoDescripcion { get; set; }

    [XmlElement("codigoEstado", Namespace = "")]
    public int? CodigoEstado { get; set; }

    [XmlElement("codigoRecepcion", Namespace = "")]
    public string? CodigoRecepcion { get; set; }

    [XmlElement("mensajesList", Namespace = "")]
    public SiatMensajeSoap[] MensajesList { get; set; } = Array.Empty<SiatMensajeSoap>();

    [XmlElement("transaccion", Namespace = "")]
    public bool Transaccion { get; set; }
}

/// <summary>
/// Documento fiscal computarizado (XSD del SIN): sin namespace y con
/// <c>xsi:noNamespaceSchemaLocation</c>; cabecera y detalle en el orden del esquema.
/// </summary>
[XmlRoot("facturaComputarizadaCompraVenta")]
public sealed class FacturaComputarizada
{
    [XmlAttribute("noNamespaceSchemaLocation", Namespace = "http://www.w3.org/2001/XMLSchema-instance")]
    public string XsiSchemaLocation { get; set; } = "facturaComputarizadaCompraVenta.xsd";

    [XmlElement("cabecera")]
    public FacturaCabeceraXml Cabecera { get; set; } = new();

    [XmlElement("detalle")]
    public FacturaDetalleXml[] Detalle { get; set; } = Array.Empty<FacturaDetalleXml>();
}

public sealed class FacturaCabeceraXml
{
    [XmlElement("nitEmisor")]
    public long NitEmisor { get; set; }

    [XmlElement("razonSocialEmisor")]
    public string RazonSocialEmisor { get; set; } = string.Empty;

    [XmlElement("municipio")]
    public string Municipio { get; set; } = string.Empty;

    [XmlElement("telefono")]
    public string Telefono { get; set; } = string.Empty;

    [XmlElement("numeroFactura")]
    public long NumeroFactura { get; set; }

    [XmlElement("cuf")]
    public string Cuf { get; set; } = string.Empty;

    [XmlElement("cufd")]
    public string Cufd { get; set; } = string.Empty;

    [XmlElement("codigoSucursal")]
    public int CodigoSucursal { get; set; }

    [XmlElement("direccion")]
    public string Direccion { get; set; } = string.Empty;

    [XmlElement("codigoPuntoVenta")]
    public int CodigoPuntoVenta { get; set; }

    [XmlElement("fechaEmision")]
    public string FechaEmision { get; set; } = string.Empty;

    [XmlElement("nombreRazonSocial")]
    public string NombreRazonSocial { get; set; } = string.Empty;

    [XmlElement("codigoTipoDocumentoIdentidad")]
    public int CodigoTipoDocumentoIdentidad { get; set; }

    [XmlElement("numeroDocumento")]
    public string NumeroDocumento { get; set; } = string.Empty;

    [XmlElement("complemento", IsNullable = true)]
    public string? Complemento { get; set; }

    [XmlElement("codigoCliente")]
    public string CodigoCliente { get; set; } = string.Empty;

    [XmlElement("codigoMetodoPago")]
    public int CodigoMetodoPago { get; set; }

    [XmlElement("numeroTarjeta", IsNullable = true)]
    public string? NumeroTarjeta { get; set; }

    [XmlElement("montoTotal")]
    public decimal MontoTotal { get; set; }

    [XmlElement("montoTotalSujetoIva")]
    public decimal MontoTotalSujetoIva { get; set; }

    [XmlElement("codigoMoneda")]
    public int CodigoMoneda { get; set; }

    [XmlElement("tipoCambio")]
    public decimal TipoCambio { get; set; }

    [XmlElement("montoTotalMoneda")]
    public decimal MontoTotalMoneda { get; set; }

    [XmlElement("montoGiftCard", IsNullable = true)]
    public decimal? MontoGiftCard { get; set; }

    [XmlElement("descuentoAdicional", IsNullable = true)]
    public decimal? DescuentoAdicional { get; set; }

    [XmlElement("codigoExcepcion", IsNullable = true)]
    public int? CodigoExcepcion { get; set; }

    [XmlElement("cafc", IsNullable = true)]
    public string? Cafc { get; set; }

    [XmlElement("leyenda")]
    public string Leyenda { get; set; } = string.Empty;

    [XmlElement("usuario")]
    public string Usuario { get; set; } = string.Empty;

    [XmlElement("codigoDocumentoSector")]
    public int CodigoDocumentoSector { get; set; }
}

public sealed class FacturaDetalleXml
{
    [XmlElement("actividadEconomica")]
    public string ActividadEconomica { get; set; } = string.Empty;

    [XmlElement("codigoProductoSin")]
    public int CodigoProductoSin { get; set; }

    [XmlElement("codigoProducto")]
    public string CodigoProducto { get; set; } = string.Empty;

    [XmlElement("descripcion")]
    public string Descripcion { get; set; } = string.Empty;

    [XmlElement("cantidad")]
    public decimal Cantidad { get; set; }

    [XmlElement("unidadMedida")]
    public int UnidadMedida { get; set; }

    [XmlElement("precioUnitario")]
    public decimal PrecioUnitario { get; set; }

    [XmlElement("montoDescuento", IsNullable = true)]
    public decimal? MontoDescuento { get; set; }

    [XmlElement("subTotal")]
    public decimal SubTotal { get; set; }

    [XmlElement("numeroSerie", IsNullable = true)]
    public string? NumeroSerie { get; set; }

    [XmlElement("numeroImei", IsNullable = true)]
    public string? NumeroImei { get; set; }
}
