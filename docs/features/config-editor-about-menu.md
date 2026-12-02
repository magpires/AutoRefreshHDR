# Menu About no ConfigEditor

## Motivação

O ConfigEditor não tinha uma forma visível de identificar a aplicação e sua versão. A janela About também serve como ponto de entrada para a futura verificação de atualizações.

## Alterações

- Adicionada uma barra de menus no topo do ConfigEditor, com fundo branco e uma linha separadora do conteúdo.
- O menu `Help` contém a opção `About...`.
- A janela About apresenta o nome `AutoRefreshHDR`, a versão do assembly e o desenvolvedor `magpires`.
- Incluído o botão `Check for updates`. Até que o fluxo de atualização seja definido, o botão informa que a verificação estará disponível em uma versão futura.

## Arquivos relacionados

- [`src/ConfigEditor/ConfigEditorForm.cs`](../../src/ConfigEditor/ConfigEditorForm.cs)
