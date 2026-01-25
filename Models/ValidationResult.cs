namespace AnaliseTagRead.Models
{
    public class ValidationResult
    {
        public string Dispositivo { get; set; } = string.Empty;
        public string Placa { get; set; } = string.Empty;
        public string TipoMovimento { get; set; } = string.Empty; // "E" ou "S"
        public DateTime DataHoraDB { get; set; }
        public int PistaDB { get; set; }
        public DateTime? DataHoraLOG { get; set; }
        public int? PistaLOG { get; set; }
        public bool TagRead { get; set; }
        public double? TimeDifferenceSeconds { get; set; }
        public bool EhTransacaoAutomatica { get; set; } = true;
    }
}
