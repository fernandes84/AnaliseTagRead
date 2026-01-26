namespace AnaliseTagRead.Models
{
    public class LogEntry
    {
        public DateTime DataHora { get; set; }
        public string Origin { get; set; } = string.Empty;
        public string Thread { get; set; } = string.Empty;
        public string LogLevel { get; set; } = string.Empty;
        public string LaneId { get; set; } = string.Empty;
        public string EventType { get; set; } = string.Empty;
        
        // Campos Tag (RFID)
        public string Issuer { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public string Rssi { get; set; } = string.Empty;
        public string Power { get; set; } = string.Empty;
        
        // Campo Placa (LPR)
        public string Plate { get; set; } = string.Empty;

        // Propriedades computadas
        public int PistaNumero => int.TryParse(LaneId, out int pista) ? pista : 0;
        public string TagNormalizado => Tag.TrimStart('0');
        public string PlacaNormalizada => Plate.ToUpperInvariant().Trim();
    }
}
