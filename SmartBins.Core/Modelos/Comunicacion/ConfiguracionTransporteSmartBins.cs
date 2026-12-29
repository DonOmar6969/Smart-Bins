using System.Globalization;

namespace SmartBins.Core.Modelos.Comunicacion;

/// <summary>
/// Opciones necesarias para elegir el transporte de Smart Bins.
/// </summary>
public sealed class ConfiguracionTransporteSmartBins
{
    public const string PuertoSerialPredeterminado = "COM3";
    public const int BaudRatePredeterminado = 9600;

    public ConfiguracionTransporteSmartBins(
        ModoTransporteSmartBins modo = ModoTransporteSmartBins.Simulada,
        string? puertoSerial = null,
        int baudRate = BaudRatePredeterminado)
    {
        Modo = modo;
        PuertoSerial = string.IsNullOrWhiteSpace(puertoSerial)
            ? PuertoSerialPredeterminado
            : puertoSerial.Trim();
        BaudRate = baudRate > 0 ? baudRate : BaudRatePredeterminado;
    }

    public ModoTransporteSmartBins Modo { get; }

    public string PuertoSerial { get; }

    public int BaudRate { get; }

    /// <summary>
    /// Convierte valores de configuración externos y conserva valores seguros
    /// cuando una clave no existe o contiene un valor no válido.
    /// </summary>
    public static ConfiguracionTransporteSmartBins DesdeValores(
        string? modo,
        string? puertoSerial,
        string? baudRate)
    {
        ModoTransporteSmartBins modoConfigurado =
            Enum.TryParse(modo, ignoreCase: true, out ModoTransporteSmartBins modoLeido) &&
            Enum.IsDefined(modoLeido)
                ? modoLeido
                : ModoTransporteSmartBins.Simulada;

        int baudRateConfigurado =
            int.TryParse(
                baudRate,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int baudRateLeido)
                ? baudRateLeido
                : BaudRatePredeterminado;

        return new ConfiguracionTransporteSmartBins(
            modoConfigurado,
            puertoSerial,
            baudRateConfigurado);
    }
}
