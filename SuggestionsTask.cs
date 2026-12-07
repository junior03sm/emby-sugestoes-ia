using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Collections;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Tasks;

namespace EmbySugestoesIA
{
    // Aparece em Painel > Tarefas agendadas. O botão "executar" da tarefa gera as sugestões.
    public class SuggestionsTask : IScheduledTask
    {
        private readonly ILibraryManager _libraryManager;
        private readonly ICollectionManager _collectionManager;
        private readonly ILogger _logger;

        public SuggestionsTask(ILibraryManager libraryManager, ICollectionManager collectionManager, ILogManager logManager)
        {
            _libraryManager = libraryManager;
            _collectionManager = collectionManager;
            _logger = logManager.GetLogger("EmbySugestoesIA");
        }

        public string Name
        {
            get { return "Gerar sugestões de filmes com IA"; }
        }

        public string Key
        {
            get { return "EmbySugestoesIA"; }
        }

        public string Description
        {
            get { return "Lê seus filmes, pede sugestões à IA e cria coleções com as categorias sugeridas."; }
        }

        public string Category
        {
            get { return "Sugestões IA"; }
        }

        // Sem agendamento: roda só quando você mandar executar.
        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return new TaskTriggerInfo[0];
        }

        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            var cfg = Plugin.Instance == null ? null : Plugin.Instance.Configuration;
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.ApiKey))
                throw new InvalidOperationException("Informe a chave de API nas configurações do plugin Sugestões IA.");

            progress.Report(5);

            var movies = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Movie" },
                Recursive = true
            }).Where(m => !string.IsNullOrWhiteSpace(m.Name)).ToList();

            if (movies.Count == 0)
                throw new InvalidOperationException("Nenhum filme encontrado na biblioteca.");

            int max = cfg.MaxMoviesSent > 0 ? cfg.MaxMoviesSent : 600;
            if (movies.Count > max)
            {
                var rnd = new Random();
                movies = movies.OrderBy(x => rnd.Next()).Take(max).ToList();
            }

            var lines = new List<MovieLine>();
            for (int i = 0; i < movies.Count; i++)
            {
                var genres = movies[i].Genres ?? new string[0];
                lines.Add(new MovieLine
                {
                    Number = i + 1,
                    Title = movies[i].Name,
                    Year = movies[i].ProductionYear,
                    Genres = string.Join(", ", genres.Take(3))
                });
            }

            _logger.Info("Sugestões IA: enviando {0} filmes para a IA", lines.Count);
            progress.Report(15);

            string answer = await AiClient.AskAsync(cfg, AiClient.SystemPrompt, AiClient.BuildUserPrompt(lines, cfg), cancellationToken)
                .ConfigureAwait(false);
            progress.Report(70);

            var suggestions = AiClient.ParseSuggestions(answer, movies.Count);
            if (suggestions.Count == 0)
                throw new InvalidOperationException("Não consegui entender a resposta da IA. Tente executar de novo.");

            var existing = new HashSet<string>(
                _libraryManager.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = new[] { "BoxSet" },
                    Recursive = true
                }).Select(b => b.Name ?? ""),
                StringComparer.OrdinalIgnoreCase);

            string date = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string prefix = string.IsNullOrWhiteSpace(cfg.CollectionPrefix) ? "IA:" : cfg.CollectionPrefix.Trim();
            int perCategory = cfg.MoviesPerCategory > 0 ? cfg.MoviesPerCategory : 8;
            int created = 0;

            for (int s = 0; s < suggestions.Count; s++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var sug = suggestions[s];
                var ids = sug.Numbers
                    .Take(perCategory)
                    .Select(n => movies[n - 1].InternalId)
                    .ToArray();
                if (ids.Length < 2 || string.IsNullOrWhiteSpace(sug.Name)) continue;

                string name = prefix + " " + sug.Name + " (" + date + ")";
                if (existing.Contains(name)) continue;

                await _collectionManager.CreateCollection(new CollectionCreationOptions
                {
                    Name = name,
                    ItemIdList = ids,
                    IsLocked = false
                }).ConfigureAwait(false);

                existing.Add(name);
                created++;
                _logger.Info("Sugestões IA: coleção criada: {0} ({1} filmes)", name, ids.Length);
                progress.Report(70 + 30.0 * (s + 1) / suggestions.Count);
            }

            _logger.Info("Sugestões IA: {0} coleções criadas", created);
            progress.Report(100);
        }
    }
}
