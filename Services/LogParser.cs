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

        // NOVO: Classe para retornar logs indexados + range de datas
        public class LogParseResult
        {
            public Dictionary<string, List<LogEntry>> IndexedLogs { get; set; } = new Dictionary<string, List<LogEntry>>(StringComparer.OrdinalIgnoreCase);
            public DateTime? PrimeiraData { get; set; }
            public DateTime? UltimaData { get; set; }
        }

        public LogParseResult ParseAndIndex(string[] logFiles)
        {
            var result = new LogParseResult();
            int totalLines = 0;
            int validEntries = 0;
            var lanesRegistradas = new HashSet<int>();

            DateTime? minDate = null;
            DateTime? maxDate = null;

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

                            // NOVO: Atualizar range de datas (apenas DIA, sem hora)
                            DateTime logDate = logEntry.DataHora.Date;
                            
                            if (minDate == null || logDate < minDate)
                                minDate = logDate;
                            
                            if (maxDate == null || logDate > maxDate)
                                maxDate = logDate;

                            string tagNormalizado = logEntry.TagNormalizado;
                            if (!result.IndexedLogs.ContainsKey(tagNormalizado))
                                result.IndexedLogs[tagNormalizado] = new List<LogEntry>();

                            result.IndexedLogs[tagNormalizado].Add(logEntry);
                            validEntries++;

                            int Pista = logEntry.PistaNumero;
                            if (Pista > 0 && lanesRegistradas.Add(Pista))
                            {
                                _pistaMapper.TryRegistrarDoLog(Pista, logEntry.Origin);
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

            result.PrimeiraData = minDate;
            result.UltimaData = maxDate;

            _logger.Log($"[OK] Parsing concluído: {validEntries} entradas válidas de {totalLines} linhas totais");
            _logger.Log($"[INFO] {result.IndexedLogs.Count} dispositivos únicos indexados");
            _logger.Log($"[INFO] {_pistaMapper.TotalPistasAprendidas} pistas únicas aprendidas dos logs");
            
            // NOVO: Reportar range de datas disponíveis
            if (minDate.HasValue && maxDate.HasValue)
            {
                _logger.Log($"[INFO] Range de logs disponíveis: {minDate.Value:dd/MM/yyyy} até {maxDate.Value:dd/MM/yyyy}");
            }
            else
            {
                _logger.Log($"[AVISO] Nenhuma data válida encontrada nos logs");
            }

            return result;
        }
    }
}
