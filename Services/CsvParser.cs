using System.Text;
using System.Text.RegularExpressions;
using AnaliseTagRead.Models;
using AnaliseTagRead.Config;

namespace AnaliseTagRead.Services
{
    public class CsvParser
    {
        private readonly AppSettings _settings;
        private readonly LoggerService _logger;
        
        public CsvParser(AppSettings settings, LoggerService logger)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }
        
        public List<CsvRecord> Parse(string filePath)
        {
            _logger.Log($"[INFO] Lendo arquivo CSV: {Path.GetFileName(filePath)}");
            
            var records = new List<CsvRecord>();
            
            try
            {
                string normalizedPath = NormalizeFile(filePath);
                var lines = File.ReadAllLines(normalizedPath, Encoding.UTF8);
                
                _logger.Log($"[INFO] Processando {lines.Length:N0} linhas...");
                
                for (int i = 0; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i]))
                        continue;
                    
                    var record = ParseLine(lines[i], i + 1);
                    if (record != null)
                    {
                        records.Add(record);
                        
                        // ✅ CORRIGIDO: NÃO registra pistas aqui!
                        // Os nomes reais serão aprendidos dos logs
                    }
                    
                    if ((i + 1) % 1000 == 0)
                        _logger.LogProgress(i + 1, lines.Length, "Parse CSV");
                }
                
                _logger.LogProgress(lines.Length, lines.Length, "Parse CSV");
                
                if (normalizedPath != filePath && File.Exists(normalizedPath))
                {
                    try { File.Delete(normalizedPath); } catch { }
                }
                
                _logger.Log($"[OK] CSV parseado com sucesso: {records.Count:N0} registros válidos");
                
                return records;
            }
            catch (Exception ex)
            {
                _logger.Log($"[ERRO] Falha ao parsear CSV: {ex.Message}");
                throw;
            }
        }
        
        private string NormalizeFile(string filePath)
        {
            try
            {
                _logger.Log($"[INFO] Normalizando arquivo...");
                
                var lines = File.ReadAllLines(filePath, Encoding.UTF8);
                var normalizedLines = new List<string>();
                bool isFirstLine = true;
                
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;
                    
                    if (isFirstLine)
                    {
                        isFirstLine = false;
                        if (line.Contains("identificador") || line.Contains("Placa") || line.Contains("data_entrada"))
                        {
                            _logger.Log($"[DEBUG] Cabeçalho detectado e ignorado", false);
                            continue;
                        }
                    }
                    
                    string normalized = line;
                    
                    normalized = normalized.Replace("\"", "");
                    
                    if (normalized.Contains(",") && !normalized.Contains("\t"))
                    {
                        normalized = normalized.Replace(",", _settings.SeparadorCsv);
                    }
                    else if (normalized.Contains(";") && !normalized.Contains("\t"))
                    {
                        normalized = normalized.Replace(";", _settings.SeparadorCsv);
                    }
                    
                    normalized = Regex.Replace(
                        normalized,
                        @"(\d{4}-\d{2}-\d{2}\s+\d{2}:\d{2}:\d{2})[.,]\d{3}",
                        "$1"
                    );
                    
                    normalizedLines.Add(normalized);
                }
                
                string tempFilePath = Path.Combine(
                    Path.GetDirectoryName(filePath) ?? string.Empty,
                    $"_temp_normalized_{Path.GetFileName(filePath)}"
                );
                
                File.WriteAllLines(tempFilePath, normalizedLines, Encoding.UTF8);
                _logger.Log($"[OK] Arquivo normalizado - {normalizedLines.Count} linhas processadas");
                
                return tempFilePath;
            }
            catch (Exception ex)
            {
                _logger.Log($"[ERRO] Falha ao normalizar: {ex.Message}");
                return filePath;
            }
        }
        
        private CsvRecord? ParseLine(string line, int lineNumber)
        {
            try
            {
                var parts = line.Split(new[] { _settings.SeparadorCsv }, StringSplitOptions.None);
                
                if (parts.Length < 8)
                {
                    _logger.Log($"[AVISO] Linha {lineNumber} ignorada: campos insuficientes ({parts.Length})", false);
                    return null;
                }
                
                return new CsvRecord
                {
                    Dispositivo = parts[0].Trim(),
                    Placa = parts[1].Trim(),
                    DataHoraEntrada = DateTime.Parse(parts[2]),
                    PistaEntrada = int.Parse(parts[3]),
                    StatusEntrada = int.Parse(parts[4]),
                    DataHoraSaida = DateTime.Parse(parts[5]),
                    PistaSaida = int.Parse(parts[6]),
                    StatusSaida = int.Parse(parts[7])
                };
            }
            catch (Exception ex)
            {
                _logger.Log($"[AVISO] Linha {lineNumber} com erro: {ex.Message}", false);
                return null;
            }
        }
    }
}
