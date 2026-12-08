using System.ComponentModel;
using Emby.Web.GenericEdit;
using MediaBrowser.Model.Attributes;

namespace EmbySugestoesIA
{
    // Tela de configuração nativa do Emby (Painel > Plugins > Sugestões IA > Configurações).
    public class PluginConfiguration : EditableOptionsBase
    {
        public override string EditorTitle
        {
            get { return "Sugestões IA"; }
        }

        public override string EditorDescription
        {
            get { return "Depois de salvar, vá em Painel > Tarefas agendadas e execute \"Gerar sugestões de filmes com IA\"."; }
        }

        [DisplayName("Provedor da IA")]
        [Description("Escreva openai (serve para OpenAI, Gemini e OpenRouter) ou anthropic (Claude).")]
        public string Provider { get; set; } = "openai";

        [DisplayName("Endereço da API (opcional)")]
        [Description("Vazio = padrão do provedor. Para Gemini: https://generativelanguage.googleapis.com/v1beta/openai")]
        public string BaseUrl { get; set; } = "";

        [DisplayName("Chave de API")]
        [IsPassword]
        public string ApiKey { get; set; } = "";

        [DisplayName("Modelo")]
        [Description("Nome do modelo, igual ao que aparece no painel do seu provedor.")]
        public string Model { get; set; } = "";

        [DisplayName("Seu gosto (opcional)")]
        [Description("Ex.: gosto de ficção científica e suspense, evito filmes muito violentos.")]
        public string Taste { get; set; } = "";

        [DisplayName("Quantidade de categorias")]
        public int NumCategories { get; set; } = 6;

        [DisplayName("Filmes por categoria")]
        public int MoviesPerCategory { get; set; } = 8;

        [DisplayName("Máximo de filmes enviados à IA")]
        [Description("Se a biblioteca for maior, uma amostra aleatória é enviada. Menos filmes = mais rápido e barato.")]
        public int MaxMoviesSent { get; set; } = 600;

        [DisplayName("Prefixo das coleções")]
        public string CollectionPrefix { get; set; } = "IA:";
    }
}
