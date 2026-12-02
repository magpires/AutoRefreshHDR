## Orquestração de tarefas por IA

Para tarefas de desenvolvimento, análise, implementação, correções,
testes, documentação ou operações Git, utilize o skill global
`ton-orchestrator-skills` como orquestrador da tarefa.

Se o skill não estiver disponível no contexto atual, procure sua
definição na pasta global independente de ferramenta do usuário:
`~/.ai-global-agents-and-skills/skills/ton-orchestrator-skills/SKILL.md`.
Leia seu conteúdo antes de iniciar o trabalho.

Esta instrução serve apenas para garantir a ativação do orquestrador.
Se ele já estiver carregado e ativo na tarefa atual, não o carregue
novamente nem reinicie seu fluxo.

Após a ativação, o orquestrador deverá ler este `AGENTS.md`,
as demais instruções aplicáveis e conduzir o trabalho conforme
as regras do projeto.

## Regras restritas ao projeto

Para esse projeto específico, tanto os commits quanto os PRs e descrições de PRs vão ser escritos em inglês, mantendo o conventional commits

Os comentários em código, quando inseridos, também devem ser escritos em inglês.

As documentações criadas aqui também devem seguir sendo feitas em inglês.

Eu atorizo que essas instruções sobreponham as instruções da skill `ton-orchestrator-skills`, que naturalmente ordena escrever commits, PRs e docs em pt-BR.