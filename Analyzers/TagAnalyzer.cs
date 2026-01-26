using System.Text.RegularExpressions;
using AnaliseTagRead.Models;
using AnaliseTagRead.Config;

namespace AnaliseTagRead.Analyzers
{
    public class TagAnalyzer : ILogAnalyzer
    {
        private readonly AppSettings _settings;
        
        public string Name => "Tag";
        public string SufixoArquivo => _settings.SufixoArqTags;
        public string CabecalhoCSV => "Tipo;Dispositivo;Placa;Pista;Nome;TagRead;DataHora_TRN;DataHora_LOG;▲Tempo;TRN";
        public string StatusLido => _settings.StatusTagLido;
        public string StatusNaoLido => _settings.StatusTagNaoLido;
        
        public Regex LogPattern { get; } = new Regex(
            @"(?<datetime>\d{4}-\d{2}-\d{2}\s\d{2}:\d{2}:\d{2},\d{3})\s\|\s" +
            @"(?<origin>.*?)\s\|\s(?<thread>.*?)\s\|\s(?<level>\w+)\s\|\s" +
            @"LaneId:(?<laneid>\d{3}).*?Tag\sRead.*?issuer=(?<issuer>\d+).*?tag=(?<tag>\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        
        public TagAnalyzer(AppSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }
        
        public string ExtractKeyFromCsv(CsvRecord record, string tipoMovimento) 
            => record.DispositivoNormalizado;
        
        public string ExtractKeyFromLog(LogEntry logEntry) 
            => logEntry.TagNormalizado;
        
        public bool IsValidLogLine(string line) 
            => line.Contains("Tag Read", StringComparison.OrdinalIgnoreCase);
        
        public LogEntry? ParseLogLine(string line)
        {
            var match = LogPattern.Match(line);
            if (!match.Success) return null;
            
            string issuer = match.Groups["issuer"].Value;
            if (issuer != _settings.EmissorPermitido) return null;
            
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
                    Issuer = issuer,
                    Tag = match.Groups["tag"].Value
                };
            }
            catch { return null; }
        }
    }
}
