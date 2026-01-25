using AnaliseTagRead.Models;
using AnaliseTagRead.Config;
using System.Globalization;
using System.Text;

namespace AnaliseTagRead.Services
{
    public class ResumoService
    {
        private readonly LoggerService logger;
        private readonly PistaMapper pistaMapper;

        public ResumoService(LoggerService logger, PistaMapper pistaMapper)
        {
            this.logger = logger;
            this.pistaMapper = pistaMapper;
        }

        public void GerarResumo(List<ValidationResult> results, string outputPath, AppSettings settings)
        {
            logger.Log($"[INFO] Gerando arquivo de resumo estatístico...");

            try
            {
                var lines = new List<string>();
                var culturaBR = new CultureInfo("pt-BR");

                // Cabeçalho
                lines.Add("Nome;Pista;Data;Tag Lido;Sem Leitura;Total;% NOK");

                // Bloco 1: Por Pista + Data
                var bloco1 = AgrupaPorPistaData(results, settings, culturaBR);
                lines.AddRange(bloco1);

                // Linha em branco
                //lines.Add("");

                // Bloco 2: Por Pista (Total)
                var bloco2 = AgrupaPorPista(results, settings, culturaBR);
                lines.AddRange(bloco2);

                // Linha em branco
                //lines.Add("");

                // Bloco 3: Por Tipo + Data
                var bloco3 = AgrupaPorTipoData(results, settings, culturaBR);
                lines.AddRange(bloco3);

                // Linha em branco
                //lines.Add("");

                // Bloco 4: Por Tipo (Total Geral)
                var bloco4 = AgrupaPorTipo(results, settings, culturaBR);
                lines.AddRange(bloco4);

                // Salvar arquivo
                File.WriteAllLines(outputPath, lines, Encoding.UTF8);
                logger.Log($"[OK] Arquivo de resumo gerado: {Path.GetFileName(outputPath)}");
                logger.Log($"[INFO] Total de linhas no resumo: {lines.Count - 1} (+ cabeçalho)");
            }
            catch (Exception ex)
            {
                logger.Log($"[ERRO] Falha ao gerar resumo: {ex.Message}");
            }
        }

        // Bloco 1: Agrupa por Nome da Pista + Número da Pista + Data
        private List<string> AgrupaPorPistaData(List<ValidationResult> results, AppSettings settings, CultureInfo cultura)
        {
            var lines = new List<string>();

            var agrupado = results
                .GroupBy(r => new
                {
                    Pista = r.PistaDB,
                    Data = r.DataHoraDB.Date
                })
                .OrderBy(g => g.Key.Pista)
                .ThenBy(g => g.Key.Data);

            foreach (var grupo in agrupado)
            {
                var (tipo, nomePista) = pistaMapper.ObterTipoENome(grupo.Key.Pista, 
                    grupo.First().TipoMovimento);

                int tagOkk = grupo.Count(r => r.TagRead);
                int tagNok = grupo.Count(r => !r.TagRead);
                int total = tagOkk + tagNok;
                double percNok = total > 0 ? (double)tagNok / total * 100 : 0;

                string linha = string.Join(settings.SeparadorSaida, new[]
                {
                    nomePista,
                    grupo.Key.Pista.ToString(),
                    grupo.Key.Data.ToString("dd/MM/yyyy"),
                    tagOkk.ToString(),
                    tagNok.ToString(),
                    total.ToString(),
                    percNok.ToString("F2", cultura)
                });

                lines.Add(linha);
            }

            return lines;
        }

        // Bloco 2: Agrupa por Nome da Pista + Número da Pista (Total Geral)
        private List<string> AgrupaPorPista(List<ValidationResult> results, AppSettings settings, CultureInfo cultura)
        {
            var lines = new List<string>();

            var agrupado = results
                .GroupBy(r => r.PistaDB)
                .OrderBy(g => g.Key);

            foreach (var grupo in agrupado)
            {
                var (tipo, nomePista) = pistaMapper.ObterTipoENome(grupo.Key, 
                    grupo.First().TipoMovimento);

                int tagOkk = grupo.Count(r => r.TagRead);
                int tagNok = grupo.Count(r => !r.TagRead);
                int total = tagOkk + tagNok;
                double percNok = total > 0 ? (double)tagNok / total * 100 : 0;

                string linha = string.Join(settings.SeparadorSaida, new[]
                {
                    nomePista,
                    grupo.Key.ToString(),
                    "Total",
                    tagOkk.ToString(),
                    tagNok.ToString(),
                    total.ToString(),
                    percNok.ToString("F2", cultura)
                });

                lines.Add(linha);
            }

            return lines;
        }

        // Bloco 3: Agrupa por Tipo de Movimento + Data
        private List<string> AgrupaPorTipoData(List<ValidationResult> results, AppSettings settings, CultureInfo cultura)
        {
            var lines = new List<string>();

            var agrupado = results
                .GroupBy(r => new
                {
                    Tipo = ObterTipoAgrupado(r.PistaDB),
                    Data = r.DataHoraDB.Date
                })
                .OrderBy(g => g.Key.Data)
                .ThenBy(g => g.Key.Tipo);

            foreach (var grupo in agrupado)
            {
                int tagOkk = grupo.Count(r => r.TagRead);
                int tagNok = grupo.Count(r => !r.TagRead);
                int total = tagOkk + tagNok;
                double percNok = total > 0 ? (double)tagNok / total * 100 : 0;

                string linha = string.Join(settings.SeparadorSaida, new[]
                {
                    grupo.Key.Tipo,
                    "---",
                    grupo.Key.Data.ToString("dd/MM/yyyy"),
                    tagOkk.ToString(),
                    tagNok.ToString(),
                    total.ToString(),
                    percNok.ToString("F2", cultura)
                });

                lines.Add(linha);
            }

            return lines;
        }

        // Bloco 4: Agrupa por Tipo de Movimento (Total Geral)
        private List<string> AgrupaPorTipo(List<ValidationResult> results, AppSettings settings, CultureInfo cultura)
        {
            var lines = new List<string>();

            var agrupado = results
                .GroupBy(r => ObterTipoAgrupado(r.PistaDB))
                .OrderBy(g => g.Key);

            foreach (var grupo in agrupado)
            {
                int tagOkk = grupo.Count(r => r.TagRead);
                int tagNok = grupo.Count(r => !r.TagRead);
                int total = tagOkk + tagNok;
                double percNok = total > 0 ? (double)tagNok / total * 100 : 0;

                string linha = string.Join(settings.SeparadorSaida, new[]
                {
                    grupo.Key,
                    "---",
                    "Total",
                    tagOkk.ToString(),
                    tagNok.ToString(),
                    total.ToString(),
                    percNok.ToString("F2", cultura)
                });

                lines.Add(linha);
            }

            return lines;
        }

        // Determina tipo agregado (Total Entradas, Total Saidas, Total Geral)
        private string ObterTipoAgrupado(int pista)
        {
            if (pista >= 1 && pista <= 50)
                return "Total Entradas";
            else if (pista >= 51 && pista <= 99)
                return "Total Saidas";
            else if (pista == 201)
                return "Total Entradas";
            else if (pista == 202)
                return "Total Saidas";
            else
                return "Total Geral";
        }
    }
}
