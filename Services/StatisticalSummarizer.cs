using System.Text;
using System.Globalization;
using AnaliseTagRead.Models;
using AnaliseTagRead.Config;
using AnaliseTagRead.Analyzers;

namespace AnaliseTagRead.Services
{
    public class StatisticalSummarizer
    {
        private readonly AppSettings _settings;
        private readonly LoggerService _logger;
        private readonly PistaMapper _pistaMapper;
        private readonly CultureInfo _culturaBR = new CultureInfo("pt-BR");
        
        public StatisticalSummarizer(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _pistaMapper = pistaMapper ?? throw new ArgumentNullException(nameof(pistaMapper));
        }
        
        public void Generate(string outputPath, List<ValidationResult> results, ILogAnalyzer analyzer)
        {
            _logger.Log($"[INFO] Gerando resumo estatístico...");
            
            try
            {
                var lines = new List<string>();
                
                lines.Add($"Nome{_settings.SeparadorSaida}Pista{_settings.SeparadorSaida}Data{_settings.SeparadorSaida}" +
                         $"{analyzer.StatusLido}{_settings.SeparadorSaida}{analyzer.StatusNaoLido}{_settings.SeparadorSaida}" +
                         $"Total{_settings.SeparadorSaida}% NOK");
                
                var grupos = results
                    .GroupBy(r => new { r.PistaDB, Data = r.DataHoraDB.Date, r.TipoMovimento })
                    .OrderBy(g => g.Key.PistaDB)
                    .ThenBy(g => g.Key.Data);
                
                foreach (var grupo in grupos)
                {
                    var (tipo, nomePista) = _pistaMapper.ObterTipoENome(grupo.Key.PistaDB, grupo.Key.TipoMovimento);
                    
                    int totalOK = grupo.Count(r => r.TagRead);
                    int totalNOK = grupo.Count(r => !r.TagRead);
                    int total = grupo.Count();
                    double percentNOK = total > 0 ? (totalNOK * 100.0 / total) : 0;
                    
                    string linha = string.Join(_settings.SeparadorSaida, new[]
                    {
                        nomePista,
                        grupo.Key.PistaDB.ToString(),
                        grupo.Key.Data.ToString("dd/MM/yyyy"),
                        totalOK.ToString(),
                        totalNOK.ToString(),
                        total.ToString(),
                        percentNOK.ToString("F2", _culturaBR)
                    });
                    
                    lines.Add(linha);
                }
                
                lines.Add(string.Empty);
                lines.Add($"TOTAIS POR PISTA{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}");
                
                var totaisPorPista = results
                    .GroupBy(r => new { r.PistaDB, r.TipoMovimento })
                    .OrderBy(g => g.Key.PistaDB);
                
                foreach (var grupo in totaisPorPista)
                {
                    var (tipo, nomePista) = _pistaMapper.ObterTipoENome(grupo.Key.PistaDB, grupo.Key.TipoMovimento);
                    
                    int totalOK = grupo.Count(r => r.TagRead);
                    int totalNOK = grupo.Count(r => !r.TagRead);
                    int total = grupo.Count();
                    double percentNOK = total > 0 ? (totalNOK * 100.0 / total) : 0;
                    
                    string linha = string.Join(_settings.SeparadorSaida, new[]
                    {
                        nomePista,
                        grupo.Key.PistaDB.ToString(),
                        "Total",
                        totalOK.ToString(),
                        totalNOK.ToString(),
                        total.ToString(),
                        percentNOK.ToString("F2", _culturaBR)
                    });
                    
                    lines.Add(linha);
                }
                
                lines.Add(string.Empty);
                lines.Add($"TOTAL GERAL{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}{_settings.SeparadorSaida}");
                
                int totalGeralOK = results.Count(r => r.TagRead);
                int totalGeralNOK = results.Count(r => !r.TagRead);
                int totalGeral = results.Count;
                double percentGeralNOK = totalGeral > 0 ? (totalGeralNOK * 100.0 / totalGeral) : 0;
                
                lines.Add(string.Join(_settings.SeparadorSaida, new[]
                {
                    "TOTAL",
                    "---",
                    "---",
                    totalGeralOK.ToString(),
                    totalGeralNOK.ToString(),
                    totalGeral.ToString(),
                    percentGeralNOK.ToString("F2", _culturaBR)
                }));
                
                File.WriteAllLines(outputPath, lines, Encoding.UTF8);
                _logger.Log($"[OK] Resumo gerado com sucesso");
            }
            catch (Exception ex)
            {
                _logger.Log($"[ERRO] Falha ao gerar resumo: {ex.Message}");
                throw;
            }
        }
        
        public void GenerateConsolidated(
            string outputPath,
            Dictionary<string, List<ValidationResult>> resultsByAnalyzer)
        {
            _logger.Log($"[INFO] Gerando relatório consolidado...");
            
            try
            {
                var lines = new List<string>();
                
                var header = new List<string> { "Nome", "Pista", "Data" };
                
                foreach (var analyzerName in resultsByAnalyzer.Keys.OrderBy(k => k))
                {
                    header.Add($"{analyzerName} OK");
                    header.Add($"{analyzerName} NOK");
                }
                
                header.Add("Total Transações");
                
                foreach (var analyzerName in resultsByAnalyzer.Keys.OrderBy(k => k))
                {
                    header.Add($"% NOK {analyzerName}");
                }
                
                lines.Add(string.Join(_settings.SeparadorSaida, header));
                
                var allKeys = resultsByAnalyzer.Values
                    .SelectMany(list => list)
                    .Select(r => new { r.PistaDB, Data = r.DataHoraDB.Date, r.TipoMovimento })
                    .Distinct()
                    .OrderBy(k => k.PistaDB)
                    .ThenBy(k => k.Data);
                
                foreach (var key in allKeys)
                {
                    var (tipo, nomePista) = _pistaMapper.ObterTipoENome(key.PistaDB, key.TipoMovimento);
                    
                    var rowData = new List<string>
                    {
                        nomePista,
                        key.PistaDB.ToString(),
                        key.Data.ToString("dd/MM/yyyy")
                    };
                    
                    int totalTransacoes = 0;
                    var percentages = new List<string>();
                    
                    foreach (var analyzerName in resultsByAnalyzer.Keys.OrderBy(k => k))
                    {
                        var subset = resultsByAnalyzer[analyzerName]
                            .Where(r => r.PistaDB == key.PistaDB && 
                                       r.DataHoraDB.Date == key.Data &&
                                       r.TipoMovimento == key.TipoMovimento)
                            .ToList();
                        
                        int ok = subset.Count(r => r.TagRead);
                        int nok = subset.Count(r => !r.TagRead);
                        int total = subset.Count;
                        
                        rowData.Add(ok.ToString());
                        rowData.Add(nok.ToString());
                        
                        totalTransacoes = Math.Max(totalTransacoes, total);
                        
                        double percentNOK = total > 0 ? (nok * 100.0 / total) : 0;
                        percentages.Add(percentNOK.ToString("F2", _culturaBR));
                    }
                    
                    rowData.Add(totalTransacoes.ToString());
                    rowData.AddRange(percentages);
                    
                    lines.Add(string.Join(_settings.SeparadorSaida, rowData));
                }
                
                File.WriteAllLines(outputPath, lines, Encoding.UTF8);
                _logger.Log($"[OK] Relatório consolidado gerado");
            }
            catch (Exception ex)
            {
                _logger.Log($"[ERRO] Falha ao gerar consolidado: {ex.Message}");
                throw;
            }
        }
    }
}
