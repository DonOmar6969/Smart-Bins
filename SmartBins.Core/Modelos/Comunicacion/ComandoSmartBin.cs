using System.Text.Json.Serialization;

namespace SmartBins.Core.Modelos.Comunicacion
{
    public sealed class ComandoSmartBin
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("slot")]
        public int Slot { get; set; }

        [JsonPropertyName("comando")]
        public string Comando { get; set; } = string.Empty;
    }
}