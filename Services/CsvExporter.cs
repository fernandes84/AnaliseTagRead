using System.Text;
using System.Globalization;
using AnaliseTagRead.Models;
using AnaliseTagRead.Config;
using AnaliseTagRead.Analyzers;

namespace AnaliseTagRead.Services
{
    public class CsvExporter
    {
        private readonly AppSettings _settings;
        private readonly LoggerService _logger;
        private readonly PistaMapper _pistaMapper;
        private readonly CultureInfo _culturaBR = new CultureInfo("pt-BR");
        
        public CsvExporter(AppSettings settings, LoggerService logger, PistaMapper pistaMapper)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _pistaMapper = pistaMapper ?? throw new ArgumentNullException(nameof(pistaMapper));
        }
        
        public void Export(string outputPath, List<ValidationResult> results, ILogAnalyzer analyzer)
        {
            _logger.Log($"[INFO] Exportando para {Path.GetFileName(outputPath)}...");
            
            try
            {
                var lines = new List<string>();
                
                lines.Add(analyzer.CabecalhoCSV);
                
                foreach (var result in results)
                {
                    var (tipo, nomePista) = _pistaMapper.ObterTipoENome(result.PistaDB, result.TipoMovimento);
                    
                    string dataHoraTrn = result.DataHoraDB.ToString(_settings.FormatoDataHora);
                    string dataHoraLog = result.DataHoraLOG.HasValue
                        ? result.DataHoraLOG.Value.ToString(_settings.FormatoDataHora)
                        : string.Empty;
                    
                    string statusLeitura = result.TagRead 
                        ? analyzer.StatusLido 
                        : analyzer.StatusNaoLido;
                    
                    string tempoSegundos = result.TimeDifferenceSeconds.HasValue
                        ? result.TimeDifferenceSeconds.Value.ToString("F1", _culturaBR)
                        : string.Empty;
                    
                    string tipoTransacao = result.EhTransacaoAutomatica 
                        ? _settings.StatusTrnAut 
                        : _settings.StatusTrnMan;
                    
                    string line = string.Join(_settings.SeparadorSaida, new[]
                    {
                        tipo,
                        result.Dispositivo,
                        result.Placa,
                        result.PistaDB.ToString(),
                        nomePista,
                        statusLeitura,
                        dataHoraTrn,
                        dataHoraLog,
                        tempoSegundos,
                        tipoTransacao
                    });
                    
                    lines.Add(line);
                }
                
                File.WriteAllLines(outputPath, lines, Encoding.UTF8);
                _logger.Log($"[OK] Exportação concluída: {results.Count} registros salvos");
            }
            catch (Exception ex)
            {
                _logger.Log($"[ERRO] Falha ao exportar: {ex.Message}");
                throw;
            }
        }
    }
}
