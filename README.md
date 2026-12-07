# Sugestões IA (plugin para Emby)

Lê os filmes da sua biblioteca, pede à IA categorias e sugestões e cria coleções no Emby.
As coleções aparecem em qualquer app (celular, TV, navegador).

Feito para o Emby Server 4.9.x. Versão 0.1: primeira versão, ainda sem testes no servidor.

## Instalar

1. Em **Actions** neste repositório, abra a última execução "Compilar plugin" e baixe o arquivo `EmbySugestoesIA` (vem em .zip).
2. Extraia o `EmbySugestoesIA.dll` e coloque na pasta `plugins` dos dados do Emby no NAS.
3. Reinicie o Emby.
4. Em **Painel > Plugins > Sugestões IA**, preencha provedor, chave de API e modelo.
5. Em **Painel > Tarefas agendadas > Sugestões IA**, execute a tarefa "Gerar sugestões de filmes com IA".

As coleções criadas têm o prefixo configurado e a data no nome (ex.: `IA: Noite leve (2026-12-06)`).
Apague as antigas quando quiser.

## Se a página de configuração não abrir

As configurações ficam num arquivo XML chamado `EmbySugestoesIA.xml`, na pasta `plugins/configurations`
dos dados do Emby. Dá para editar à mão os campos `Provider`, `ApiKey`, `Model`, etc.

## Provedores

- `openai`: OpenAI e qualquer serviço compatível (Gemini, OpenRouter...). Informe o endereço da API se não for a OpenAI.
- `anthropic`: Claude.

A chave fica só no servidor. Os títulos, anos e gêneros dos filmes são enviados ao provedor escolhido.
