using System;
using System.IO;
using MediaBrowser.Common;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Drawing;

namespace EmbySugestoesIA
{
    public class Plugin : BasePluginSimpleUI<PluginConfiguration>, IHasThumbImage
    {
        public Plugin(IApplicationHost applicationHost)
            : base(applicationHost)
        {
            Instance = this;
        }

        public static Plugin Instance { get; private set; }

        public PluginConfiguration Options
        {
            get { return GetOptions(); }
        }

        public override string Name
        {
            get { return "Sugestões IA"; }
        }

        public override string Description
        {
            get { return "Cria coleções de sugestões de filmes e categorias a partir da sua biblioteca, usando IA."; }
        }

        public override Guid Id
        {
            get { return new Guid("fa352d77-7cf2-4405-9e23-ca3625402319"); }
        }

        public Stream GetThumbImage()
        {
            var type = GetType();
            return type.Assembly.GetManifestResourceStream(type.Namespace + ".Images.plugin.png");
        }

        public ImageFormat ThumbImageFormat
        {
            get { return ImageFormat.Png; }
        }
    }
}
