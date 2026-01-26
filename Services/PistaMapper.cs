namespace AnaliseTagRead.Services
{
    /// <summary>
    /// Mapeia números de pistas para nomes aprendidos dos logs.
    /// Prioriza nomes reais extraídos de "SpartanPy.Lane.XXXXX" sobre nomes genéricos.
    /// </summary>
    public class PistaMapper
    {
        private readonly Dictionary<int, string> _nomesPistas = new Dictionary<int, string>();
        private readonly object _lockObject = new object();

        /// <summary>
        /// Registra nome de pista extraído do campo Origin do log.
        /// Só registra na PRIMEIRA ocorrência (evita sobrescrever).
        /// </summary>
        public void TryRegistrarDoLog(int numeroPista, string origin)
        {
            if (numeroPista <= 0) return;
            
            lock (_lockObject)
            {
                // Só registra se ainda NÃO conhece essa pista
                if (_nomesPistas.ContainsKey(numeroPista)) return;

                string nomeLimpo = LimparNomePista(origin);
                if (!string.IsNullOrWhiteSpace(nomeLimpo))
                {
                    _nomesPistas[numeroPista] = nomeLimpo;
                }
            }
        }

        /// <summary>
        /// Obtém tipo (Entrada/Saida) e nome da pista.
        /// Usa nome aprendido do log OU gera genérico sob demanda.
        /// </summary>
        public (string Tipo, string Nome) ObterTipoENome(int numeroPista, string tipoMovimento)
        {
            string tipo = tipoMovimento == "E" ? "Entrada" : "Saida";
            
            string nome;
            lock (_lockObject)
            {
                nome = _nomesPistas.ContainsKey(numeroPista) 
                    ? _nomesPistas[numeroPista] 
                    : GerarNomeGenerico(numeroPista, tipoMovimento);
            }

            return (tipo, nome);
        }

        /// <summary>
        /// Retorna estatísticas de pistas aprendidas (para debug)
        /// </summary>
        public int TotalPistasAprendidas()
        {
            lock (_lockObject)
            {
                return _nomesPistas.Count;
            }
        }

        /// <summary>
        /// Remove prefixos do campo Origin para extrair nome limpo da pista
        /// </summary>
        private string LimparNomePista(string origin)
        {
            if (string.IsNullOrWhiteSpace(origin)) return string.Empty;

            string limpo = origin.Trim();
            
            // Remover prefixos conhecidos (em ordem de especificidade)
            string[] prefixosRemover = { 
                "SpartanPy.Lane.", 
                "SpartanPy.", 
                "Lane." 
            };

            foreach (var prefixo in prefixosRemover)
            {
                if (limpo.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase))
                {
                    limpo = limpo.Substring(prefixo.Length);
                    break; // Remove apenas o primeiro match
                }
            }

            return limpo.Trim();
        }

        /// <summary>
        /// Gera nome genérico quando não há nome real disponível
        /// </summary>
        private string GerarNomeGenerico(int numeroPista, string tipoMovimento)
        {
            // Pistas virtuais têm nomes especiais
            if (numeroPista == 201) return "Ent_Virtual";
            if (numeroPista == 202) return "Sai_Virtual";

            // Pistas normais: formato "Entrada 01" ou "Saida 55"
            if (tipoMovimento == "E")
            {
                return $"Entrada {numeroPista:D2}";
            }
            else
            {
                return $"Saida {numeroPista:D2}";
            }
        }
    }
}
