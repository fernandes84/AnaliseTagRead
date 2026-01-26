using System.Text;

namespace AnaliseTagRead.Services
{
    public class LoggerService
    {
        private readonly string _logFilePath;
        private readonly object _lockObject = new object();

        public LoggerService(string baseDirectory)
        {
            // ✅ CORRIGIDO: Apenas DATA (sem hora), um log por dia
            string timestamp = DateTime.Now.ToString("yyyyMMdd");
            _logFilePath = Path.Combine(baseDirectory, $"AnaliseTagRead_{timestamp}.log");
        }

        public void Log(string message, bool writeToFile = true)
        {
            Console.WriteLine(message);

            if (writeToFile)
            {
                lock (_lockObject)
                {
                    try
                    {
                        // ✅ Append ao arquivo do dia (não sobrescreve)
                        File.AppendAllText(_logFilePath, message + Environment.NewLine, Encoding.UTF8);
                    }
                    catch { }
                }
            }
        }

        public void LogProgress(int current, int total, string action)
        {
            if (total <= 0) return;

            double percentage = (current * 100.0) / total;
            int barLength = 40;
            int filled = (int)((current / (double)total) * barLength);

            var bar = new StringBuilder();
            bar.Append('[');
            bar.Append(new string('█', filled));
            bar.Append(new string('░', barLength - filled));
            bar.Append(']');

            string progressText = $"\r{action}: {bar} {percentage:F1}% ({current:N0}/{total:N0})";
            Console.Write(progressText);

            if (current == total)
            {
                Console.WriteLine();
            }
        }

        public string GetLogFilePath() => _logFilePath;
    }
}
