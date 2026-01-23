using System.Text;

namespace AnaliseTagRead.Config
{
    public class AppSettings
    {
        // Configuráveis via appsettings.json externo
        public string SufixoArquivo { get; set; } = "_tag_read.csv";
        public int TempoMaximoEmSegundos { get; set; } = 90;
        public string SeparadorSaida { get; set; } = ";";
        public string FormatoDataHora { get; set; } = "yyyy-MM-dd HH:mm:ss";
        public string EmissorPermitido { get; set; } = "290";
        public string StatusTagLido { get; set; } = "Sim";
        public string StatusTagNaoLido { get; set; } = "Não";
        public string CabecalhoCSV { get; } = "Tipo;Dispositivo;Placa;Pista;Nome;TagRead;DataHora_TRN;DataHora_LOG;▲Tempo";
        public string SeparadorCsv { get; } = "\t";

        private static readonly string ConfigFileName = "appsettings.json";

        public static AppSettings Load(string baseDirectory, Action<string> logger)
        {
            string configPath = Path.Combine(baseDirectory, ConfigFileName);
            var defaultSettings = new AppSettings();

            if (!File.Exists(configPath))
            {
                logger($"[INFO] Arquivo {ConfigFileName} não encontrado. Criando com valores padrão...");
                defaultSettings.Save(baseDirectory, logger);
                logger($"[OK] Arquivo {ConfigFileName} criado com sucesso");
                return defaultSettings;
            }

            try
            {
                string json = File.ReadAllText(configPath);

                // Detectar se é versão antiga
                if (IsOldVersion(json))
                {
                    logger($"[INFO] Detectada versão antiga do {ConfigFileName}");
                    logger($"[INFO] Migrando para novo formato...");
                    
                    // Fazer backup do arquivo antigo
                    string backupPath = configPath.Replace(".json", $"_backup_{DateTime.Now:yyyyMMdd_HHmmss}.json");
                    File.Copy(configPath, backupPath);
                    logger($"[INFO] Backup criado: {Path.GetFileName(backupPath)}");

                    // Tentar migrar valores do arquivo antigo
                    var migratedSettings = MigrateFromOldVersion(json);
                    migratedSettings.Save(baseDirectory, logger);
                    logger($"[OK] Migração concluída com sucesso");
                    return migratedSettings;
                }

                var settings = ParseJson(json);
                logger($"[OK] Configurações carregadas de {ConfigFileName}");
                return settings;
            }
            catch (Exception ex)
            {
                logger($"[ERRO] Falha ao ler {ConfigFileName}: {ex.Message}");
                logger($"[INFO] Recriando arquivo com valores padrão...");
                defaultSettings.Save(baseDirectory, logger);
                return defaultSettings;
            }
        }

        // Detectar versão antiga do arquivo
        private static bool IsOldVersion(string json)
        {
            return json.Contains("\"NomenclaturaArquivo\"") ||
                   json.Contains("\"VariacaoTempoMaximoSegundos\"") ||
                   json.Contains("\"EstruturaArquivoSaida\"") ||
                   json.Contains("\"IssuerPermitido\"") ||
                   json.Contains("\"CabecalhoCSV\"") ||
                   json.Contains("\"SeparadorCsv\"");
        }

        private static AppSettings MigrateFromOldVersion(string json)
        {
            var settings = new AppSettings();

            try
            {
                var lines = json.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                foreach (var line in lines)
                {
                    var trimmed = line.Trim().TrimEnd(',');

                    // Mapear nomenclaturas antigas para novas
                    if (trimmed.Contains("\"NomenclaturaArquivo\"") || trimmed.Contains("\"SufixoArquivo\""))
                        settings.SufixoArquivo = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"VariacaoTempoMaximoSegundos\"") || trimmed.Contains("\"TempoMaximoEmSegundos\""))
                        settings.TempoMaximoEmSegundos = ExtractIntValue(trimmed);
                    else if (trimmed.Contains("\"TempoMaximoSegundos\"") || trimmed.Contains("\"TempoMaximoEmSegundos\""))
                        settings.TempoMaximoEmSegundos = ExtractIntValue(trimmed);
                    else if (trimmed.Contains("\"TempoMaximoSeguindos\"") || trimmed.Contains("\"TempoMaximoEmSegundos\""))
                        settings.TempoMaximoEmSegundos = ExtractIntValue(trimmed);
                    else if (trimmed.Contains("\"IssuerPermitido\"") || trimmed.Contains("\"EmissorPermitido\""))
                        settings.EmissorPermitido = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"SeparadorSaida\""))
                        settings.SeparadorSaida = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"FormatoDataHora\""))
                        settings.FormatoDataHora = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"StatusTagLido\""))
                        settings.StatusTagLido = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"StatusTagNaoLido\""))
                        settings.StatusTagNaoLido = ExtractStringValue(trimmed);
                    
                    // CabecalhoCSV e SeparadorCsv são IGNORADOS (fixos no código)
                }
            }
            catch
            {
                // Se falhar, retorna valores padrão
            }

            return settings;
        }

        public void Save(string baseDirectory, Action<string> logger)
        {
            try
            {
                string configPath = Path.Combine(baseDirectory, ConfigFileName);
                string? directory = Path.GetDirectoryName(configPath);

                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"\t\"SufixoArquivo\": \"{EscapeJson(SufixoArquivo)}\",");
                sb.AppendLine($"\t\"TempoMaximoEmSegundos\": {TempoMaximoEmSegundos},");
                sb.AppendLine($"\t\"SeparadorSaida\": \"{EscapeJson(SeparadorSaida)}\",");
                sb.AppendLine($"\t\"FormatoDataHora\": \"{EscapeJson(FormatoDataHora)}\",");
                sb.AppendLine($"\t\"EmissorPermitido\": \"{EscapeJson(EmissorPermitido)}\",");
                sb.AppendLine($"\t\"StatusTagLido\": \"{EscapeJson(StatusTagLido)}\",");
                sb.AppendLine($"\t\"StatusTagNaoLido\": \"{EscapeJson(StatusTagNaoLido)}\"");
                sb.AppendLine("}");

                File.WriteAllText(configPath, sb.ToString(), new UTF8Encoding(false));
                logger($"[DEBUG] Arquivo salvo em: {configPath}");
            }
            catch (Exception ex)
            {
                logger($"[ERRO] Falha ao salvar {ConfigFileName}: {ex.Message}");
            }
        }

        private static string EscapeJson(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r")
                .Replace("\t", "\\t");
        }

        private static AppSettings ParseJson(string json)
        {
            var settings = new AppSettings();

            try
            {
                var lines = json.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                foreach (var line in lines)
                {
                    var trimmed = line.Trim().TrimEnd(',');

                    if (trimmed.Contains("\"SufixoArquivo\""))
                        settings.SufixoArquivo = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"TempoMaximoEmSegundos\""))
                        settings.TempoMaximoEmSegundos = ExtractIntValue(trimmed);
                    else if (trimmed.Contains("\"SeparadorSaida\""))
                        settings.SeparadorSaida = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"FormatoDataHora\""))
                        settings.FormatoDataHora = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"EmissorPermitido\""))
                        settings.EmissorPermitido = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"StatusTagLido\""))
                        settings.StatusTagLido = ExtractStringValue(trimmed);
                    else if (trimmed.Contains("\"StatusTagNaoLido\""))
                        settings.StatusTagNaoLido = ExtractStringValue(trimmed);
                    
                    // CabecalhoCSV e SeparadorCsv são IGNORADOS (fixos no código)
                }
            }
            catch
            {
                // Se falhar, retorna valores padrão
            }

            return settings;
        }

        private static string ExtractStringValue(string line)
        {
            var colonIndex = line.IndexOf(':');
            if (colonIndex < 0) return string.Empty;

            var valueStart = line.IndexOf('"', colonIndex + 1);
            var valueEnd = line.LastIndexOf('"');

            if (valueStart >= 0 && valueEnd > valueStart)
            {
                return line.Substring(valueStart + 1, valueEnd - valueStart - 1)
                    .Replace("\\t", "\t")
                    .Replace("\\n", "\n")
                    .Replace("\\r", "\r")
                    .Replace("\\\"", "\"")
                    .Replace("\\\\", "\\");
            }

            return string.Empty;
        }

        private static int ExtractIntValue(string line)
        {
            var colonIndex = line.IndexOf(':');
            if (colonIndex < 0) return 0;

            var valueStr = line.Substring(colonIndex + 1).Trim().TrimEnd(',');

            if (int.TryParse(valueStr, out int result))
                return result;

            return 0;
        }
    }
}
