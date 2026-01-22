using AnaliseTagRead.Models;
using AnaliseTagRead.Config;

namespace AnaliseTagRead.Services
{
    public class CorrelationService
    {
        private readonly AppSettings settings;
        private readonly LoggerService logger;
        private readonly PistaMapper pistaMapper; // reservado para uso futuro se precisar de nomes na correlação

        public CorrelationService(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            this.settings = settings;
            this.logger = logger;
            this.pistaMapper = pistaMapper;
        }

        public List<ValidationResult> Correlate(List<CsvRecord> csvRecords, Dictionary<string, List<LogEntry>> indexedLogs)
        {
            var results = new List<ValidationResult>();
            int totalProcessing = csvRecords.Count * 2; // Entrada + Saída
            int currentProgress = 0;

            logger.Log($"INFO: Iniciando correlação de {csvRecords.Count} registros (entrada+saída)...");

            foreach (var record in csvRecords)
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

                currentProgress++;
                if (currentProgress % 100 == 0)
                    logger.LogProgress(currentProgress, totalProcessing, "Correlação");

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

                currentProgress++;
                if (currentProgress % 100 == 0)
                    logger.LogProgress(currentProgress, totalProcessing, "Correlação");
            }

            logger.LogProgress(totalProcessing, totalProcessing, "Correlação");

            int successCount = results.Count(r => r.Status);
            int failureCount = results.Count(r => !r.Status);

            logger.Log($"OK: Correlação concluída - {successCount} matches encontrados, {failureCount} não encontrados");

            return results;
        }

        private ValidationResult ProcessMovement(
            string dispositivo,
            string placa,
            string tipoMovimento,
            DateTime dataHoraDB,
            int pistaDB,
            Dictionary<string, List<LogEntry>> indexedLogs)
        {
            var result = new ValidationResult
            {
                Dispositivo = dispositivo,
                Placa = placa,
                TipoMovimento = tipoMovimento, // "E" ou "S"
                DataHoraDB = dataHoraDB,
                PistaDB = pistaDB,
                Status = false,
                TimeDifferenceSeconds = null
            };

            if (!indexedLogs.ContainsKey(dispositivo))
                return result;

            var candidateLogs = indexedLogs[dispositivo];

            foreach (var logEntry in candidateLogs)
            {
                if (logEntry.PistaNumero != pistaDB)
                    continue;

                var timeDifference = Math.Abs((logEntry.DataHora - dataHoraDB).TotalSeconds);

                if (timeDifference <= settings.TempoMaximoSeguindos)
                {
                    result.DataHoraLOG = logEntry.DataHora;
                    result.PistaLOG = logEntry.PistaNumero;
                    result.Status = true;
                    result.TimeDifferenceSeconds = Math.Round(timeDifference, 2);
                    break;
                }
            }

            return result;
        }
    }
}
