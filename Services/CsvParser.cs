using AnaliseTagRead.Models;
using AnaliseTagRead.Config;
using System.Globalization;
using System.Text;

namespace AnaliseTagRead.Services
{
    public class CsvParser
    {
        private readonly AppSettings settings;
        private readonly LoggerService logger;
        private readonly PistaMapper pistaMapper;

        public CsvParser(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            this.settings = settings;
            this.logger = logger;
            this.pistaMapper = pistaMapper;
        }

        /// <summary>
        /// Normaliza o CSV: remove aspas, converte vírgulas para ponto-e-vírgula e remove milissegundos
        /// </summary>
        private string NormalizeCsv(string filePath)
        {
            try
            {
                logger.Log($"INFO: Normalizando arquivo CSV...");

                var lines = File.ReadAllLines(filePath, Encoding.UTF8);
                var normalizedLines = new List<string>();
                bool isFirstLine = true;

                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    // Pular linha de cabeçalho original do banco
                    if (isFirstLine)
                    {
                        isFirstLine = false;
                        if (line.Contains("identificador") || line.Contains("Placa") || line.Contains("data_entrada"))
                        {
                            logger.Log($"DEBUG: Cabeçalho detectado e ignorado", false);
                            continue;
                        }
                    }

                    string normalizedLine = line;

                    // 1. Remover aspas duplas
                    normalizedLine = normalizedLine.Replace("\"", "");

                    // 2. Converter vírgulas para ponto-e-vírgula
                    normalizedLine = normalizedLine.Replace(',', ';');

                    // 3. Remover milissegundos das datas (caso existam)
                    normalizedLine = System.Text.RegularExpressions.Regex.Replace(
                        normalizedLine,
                        @"(\d{4}-\d{2}-\d{2}\s+\d{2}:\d{2}:\d{2})[.,]\d{3}",
                        "$1"
                    );

                    normalizedLines.Add(normalizedLine);
                }

                string tempFilePath = Path.Combine(
                    Path.GetDirectoryName(filePath) ?? string.Empty,
                    $"_temp_normalized_{Path.GetFileName(filePath)}"
                );

                File.WriteAllLines(tempFilePath, normalizedLines, Encoding.UTF8);

                logger.Log($"OK: CSV normalizado - {normalizedLines.Count} linhas de dados processadas");

                return tempFilePath;
            }
            catch (Exception ex)
            {
                logger.Log($"ERRO: Falha ao normalizar CSV: {ex.Message}");
                return filePath;
            }
        }

        private DateTime ParseDateTime(string dateString, int lineNumber)
        {
            var formats = new[]
            {
                "yyyy-MM-dd HH:mm:ss",
                "yyyy-MM-dd HH:mm:ss.fff",
                "dd/MM/yyyy HH:mm:ss",
                "dd/MM/yyyy HH:mm:ss.fff",
                "MM/dd/yyyy HH:mm:ss",
                "MM/dd/yyyy HH:mm:ss.fff"
            };

            foreach (var format in formats)
            {
                if (DateTime.TryParseExact(dateString, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result))
                {
                    return result;
                }
            }

            if (DateTime.TryParse(dateString, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fallbackResult))
            {
                return fallbackResult;
            }

            throw new FormatException($"Data inválida: '{dateString}' (linha {lineNumber})");
        }

        /// <summary>
        /// Lê o CSV normalizado e converte em lista de CsvRecord
        /// </summary>
        public List<CsvRecord> Parse(string filePath)
        {
            var records = new List<CsvRecord>();

            if (!File.Exists(filePath))
            {
                logger.Log($"ERRO: Arquivo CSV não encontrado: {filePath}");
                return records;
            }

            string workingFilePath = filePath;
            bool isTempFile = false;

            try
            {
                // Normalizar
                workingFilePath = NormalizeCsv(filePath);
                isTempFile = workingFilePath != filePath;

                var lines = File.ReadAllLines(workingFilePath);
                logger.Log($"INFO: Processando {lines.Length} linhas do CSV normalizado...");

                if (lines.Length > 0)
                {
                    logger.Log($"DEBUG: Primeira linha após normalização:", false);
                    logger.Log($"DEBUG: {lines[0].Substring(0, Math.Min(120, lines[0].Length))}", false);
                }

                int lineErrors = 0;
                int parseErrors = 0;

                for (int i = 0; i < lines.Length; i++)
                {
                    try
                    {
                        var parts = lines[i].Split(';');

                        // Espera 8 colunas:
                        // Dispositivo;Placa;data_entrada;pista_entrada;status_entrada;data_saida;pista_saida;status_saida
                        if (parts.Length != 8)
                        {
                            lineErrors++;
                            if (lineErrors <= 3)
                            {
                                logger.Log($"AVISO: Linha {i + 1}: {parts.Length} colunas (esperado 8)", false);
                                logger.Log($"DEBUG: Conteúdo: {lines[i]}", false);
                            }
                            continue;
                        }

                        var record = new CsvRecord
                        {
                            Dispositivo = parts[0].Trim(),
                            Placa = parts[1].Trim(),
                            DataHoraEntrada = ParseDateTime(parts[2].Trim(), i + 1),
                            PistaEntrada = int.Parse(parts[3].Trim()),
                            StatusEntrada = int.Parse(parts[4].Trim()),
                            DataHoraSaida = ParseDateTime(parts[5].Trim(), i + 1),
                            PistaSaida = int.Parse(parts[6].Trim()),
                            StatusSaida = int.Parse(parts[7].Trim())
                        };

                        records.Add(record);

                        if ((i + 1) % 500 == 0)
                        {
                            logger.LogProgress(i + 1, lines.Length, "Leitura CSV");
                        }
                    }
                    catch (Exception ex)
                    {
                        parseErrors++;

                        if (parseErrors <= 5)
                        {
                            logger.Log($"ERRO: Linha {i + 1}: {ex.Message}", false);
                            logger.Log($"DEBUG: Conteúdo linha: {lines[i]}", false);
                        }
                    }
                }

                if (lineErrors > 0)
                    logger.Log($"RESUMO: Linhas com colunas incorretas: {lineErrors}", false);

                if (parseErrors > 0)
                    logger.Log($"RESUMO: Linhas com erro de parsing: {parseErrors}", false);

                logger.LogProgress(lines.Length, lines.Length, "Leitura CSV");
                logger.Log($"OK: {records.Count} registros válidos extraídos do CSV");
            }
            catch (Exception ex)
            {
                logger.Log($"ERRO: Falha ao processar CSV: {ex.Message}");
                logger.Log($"DETALHE: {ex.StackTrace}", false);
            }
            finally
            {
                if (isTempFile && File.Exists(workingFilePath))
                {
                    try
                    {
                        File.Delete(workingFilePath);
                        logger.Log($"DEBUG: Arquivo temporário removido", false);
                    }
                    catch
                    {
                        // silencioso
                    }
                }
            }

            return records;
        }

        /// <summary>
        /// Exporta resultados da correlação para CSV final
        /// </summary>
        // ✅ MÉTODO ExportResults COMPLETO E MODIFICADO
// O restante do CsvParser.cs permanece EXATAMENTE IGUAL

        public void ExportResults(string outputPath, List<ValidationResult> results)
        {
            logger.Log($"[INFO] Exportando resultados para {Path.GetFileName(outputPath)}...");

            try
            {
                var lines = new List<string>();
                var culturaBR = new CultureInfo("pt-BR");

                // ✅ CABEÇALHO ATUALIZADO (agora vem do AppSettings com coluna TRN)
                string header = settings.CabecalhoCSV;
                lines.Add(header);

                foreach (var result in results)
                {
                    // Tipo/Nome conforme PistaMapper + Tipo original "E"/"S"
                    var (Tipo, nomePista) = pistaMapper.ObterTipoENome(result.PistaDB, result.TipoMovimento);

                    string dataHoraTrn = result.DataHoraDB.ToString(settings.FormatoDataHora);
                    string dataHoraLog = result.DataHoraLOG.HasValue
                        ? result.DataHoraLOG.Value.ToString(settings.FormatoDataHora)
                        : string.Empty;

                    string statusTexto = result.TagRead ? settings.StatusTagLido : settings.StatusTagNaoLido;

                    string tempoSegundos = result.TimeDifferenceSeconds.HasValue
                        ? result.TimeDifferenceSeconds.Value.ToString("F1", culturaBR)
                        : string.Empty;

                    // ✅ NOVA COLUNA TRN: Aut ou Man
                    string tipoTransacao = result.EhTransacaoAutomatica 
                        ? settings.StatusTransacaoAutomatica 
                        : settings.StatusTransacaoManual;

                    string line = string.Join(settings.SeparadorSaida, new[]
                    {
                        Tipo,
                        result.Dispositivo,
                        result.Placa,
                        result.PistaDB.ToString(),
                        nomePista,
                        statusTexto,
                        dataHoraTrn,
                        dataHoraLog,
                        tempoSegundos,
                        tipoTransacao
                    });

                    lines.Add(line);
                }

                File.WriteAllLines(outputPath, lines, Encoding.UTF8);
                logger.Log($"[OK] Exportação concluída: {results.Count} registros salvos (+ cabeçalho)");
            }
            catch (Exception ex)
            {
                logger.Log($"[ERRO] Falha ao exportar resultados: {ex.Message}");
                throw;
            }
        }

    }
}
