namespace AnaliseTagRead.Models
{
    public class CsvRecord
    {
        public string Dispositivo { get; set; } = string.Empty;
        public string Placa { get; set; } = string.Empty;
        public DateTime DataHoraEntrada { get; set; }
        public int PistaEntrada { get; set; }
        public int StatusEntrada { get; set; }
        public DateTime DataHoraSaida { get; set; }
        public int PistaSaida { get; set; }
        public int StatusSaida { get; set; }

        public string DispositivoNormalizado => Dispositivo.TrimStart('0');
    }
}
