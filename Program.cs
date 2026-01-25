using AnaliseTagRead.Config;
using AnaliseTagRead.Services;

namespace AnaliseTagRead
{
    class Program
    {
        static void Main(string[] args)
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string folderName = new DirectoryInfo(baseDirectory).Name;
            var logger = new LoggerService(baseDirectory);

            PrintHeader(logger);
            logger.Log($"[INFO] Diretório de execução: {baseDirectory}");
            logger.Log($"[INFO] Nome da pasta: {folderName}");
            logger.Log(string.Empty);

            try
            {
                // Carregar configurações (cria appsettings.json se não existir)
                logger.Log($"[INFO] Verificando arquivo de configuração...");
                var settings = AppSettings.Load(baseDirectory, msg => logger.Log(msg));
                logger.Log(string.Empty);

                // Localizar arquivos CSV
                string csvFileName = $"{folderName}.csv";
                string csvFilePath = Path.Combine(baseDirectory, csvFileName);

                if (!File.Exists(csvFilePath))
                {
                    logger.Log($"[ERRO] CRÍTICO - Arquivo CSV não encontrado: {csvFileName}");
                    logger.Log($"[INFO] A ferramenta espera um arquivo CSV com o mesmo nome da pasta.");
                    ExitWithPause(logger);
                    return;
                }

                // Localizar arquivos de log
                var logFiles = Directory.GetFiles(baseDirectory, "*.log", SearchOption.TopDirectoryOnly)
                    .Where(f => !Path.GetFileName(f).StartsWith("AnaliseTagRead"))
                    .ToArray();

                if (logFiles.Length == 0)
                {
                    logger.Log($"[ERRO] CRÍTICO - Nenhum arquivo de log encontrado no diretório.");
                    ExitWithPause(logger);
                    return;
                }

                logger.Log($"[INFO] Arquivos de log encontrados: {logFiles.Length}");
                foreach (var logFile in logFiles)
                {
                    logger.Log($"  - {Path.GetFileName(logFile)}");
                }
                logger.Log(string.Empty);

                // NOVO: mapper de pistas
                var pistaMapper = new PistaMapper();

                // Inicializar serviços com o mapper
                var csvParser = new CsvParser(settings, logger, pistaMapper);
                var logParser = new LogParser(settings, logger, pistaMapper);
                var correlationService = new CorrelationService(settings, logger, pistaMapper);

                // Etapa 1: Parse CSV
                logger.Log($"[ETAPA 1/3] Leitura do arquivo CSV");
                var csvRecords = csvParser.Parse(csvFilePath);

                if (csvRecords.Count == 0)
                {
                    logger.Log($"[ERRO] Nenhum registro válido no CSV. Abortando.");
                    ExitWithPause(logger);
                    return;
                }

                // Etapa 2: Parse Logs (NOVO: retorna range de datas)
                logger.Log($"[ETAPA 2/3] Processamento dos arquivos de log");
                var logParseResult = logParser.ParseAndIndex(logFiles);

                if (logParseResult.IndexedLogs.Count == 0)
                {
                    logger.Log($"[AVISO] Nenhuma entrada Tag Read válida encontrada nos logs.");
                }

                // Etapa 3: Correlação (NOVO: passa range de datas)
                logger.Log($"[ETAPA 3/3] Correlação entre CSV e Logs");
                var results = correlationService.Correlate(
                    csvRecords, 
                    logParseResult.IndexedLogs,
                    logParseResult.PrimeiraData,
                    logParseResult.UltimaData
                );

                // Exportar resultados detalhados
                string outputFileName = $"{folderName}{settings.SufixoArquivo}";
                string outputPath = Path.Combine(baseDirectory, outputFileName);
                csvParser.ExportResults(outputPath, results);

                // NOVO: Gerar arquivo de resumo
                logger.Log(string.Empty);
                var resumoService = new ResumoService(logger, pistaMapper);
                string resumoFileName = $"{folderName}_resumo{settings.SufixoArquivo}";
                string resumoPath = Path.Combine(baseDirectory, resumoFileName);
                resumoService.GerarResumo(results, resumoPath, settings);

                PrintFooter(logger, outputFileName, resumoFileName);
            }
            catch (Exception ex)
            {
                logger.Log($"[ERRO] CRÍTICO - {ex.Message}");
                logger.Log($"[DETALHE] {ex.StackTrace}", false);
            }

            ExitWithPause(logger);
        }

        private static void PrintHeader(LoggerService logger)
        {
            logger.Log(string.Empty);
            logger.Log("========================================");
            logger.Log("  AnaliseTagRead - Validação Tag Read");
            logger.Log("========================================");
        }

        private static void PrintFooter(LoggerService logger, string outputFileName, string resumoFileName)
        {
            logger.Log(string.Empty);
            logger.Log("========================================");
            logger.Log("  Processamento Concluído com Sucesso!");
            logger.Log("========================================");
            logger.Log($"[INFO] Arquivo detalhado: {outputFileName}");
            logger.Log($"[INFO] Arquivo resumo: {resumoFileName}");
            logger.Log($"[INFO] Log de execução: {Path.GetFileName(logger.GetLogFilePath())}");
            logger.Log($"[INFO] Configuração: appsettings.json");
        }

        private static void ExitWithPause(LoggerService logger)
        {
            logger.Log(string.Empty);
            int timeoutSeconds = 300; // 5 minutos
            int countdown = timeoutSeconds;

            var keyTask = Task.Run(() => Console.ReadKey(true));

            while (countdown > 0)
            {
                int minutes = countdown / 60;
                int seconds = countdown % 60;
                string timeFormatted = $"{minutes:D2}:{seconds:D2}";

                Console.Write($"\rPressione qualquer tecla para sair (fechamento automático em {timeFormatted})... ");

                if (keyTask.Wait(1000))
                {
                    Console.WriteLine("\r" + new string(' ', 100));
                    logger.Log("Encerrando aplicação...");
                    return;
                }

                countdown--;
            }

            Console.WriteLine("\r" + new string(' ', 100));
            logger.Log("Timeout atingido. Encerrando aplicação automaticamente...");
        }
    }
}
