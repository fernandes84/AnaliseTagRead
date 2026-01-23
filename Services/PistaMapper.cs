namespace AnaliseTagRead.Services
{
    public class PistaMapper
    {
        private readonly Dictionary<int, string> _cache = new Dictionary<int, string>();

        public void TryRegistrarDoLog(int laneId, string origin)
        {
            if (laneId <= 0 || _cache.ContainsKey(laneId))
                return;

            if (string.IsNullOrWhiteSpace(origin))
                return;

            const string prefix = "SpartanPy.Lane.";
            int idx = origin.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
                return;

            string Nome = origin.Substring(idx + prefix.Length).Trim();
            if (!string.IsNullOrEmpty(Nome))
                _cache[laneId] = Nome;
        }

        public (string Tipo, string Nome) ObterTipoENome(int Pista, string tipoMovimentoCsv)
        {
            if (_cache.TryGetValue(Pista, out var nomeLog))
            {
                string tipoFromCsv = tipoMovimentoCsv == "E" ? "Entrada" :
                                     tipoMovimentoCsv == "S" ? "Saida" :
                                     "Outros";
                return (tipoFromCsv, nomeLog);
            }

            if (Pista >= 1 && Pista <= 50)
                return ("Entrada", "Entrada");

            if (Pista >= 51 && Pista <= 99)
                return ("Saida", "Saida");

            if (Pista == 201)
                return ("Entrada", "Ent_Virtual");

            if (Pista == 202)
                return ("Saida", "Sai_Virtual");

            return ("Outros", "Outros");
        }

        public int TotalPistasAprendidas => _cache.Count;
    }
}
