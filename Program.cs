using AnaliseTagRead.Config;
using AnaliseTagRead.Services;
using AnaliseTagRead.Analyzers;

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
                // 1. Carregar configurações
                var settings = AppSettings.Load(baseDirectory, msg => logger.Log(msg));
                logger.Log(string.Empty);

                // 2. Validar arquivos de entrada
                // ✅ CORRIGIDO: string? ao invés de string
                string? csvFilePath = ValidateInputFiles(baseDirectory, folderName, logger, out string[] logFiles);
                if (csvFilePath == null)
                {
                    ExitWithPause(logger);
                    return;
                }

                // 3. Inicializar serviços compartilhados
                var pistaMapper = new PistaMapper();
                var csvParser = new CsvParser(settings, logger);
                var pipeline = new AnalysisPipeline(settings, logger, pistaMapper);

                // 4. Parse do CSV
                logger.Log($"========================================");
                logger.Log($"  LEITURA DO CSV");
                logger.Log($"========================================");
                logger.Log(string.Empty);
                
                var csvRecords = csvParser.Parse(csvFilePath);
                if (csvRecords.Count == 0)
                {
                    logger.Log($"[ERRO] Nenhum registro válido no CSV. Abortando.");
                    ExitWithPause(logger);
                    return;
                }
                logger.Log(string.Empty);

                // 5. Configurar analisadores
                var analyzers = new List<ILogAnalyzer>
                {
                    new TagAnalyzer(settings),
                    new PlateAnalyzer(settings)
                };

                // 6. Executar pipeline para cada analisador
                var allResults = new Dictionary<string, List<Models.ValidationResult>>();
                
                foreach (var analyzer in analyzers)
                {
                    var results = pipeline.Execute(
                        analyzer, 
                        csvRecords, 
                        logFiles, 
                        baseDirectory, 
                        folderName
                    );
                    
                    allResults[analyzer.Name] = results;
                }

                // 7. Gerar resumo consolidado
                logger.Log($"========================================");
                logger.Log($"  RESUMO CONSOLIDADO");
                logger.Log($"========================================");
                logger.Log(string.Empty);
                
                string resumoConsolidado = $"{folderName}_resumo.csv";
                string resumoPath = Path.Combine(baseDirectory, resumoConsolidado);
                
                var summarizer = new StatisticalSummarizer(settings, logger, pistaMapper);
                summarizer.GenerateConsolidated(resumoPath, allResults);
                logger.Log(string.Empty);

                // 8. Relatório final
                PrintFooter(logger, allResults, resumoConsolidado, pistaMapper);
            }
            catch (Exception ex)
            {
                logger.Log($"[ERRO] CRÍTICO - {ex.Message}");
                logger.Log($"[DETALHE] {ex.StackTrace}", false);
            }

            ExitWithPause(logger);
        }

        private static string? ValidateInputFiles(
            string baseDirectory, 
            string folderName, 
            LoggerService logger, 
            out string[] logFiles)
        {
            // Validar CSV
            string csvFileName = $"{folderName}.csv";
            string csvFilePath = Path.Combine(baseDirectory, csvFileName);

            if (!File.Exists(csvFilePath))
            {
                logger.Log($"[ERRO] CRÍTICO - Arquivo CSV não encontrado: {csvFileName}");
                logger.Log($"[INFO] O arquivo CSV deve ter o mesmo nome da pasta e estar na raiz.");
                logFiles = Array.Empty<string>();
                return null;
            }

            // Validar LOGs
            logFiles = Directory.GetFiles(baseDirectory, "*.log", SearchOption.TopDirectoryOnly)
                .Where(f => !Path.GetFileName(f).StartsWith("AnaliseTagRead"))
                .ToArray();

            if (logFiles.Length == 0)
            {
                logger.Log($"[ERRO] CRÍTICO - Nenhum arquivo de log (.log) encontrado.");
                logger.Log($"[INFO] Coloque os arquivos de log do SpartanPy na pasta.");
                return null;
            }

            logger.Log($"[INFO] CSV encontrado: {csvFileName}");
            logger.Log($"[INFO] Arquivos de log encontrados: {logFiles.Length}");
            foreach (var logFile in logFiles)
            {
                logger.Log($"  - {Path.GetFileName(logFile)}");
            }
            logger.Log(string.Empty);

            return csvFilePath;
        }

        private static void PrintHeader(LoggerService logger)
        {
            logger.Log(string.Empty);
            logger.Log("========================================");
            logger.Log("  AnaliseTagRead v2.0");
            logger.Log("  Validação de Tag RFID e Placa LPR");
            logger.Log("========================================");
            logger.Log(string.Empty);
        }

        private static void PrintFooter(
            LoggerService logger, 
            Dictionary<string, List<Models.ValidationResult>> allResults,
            string resumoConsolidado,
            PistaMapper pistaMapper)
        {
            logger.Log($"========================================");
            logger.Log($"  PROCESSAMENTO CONCLUÍDO COM SUCESSO!");
            logger.Log($"========================================");
            logger.Log(string.Empty);
            
            foreach (var kvp in allResults.OrderBy(x => x.Key))
            {
                int ok = kvp.Value.Count(r => r.TagRead);
                int nok = kvp.Value.Count(r => !r.TagRead);
                int total = kvp.Value.Count;
                double percentOK = total > 0 ? (ok * 100.0 / total) : 0;
                
                logger.Log($"[{kvp.Key}] {ok:N0} OK / {nok:N0} NOK ({percentOK:F1}% sucesso)");
            }
            
            logger.Log(string.Empty);
            logger.Log($"[PISTAS] {pistaMapper.TotalPistasAprendidas()} pistas mapeadas dos logs");
            logger.Log(string.Empty);
            logger.Log($"[ARQUIVOS GERADOS]");
            
            foreach (var kvp in allResults.OrderBy(x => x.Key))
            {
                logger.Log($"  - {kvp.Key}: arquivo detalhado e resumo individual");
            }
            
            logger.Log($"  - {resumoConsolidado} (relatório unificado)");
            logger.Log($"  - {Path.GetFileName(logger.GetLogFilePath())} (log de execução)");
            logger.Log(string.Empty);
        }

        private static void ExitWithPause(LoggerService logger)
        {
            const int timeoutSeconds = 180;
            logger.Log($"[INFO] Pressione qualquer tecla para sair (fechamento automático em {timeoutSeconds}s)...");
            logger.Log(string.Empty);
            
            var cts = new CancellationTokenSource();
            var keyPressTask = Task.Run(() => 
            {
                Console.ReadKey(true);
                cts.Cancel();
            });
            
            var startTime = DateTime.Now;
            var endTime = startTime.AddSeconds(timeoutSeconds);
            
            while (DateTime.Now < endTime)
            {
                if (cts.Token.IsCancellationRequested)
                {
                    Console.WriteLine();
                    logger.Log($"[INFO] Aplicação encerrada pelo usuário.", false);
                    return;
                }
                
                var remaining = (endTime - DateTime.Now).TotalSeconds;
                if (remaining < 0) remaining = 0;
                
                int totalBars = 40;
                int filledBars = (int)((remaining / timeoutSeconds) * totalBars);
                
                var bar = new string('█', filledBars) + new string('░', totalBars - filledBars);
                
                Console.Write($"\rFechando em: [{bar}] {remaining:F0}s   ");
                
                Thread.Sleep(100);
            }
            
            Console.WriteLine();
            logger.Log($"[INFO] Timeout atingido. Fechando aplicação...", false);
        }
    }
}
