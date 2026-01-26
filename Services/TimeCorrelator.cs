using AnaliseTagRead.Models;
using AnaliseTagRead.Config;
using AnaliseTagRead.Analyzers;

namespace AnaliseTagRead.Services
{
    public class TimeCorrelator
    {
        private readonly AppSettings _settings;
        private readonly LoggerService _logger;
        private readonly PistaMapper _pistaMapper;
        
        public TimeCorrelator(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _pistaMapper = pistaMapper ?? throw new ArgumentNullException(nameof(pistaMapper));
        }
        
        public List<ValidationResult> Correlate(
            List<CsvRecord> csvRecords,
            Dictionary<string, List<LogEntry>> indexedLogs,
            ILogAnalyzer analyzer,
            DateTime? startDate,
            DateTime? endDate)
        {
            var results = new List<ValidationResult>();
            int totalProcessing = csvRecords.Count * 2;
            int currentProgress = 0;
            int excludedByDateRange = 0;
            
            _logger.Log($"[INFO] Iniciando correlação temporal...");
            
            foreach (var record in csvRecords)
            {
                // Processar ENTRADA
                if (IsWithinDateRange(record.DataHoraEntrada, startDate, endDate))
                {
                    var entradaResult = ProcessMovement(
                        record, "E", record.DataHoraEntrada, record.PistaEntrada,
                        indexedLogs, analyzer
                    );
                    results.Add(entradaResult);
                }
                else
                {
                    excludedByDateRange++;
                }
                
                currentProgress++;
                if (currentProgress % 100 == 0)
                    _logger.LogProgress(currentProgress, totalProcessing, "Correlação");
                
                // Processar SAÍDA
                if (IsWithinDateRange(record.DataHoraSaida, startDate, endDate))
                {
                    var saidaResult = ProcessMovement(
                        record, "S", record.DataHoraSaida, record.PistaSaida,
                        indexedLogs, analyzer
                    );
                    results.Add(saidaResult);
                }
                else
                {
                    excludedByDateRange++;
                }
                
                currentProgress++;
                if (currentProgress % 100 == 0)
                    _logger.LogProgress(currentProgress, totalProcessing, "Correlação");
            }
            
            _logger.LogProgress(totalProcessing, totalProcessing, "Correlação");
            
            int successCount = results.Count(r => r.TagRead);
            int failureCount = results.Count(r => !r.TagRead);
            
            _logger.Log($"[OK] Correlação concluída - {successCount} matches, {failureCount} não encontrados");
            
            if (excludedByDateRange > 0)
            {
                _logger.Log($"[INFO] {excludedByDateRange} transação(ões) excluída(s) por data fora do range");
            }
            
            return results;
        }
        
        private bool IsWithinDateRange(DateTime transactionDate, DateTime? startDate, DateTime? endDate)
        {
            if (!startDate.HasValue || !endDate.HasValue)
                return true;
            
            DateTime dateOnly = transactionDate.Date;
            return dateOnly >= startDate.Value && dateOnly <= endDate.Value;
        }
        
        private ValidationResult ProcessMovement(
            CsvRecord record,
            string tipoMovimento,
            DateTime dataHoraDB,
            int pistaDB,
            Dictionary<string, List<LogEntry>> indexedLogs,
            ILogAnalyzer analyzer)
        {
            var result = new ValidationResult
            {
                Dispositivo = analyzer.ExtractKeyFromCsv(record, tipoMovimento),
                Placa = record.Placa,
                TipoMovimento = tipoMovimento,
                DataHoraDB = dataHoraDB,
                PistaDB = pistaDB,
                TagRead = false,
                TimeDifferenceSeconds = null
            };
            
            bool isPistaVirtual = (pistaDB == 201 || pistaDB == 202);
            result.EhTransacaoAutomatica = !isPistaVirtual;
            
            string searchKey = analyzer.ExtractKeyFromCsv(record, tipoMovimento);
            if (!indexedLogs.ContainsKey(searchKey))
                return result;
            
            var candidateLogs = indexedLogs[searchKey];
            
            int deltaSegundos;
            int pistaMin, pistaMax;
            
            if (pistaDB == 201)
            {
                deltaSegundos = _settings.DeltaTempoMan;
                pistaMin = 1;
                pistaMax = 50;
                _logger.Log($"[DEBUG] Pista 201 (MANUAL) - buscando em 1-50 com delta {deltaSegundos}s", false);
            }
            else if (pistaDB == 202)
            {
                deltaSegundos = _settings.DeltaTempoMan;
                pistaMin = 51;
                pistaMax = 99;
                _logger.Log($"[DEBUG] Pista 202 (MANUAL) - buscando em 51-99 com delta {deltaSegundos}s", false);
            }
            else
            {
                deltaSegundos = _settings.DeltaTempoAut;
                pistaMin = pistaDB;
                pistaMax = pistaDB;
            }
            
            foreach (var logEntry in candidateLogs)
            {
                if (logEntry.PistaNumero < pistaMin || logEntry.PistaNumero > pistaMax)
                    continue;
                
                var timeDifference = Math.Abs((logEntry.DataHora - dataHoraDB).TotalSeconds);
                
                if (timeDifference <= deltaSegundos)
                {
                    result.DataHoraLOG = logEntry.DataHora;
                    result.PistaLOG = logEntry.PistaNumero;
                    result.TagRead = true;
                    result.TimeDifferenceSeconds = Math.Round(timeDifference, 2);
                    
                    if (isPistaVirtual)
                    {
                        _logger.Log($"[DEBUG] Match na pista real {logEntry.PistaNumero} (delta: {result.TimeDifferenceSeconds}s)", false);
                    }
                    
                    break;
                }
            }
            
            return result;
        }
    }
}
