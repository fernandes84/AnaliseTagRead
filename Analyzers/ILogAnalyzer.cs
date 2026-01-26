using System.Text.RegularExpressions;
using AnaliseTagRead.Models;

namespace AnaliseTagRead.Analyzers
{
    /// <summary>
    /// Contrato para análise de eventos em logs
    /// </summary>
    public interface ILogAnalyzer
    {
        string Name { get; }
        string SufixoArquivo { get; }
        string CabecalhoCSV { get; }
        string StatusLido { get; }
        string StatusNaoLido { get; }
        
        Regex LogPattern { get; }
        
        string ExtractKeyFromCsv(CsvRecord record, string tipoMovimento);
        string ExtractKeyFromLog(LogEntry logEntry);
        bool IsValidLogLine(string line);
        LogEntry? ParseLogLine(string line);
    }
}
