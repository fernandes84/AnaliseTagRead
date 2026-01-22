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

            string nome = origin.Substring(idx + prefix.Length).Trim();
            if (!string.IsNullOrEmpty(nome))
                _cache[laneId] = nome;
        }

        public (string tipo, string nome) ObterTipoENome(int pista, string tipoMovimentoCsv)
        {
            if (_cache.TryGetValue(pista, out var nomeLog))
            {
                string tipoFromCsv = tipoMovimentoCsv == "E" ? "Entrada" :
                                     tipoMovimentoCsv == "S" ? "Saida" :
                                     "Outros";
                return (tipoFromCsv, nomeLog);
            }

            if (pista >= 1 && pista <= 50)
                return ("Entrada", "Entrada");

            if (pista >= 51 && pista <= 99)
                return ("Saida", "Saida");

            if (pista == 201)
                return ("Entrada", "Ent_Virtual");

            if (pista == 202)
                return ("Saida", "Sai_Virtual");

            return ("Outros", "Outros");
        }

        public int TotalPistasAprendidas => _cache.Count;
    }
}
