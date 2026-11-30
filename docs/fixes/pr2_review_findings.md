# Correção dos achados da revisão do PR #2

## Causa e correções

- **Perfil sem nome bloqueava o monitoramento:** o botão `+ Add` cria uma linha ativa vazia e o Config Editor permitia salvá-la. A tela agora valida o nome de perfis ativos antes de gravar; o serviço também ignora perfis sem nome, inclusive em configurações editadas manualmente. A busca de tela cheia não inclui entradas vazias.
- **Perfis de configurações antigas ficavam inativos:** versões anteriores não tinham a propriedade `Active`. Como o padrão de `bool` era `false`, esses perfis deixavam de ser monitorados após a migração. `Active` agora inicia como `true` quando o campo não está presente; um `false` explícito continua inativando o perfil.
- **Extensões `.EXE` em maiúsculas não encontravam processos:** a remoção da extensão era sensível a maiúsculas e minúsculas. A normalização agora remove apenas o sufixo `.exe` sem diferenciar caixa, preservando nomes de processo com pontos.
- **Documentação do publicador citava `appsettings.jsonc`:** o texto foi alinhado ao arquivo atual, `appsettings.json`.
- **Mensagem de erro citava o arquivo antigo:** ao detectar um caminho de configuração inválido, o Config Editor agora informa `appsettings.json`, que é o arquivo carregado e salvo pela aplicação.
- **Documentação de tela cheia citava a extensão antiga:** a referência ao arquivo salvo foi corrigida de `appsettings.jsonc` para `appsettings.json`.

## Impacto

Perfis incompletos não conseguem travar o loop de monitoramento, perfis legados continuam ativos por padrão, e executáveis selecionados com extensões em caixa mista podem ser encontrados corretamente. A documentação e as mensagens de erro descrevem o nome de arquivo usado pelo editor e pela release.

## Verificação

A solução foi compilada com `dotnet build AutoRefreshHDR.sln -c Release`: 0 erros e 58 avisos (analisadores de plataforma e nulabilidade). Não há projeto de testes automatizados na solução.
