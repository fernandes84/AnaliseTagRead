using System.Text.RegularExpressions;
using AnaliseTagRead.Models;
using AnaliseTagRead.Config;

namespace AnaliseTagRead.Services
{
    public class LogParser
    {
        private readonly AppSettings _settings;
        private readonly LoggerService _logger;
        private readonly PistaMapper _pistaMapper;

        private static readonly Regex LogPattern = new Regex(
            @"(?<datetime>\d{4}-\d{2}-\d{2}\s\d{2}:\d{2}:\d{2},\d{3})\s\|\s(?<origin>.*?)\s\|\s(?<thread>.*?)\s\|\s(?<level>\w+)\s\|\sLaneId:(?<laneid>\d{3}).*?Tag\sRead.*?issuer=(?<issuer>\d+).*?tag=(?<tag>\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );

        public LogParser(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            _settings = settings;
            _logger = logger;
            _pistaMapper = pistaMapper;
        }

        public Dictionary<string, List<LogEntry>> ParseAndIndex(string[] logFiles)
        {
            var indexedLogs = new Dictionary<string, List<LogEntry>>(StringComparer.OrdinalIgnoreCase);
            int totalLines = 0;
            int validEntries = 0;
            var lanesRegistradas = new HashSet<int>();

            _logger.Log($"[INFO] Iniciando parsing de {logFiles.Length} arquivo(s) de log...");

            foreach (var logFile in logFiles)
            {
                if (!File.Exists(logFile))
                {
                    _logger.Log($"[AVISO] Arquivo de log não encontrado: {logFile}");
                    continue;
                }

                try
                {
                    var lines = File.ReadAllLines(logFile);
                    totalLines += lines.Length;

                    _logger.Log($"[INFO] Processando {Path.GetFileName(logFile)} ({lines.Length} linhas)...");

                    for (int i = 0; i < lines.Length; i++)
                    {
                        var match = LogPattern.Match(lines[i]);
                        if (!match.Success) continue;

                        string issuer = match.Groups["issuer"].Value;
                        if (issuer != _settings.EmissorPermitido) continue;

                        try
                        {
                            var logEntry = new LogEntry
                            {
                                DataHora = DateTime.ParseExact(
                                    match.Groups["datetime"].Value,
                                    "yyyy-MM-dd HH:mm:ss,fff",
                                    null
                                ),
                                Origin = match.Groups["origin"].Value,
                                Thread = match.Groups["thread"].Value,
                                LogLevel = match.Groups["level"].Value,
                                LaneId = match.Groups["laneid"].Value,
                                Issuer = issuer,
                                Tag = match.Groups["tag"].Value
                            };

                            string tagNormalizado = logEntry.TagNormalizado;

                            if (!indexedLogs.ContainsKey(tagNormalizado))
                                indexedLogs[tagNormalizado] = new List<LogEntry>();

                            indexedLogs[tagNormalizado].Add(logEntry);
                            validEntries++;

                            int pista = logEntry.PistaNumero;
                            if (pista > 0 && lanesRegistradas.Add(pista))
                            {
                                _pistaMapper.TryRegistrarDoLog(pista, logEntry.Origin);
                            }

                            if ((i + 1) % 5000 == 0)
                                _logger.LogProgress(i + 1, lines.Length, $"Parse {Path.GetFileName(logFile)}");
                        }
                        catch (Exception ex)
                        {
                            _logger.Log($"[AVISO] Erro ao processar linha {i + 1} de {logFile}: {ex.Message}", false);
                        }
                    }

                    _logger.LogProgress(lines.Length, lines.Length, $"Parse {Path.GetFileName(logFile)}");
                }
                catch (Exception ex)
                {
                    _logger.Log($"[ERRO] Falha ao processar arquivo {logFile}: {ex.Message}");
                }
            }

            _logger.Log($"[OK] Parsing concluído: {validEntries} entradas válidas de {totalLines} linhas totais");
            _logger.Log($"[INFO] {indexedLogs.Count} dispositivos únicos indexados");
            _logger.Log($"[INFO] {_pistaMapper.TotalPistasAprendidas} pistas únicas aprendidas dos logs");

            return indexedLogs;
        }
    }
}
