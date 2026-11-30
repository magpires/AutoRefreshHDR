# Atualização da dependência Newtonsoft.Json

## Causa
A restauração do projeto `AutoRefreshHDR` identificava uma versão transitiva antiga do pacote `Newtonsoft.Json` (`12.0.3`), trazida pelo pacote `LocalStorage`. O NuGet reportava o alerta de alta severidade `NU1903` para essa versão, associado ao advisory `CVE-2024-21907`.

## Alteração
Foi adicionada uma referência explícita a `Newtonsoft.Json` versão `13.0.4` em `src/AutoRefreshHDR/AutoRefreshHDR.csproj`. Essa referência garante que a árvore de dependências use uma versão corrigida, mesmo com a dependência transitiva declarada pelo `LocalStorage`.

## Impacto
A atualização corrige a dependência vulnerável sem alterar o comportamento do AutoRefreshHDR. O advisory informa que versões anteriores a `13.0.1` são afetadas e que `13.0.1` contém a correção; a versão usada pelo projeto é `13.0.4`.

## Verificação
`dotnet build AutoRefreshHDR.sln -c Release` concluiu sem erros e não reportou mais o alerta `NU1903` para `Newtonsoft.Json`.

## Referências
- [GitHub Advisory GHSA-5crp-9r3c-p9vr / CVE-2024-21907](https://github.com/advisories/GHSA-5crp-9r3c-p9vr)
- [Newtonsoft.Json 13.0.4 no NuGet](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4)
