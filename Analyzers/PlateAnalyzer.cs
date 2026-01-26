using System.Text.RegularExpressions;
using AnaliseTagRead.Models;
using AnaliseTagRead.Config;

namespace AnaliseTagRead.Analyzers
{
    public class PlateAnalyzer : ILogAnalyzer
    {
        private readonly AppSettings _settings;
        
        public string Name => "Placa";
        public string SufixoArquivo => _settings.SufixoArqPlacas;
        public string CabecalhoCSV => "Tipo;Placa;Dispositivo;Pista;Nome;PlacaRead;DataHora_TRN;DataHora_LOG;▲Tempo;TRN";
        public string StatusLido => _settings.StatusPlacaLida;
        public string StatusNaoLido => _settings.StatusPlacaNaoLida;
        
        public Regex LogPattern { get; } = new Regex(
            @"(?<datetime>\d{4}-\d{2}-\d{2}\s\d{2}:\d{2}:\d{2},\d{3})\s\|\s" +
            @"(?<origin>.*?)\s\|\s(?<thread>.*?)\s\|\s(?<level>\w+)\s\|\s" +
            @"LaneId:(?<laneid>\d{3})\s\|\sPlate\sRead\s\|\splate=(?<plate>[A-Z0-9]+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        
        public PlateAnalyzer(AppSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }
        
        public string ExtractKeyFromCsv(CsvRecord record, string tipoMovimento) 
            => record.Placa.ToUpperInvariant().Trim();
        
        public string ExtractKeyFromLog(LogEntry logEntry) 
            => logEntry.PlacaNormalizada;
        
        public bool IsValidLogLine(string line) 
            => line.Contains("Plate Read", StringComparison.OrdinalIgnoreCase);
        
        public LogEntry? ParseLogLine(string line)
        {
            var match = LogPattern.Match(line);
            if (!match.Success) return null;
            
            try
            {
                return new LogEntry
                {
                    DataHora = DateTime.ParseExact(
                        match.Groups["datetime"].Value, 
                        "yyyy-MM-dd HH:mm:ss,fff", 
                        System.Globalization.CultureInfo.InvariantCulture
                    ),
                    Origin = match.Groups["origin"].Value,
                    Thread = match.Groups["thread"].Value,
                    LogLevel = match.Groups["level"].Value,
                    LaneId = match.Groups["laneid"].Value,
                    Plate = match.Groups["plate"].Value
                };
            }
            catch { return null; }
        }
    }
}
