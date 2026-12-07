using MediaBrowser.Model.Plugins;

namespace EmbySugestoesIA
{
    public class PluginConfiguration : BasePluginConfiguration
    {
        // "openai" (OpenAI e compatíveis: Gemini, OpenRouter...) ou "anthropic"
        public string Provider { get; set; } = "openai";

        // Vazio = endereço padrão do provedor
        public string BaseUrl { get; set; } = "";

        public string ApiKey { get; set; } = "";

        public string Model { get; set; } = "";

        // Texto livre com o gosto do usuário (opcional)
        public string Taste { get; set; } = "";

        public int NumCategories { get; set; } = 6;

        public int MoviesPerCategory { get; set; } = 8;

        // Máximo de filmes enviados à IA (amostra aleatória se a biblioteca for maior)
        public int MaxMoviesSent { get; set; } = 600;

        public string CollectionPrefix { get; set; } = "IA:";
    }
}
