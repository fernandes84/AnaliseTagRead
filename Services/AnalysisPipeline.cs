using AnaliseTagRead.Models;
using AnaliseTagRead.Config;
using AnaliseTagRead.Analyzers;

namespace AnaliseTagRead.Services
{
    public class AnalysisPipeline
    {
        private readonly AppSettings _settings;
        private readonly LoggerService _logger;
        private readonly PistaMapper _pistaMapper;
        
        public AnalysisPipeline(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _pistaMapper = pistaMapper ?? throw new ArgumentNullException(nameof(pistaMapper));
        }
        
        public List<ValidationResult> Execute(
            ILogAnalyzer analyzer,
            List<CsvRecord> csvRecords,
            string[] logFiles,
            string baseDirectory,
            string folderName)
        {
            _logger.Log($"========================================");
            _logger.Log($"  ANÁLISE: {analyzer.Name.ToUpper()}");
            _logger.Log($"========================================");
            _logger.Log(string.Empty);
            
            // Etapa 1: Parse Logs (aqui que aprende os nomes!)
            _logger.Log($"[ETAPA 1/4] Processamento de logs");
            var (indexedLogs, startDate, endDate) = ParseLogs(analyzer, logFiles);
            _logger.Log(string.Empty);
            
            // Etapa 2: Correlação
            _logger.Log($"[ETAPA 2/4] Correlação temporal");
            var correlator = new TimeCorrelator(_settings, _logger, _pistaMapper);
            var results = correlator.Correlate(csvRecords, indexedLogs, analyzer, startDate, endDate);
            _logger.Log(string.Empty);
            
            // Etapa 3: Exportação
            _logger.Log($"[ETAPA 3/4] Exportação de resultados");
            string outputPath = Path.Combine(baseDirectory, $"{folderName}{analyzer.SufixoArquivo}");
            var exporter = new CsvExporter(_settings, _logger, _pistaMapper);
            exporter.Export(outputPath, results, analyzer);
            _logger.Log(string.Empty);
            
            // Etapa 4: Resumo
            _logger.Log($"[ETAPA 4/4] Resumo estatístico");
            string resumoPath = Path.Combine(baseDirectory, $"{folderName}_resumo{analyzer.SufixoArquivo}");
            var summarizer = new StatisticalSummarizer(_settings, _logger, _pistaMapper);
            summarizer.Generate(resumoPath, results, analyzer);
            _logger.Log(string.Empty);
            
            _logger.Log($"[CONCLUÍDO] {analyzer.Name}");
            _logger.Log(string.Empty);
            
            return results;
        }
        
        private (Dictionary<string, List<LogEntry>>, DateTime?, DateTime?) ParseLogs(
            ILogAnalyzer analyzer, 
            string[] logFiles)
        {
            var indexed = new Dictionary<string, List<LogEntry>>(StringComparer.OrdinalIgnoreCase);
            DateTime? min = null, max = null;
            int valid = 0;
            var pistasUnicas = new HashSet<int>(); // ✅ Garante registro único por pista
            int totalLines = 0;
            
            foreach (var file in logFiles)
            {
                if (!File.Exists(file)) continue;
                
                var lines = File.ReadAllLines(file);
                totalLines += lines.Length;
                
                _logger.Log($"[INFO] {Path.GetFileName(file)} ({lines.Length:N0} linhas)");
                
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!analyzer.IsValidLogLine(lines[i])) 
                        continue;
                    
                    var log = analyzer.ParseLogLine(lines[i]);
                    if (log == null) 
                        continue;
                    
                    var date = log.DataHora.Date;
                    if (min == null || date < min) min = date;
                    if (max == null || date > max) max = date;
                    
                    var key = analyzer.ExtractKeyFromLog(log);
                    if (!indexed.ContainsKey(key)) 
                        indexed[key] = new List<LogEntry>();
                    
                    indexed[key].Add(log);
                    valid++;
                    
                    // ✅ REGISTRA NOME DA PISTA APENAS NA PRIMEIRA OCORRÊNCIA
                    if (log.PistaNumero > 0 && pistasUnicas.Add(log.PistaNumero))
                    {
                        _pistaMapper.TryRegistrarDoLog(log.PistaNumero, log.Origin);
                        
                        // Log de debug para ver nomes sendo aprendidos
                        _logger.Log($"[DEBUG] Pista {log.PistaNumero} → \"{log.Origin}\"", false);
                    }
                    
                    if ((i + 1) % 5000 == 0)
                        _logger.LogProgress(i + 1, lines.Length, $"Parse {Path.GetFileName(file)}");
                }
                
                _logger.LogProgress(lines.Length, lines.Length, $"Parse {Path.GetFileName(file)}");
            }
            
            _logger.Log($"[OK] {valid:N0} entradas válidas de {totalLines:N0} linhas totais");
            _logger.Log($"[INFO] {indexed.Count:N0} chaves únicas indexadas");
            _logger.Log($"[INFO] {pistasUnicas.Count} pistas únicas aprendidas dos logs"); // ✅ Mostra quantas pistas foram mapeadas
            
            if (min.HasValue && max.HasValue)
                _logger.Log($"[INFO] Range: {min:dd/MM/yyyy} - {max:dd/MM/yyyy}");
            
            return (indexed, min, max);
        }
    }
}
