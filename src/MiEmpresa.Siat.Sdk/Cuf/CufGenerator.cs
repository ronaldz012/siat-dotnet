namespace MiEmpresa.Siat.Sdk.Cuf;

using System.Globalization;
using System.Numerics;

/// <summary>
/// CUF (Código Único de Factura) según el algoritmo del SIAT: clave de 53 dígitos
/// (nit + fecha/hora con milisegundos + sucursal + modalidad + emisión + tipo de
/// factura + documento sector + número de factura + punto de venta), dígito
/// verificador módulo 11, conversión a hexadecimal y concatenación del código de
/// control del CUFD vigente.
/// </summary>
public static class CufGenerator
{
    public static string Generar(
        long nit,
        DateTime fechaEmision,
        int codigoSucursal,
        int codigoModalidad,
        int codigoEmision,
        int tipoFacturaDocumento,
        int codigoDocumentoSector,
        long numeroFactura,
        int codigoPuntoVenta,
        string cufdCodigoControl)
    {
        var cadena = string.Concat(
            nit.ToString("D13", CultureInfo.InvariantCulture),
            fechaEmision.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture),
            codigoSucursal.ToString("D4", CultureInfo.InvariantCulture),
            codigoModalidad.ToString("D1", CultureInfo.InvariantCulture),
            codigoEmision.ToString("D1", CultureInfo.InvariantCulture),
            tipoFacturaDocumento.ToString("D1", CultureInfo.InvariantCulture),
            codigoDocumentoSector.ToString("D2", CultureInfo.InvariantCulture),
            numeroFactura.ToString("D10", CultureInfo.InvariantCulture),
            codigoPuntoVenta.ToString("D4", CultureInfo.InvariantCulture));

        cadena += DigitoVerificador(cadena);

        // BigInteger antepone un 0 cuando el primer dígito hex es 8-F (para no
        // confundirse con negativos); el CUF va sin ese relleno, como el SIN.
        var hexadecimal = BigInteger.Parse(cadena, CultureInfo.InvariantCulture)
            .ToString("X", CultureInfo.InvariantCulture)
            .TrimStart('0');

        return hexadecimal + cufdCodigoControl;
    }

    /// <summary>Dígito verificador módulo 11 con pesos 2..9 de derecha a izquierda.</summary>
    private static string DigitoVerificador(string cadena)
    {
        var suma = 0;
        var peso = 2;

        for (var i = cadena.Length - 1; i >= 0; i--)
        {
            suma += (cadena[i] - '0') * peso;
            peso++;
            if (peso > 9)
                peso = 2;
        }

        var digito = suma % 11;
        return digito == 10 ? "1" : digito.ToString(CultureInfo.InvariantCulture);
    }
}
