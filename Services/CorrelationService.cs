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
                // Verificar se entrada está dentro do range de logs disponíveis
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

                // Verificar se saída está dentro do range de logs disponíveis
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
            
            // Reportar transações excluídas
            if (transacoesForaDoRange > 0)
            {
                logger.Log($"[INFO] {transacoesForaDoRange} transação(ões) excluída(s) por data fora do range de logs disponíveis");
            }

            return results;
        }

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

        // ✅ MÉTODO MODIFICADO: Lógica diferenciada para pistas 201/202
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
                TipoMovimento = tipoMovimento,
                DataHoraDB = dataHoraDB,
                PistaDB = pistaDB,
                TagRead = false,
                TimeDifferenceSeconds = null
            };

            // ✅ DETECTAR SE É PISTA VIRTUAL (201 ou 202)
            bool isPistaVirtual = (pistaDB == 201 || pistaDB == 202);
            result.EhTransacaoAutomatica = !isPistaVirtual;

            if (!indexedLogs.ContainsKey(Dispositivo))
                return result;

            var candidateLogs = indexedLogs[Dispositivo];

            // ✅ DEFINIR JANELA DE TEMPO E RANGE DE PISTAS
            int deltaTempoSegundos;
            int pistaMin, pistaMax;

            if (pistaDB == 201)
            {
                // Pista virtual de ENTRADA - buscar nas pistas de entrada (1-50)
                deltaTempoSegundos = settings.DeltaTempoMan;
                pistaMin = 1;
                pistaMax = 50;
                
                logger.Log($"[DEBUG] Pista 201 detectada (MANUAL) - buscando nas entradas (1-50) com delta de {deltaTempoSegundos}s", false);
            }
            else if (pistaDB == 202)
            {
                // Pista virtual de SAÍDA - buscar nas pistas de saída (51-99)
                deltaTempoSegundos = settings.DeltaTempoMan;
                pistaMin = 51;
                pistaMax = 99;
                
                logger.Log($"[DEBUG] Pista 202 detectada (MANUAL) - buscando nas saídas (51-99) com delta de {deltaTempoSegundos}s", false);
            }
            else
            {
                // Pista NORMAL - buscar na mesma pista
                deltaTempoSegundos = settings.DeltaTempoAut;
                pistaMin = pistaDB;
                pistaMax = pistaDB;
            }

            // ✅ BUSCA COM NOVA LÓGICA
            foreach (var logEntry in candidateLogs)
            {
                // Validar se pista do log está no range permitido
                if (logEntry.PistaNumero < pistaMin || logEntry.PistaNumero > pistaMax)
                    continue;

                var timeDifference = Math.Abs((logEntry.DataHora - dataHoraDB).TotalSeconds);

                if (timeDifference <= deltaTempoSegundos)
                {
                    result.DataHoraLOG = logEntry.DataHora;
                    result.PistaLOG = logEntry.PistaNumero;
                    result.TagRead = true;
                    result.TimeDifferenceSeconds = Math.Round(timeDifference, 2);
                    
                    // ✅ LOG INFORMATIVO para pistas virtuais
                    if (isPistaVirtual)
                    {
                        logger.Log($"[DEBUG] Match encontrado na pista real {logEntry.PistaNumero} (delta temporal: {result.TimeDifferenceSeconds}s)", false);
                    }
                    
                    break; // Primeira correspondência válida
                }
            }

            return result;
        }
    }
}
