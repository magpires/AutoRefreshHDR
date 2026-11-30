# Correção: inclusão da pasta Utils na publicação

## Causa
O arquivo `Utils/hdr_switch_tray.exe` é incluído pelo SDK como item `None`. A tentativa de configurá-lo como `<Content Update="...">` não alterava metadados de nenhum item existente. Além disso, `ExcludeFromSingleFile=false` fazia o SDK tentar empacotar o executável auxiliar no single-file, gerando o aviso `NETSDK1236` e deixando o arquivo fora da saída.

## Correção
No `src/AutoRefreshHDR/AutoRefreshHDR.csproj`, o item é atualizado como `None` com `CopyToOutputDirectory` e `CopyToPublishDirectory` definidos como `Always`. `ExcludeFromSingleFile=true` mantém o utilitário como arquivo independente e `TargetPath` preserva a estrutura `Utils/hdr_switch_tray.exe`.

## Verificação
Foi executado `dotnet publish` com os mesmos parâmetros do script para `AutoRefreshHDR` e depois `ConfigEditor`, ambos apontando para uma pasta temporária compartilhada. O utilitário permaneceu em `Utils/hdr_switch_tray.exe` após as duas publicações.
