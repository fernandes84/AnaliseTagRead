namespace AnaliseTagRead.Services
{
    public class LoggerService
    {
        private readonly string logFilePath;
        private readonly object lockObj = new object();
        private int lastProgressLength = 0;

        public LoggerService(string baseDirectory)
        {
            // Nome do log baseado apenas na DATA (sem hora)
            string dateStamp = DateTime.Now.ToString("yyyyMMdd");
            logFilePath = Path.Combine(baseDirectory, $"AnaliseTagRead_{dateStamp}.log");

            // Se já existe log do dia, adicionar separador de execução
            if (File.Exists(logFilePath))
            {
                string separator = $"\n{new string('=', 80)}\n" +
                                  $"NOVA EXECUÇÃO - {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
                                  $"{new string('=', 80)}\n";
                File.AppendAllText(logFilePath, separator);
            }
        }

        public void Log(string message, bool writeToConsole = true)
        {
            string timestampedMessage = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}";

            lock (lockObj)
            {
                try
                {
                    File.AppendAllText(logFilePath, timestampedMessage + Environment.NewLine);
                }
                catch
                {
                    // Silenciar erros de escrita
                }
            }

            if (writeToConsole)
            {
                Console.WriteLine(message);
            }
        }

        public void LogProgress(int current, int total, string action)
        {
            double percentage = (double)current / total * 100;
            int barLength = 40;
            int filledLength = (int)(barLength * current / total);
            string bar = new string('█', filledLength) + new string('░', barLength - filledLength);
            string message = $"{action}: [{bar}] {percentage:F1}% ({current}/{total})";

            lock (lockObj)
            {
                // Limpar linha anterior
                Console.Write(new string('\r', lastProgressLength));
                Console.Write('\r');

                // Escrever nova linha
                Console.Write(message);
                lastProgressLength = message.Length;

                // Gravar no log a cada 100 registros ou no final
                if (current % 100 == 0 || current == total)
                {
                    try
                    {
                        File.AppendAllText(logFilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {action} {percentage:F1}% ({current}/{total}){Environment.NewLine}");
                    }
                    catch { }
                }

                if (current == total)
                {
                    Console.WriteLine();
                    lastProgressLength = 0;
                }
            }
        }

        public string GetLogFilePath() => logFilePath;
    }
}
