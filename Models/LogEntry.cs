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
        public string Issuer { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public string Rssi { get; set; } = string.Empty;
        public string Power { get; set; } = string.Empty;

        //private string? _nomePista;
        //public string NomePista
        //{
        //    get
        //    {
        //        if (_nomePista == null)
        //        {
        //            _nomePista = ExtrairNomePista();
        //        }
        //        return _nomePista;
        //    }
        //}

        //private string ExtrairNomePista()
        //{
        //    if (string.IsNullOrEmpty(Origin))
        //        return string.Empty;
        //
        //    // Extrair apenas o Nome após "SpartanPy.Lane."
        //    const string prefix = "SpartanPy.Lane.";
        //    int startIndex = Origin.IndexOf(prefix);
        //
        //    if (startIndex >= 0)
        //    {
        //        return Origin.Substring(startIndex + prefix.Length).Trim();
        //    }
        //
        //    return string.Empty;
        //}

        public int PistaNumero => int.TryParse(LaneId, out int Pista) ? Pista : 0;

        public string TagNormalizado => Tag.TrimStart('0');
    }
}
