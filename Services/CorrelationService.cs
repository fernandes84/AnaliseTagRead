using AnaliseTagRead.Models;
using AnaliseTagRead.Config;

namespace AnaliseTagRead.Services
{
    public class CorrelationService
    {
        private readonly AppSettings settings;
        private readonly LoggerService logger;
        private readonly PistaMapper pistaMapper;

        public CorrelationService(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            this.settings = settings;
            this.logger = logger;
            this.pistaMapper = pistaMapper;
        }

        public List<ValidationResult> Correlate(
            List<CsvRecord> csvRecords, 
            Dictionary<string, List<LogEntry>> indexedLogs,
            DateTime? primeiraDataLog,
            DateTime? ultimaDataLog)
        {
            var results = new List<ValidationResult>();
            int totalProcessing = csvRecords.Count * 2; // Entrada + Saída
            int currentProgress = 0;
            int transacoesForaDoRange = 0;

            logger.Log($"[INFO] Iniciando correlação de {csvRecords.Count} registros (entrada+saída)...");

            foreach (var record in csvRecords)
            {
                // NOVO: Verificar se entrada está dentro do range de logs disponíveis
                bool entradaDentroDoRange = IsDataDentroDoRange(record.DataHoraEntrada, primeiraDataLog, ultimaDataLog);
                
                if (entradaDentroDoRange)
                {
                    // Processar ENTRADA
                    var entradaResult = ProcessMovement(
                        record.DispositivoNormalizado,
                        record.Placa,
                        "E",
                        record.DataHoraEntrada,
                        record.PistaEntrada,
                        indexedLogs
                    );
                    results.Add(entradaResult);
                }
                else
                {
                    transacoesForaDoRange++;
                }

                currentProgress++;
                if (currentProgress % 100 == 0)
                    logger.LogProgress(currentProgress, totalProcessing, "Correlação");

                // NOVO: Verificar se saída está dentro do range de logs disponíveis
                bool saidaDentroDoRange = IsDataDentroDoRange(record.DataHoraSaida, primeiraDataLog, ultimaDataLog);
                
                if (saidaDentroDoRange)
                {
                    // Processar SAÍDA
                    var saidaResult = ProcessMovement(
                        record.DispositivoNormalizado,
                        record.Placa,
                        "S",
                        record.DataHoraSaida,
                        record.PistaSaida,
                        indexedLogs
                    );
                    results.Add(saidaResult);
                }
                else
                {
                    transacoesForaDoRange++;
                }

                currentProgress++;
                if (currentProgress % 100 == 0)
                    logger.LogProgress(currentProgress, totalProcessing, "Correlação");
            }

            logger.LogProgress(totalProcessing, totalProcessing, "Correlação");

            int successCount = results.Count(r => r.TagRead);
            int failureCount = results.Count(r => !r.TagRead);

            logger.Log($"[OK] Correlação concluída - {successCount} matches encontrados, {failureCount} não encontrados");
            
            // NOVO: Reportar transações excluídas
            if (transacoesForaDoRange > 0)
            {
                logger.Log($"[INFO] {transacoesForaDoRange} transação(ões) excluída(s) por data fora do range de logs disponíveis");
            }

            return results;
        }

        // NOVO: Método para validar se data está dentro do range
        private bool IsDataDentroDoRange(DateTime dataTransacao, DateTime? primeiraDataLog, DateTime? ultimaDataLog)
        {
            // Se não há range definido, aceita tudo (fallback seguro)
            if (!primeiraDataLog.HasValue || !ultimaDataLog.HasValue)
                return true;

            // Comparar apenas a DATA (sem hora)
            DateTime dataTransacaoSemHora = dataTransacao.Date;
            
            return dataTransacaoSemHora >= primeiraDataLog.Value && 
                   dataTransacaoSemHora <= ultimaDataLog.Value;
        }

        private ValidationResult ProcessMovement(
            string Dispositivo,
            string Placa,
            string tipoMovimento,
            DateTime dataHoraDB,
            int pistaDB,
            Dictionary<string, List<LogEntry>> indexedLogs)
        {
            var result = new ValidationResult
            {
                Dispositivo = Dispositivo,
                Placa = Placa,
                TipoMovimento = tipoMovimento, // "E" ou "S"
                DataHoraDB = dataHoraDB,
                PistaDB = pistaDB,
                TagRead = false,
                TimeDifferenceSeconds = null
            };

            if (!indexedLogs.ContainsKey(Dispositivo))
                return result;

            var candidateLogs = indexedLogs[Dispositivo];

            foreach (var logEntry in candidateLogs)
            {
                if (logEntry.PistaNumero != pistaDB)
                    continue;

                var timeDifference = Math.Abs((logEntry.DataHora - dataHoraDB).TotalSeconds);

                if (timeDifference <= settings.TempoMaximoEmSegundos)
                {
                    result.DataHoraLOG = logEntry.DataHora;
                    result.PistaLOG = logEntry.PistaNumero;
                    result.TagRead = true;
                    result.TimeDifferenceSeconds = Math.Round(timeDifference, 2);
                    break;
                }
            }

            return result;
        }
    }
}
