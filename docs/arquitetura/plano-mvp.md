# Plano do Rastro AI (MVP): EXECUTADO (Fases 0 a 14, 17 a 21 e 23 a 29); Fases 15, 16 e 22 esperam o uso real; Fases 30 a 35 executadas (prints e UX da Fase 31 pendentes); plano do banco (Fases 36 a 42) EXECUTADO em 2026-11-06

> Criado em 2026-10-15. Visão e decisões: [`visao.md`](visao.md).
> Execução fase a fase, no mesmo molde da skill `executar-plano-faseado` de outro projeto do dono: **uma fase por vez, portões verdes, commit, e só então a próxima.**

## Portões de toda fase (não negociáveis)

1. **Build do backend:** `dotnet build backend/Rastro.slnx` com 0 erros.
2. **Suíte backend inteira:** `dotnet test backend/Rastro.slnx` com 0 falhas (Testcontainers a partir da Fase 2).
3. **Build do frontend:** `cd frontend && npm run build` sem erros (a partir da Fase 0).
4. **Teste falhou → corrigir até verde.** Teste não é "ajustado" para passar sem entender a causa.
5. **Este plano atualizado no mesmo commit:** fase marcada `[x]`, o que foi feito e os sub-itens descobertos como `[ ]`.
6. **Commit** `tipo(escopo): descrição` em pt-BR, com a linha `Testes: ...` e números reais, sem assinatura de IA. Depois do commit, **push na `main`** (`git push origin main`, nunca `--force`). Remoto: Azure DevOps `meu-portfolio/_git/rastro-ai`.
7. **Release:** só quando o dono pedir. A versão (arquivo `VERSION`) nasce na Fase 0. Tag e pipeline ficam para depois.
8. **Fase marcada "checkpoint":** parar e mostrar o resultado ao dono antes de seguir.
9. **UX:** fase com mudança grande no frontend termina com a skill `levantamento-ux` sobre as telas tocadas (baixo e médio risco entram na fase; alto risco vira `[ ]` e espera aprovação). **No fim do plano, `levantamento-ux` completo.**
10. **IA plugável ([ADR-001](../adr/adr-001-ia-opcional-e-plugavel.md)):** o teste de arquitetura (núcleo sem referência a IA) continua verde em toda fase.

Skills do projeto: `.claude/skills/executar-plano-faseado` e `.claude/skills/levantamento-ux`.

## Decisões do dono (2026-10-15)

| Tema | Decisão |
|---|---|
| Biblioteca de grafo no Angular | **Foblex Flow** (nativo Angular, drag and drop, arestas customizáveis) |
| Layout automático do grafo | **ELK.js** até a Fase 20; desde a Fase 21, desenho próprio (linha do tempo, em `core/graph/timeline-layout.ts`) |
| Acesso a dados | **EF Core + Npgsql**, grafo em coluna `jsonb` (trocado por **EF Core + SQLite** na Fase 14, ADR-002) |
| Leitura do código-alvo | **MSBuildWorkspace** (carrega a solution real, com tipos resolvidos, necessário para o DI) |
| IA | **Opcional e plugável, em dois modos** ([ADR-001](../adr/adr-001-ia-opcional-e-plugavel.md)). O núcleo (extração, grafo, edição, prompt, métricas, C4) funciona **sem IA nenhuma**. (a) **Modo agente:** um agente externo (ex.: o Claude Code, pela assinatura) usa o Rastro por um **servidor MCP** e faz o papel da IA, sem chave de API. (b) **Modo provedor:** o Rastro chama a IA direto, com **Claude, OpenAI ou Gemini** escolhidos numa tela de configuração, no mesmo padrão do `meu-portfolio` (`AiProvider`, `AiSettings`, `IAiTextService` por provedor, chaves cifradas com DataProtection, modelo por provedor, flag geral e orçamento diário de tokens). Os dois modos passam pelo **mesmo validador de prova**. |
| Repositório-alvo da validação | **repositório A** (job de alertas do Telegram). O Rastro só lê, nunca altera. |

---

## Fase 0: Fundação `[x]`

**Entrega:** esqueleto que compila e testa, sem funcionalidade.

**Status: concluída em 2026-10-15.**
- [x] `backend/Rastro.slnx` (.NET 10): `Rastro.Core` (`EdgeConfidence`, `ProposalOrigin`, `RastroSchema`, `RastroVersion`), `Rastro.Extractor` (vazio, sem IA), `Rastro.Cli` (`--version`), `Rastro.Api` (`GET /api/health`), `Rastro.Tests`. `Directory.Build.props` lê a versão do `VERSION` e trata warning como erro.
- [x] **Teste de arquitetura** (ADR-001): verifica `.csproj` e assembly de `Rastro.Core` e `Rastro.Extractor`. Comprovado que falha ao colocar um pacote de IA no núcleo.
- [x] `frontend/`: Angular 20 (`rastro-web`), SCSS, rotas, sem SSR, `ng serve` na **4300** com proxy de `/api` para a API local (5310), script `test:ci` (Chrome headless).
- [x] `docker/docker-compose.yml`: Postgres 16, API e web (nginx com proxy de `/api` pelo `container_name`). Portas livres na máquina, presas ao `127.0.0.1`: **web 7400, api 7410, postgres 5460**. Senha no `docker/.env` (fora do Git), modelo em `.env.example`.
- [x] `VERSION` (`0.1.0`), README com como rodar.
- [x] Os pacotes do Roslyn (`Microsoft.CodeAnalysis.*`, `Microsoft.Build.Locator` só no `Rastro.Cli`) entram na Fase 1, junto com o primeiro uso. O Locator no projeto de biblioteca quebra o build dos consumidores (MSBL001). **Feito:** entraram na Fase 1, com o `MSBuildLocator` só no `Rastro.Cli`.

**Portões:** backend build 0 erros, 8/8 testes; frontend build ok, 2/2 testes; Docker de pé com `/api/health` ok direto e pelo web.

## Fase 1: Extrator v0 (o coração) `[x]`

**Entrega:** `rastro analyze <solution> <Tipo.Metodo>` gera o JSON do fluxo.

**Status: concluída em 2026-10-15.**
- [x] `Rastro.Core/Graph`: `FlowGraph`, `FlowNode`, `FlowEdge`, `SourceLocation`, `NodeKind` (Entry, Method, Decision, Loop, Try, Return, Throw, External, Unresolved, Jump), `UnresolvedReason` (MultipleImplementations, NoImplementation, DynamicDispatch, Delegate, MessageDispatch, Reflection, DepthLimit) e `FlowGraphJson` (camelCase, enums int, nulos omitidos). Schema v1.
- [x] `Rastro.Extractor`: `SolutionLoader` (MSBuildWorkspace, ignora avisos de auditoria do NuGet), `EntryPointResolver`, `DiRegistrationIndex` (`Add*`/`TryAdd*`/`AddKeyed*` genérico e `typeof`), `FlowWalker` e `FlowExtractor`.
- [x] Percurso: chamadas na ordem de execução, inclusive dentro de lambdas; `if/else`, `switch` (case e pattern), `try/catch (when)/finally`, laços, `return` antecipado, `throw`, `break`/`continue` de laço; recursão sem duplicar nó; limite de profundidade.
- [x] Interface/abstrato: implementação única segue; fakes de projetos de teste não competem com a de produção; o DI desempata; sem desempate vira não resolvido com os candidatos.
- [x] Externo só quando é fronteira (chamada a partir de campo, propriedade, parâmetro ou local, fora de LINQ, coleções, texto, log e afins).
- [x] CLI: `rastro analyze <solution|csproj> <Tipo.Metodo> [--out arquivo] [--depth N]`. O `MSBuildLocator` fica só no `Rastro.Cli` (com `Microsoft.Build.Framework` sem assets de runtime).
- [x] Testes EXT-FLOW-001 a 015 sobre a fixture `Fixtures/Alerts` (+ `Alerts.Tests` com um fake), carregada em workspace em memória. Em vez de JSON "golden", asserções explícitas por cenário mais um teste de determinismo (duas extrações geram o mesmo JSON).

**Portões:** backend build 0 erros, 25/25 testes; frontend build ok.

**Checkpoint (avaliado por mim, por decisão do dono de não parar):** job de alertas do repositório A, carregado em ~40 s.
- Primeira rodada: 22 nós, 2 não resolvidos falsos (fakes dos testes do repositório A contando como implementação), `break` sumindo e avisos de auditoria do NuGet como falha. Os três foram corrigidos na própria fase.
- Rodada final: **58 nós, 62 arestas, 0 não resolvidos**. Conferido contra o código: try/catch com `throw`, retorno antecipado, laço com `break` e `continue`, configurações (cache, repositório, descriptografia), envio pelo `NotificationService` até o `HttpClient.PostAsync` e a marcação de enviado no banco.
- [x] Nó externo não tem localização (é compartilhado entre chamadas). A posição da chamada pode ir para a aresta numa fase futura, se fizer falta na tela. Feito na Fase 13.
- [x] `IServiceProvider.GetRequiredService` (service locator) aparece como externo comum. Pode virar destaque nas sugestões de melhoria (Fase 10). **Feito:** virou o achado `ServiceLocator` da Fase 10.

## Fase 2: Persistência e API `[x]`

**Entrega:** levantamentos salvos e consultáveis.

**Status: concluída em 2026-10-15.**
- [x] `Rastro.Core/Surveys/Survey` (status Pending, Running, Completed, Failed; commit, branch, grafo em JSON, contagens) e `Rastro.Infrastructure` (EF Core + Npgsql, snake_case, grafo em `jsonb`, migration `Inicial`, aplicada ao subir).
- [x] Análise em segundo plano: `SurveyQueue` (canal em memória, um por vez) e `SurveyWorker` (ao subir, o que estava rodando vira falha e o pendente volta para a fila; erro de análise vira mensagem para o usuário, erro inesperado vai para o log).
- [x] Endpoints: `POST /api/surveys` (202), `GET /api/surveys`, `GET /api/surveys/{id}` (com o grafo), `GET /api/surveys/{id}/stale`, `GET /api/repositories` e `GET /api/repositories/{nome}/solutions`. Erros 400 com `code` estável (`REPOSITORY_NOT_ALLOWED`, `SOLUTION_PATH_INVALID`, `SOLUTION_NOT_FOUND`, `ENTRY_POINT_REQUIRED`, `DEPTH_OUT_OF_RANGE`).
- [x] Segurança de caminho: só repositórios da configuração, solution relativa e canonicalizada dentro da raiz (sem `..` nem caminho absoluto), só `.sln`/`.slnx`/`.csproj`; a API nunca devolve caminho do disco. Git chamado sem shell e com timeout.
- [x] Logs estruturados sem código-fonte; métricas `rastro_surveys_total{result,reason}` e `rastro_survey_duration_seconds`.
- [x] Docker: a imagem da API passou a ser o SDK (o MSBuild precisa dele); repositórios do host montados só leitura em `/repos`; a análise copia para `/work` e roda o `dotnet restore` lá (cache do NuGet em volume). Local: user-secrets para conexão e repositórios.
- [x] Testes de integração com Postgres real (Testcontainers) e repositório git temporário: API-SRV-001 a 010 e API-REP-001 a 003.

**Portões:** backend build 0 erros, 46/46 testes; frontend build ok. Docker: levantamento real do job de alertas do repositório A dentro do container, 58 nós e 0 não resolvidos, igual à análise local.

## Fase 3: Visualização só de leitura `[x]`

**Entrega:** ver o fluxo no navegador.

**Status: concluída em 2026-10-15.**
- [x] Design system próprio (`docs/frontend/design-system.md`): papel frio, tinta ardósia, âmbar só para a trilha; claro e escuro; Instrument Sans + JetBrains Mono empacotadas no build.
- [x] Lista de levantamentos com polling e formulário (repositório, solution sugerida pela API, ponto de entrada, profundidade) com validação por campo.
- [x] Tela do fluxo: grafo com Foblex Flow + ELK (esquerda para a direita), cores e traços por confiança, não resolvidos em destaque e botão para percorrê-los, minimapa, zoom, legenda.
- [x] **Trilha:** ao escolher um nó, o caminho da entrada até ele acende em âmbar e o resto apaga.
- [x] Painel do nó: tipo, símbolo, `arquivo:linha` com copiar, condição, motivo do não resolvido, ligações (vem de / segue para com confiança e origem), caminho desde a entrada e o trecho do código com a linha destacada.
- [x] Backend: `GET /api/surveys/{id}/source` (trecho do código, só `.cs` dentro do repositório) com testes API-SRC-001 a 003.
- [x] Aviso de "o código mudou" com "Levantar de novo".
- [x] Levantamento de UX feito (`docs/frontend/plano-ux-2026-10-15.md`): 7 achados da revisão visual e 14 do agente aplicados.
- [x] UX-07 ELK em Web Worker, UX-08 não resolvidos no minimapa e UX-16 indicador da IA: **feitos** (UX-16 na Fase 5; UX-07 e UX-08 no plano de UX de 2026-10-16).
- [x] UX-02 andar entre os passos com as setas: feito na Fase 13.
- [x] **Aguardando aprovação do dono (alto risco):** UX-18 copy, UX-19 reordenar o painel, UX-20 legenda recolhível. **Feito:** aprovados e executados em 2026-10-16 (UX-18 como texto real do painel, UX-19 pelo UX-34, UX-20 pelo UX-66).
- [x] Prints em `docs/telas/fase-03/`.

**Portões:** backend build 0 erros, 53/53 testes; frontend build sem avisos, 14/14 testes; verificado no Chrome com o fluxo real do repositório A (claro e escuro).

**Checkpoint go/no-go (avaliado por mim, por decisão do dono de não parar):** **go**. O fluxo do job de alertas aparece completo e legível, a trilha responde à pergunta "como chego aqui?" e o painel liga cada nó ao código. Nenhum bloqueio para seguir com a IA.

## Fase 4: Modo agente: servidor MCP `[x]`

**Entrega:** um agente (Claude Code, por exemplo) usa o Rastro para analisar um código e completar os buracos, sem chave de API.

**Status: concluída em 2026-10-15.**
- [x] Serviços compartilhados movidos da API para `Rastro.Infrastructure` (catálogo, git, processo, analisador) com registro único `AddRastroCore`, usado pela API e pelo MCP.
- [x] `ISolutionSource` com cache de 10 min (uma carga por vez); análise nova sempre lê o código atual.
- [x] Núcleo sem IA: `GraphEditor` (ramo inferido, decisão do usuário com poda do que fica inalcançável, regra do nó), `NodeRule` com origem, `SurveyProposal` (histórico de propostas aceitas, recusadas, confirmadas e descartadas; migrations `Propostas` e `PropostaQuando`).
- [x] `ProofValidator` (Roslyn): aceita só método com corpo na solution cujo `arquivo:linha` cai dentro da declaração; busca de métodos para o agente montar a prova.
- [x] `ProposalService`: porta única para propostas (agente agora, provedor na Fase 5). Recusa nó que não é buraco, levantamento desatualizado (commit mudou) e destino repetido. A prova aceita acrescenta o rastro a partir do destino.
- [x] `Rastro.Mcp` (stdio, SDK oficial 2.2): `list_repositories`, `analyze_flow`, `list_surveys`, `get_flow` (sumário com apelidos n1, n2...), `list_unresolved`, `get_node_code`, `search_methods`, `propose_edge` e `describe_node`, com instruções de uso para o agente. **Sem ferramenta de confirmar:** decisão é do usuário.
- [x] **Adiantado da Fase 6, a pedido do dono:** `describe_node`, para o agente escrever a regra do nó; o painel mostra a regra com a origem.
- [x] **Ajuste descoberto com dado real:** um buraco aceita vários destinos (despacho por tipo de evento no billing do repositório A), cada um com "quando" no rótulo da aresta.
- [x] API `POST /api/surveys/{id}/edges/decision` e tela com Confirmar/Descartar nas arestas inferidas, origem da proposta e buraco "aguardando você".
- [x] **Pedido do dono:** botão para esconder ou mostrar as chamadas do .NET (`System.*`/`Microsoft.*`), escondidas por padrão. Painel mais largo (460 px).
- [x] Zoom inicial calculado pelo layout (o `getScale()` logo após o `fitToScreen` devolvia o valor antigo).
- [x] Testes: CORE-GE-001 a 005, EXT-PROOF-001 a 006, MCP-TOOL-001 a 008, API-DEC-001 a 003 (Testcontainers + fixture). Front: visibilidade das chamadas do .NET.
- [x] Verificado de ponta a ponta com o servidor MCP real por stdio: regras escritas no job de alertas, buraco por reflection no `EventDispatcher` completado com os 11 handlers (uma prova errada recusada de propósito), confirmação feita na tela.
- [x] Abrir em modo legível centraliza a entrada no meio da tela; melhor seria a entrada à esquerda (o canvas do Foblex não tem "pan" direto). Feito na Fase 13.
- [x] UX-08 marcar não resolvidos no minimapa e UX-07 ELK em Web Worker continuam pendentes (grafo de 281 nós já desenha, mas trava a tela por um instante). **Feito:** ELK em Web Worker e não resolvidos (e trilha) no minimapa, Fase C do plano de UX de 2026-10-16.

**Portões:** backend build 0 erros, 80/80 testes; frontend build sem avisos, 16/16 testes. Prints em `docs/telas/fase-04/`.

## Fase 5: Modo provedor: IA configurável `[x]`

**Entrega:** o Rastro completa os buracos sozinho, com o provedor escolhido.

**Status: concluída em 2026-10-15.**
- [x] Projeto `Rastro.Ai` isolado (ADR-001): `AiDbContext` próprio no mesmo Postgres (tabela de histórico `__ai_migrations_history`, migration `IaInicial`), registrado só pela API. Teste de arquitetura novo: nem `Rastro.Infrastructure` nem `Rastro.Mcp` dependem dele.
- [x] Padrão do `meu-portfolio`: `AiProvider` (Claude, OpenAI, Gemini), `AiSettings` (linha única com flag geral, provedor, chave cifrada e modelo por provedor, orçamento diário e uma flag por uso) e `IAiTextService` com uma implementação por provedor (HTTP direto).
- [x] Claude no formato atual da API: saída estruturada por `output_config.format` (o `tool_choice` forçado dá 400 nos modelos atuais), `fallbacks: "default"` com o beta `server-side-fallback-2026-07-01` nos modelos que aceitam, `refusal` e `max_tokens` tratados antes de ler o conteúdo, cache no bloco de sistema. Modelo padrão `claude-opus-5-5`, editável.
- [x] OpenAI com `json_schema` estrito; Gemini com `responseJsonSchema` e a chave no cabeçalho (nunca na URL).
- [x] Chaves cifradas com DataProtection, com as chaves de cifra no banco (sobrevivem ao Docker). A chave nunca volta pela API nem vai para log; o log leva só tokens e um hash curto do pedido. Métricas `rastro_ai_calls_total` e `rastro_ai_tokens_total` (provedor, uso, resultado).
- [x] `AiGateway`: confere flag geral, flag do uso, chave e orçamento antes de gastar; registra o uso do dia.
- [x] `HoleFiller`: a IA vê só o buraco, o código em volta como dado delimitado (com ordem para ignorar instruções dentro dele) e candidatos achados pelo compilador (nome chamado, tipos do motivo, nomes entre aspas no código). Cada resposta passa pelo `ProposalService` e pelo validador de prova, como no modo agente.
- [x] API: `GET/PUT /api/settings/ai`, `GET /api/ai/status`, `POST /api/surveys/{id}/ai/fill-hole` (409 desligada/sem chave/uso desligado, 429 orçamento, 502 falha do provedor).
- [x] Tela **Configurações** (feature flags): modo agente com o comando do MCP para copiar, modo provedor com os três provedores, usos e orçamento com o gasto de hoje. Barra superior com o estado da IA (UX-16). Botão "Propor destinos com IA" no buraco só com IA ligada, configurada e uso habilitado.
- [x] Testes: AI-HTTP-001 a 005 (pedido e resposta de cada provedor, sem rede), AI-API-001 a 006 (chave nunca sai e fica cifrada, bloqueios, alucinação recusada, orçamento, falha do provedor), arquitetura; front: regra do "sem botão morto".
- [ ] **Não verificado contra as APIs reais:** sem chave de API nesta máquina. Os testes cobrem o formato de pedido e resposta; o primeiro uso real (principalmente o `responseJsonSchema` do Gemini) precisa ser conferido com uma chave. Foi para a Fase 13.

**Portões:** backend build 0 erros, 97/97 testes; frontend build sem avisos, 17/17 testes. Prints em `docs/telas/fase-05/`.

## Fase 6: Regras em linguagem humana `[x]`

**Status: concluída em 2026-10-16.**
- [x] Modo agente adiantado na Fase 4 (`describe_node`, regra com origem no painel).
- [x] Modo provedor: `RuleWriter` escreve a regra de métodos, decisões, laços e tratamentos de erro em lotes de até 12 nós (até 36 por pedido), com o código como dado delimitado e um identificador por nó (r1, r2...). Regra para nó não pedido é ignorada.
- [x] Cache pelo hash do trecho de código (`ai_rule_cache`, migration `CacheDeRegras`): mesmo código reaproveita a regra sem chamar a IA.
- [x] **Bug achado pelos testes e corrigido:** com o uso desligado, o cache ainda aplicava regras. Agora o portão (`AiGateway.EnsureAllowedAsync`) é conferido antes de cache ou chamada, nos dois usos (regras e buracos).
- [x] API `POST /api/surveys/{id}/ai/describe` (nós escolhidos ou todos os que faltam; sobrescrever opcional).
- [x] Tela: "Escrever regra com IA"/"Reescrever com IA" no nó e "Escrever as regras que faltam com IA" na visão geral (só com IA ligada, configurada e uso habilitado). **Linha do tempo "Regras do fluxo"** na ordem de execução.
- [x] **Pedidos do dono no meio da fase:** arrastar o canvas não desmarca mais o nó (só o clique sem arraste no fundo, o Esc ou o Fechar limpam); seletor de paletas na barra (Papel, Carta náutica, Planta técnica, cada uma em claro e escuro).
- [x] Testes: AI-RULE-001 a 004; front: ordem da linha do tempo.
- [ ] Dono escolher a paleta definitiva (as nove propostas ficam no seletor até lá). Foi para a Fase 13.

**Portões:** backend build 0 erros, 101/101 testes; frontend build sem avisos (orçamento de CSS por componente subiu para 6 kB, decisão registrada no design system), 18/18 testes. Prints em `docs/telas/fase-06/`.

## Fase 7: Edição visual `[x]`

**Status: concluída em 2026-10-16.**
- [x] Núcleo: `ChangeKind` (novo, sai, muda) e `Intent` em nós e arestas, só no rascunho; `DraftValidator` confere o rascunho contra o extraído (passo do código nunca some nem muda de nome: só é marcado; passo novo com id `new:`, nome e intenção; ligação do código só marcada; ligação nova só entre passos que existem).
- [x] `SurveyDraft` (um por levantamento, `jsonb`, migration `Rascunhos`) e API `GET/PUT/DELETE /api/surveys/{id}/draft` (400 `DRAFT_INVALID` com a lista de erros).
- [x] Front: edição como funções puras (`draft-editor.ts`: novo passo, ligar, remover ligação, mover/religar, remover e restaurar passo, intenção) com desfazer e refazer por pilha (Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y).
- [x] Modo "Editar fluxo": portas visíveis; **ligar arrastando** de uma porta a outra (Foblex `fCreateConnection`); **mover arrastando a ponta** da ligação (`fReassignConnection`); barra com novo passo, desfazer, refazer, contagem de mudanças, salvar, descartar e sair (sair salva o pendente).
- [x] Painel no modo edição: intenção do passo ("o que deve mudar" ou "o que deve fazer"), remover ou restaurar passo, "Seguir para outro passo" (alternativa de teclado ao arraste) e "Remover ligação" em cada ligação.
- [x] Visual: selos "Passo novo", "Muda" e "Sai do fluxo"; passo novo tracejado; passo que sai riscado e apagado; ligação nova tracejada em tinta; ligação que sai apagada. Re-layout sem piscar nem pular a visão.
- [x] Testes: CORE-DRAFT-001 a 004, API-DRAFT-001 a 003; front: operações do rascunho (6 cenários).
- [x] Verificado no Chrome: criar passo, ligar arrastando, remover passo, desfazer/refazer com teclas reais e salvar rascunho validado pelo servidor.
- [x] Rótulo do passo com selo de mudança fica curto demais (o dono do método some); ajustar no levantamento de UX do fim. **Feito:** marcas foram para o canto do nó (UX-53). O corte que sobra, com nome de método longo, vai para a Fase 13.

**Portões:** backend build 0 erros, 108/108 testes; frontend build sem avisos, 24/24 testes. Prints em `docs/telas/fase-07/`.

## Fase 8: Geração do prompt `[x]`

**Status: concluída em 2026-10-16.**
- [x] `DraftDiff` (núcleo, sem IA): passos novos (com quem chama e o que vem depois), modificados, que saem, **movidos** (ligação do código que sai + ligação nova que chega ao mesmo passo), ligações soltas novas e removidas, na ordem do fluxo.
- [x] `ChangePromptBuilder` (núcleo, determinístico): contexto (repositório, solution, commit), o que mudar com âncoras `arquivo:linha` e símbolo, regra atual quando houver, o que não mexer (vizinhos das mudanças), critérios de aceite que o Rastro confere depois (ligações que devem existir e que não devem) e o pedido de validação.
- [x] API `GET /api/surveys/{id}/prompt` e tela: "Gerar prompt" na barra de edição (salva o pendente antes) com janela, copiar e regerar (Esc fecha).
- [x] **Ideia do dono, memória de fluxo:** ferramentas MCP `impact_of` (caminhos da entrada até o passo e o que roda depois) e `get_change_prompt` (o mesmo prompt da tela, como especificação para o agente).
- [x] Contagem de mudanças na barra alinhada ao critério do prompt (passo novo e a ligação dele contam uma; passo movido conta uma).
- [x] Testes: CORE-PROMPT-001 a 004, API-PROMPT-001 e 002, MCP-TOOL-009 e 010; front: contagem.
- [x] Verificado no Chrome com o rascunho real do job de alertas (decisão do chat que muda + passo de auditoria novo).

**Portões:** backend build 0 erros, 116/116 testes; frontend build sem avisos, 25/25 testes. Prints em `docs/telas/fase-08/`.

## Fase 9: Validação pós-alteração e documentação `[x]`

- [x] Validação da mudança (`ChangeValidationService`, comum à API e ao MCP): levanta o fluxo de novo no código atual (vira um levantamento comum, com as regras do original levadas para os passos que continuam), compara com o rascunho e procura mudanças fora do pedido. Sem IA: determinística.
- [x] Critérios conferidos: chamada nova presente (casada pelo id do símbolo ou pelo nome `Tipo.Metodo`), chamada removida ausente, passo alterado ainda no fluxo (a regra nova fica para o usuário conferir).
- [x] Build e testes do repositório por comandos configuráveis (`Rastro:Repositories:N:BuildCommand` e `TestCommand`, sem shell, com tempo limite). Sem comando, aparece "não configurado" e não conta como aprovado. Build quebrado pula os testes.
- [x] **Nota objetiva** (`ChangeValidator.Judge`): percentual de critérios cumpridos; aprovada (tudo cumprido, nada fora do pedido, build e testes sem falha), parcial ou reprovada (build ou testes falharam, ou nenhum critério). Variação dos pontos de decisão (if, laço, try) antes e depois.
- [x] Fila e worker próprios (`ValidationQueue`, `ValidationWorker`), métrica `rastro_validations_total` por veredito, recuperação do que estava rodando ao reiniciar.
- [x] Aprovação do usuário gera a documentação do fluxo em Markdown (`FlowDocumentBuilder`): regras na ordem do fluxo, diagrama Mermaid sem as chamadas do .NET e histórico da mudança com o resultado da validação. Validação reprovada não é aprovada.
- [x] API: `POST /api/surveys/{id}/validations`, `GET /api/surveys/{id}/validations`, `GET /api/validations/{id}`, `POST /api/validations/{id}/approve`, `GET /api/validations/{id}/document`.
- [x] Ferramenta MCP `check_change`: o agente pede a validação depois de alterar e recebe a nota em texto. Aprovar continua sendo do usuário.
- [x] Tela: "Validar mudança" na barra de edição, botão com o resultado da última validação na barra do levantamento, diálogo com nota, critérios, fora do pedido, build e testes (saída do que falhou), aprovar, baixar a documentação e abrir o fluxo novo.
- [x] **Ver somente este fluxo (pedido do dono, 2026-10-16):** botão direito num passo (ou tecla de menu, Shift+F10) abre o menu de contexto; "Ver somente este fluxo" recorta o grafo nos caminhos da entrada até o passo e no que roda depois dele (`focusOn`), sem as ligações laterais. Faixa "Mostrando só o fluxo de X" com "Mostrar tudo", Esc volta. O recorte é enquadrado de novo e centrado no passo.
- [x] Verificado no Docker com o rascunho real do job de alertas do repositório A: build real da solution do repositório A passou (cerca de 3 minutos com restore), validação parcial com nota 50 (o passo de auditoria ainda não existe no código, a decisão do chat continua no fluxo), documentação gerada com as 5 regras escritas pelo agente.
- [x] Feito na Fase 13: o passo novo casado pelo nome confere a assinatura, e os testes do repositório A rodam pelo executor no Windows (`Rastro.Runner`), com Testcontainers.

**Portões:** backend build 0 erros, 129/129 testes; frontend build sem avisos, 31/31 testes. Prints em `docs/telas/fase-09/`.

## Fase 10: Sugestões de melhoria `[x]`

- [x] Métricas do Roslyn por método do fluxo (`QualityInspector`, no extrator, sem IA): complexidade ciclomática, linhas, maior aninhamento e dependências injetadas (só interfaces e serviços contam; construtor de entidade e de record fica de fora). Limiares em `QualityThresholds` (núcleo), iguais para tela, MCP e prompt.
- [x] Heurísticas de código limpo: `catch` vazio (crítico) e `catch` sem log, sem relançar e sem usar a exceção (traduzir a exceção num erro de retorno não conta); service locator (`GetService`/`GetRequiredService` fora da raiz de composição; em job e serviço em segundo plano vira informativo).
- [x] **Regras de DDD (pedido do dono, "trazer à luz as bizarrices"):** entidade alterada fora do domínio (atribuição ou ++ numa propriedade de entidade a partir de controller, job ou serviço de aplicação); gravação da entidade pelo repositório ou `DbSet` fora do domínio (o próprio repositório não conta); setter público nas propriedades da própria entidade (as da classe base de auditoria ficam de fora). "Domínio" é o namespace com o segmento Domain ou Dominio; "entidade" é a classe com Id que mora no domínio ou herda de `*Entity`, `*Document` ou `*Aggregate*`.
- [x] Cada achado ancorado no nó do fluxo (o caminho da entrada até ele é a prova) e na linha exata quando há.
- [x] **Validado no repositório B** (`ApprovalAppService.RegisterDecisionAsync`, 483 nós): 19 achados. Gravação de convite pelo repositório direto da camada de aplicação, `catch (Exception)` que devolve um valor alternativo sem log no `AuditoriaColetor`, service locator no `FeatureFlagProvider`, métodos longos e complexos. O primeiro corte deu 40 achados com ruído (repositório apontado como violador, setter de auditoria da base, construtor de entidade como dependência, catch que traduz a exceção); as regras foram corrigidas com o código real.
- [x] Prompt de refatoração por achado (`RefactorPromptBuilder`, determinístico): problema, local, métricas, caminho do fluxo, o que fazer, o que não mexer e critérios que o Rastro confere. API `GET /api/surveys/{id}/findings/{index}/prompt`; MCP `list_findings` e `get_refactor_prompt`.
- [x] Tela: lista "Melhorias e dívida técnica" na visão geral (DDD primeiro, depois código limpo e métricas), métricas e achados no painel do passo, marca com a contagem e a pior severidade no nó, prompt de refatoração no mesmo diálogo do prompt da mudança.
- [x] **Arrastar os passos (pedido do dono, 2026-10-16):** cada passo pode ser arrastado no fluxo completo e no recorte do "ver somente este fluxo"; as ligações acompanham o passo. A posição fica guardada no navegador por levantamento e por recorte, e "Reorganizar" volta à organização automática.
- [x] Levantamento de UX desta fase: fica junto do levantamento completo no fim do plano (a Fase 11 também mexe na tela).
- [x] A IA sugerir o refactor em cima das métricas (uso "Sugestões" do modo provedor): fica para depois; hoje o prompt determinístico já vai para o agente. Foi para a Fase 13. Feito na Fase 13.
- [x] Regra cruzada entre fluxos ("este fluxo grava a entidade sem a validação que os outros fluxos dela usam"): precisa de mais de um levantamento por entidade; fica para depois. Foi para a Fase 13. Feito na Fase 13.

**Portões:** backend build 0 erros, 137/137 testes; frontend build sem avisos, 34/34 testes. Prints em `docs/telas/fase-10/`.

## Fase 11: Exportação C4 (Structurizr) `[x]`

- [x] Gerador no núcleo, sem IA (`C4WorkspaceBuilder`): Structurizr DSL (`workspace.dsl`) a partir do grafo do fluxo, determinístico.
  - **C4 (código):** visão dinâmica do container da entrada com a ordem numerada das chamadas do fluxo.
  - **C3 (componentes):** os tipos do fluxo, por projeto, com quem chama quem (os nós de estrutura são atravessados).
  - **C2 (containers):** os projetos do fluxo (o extrator agora grava o assembly de cada método) e o banco, quando o fluxo chama EF Core, Npgsql, Dapper ou passa por DbContext ou repositório.
  - **C1 (contexto):** sistemas externos detectados pelas chamadas (HTTP e SDK de terceiro; chamadas do próprio .NET ficam de fora) e as pessoas que o usuário cadastra na tela.
- [x] Pessoas do C1 salvas junto com o levantamento (`SurveyArchitecture`, tabela própria): nome obrigatório e sem repetir, até 10.
- [x] API `GET /api/surveys/{id}/c4`, `PUT /api/surveys/{id}/c4/people`, `GET /api/surveys/{id}/c4/workspace.dsl`; MCP `get_c4`; CLI `rastro c4 fluxo.json`.
- [x] Tela: botão "Diagramas C4" no levantamento, com as pessoas, a prévia do DSL, copiar, baixar e o comando para abrir no Structurizr local.
- [x] Teste golden do DSL da fixture Alerts. O DSL passou no `validate` do Structurizr oficial (`structurizr/structurizr`), e o validador reprova um DSL quebrado de propósito.
- [x] Verificado no repositório B real (`ApprovalAppService.RegisterDecisionAsync`): DSL válido e renderizado no Structurizr local (C1 com Cliente e Vendedor, C2 com 17 projetos, banco e serviço HTTP externo, C4 dinâmico com 10 passos numerados).
- [x] C2 a partir do `docker-compose` (o que roda separado de verdade): hoje cada projeto vira um container, e num monólito modular o C2 fica cheio. Fica para depois. Foi para a Fase 13. Feito na Fase 13.
- [x] A IA sugerir as pessoas e os papéis do C1 (marcado como inferido): fica para depois. Foi para a Fase 13. Feito na Fase 13.

**Portões:** backend build 0 erros, 143/143 testes; frontend build sem avisos, 36/36 testes. Prints em `docs/telas/fase-11/`.

---

## Fase 12: Leitura e navegação do grafo `[x]`

**Status: concluída em 2026-10-16** (o dono pediu todos os itens, mais o ícone da aba e o layout vertical).

**Levantamento de UX da fase:** [`plano-ux-2026-10-16-fase12.md`](../frontend/plano-ux-2026-10-16-fase12.md), 40 achados. Corrigido junto o defeito dos menus suspensos que não recebiam clique do mouse (desde a Fase D). Fases E (baixo risco), F (médio) e G (alto, aprovada pelo dono) executadas.
- [x] Fase G do levantamento de UX da Fase 12.

Nasceu do "Ver somente este fluxo" (Fase 9): o menu do botão direito vira o lugar das ações sobre um passo. Sugestões, em ordem de valor:

- [x] **Buscar no grafo (Ctrl+F):** digita parte do nome, os passos que batem acendem e Enter pula de um para o outro. Em fluxo de 280 nós é o que mais falta.
  Feito: `core/graph/search.ts` (sem acento, todos os termos, nome e símbolo); Ctrl+F ou o botão ⌕ abre a faixa de busca; contorno nos passos que batem e mais forte no atual; "N de M", Enter e Shift+Enter dão a volta; os achados aparecem no minimapa. Verificado no repositório B: "convite" acha 15 passos.
- [x] **Recolher e expandir a partir de um passo:** esconde tudo o que roda depois dele num nó só ("+34 passos"), para ler o fluxo por camadas.
  Feito: `core/graph/collapse.ts` some só o que se alcança passando pelo passo (o que também vem por outro caminho fica); recolher dentro de recolhido some junto; menu do botão direito "Recolher/Expandir o que vem depois", clicar ou Enter no "+N passos" expande, faixa "Expandir tudo", centraliza no passo depois do novo layout; a edição não liga nada ao nó recolhido. Corrigido junto: focar um passo fora da tela rolava o contêiner do grafo (`overflow: hidden`) e descolava a imagem do Foblex; agora o foco não rola e o contêiner volta a zero. Verificado no repositório B: 123 passos atrás do `SaveChangesAsync`.
- [x] **Caminho entre dois passos:** escolhe A e depois B, o grafo destaca só os caminhos de A até B (útil para "como esse job chega no Telegram").
  Feito: `core/graph/between.ts` (passos alcançados a partir de A que também alcançam B, mais o caminho mais curto para o painel); menu "Caminhos a partir daqui", o próximo clique (ou "Caminhos de A até aqui" no menu) escolhe B; faixa com a contagem ou "não é alcançado"; Esc limpa; o painel diz "Caminho a partir de A". Verificado no job de alertas.
- [x] **Comparar antes e depois:** abre o levantamento novo da validação com o original por cima, passos e ligações novas em uma cor e as que sumiram em outra.
  Feito: `core/graph/compare.ts` junta os dois levantamentos pelo id do passo (vem do símbolo); a página aceita `?comparar=<id>` e desenha o antigo por cima: novo em azul, o que saiu em vermelho tracejado e riscado, com a contagem pelo que está na tela. Portas: "Comparar com o original" no diálogo da validação e "Comparar com…", que lista os outros levantamentos prontos do mesmo método. Verificado no job de alertas: profundidade 15 contra 3 dá 9 passos novos e 1 que saiu (o limite de profundidade).
- [x] **Abrir no editor:** do menu, abre o arquivo na linha no VS Code (`vscode://file/...`) ou copia `arquivo:linha` e o nome do método.
  Feito: a pasta de cada repositório nesta máquina é informada em Configurações e fica só no navegador (`core/editor-links.ts`), porque a API nunca manda caminho de disco (no Docker nem conhece o do Windows). Com ela, "Abrir no VS Code" no painel e no menu monta `vscode://file/<pasta>/<arquivo>:<linha>` (caminho que sobe de pasta é recusado) e abre pelo navegador, sem `[href]` nem bypass do sanitizador; "Copiar arquivo:linha e método" no menu. Sem a pasta, o painel diz onde configurar.
- [x] **Exportar o recorte:** baixa o que está na tela (inteiro ou recortado) como imagem e como Mermaid, para colar em documento ou PR.
  Feito: `core/graph/export.ts` gera o Mermaid (direção da tela, forma por tipo, inferida tracejada, confirmada grossa, texto escapado) e o SVG com as posições atuais (inclusive arrastadas) e as cores da paleta; o PNG sai do SVG em até 2x, reduzido se o grafo passar do limite de canvas do navegador. Menu "Exportar": PNG, SVG, copiar Mermaid (em bloco ```mermaid) e baixar .mmd; o nome do arquivo marca "-recorte" quando há foco.
- [x] **Anotação do usuário no passo:** uma nota curta sua num nó ("cuidado: chamado também pelo webhook"), que aparece no painel e na documentação.
  Feito: entidade `NodeNote` (repositório + passo, até 500 caracteres, índice único) e migration `AnotacoesDosPassos`; `GET/PUT api/surveys/{id}/notes` (texto vazio apaga; passo fora do fluxo ou texto longo dá `NOTE_INVALID`); como o id do passo vem do símbolo, a nota reaparece no levantamento seguinte e em outro fluxo que passe pelo mesmo método. Painel com "Anotar este passo", marca ✎ no nó e seção "Anotações" na documentação gerada na aprovação da validação. Cenários API-NOTE-001 a 003 e CORE-VAL-009.
- [x] **Ícone da aba com o logo do Rastro** (pedido do dono em 2026-10-16): `favicon.svg` com a mesma trilha tracejada do logo da barra, mais `favicon.ico` (16, 32 e 48 px) e `apple-touch-icon.png` gerados do mesmo desenho.
- [x] **Layout vertical, além do horizontal** (pedido do dono em 2026-10-16): escolher a direção do grafo (da esquerda para a direita ou de cima para baixo), lembrada no navegador.
  Feito: `LayoutDirection` em `core/graph/layout.ts` (ELK `RIGHT` ou `DOWN`); botão ⇊/⇉ na barra do canvas, escolha guardada no navegador; portas em cima e embaixo do nó na vertical; o arranjo feito à mão é guardado separado por direção. Verificado no job de alertas do repositório A.

## Fase 13: o que ficou para depois `[ ]` (em execução desde 2026-10-16, a pedido do dono)

Juntada em 2026-10-16 a partir das pendências das fases anteriores, para nenhuma ficar esquecida no meio do plano. Cada item diz de qual fase veio e se depende do dono. Os itens de IA, regra cruzada e C2 seguem a regra que já existe (a IA só propõe, o usuário confirma) e a heurística mais conservadora, calibrada no repositório A e no repositório B.

**Depende do dono (não dá para fazer sozinho):**
- [ ] **Modo provedor com chave real** (Fase 5): a configuração já existe (tela de Configurações, chave cifrada). Falta só o dono colar uma chave e usar uma vez ("Escrever regra com IA"); a IA não digita chave de API.
- [ ] **Paleta definitiva** (Fase 6): o dono ainda pesquisa e aceita proposta. Feita a **proposta de 3 paletas de aplicação web** (sem verde), Grafite, Cobalto e Vinho, no seletor e com prints em `docs/telas/fase-13/`; depois, a pedido do dono, mais três a partir de referências de aplicações web (Monocromo e azul, Rosa e carvão, Ártico), sem tirar as anteriores; a escolha segue com o dono.
  Proposta feita na Fase 13 (a escolha segue com o dono): três paletas a mais no seletor, com par claro e escuro, sem verde e com contraste conferido (texto secundário de 6,3:1 para cima, linhas de 3,4:1 para cima):
  - **Grafite e índigo:** neutra, de ferramenta de desenvolvimento; trilha índigo, inferida magenta, confirmada azul.
  - **Cobalto e laranja:** papel frio azulado e tinta marinho; trilha laranja, que salta sobre o azul.
  - **Vinho e pedra:** neutro quente; trilha vinho. Ponto fraco: a trilha fica perto do vermelho dos achados críticos.
  Prints em `docs/telas/fase-13/05` a `07`.

**Leitura do grafo (frontend):**
- [x] **Nome do tipo cortado no nó** (Fase 7 e plano de UX): com nome de método longo, o dono vira "A…" porque o nó tem largura fixa (252px). Proposta: largura do nó calculada pelo texto, com teto, antes de passar ao ELK.
  Feito: `nodeSize` calcula a largura pelo nome (7,8px por caractere em mono 13px, mais 52px de padding e glifo), com o mínimo do tipo e teto de 440px; junto, corrigido o padding de 24px que o Foblex impunha ao nó. No repositório B, nomes cortados caíram de 150 para 20 (os 20 passam do teto, de propósito).
- [x] **UX-02, andar entre os passos com as setas** (plano de UX de 2026-10-15): setas levam ao passo seguinte ou anterior pelas ligações, sem o mouse (Alt+setas continua movendo).
  Feito: `core/graph/keyboard.ts` (para a frente pela 1ª ligação, para trás pelo caminho, para os lados entre os irmãos, na ordem de execução); na vertical as direções giram; roving tabindex (uma parada de Tab no grafo, o passo escolhido ou a entrada); o painel acompanha. Verificado com teclas reais no job de alertas.
- [x] **Abrir com a entrada à esquerda** (Fase 3): no modo legível a entrada abre no meio da tela; o certo é no canto onde a leitura começa.
  Feito: grafo grande abre na escala legível com a entrada a 80px da borda esquerda, na altura do meio (na vertical, a 80px do topo e centralizada); o recorte "ver somente" segue centralizado no passo escolhido. Verificado no repositório B nas duas direções.
- [x] **Nó externo com a posição da chamada** (Fase 1): o nó externo é compartilhado entre chamadas e não tem arquivo e linha; a posição pode ir para a ligação e aparecer no painel.
  Feito: `FlowEdge.Location` (opcional, schema compatível) com o arquivo e a linha da chamada, preenchido pelo extrator na ligação que chega ao nó externo; no painel do externo, o bloco do arquivo diz "Chamado em" (com abrir no VS Code, copiar e o trecho do código) e cada ligação que chega mostra onde acontece. Levantamentos antigos não têm a posição; "Levantar de novo" traz. Cenário EXT-FLOW-016.

**Validação da mudança:**
- [x] **Passo novo conferido pela assinatura** (Fase 9): hoje o passo novo do rascunho casa com o levantado só pelo nome.
  Feito: `StepSignature` casa "Tipo.Metodo" pelo nome e "Tipo.Metodo(string, int)" também pelos parâmetros do símbolo (último segmento do tipo, alias como string = String, genéricos e nome de parâmetro ignorado); com mais de um candidato, vence o chamado pelo passo de origem. A tela de novo passo explica como escrever os tipos. Cenários CORE-VAL-010 a 012.
- [x] **Testes do repositório A na validação** (Fase 9): o comando de testes precisa de Docker (Testcontainers) e o container da API não cria containers. **Decisão do dono (2026-10-16): executor no Windows (`rastro-runner`).** A API no container pede, o executor fora do Docker roda só os `BuildCommand` e `TestCommand` da configuração, sem shell, com timeout, escutando em `127.0.0.1` com chave compartilhada. Recusados: montar o socket do Docker e Docker dentro do Docker (dão ao container poder de administrador da máquina).
  Feito: projeto `Rastro.Runner` (só `127.0.0.1:7420`, chave de 24+ caracteres comparada em tempo constante, um comando por vez, sem shell, com timeout); o pedido diz só o repositório e se é build ou teste, e a linha de comando, a pasta e as variáveis de ambiente (`Environment`, ex.: `TestContainers=true` do repositório A) ficam na configuração do executor (user-secrets). A API usa o executor quando `Rastro:Runner:Url` está preenchido (no Docker, `RUNNER_URL=http://host.docker.internal:7420` e `RUNNER_KEY` no `docker/.env`); sem ele, roda local como antes; executor fora do ar vira resultado "Suba o executor e valide de novo". Verificado: de dentro do container, build do repositório A com código 0; pelo executor, a suíte inteira do repositório A com o Postgres do Testcontainers (1862 aprovados, 0 falhas, 1 ignorado, 3 min 44 s). Para usar: `dotnet run --project backend/src/Rastro.Runner` antes de validar. Cenários RUNNER-001 a 007.

**Qualidade e arquitetura:**
- [x] **IA sugere o refactor sobre as métricas** (Fase 10): uso "Sugestões" do modo provedor; hoje vai o prompt determinístico para o agente.
  Feito: `RefactorAdvisor` (uso "Sugestões"): código do método como dado delimitado, resposta em formato fixo (resumo e até 6 passos), orçamento e flag conferidos antes; no diálogo do prompt de refatoração, "Pedir sugestão de refactor à IA" mostra a sugestão marcada como da IA e "Acrescentar ao prompt". Não muda o grafo. Cenários AI-SUG-001 e 002.
- [x] **Regra cruzada entre fluxos** (Fase 10): "este fluxo grava a entidade sem a validação que os outros fluxos dela usam"; precisa de mais de um levantamento por entidade.
  Feito: `CrossFlowInspector` compara o levantamento com o mais recente de cada outro ponto de entrada do repositório: passo que grava (repositório ou store com método de escrita), entidade pelo tipo do parâmetro, guardas com nome de checagem no caminho; achado só quando 2 ou mais outros fluxos usam a guarda que este pula. `GET api/surveys/{id}/cross-flow` e seção "Entre fluxos" na visão geral. Cenários CORE-CROSS-001 a 003 e API-CROSS-001.
- [x] **C2 a partir do `docker-compose`** (Fase 11): o que roda separado de verdade, em vez de um container por projeto.
  Feito: `DeploymentReader` lê o compose do repositório (raiz, `docker/` ou `deploy/`): serviço com `build` vira container com o projeto do Dockerfile (o `.csproj` da pasta ou o citado nele) e as referências; serviço de banco dá nome ao banco; arquivo fora da raiz é ignorado. Sem compose, o C2 continua por projeto (golden igual). Vale para a tela, o download e o `get_c4` do MCP. Cenários C4-DEPLOY-001 a 003.
- [x] **IA sugere as pessoas do C1** (Fase 11), marcadas como inferidas para o usuário confirmar.
  Feito: `ContextAdvisor` (uso "Contexto do C4"): nomes do ponto de entrada, das classes e dos sistemas externos como dado; até 5 pessoas, sem repetir as cadastradas; no diálogo do C4, "Sugerir pessoas com IA" e "Acrescentar" por pessoa (vale depois de salvar). Cenário AI-C1-001.

**Levantamento de UX da Fase 13** (2026-10-16, 15 achados, UX-140 a UX-154):
- [x] Risco baixo e médio, aplicados: setas não viram destino de "Caminhos a partir daqui" (UX-140); seta sem para onde ir é anunciada e o nó descreve as teclas ao leitor de tela (UX-141, UX-142); excluir também o levantamento que falhou (UX-143); excluir com "Excluindo…" e aviso na lista (UX-144); sugestão acrescentada ao prompt vira aviso e o foco vai ao prompt (UX-145); C4 diz quando todas as sugestões foram acrescentadas, anuncia o resultado e mostra onde ligar a IA (UX-146 a UX-148); ligações que saem mostram arquivo:linha e "Chamado em" diz quantas chamadas há (UX-152); paletas sem colisão entre trilha, não resolvido e erro (UX-153, UX-154); o trecho de código espera a seleção parar antes de ser pedido.
- [x] UX-149: a pessoa do C1 que veio da IA guarda a origem ao salvar, mostra o selo "IA" até ser editada e sai no DSL com a tag "Inferida" (borda tracejada). Cenários API-C4-004 e AI-C1-001.
- [x] **Aprovados pelo dono e aplicados:** UX-150, padronizar os rótulos destrutivos ("Tirar" vira "Remover"; "Apagar anotação" vira "Excluir anotação"); UX-151, trocar "refactor" por "refatoração" no botão e reescrever o texto de "Entre fluxos" ("salva X sem a verificação Y, que os fluxos Z fazem antes de salvar"). "Apagar a chave salva" nas Configurações também virou "Excluir a chave salva".

**Dados locais:**
- [x] **Excluir levantamento** (governança da Fase 12): não havia como apagar um levantamento pela tela nem pela API.
  Feito: `DELETE api/surveys/{id}` apaga com rascunho, propostas, validações e pessoas do C4 (cascata); as anotações ficam, porque são do repositório e do passo. Recusa levantamento em análise (`SURVEY_RUNNING`) e com validação rodando (`VALIDATION_RUNNING`). Na tela, menu "⋯" com "Excluir levantamento…" e confirmação; volta à lista. Os dois levantamentos de teste criados nesta fase e na 12 foram apagados. Cenários API-SURVEY-DEL-001 e 002.

## Fase 14: produto distribuído como `dotnet tool` `[x]` (pedido do dono em 2026-10-16)

Decisão: [ADR-002](../adr/adr-002-produto-dotnet-tool.md). O Rastro deixa de ser ferramenta interna: o cliente instala com `dotnet tool install -g rastro-ai` e roda `rastro`, sem Docker e sem Postgres. O dono começa usando o pacote e refina a experiência; a página de venda vem depois (Fase 15).

**Status: concluída em 2026-10-16.** Pacote `artifacts/rastro-ai.0.1.0.nupkg` (35 MB) instalado na máquina do dono com `dotnet tool install -g`, com os dados dele migrados e a licença dele ativa.

- [x] **SQLite no lugar do Postgres:** provedor trocado nos dois contextos (núcleo e IA), migrations novas, datas gravadas como número para ordenar e comparar no SQLite, modo WAL ao abrir, testes sem Testcontainers (banco em arquivo temporário).
  Feito: `RastroDatabase` (connection string padrão em `~/.rastro/rastro.db`, `DateTimeOffsetToBinaryConverter` por convenção, `PRAGMA journal_mode=WAL` na API e no MCP); migrations do Postgres substituídas por `Inicial` e `IaInicial`; no Windows as chaves do DataProtection ficam cifradas com o DPAPI do usuário (copiar o `rastro.db` para outra máquina não abre a chave de API). A suíte inteira roda no SQLite.
- [x] **Pasta do usuário** (`~/.rastro`, ou `RASTRO_HOME`): banco e `config.json` com os repositórios; sem connection string configurada, o banco vai para lá. Comandos `rastro repo add|remove|list`.
  Feito: `RastroHome`; o `config.json` entra por último na configuração e recarrega ao mudar, e o `RepositoryCatalog` passou a `IOptionsMonitor` (repositório novo aparece sem reiniciar). `rastro repo add <nome> <pasta> [--build] [--testes]` valida o nome, a pasta e a repetição. Cenários CLI-REPO-001 a 004.
- [x] **Um executável só:** a API vira o pacote (`PackAsTool`, comando `rastro`); a tela Angular vai embutida e é servida pela própria API; `rastro mcp` sobe o servidor MCP (o `Rastro.Mcp` vira biblioteca); porta padrão 7450, só em `127.0.0.1`, com `--porta`.
  Feito: `RastroCommandLine` (`mcp`, `repo`, `licenca`, `--version`, `--help`); sem comando, sobe a tela com a raiz de conteúdo ao lado do executável e o `wwwroot` com fallback para o `index.html` (rota `api/` desconhecida continua 404); o MCP só carrega o user-secrets no desenvolvimento e se apresenta como `rastro`. Terminal em UTF-8. Comando do MCP na tela de Configurações: `claude mcp add rastro -- rastro mcp`; os avisos de "nenhum repositório" apontam para o `rastro repo add`.
- [x] **Licença:** chave assinada (ECDsa P-256) com e-mail, emissão e validade; avaliação de 14 dias a partir do primeiro uso; `rastro licenca` mostra a situação e `rastro licenca ativar <chave>` grava. Obrigatória só no build de release. Emissor separado (`Rastro.Licensing.Issuer`, fora do pacote), com a chave privada fora do repositório.
  Feito: `Rastro.Licensing` (`LicenseKey`, `LicenseGate`, chave pública embutida); par de chaves gerado na máquina do dono (`~/.rastro-emissor/chave-privada.pem`); e-mail mascarado no terminal; chave inválida não substitui a gravada. Verificado no pacote: avaliação vencida fecha a tela e o MCP com código 2 e diz como ativar. Cenários LIC-001 a 007.
- [x] **Ofuscação** com o Obfuscar nos assemblies do Rastro dentro do pacote, preservando a API pública; pacote ofuscado instalado e testado de ponta a ponta.
  Feito: Obfuscar 2.2.50 como local tool do repositório; ofusca `Rastro.Core`, `Rastro.Extractor`, `Rastro.Infrastructure` e `Rastro.Licensing` (internos renomeados, strings escondidas, propriedades mantidas por causa do JSON e do EF); API, IA e MCP ficam de fora, porque ASP.NET, JSON e o esquema das ferramentas MCP dependem dos nomes. Verificado no pacote instalado: levantamento do job de alertas do repositório A (58 passos), C4, anotação, configuração da IA com chave, exclusão e o MCP (15 ferramentas, parâmetros com os nomes) com a tela no ar no mesmo banco.
- [x] **Empacotamento:** `scripts/empacotar.ps1` (build do front, pack, ofuscação), README e termos de uso no pacote, versão do `VERSION`.
  Feito: o script troca as DLLs ofuscadas dentro do `.nupkg` e guarda o mapa da ofuscação em `artifacts/` (não se publica); README e termos de uso em `docs/pacote/`; `RASTRO_BIN` no `Directory.Build.props` para compilar com o Visual Studio rodando a API.
- [x] **Docker e executor no Windows aposentados;** dados do dono copiados do Postgres para o SQLite.
  Feito: `docker/`, `Rastro.Runner` e o cliente remoto removidos; o build e os testes da validação rodam pelo `LocalCommandRunner` (cenários VAL-CMD-001 a 003 no lugar dos RUNNER-*). Copiados para o `~/.rastro`: 6 levantamentos, 19 propostas, 1 rascunho, 1 validação, 2 C4 e a configuração da IA com o anel de chaves; repositórios `repositorio-a` (build e testes com `TestContainers=true`) e `repositorio-b` no `config.json`.
- [x] **Docker da versão nova** (pedido do dono em 2026-10-16, depois de aposentar o antigo): imagens, containers e volumes antigos apagados; um container só (`rastro`, API com a tela embutida, SQLite no volume `rastro-data`) em `localhost:7400`, com o código montado só para leitura e cópia de trabalho para o restore. Banco próprio, separado do `~/.rastro` do `rastro` instalado. Verificado com a licença do dono e seis levantamentos (repositório A: `WebhookController.Receive` com 515 passos, job de alertas, `PaymentWebhookController.Handle`; repositório B: `ApprovalAppService.RegisterDecisionAsync` com 480, `ProcessosMudancasController.AvancarEtapa`, `CotacoesController.Gerar`).
- [x] **Documentação:** README (instalar e usar), `visao.md`, `CLAUDE.md` (ambiente) e o comando do MCP na tela de Configurações (`rastro mcp`). Prints em `docs/telas/fase-14/`.

**Depende do dono:**
- [ ] Criar a conta no nuget.org e publicar o pacote (o nome `rastro-ai` precisa estar livre lá).
- [ ] Revisar os termos de uso do pacote.
- [ ] Guardar cópia da chave privada de licença fora da máquina (sem ela, não se emite licença nova).

## Refinos pedidos no uso (desde 2026-10-16)

Ajustes que o dono pede enquanto usa o Rastro, antes da página de venda. Cada um entra com teste e conferido na tela.

- [x] **Recolher o painel da direita** (pedido do dono em 2026-10-16): mais espaço para o grafo.
  Feito: aba ‹/› na borda do painel (no celular, na borda de cima); recolhido, o grafo ocupa a largura toda; a escolha fica guardada no navegador e vale para os outros levantamentos.
- [x] **Seleção múltipla para mover vários passos juntos** (pedido do dono em 2026-10-16): arrastar no fundo do grafo desenha o laço; Ctrl+clique marca e desmarca um passo; os marcados ganham contorno tracejado e se movem juntos, com as posições guardadas como no arraste de um passo só.
  Feito: `f-selection-area` do Foblex com gatilho próprio.
- [x] **Levantamento que falhou volta ao formulário preenchido** (pedido do dono em 2026-10-17): hoje "Voltar e tentar outro ponto de entrada" leva à lista com o formulário vazio, e é preciso escolher repositório, solution e ponto de entrada de novo. O botão passa a ser "Corrigir e levantar de novo" e leva os dados do levantamento que falhou para o formulário, com o foco no ponto de entrada.
  Feito: o pedido vai pelo estado da navegação; a lista escolhe o repositório e a solution, preenche o ponto de entrada e a profundidade e seleciona o ponto de entrada para trocar.
- [x] **Ponto de entrada não encontrado sugere os métodos com esse nome** (achado no mesmo uso): o dono escreveu `Loja.Api.Controllers.Reservar`, sem a classe, e o erro só dizia "não encontrado". O erro passa a listar até 5 métodos com o mesmo nome na solution (`Namespace.Tipo.Metodo`), ou dizer que não há nenhum.
  Feito: `EntryPointResolver` guarda os métodos de mesmo nome que não bateram com o tipo. Cenários EXT-FLOW-017 e 018.
- [x] **Lista de solutions só com `.sln` e `.slnx`** (pedido do dono em 2026-10-17): hoje a lista também traz todos os `.csproj`, e a solution se perde no meio deles. Os `.csproj` só aparecem quando o repositório não tem nenhuma solution. O levantamento continua aceitando `.csproj` (pelo MCP e nos levantamentos antigos).
  Feito: `RepositoryCatalog.Solutions`. Cenários CAT-SOL-001 a 003.
- [x] **Explicação de cada campo do levantamento novo** (pedido do dono em 2026-10-17): não fica claro o que se escreve em "Ponto de entrada", nem para que servem solution e profundidade. Cada campo ganha um botão "i" ao lado do nome, que abre e fecha a explicação com exemplos logo abaixo (com mouse, teclado e leitor de tela; Esc fecha), e o resumo aparece também ao passar o mouse.
  Feito: `.info-toggle` e `.info-text` no tema, para reaproveitar em outras telas; os textos ficam num `Record` por campo.
- [x] **Arrastar no fundo volta a mover a visão** (pedido do dono em 2026-10-17): com a seleção múltipla, arrastar no fundo passou a desenhar o laço, e o dono não conseguia mais arrastar o grafo até um ponto para dar zoom. Arrastar volta a mover a visão; o laço passa para Shift+arrastar, e Ctrl+clique continua marcando um passo.
  Feito: `isSelectionGesture` exige Shift; legenda e ajuda do teclado atualizadas. Verificado no pacote com arraste de verdade no fundo. Cenários SEL-001 a 006. Como arrastar no fundo passou a ser o laço, mover a visão é com Espaço+arrastar ou o botão do meio; a roda continua no zoom. Com vários marcados o painel fica no passo que já estava. Legenda atualizada. Cenários SEL-001 a 005 (`flow-canvas.component.spec.ts`).
- [x] **Abrir o `rastro` com ele já aberto não dá erro** (pedido do dono em 2026-11-02): o segundo `rastro` despejava a pilha de `address already in use` no terminal, e até migrava o banco antes de falhar. Agora ele confere a porta antes de migrar: se quem responde é um Rastro, diz o endereço e sai com sucesso; se é outro programa, sugere `--porta` e sai com erro.
  Feito: `PortProbe`, mais o tratamento de porta tomada entre a conferência e a subida. Cenários CLI-PORT-001 a 007.

## Fase 17: pronto para distribuir `[x]` (pedido do dono em 2026-10-17)

O dono olhou a tela pensando no cliente e achou o que só faz sentido na máquina dele. Decisão do dono (2026-10-17): os repositórios passam a ser cadastrados pela tela ([ADR-003](../adr/adr-003-repositorios-pela-tela.md)).

**Status: concluída em 2026-10-17**, menos o resto da passada no navegador (item em aberto abaixo).

**Configurações e navegação:**
- [x] **Repositórios pela tela** (ADR-003): seção "Repositórios" nas Configurações, com a lista (nome e pasta), adicionar (nome e pasta) e remover com confirmação. O "Abrir no VS Code" passa a usar a pasta cadastrada; some a pasta digitada no navegador. Build e testes da validação continuam só pelo terminal (`rastro repo add --build --testes`), porque comando nunca vem da requisição. A gravação do `config.json` sai do comando `rastro repo` para um serviço da infraestrutura, usado pela CLI e pela API.
  Feito: `RepositoryConfigFile` (único que grava o `config.json`, com trava), usado pelo `rastro repo` e pelo `RepositoriesController` (`POST` e `DELETE api/repositories`; a lista devolve a pasta, se há `.git` e se build e testes estão configurados). Depois de gravar, a API recarrega a configuração na hora, e o levantamento novo já vê o repositório. O `ApiFixture` passou a cadastrar o repositório de teste no `config.json` do `RASTRO_HOME` próprio. Na tela, `EditorLinks` lê a pasta da API. Verificado no pacote: cadastrar e remover uma pasta temporária com clique de verdade. Cenários API-REPO-001 a 013.
- [x] **API protegida contra pedido de outro site** (ADR-003): `AllowedHosts` só com `localhost`, `127.0.0.1` e `[::1]` (contra DNS rebinding) e pedido que muda dado (POST, PUT, PATCH, DELETE) recusado quando o `Origin` não é da própria máquina. Vale para todas as rotas, não só para os repositórios (a validação já roda build e testes).
  Feito: `OriginGuardMiddleware` (403 `ORIGIN_NOT_ALLOWED`, `Origin: null` também recusado, log sem o corpo). Verificado no pacote: `Origin` de fora dá 403, `Host` de fora dá 400, a tela local passa.
- [x] **Engrenagem no cabeçalho** que leva às Configurações, como nos outros sistemas do dono, e **botão "Voltar"** nas Configurações (volta para a tela anterior ou para a lista).
- [x] **Sem dado do dono no produto:** placeholder e mensagens com nomes de repositórios do dono ou caminho da máquina dele trocados por exemplo genérico.
  Feito: ponto de entrada (`PedidosController.Criar`), novo passo, anotação, pessoa do C4, pasta (`C:\codigo\meu-sistema`) e a descrição da ferramenta do MCP. Sem repositório, a lista leva às Configurações em vez de mandar ao terminal e recarregar.

**Defeitos:**
- [x] **Diálogo do C4 cortado à direita:** ao exportar para o Structurizr, o diálogo passa da largura da tela.
  Causa: o `.overlay` é grid e a trilha automática crescia até o tamanho do conteúdo, então o `max-height` do diálogo não valia (1870px de altura numa janela de 911px, rodapé fora da tela). Corrigido no tema com trilhas `minmax(0, 1fr)`, o que vale para todos os diálogos.

**Revisão completa da tela:**
- [ ] Passada no navegador, com clique de verdade, por todas as telas e funcionalidades, corrigindo o que aparecer.
  Feito em 2026-10-17: lista, primeiro uso (`RASTRO_HOME` vazio), grafo, painel, menu "⋯", edição (novo passo, gerar prompt e validar sem mudança), C4 e Configurações, em 1920. Falta: validação com mudança de verdade, sugestões com a IA ligada, anotação, exclusão e a largura 1280 (a janela do Chrome maximizada não encolheu).
- [x] **Skill `levantamento-ux` revisada** com o que se aprendeu: checagem de dado do dono na tela, diálogo com conteúdo real nas duas larguras, caminho de ida e volta de cada tela e clique de verdade.
  Feito: olhar de cliente, primeiro uso com `RASTRO_HOME` vazio, ida e volta, e uma seção de verificação obrigatória no navegador (clique pelo `ref`, nunca por coordenada de print reduzido; diálogo medido contra a janela; console sem erro).
- [x] Prints em `docs/telas/fase-17/` e pacote gerado de novo.

## Fase 18: tronco do método e visão em árvore `[x]` (pedido do dono em 2026-10-17)

O dono olhou o `Reservation.Create` do repositório C: seis validações em sequência (`if` com `throw`) apareciam como seis caminhos paralelos saindo do método, como se cada `if` fosse um método, e o grafo ficava largo e enganava a leitura. Pediu que os comandos de um método formem um tronco reto, na ordem do código, com os ramos saindo como galhos, também no desenho horizontal e no vertical, e um botão para abrir ou fechar o detalhe de cada método. Pediu ainda que a visão "Árvore" fique como opção.

O dado já existia: cada ligação guarda a ordem (`Order`) e o ramo (`Label`: then, else, case, catch, each). A fase é de desenho; o extrator não muda, e nenhuma ramificação se perde.

**Status: concluída em 2026-10-17.** Prints em `docs/telas/fase-18/`.

- [x] **Tronco do método no horizontal e no vertical:** os comandos de um bloco (`if`, `switch`, laço, `try`) saem um do outro, na ordem do `Order`, e não mais todos do método. O `throw` de cada validação sai como galho, com o rótulo do ramo. Chamada de método sai do tronco como passo normal, e o comando seguinte não sai dela (uma seta saindo de um método leria "ele chama o próximo"); `return`, `throw` e desvio encerram o bloco.
  Feito: `trunkSources` (`core/graph/sequence.ts`) decide de onde a linha sai na tela, e o ELK usa as mesmas ligações. A ligação guardada continua do método para o comando: a trilha, a edição e o Mermaid seguem o dado do extrator. O rótulo do ramo aparece só na primeira ligação dele (os passos de um `try` não repetem "try").
- [x] **Visão "Árvore"**, terceira opção no botão que troca o desenho (horizontal, vertical, árvore). Determinística e sem ELK: o tronco do método desce um nível para dentro, na ordem, e os ramos saem para a direita, na linha do passo de onde saem. Ligação em ângulo reto por um desenhista próprio registrado no Foblex (`F_CONNECTION_BUILDERS`), igual ao SVG exportado.
  Feito: `treeLayout` (`core/graph/tree-layout.ts`) e `TreeConnectionBuilder` (`core/graph/tree-connection.ts`); posições arrastadas guardadas por desenho.
- [x] **Abrir e fechar o detalhe do método:** ▾/▸ no passo do método (nos três desenhos), também pelas teclas + e −, usando o recolher que já existia ("+N passos").
- [x] **Defeito achado no caminho:** o efeito que calcula o layout lia os passos já posicionados e, ao gravá-los, rodava de novo sem fim. Com o ELK, o layout era recalculado sem parar em segundo plano; com a árvore, que é instantânea, a tela travava. Corrigido lendo sem rastrear.
- [x] Rótulo de ramo longo (como `catch (Exception)`) fica no meio de uma ligação comprida na árvore; aproximar do passo de destino. Feito na Fase 19 (o `catch` vira seção do bloco, com o rótulo no cabeçalho).
- [ ] Fica para decidir com o dono: o `return` do fim do método e o construtor chamado com `new` (`return new Reservation(...)`) não viram passo hoje. Mostrar mudaria todos os grafos (mais nós) e os testes de referência do extrator.

## Fase 19: ramificação mais legível `[x]` (pedido do dono em 2026-10-17)

O dono achou que a ramificação ainda pesa na leitura. Olhando o `ReservationController.Reserve` do repositório C, cada validação ocupava três peças (a caixa do `if`, a etiqueta "then" e a caixa do `throw`), os erros ficavam espalhados em alturas e colunas diferentes, o corpo do `try` parecia solto e o comando chamava mais atenção que o método. O dono aprovou as cinco mudanças abaixo. A fase é só de desenho: o extrator e o dado guardado não mudam.

**Status: concluída em 2026-10-17.** Prints em `docs/telas/fase-19/`.

- [x] **Validação num passo só:** `if` sem `else` cujo único passo é um `throw`, `return`, `break` ou `continue` vira um passo só, com o desfecho em destaque na ponta (`if (productId == Guid.Empty) → throw new ArgumentException`). Vale para os três desenhos e para o SVG exportado. Fica separado quando o desfecho tem marca própria (mudança do rascunho, achado, anotação) e no modo de edição, para que seja possível ligar nele.
  Feito: `findGuards` e `withGuards` (`core/graph/guards.ts`); `throw new X` aparece como `throw X`, e a validação tem teto de largura maior. Busca, seleção e setas que caem no desfecho escondido vão para a validação.
- [x] **Etiqueta só onde muda o sentido:** `else`, `case`, `catch` e `finally`; o "then" só aparece quando o `if` tem `else`, e o "try" e o "each" somem.
- [x] **Galhos alinhados na árvore:** os galhos dos passos de um mesmo tronco começam na mesma coluna, e as validações em sequência têm a mesma largura, com o desfecho alinhado. O vão do galho cresce com o rótulo (`catch (Exception)` cabe inteiro).
- [x] **`try` e laço como bloco na árvore:** o corpo desce dentro de um bloco com fundo próprio; cada `catch` e o `finally` viram uma seção do mesmo bloco, com o rótulo no cabeçalho.
  Feito: `treeDrawing` devolve os passos e os blocos; o bloco some quando algum passo foi arrastado à mão (o fundo não acompanha o arraste). O SVG exportado não desenha o bloco.
- [x] **Método em destaque, comando leve:** a caixa do método ganha contorno e nome mais fortes; `if`, `switch`, laço e `try` ficam sem fundo e com contorno claro.

## Fase 20: linha do tempo no lugar do desenho vertical `[x]` (pedido do dono em 2026-10-17)

No job de alertas do repositório A, o desenho vertical punha lado a lado passos que acontecem um depois do outro: dentro do `try`, o `GetPendingAlertsAsync`, o `if`, o `MarkFailure` e o `throw` ficavam na mesma linha, como se fossem caminhos alternativos, e o `foreach` parecia sair de dentro do `if`. A causa: só `if`, laço e `try` puxavam o passo seguinte, e o ELK espalhava os irmãos lado a lado. O dono pediu uma linha do tempo misturada com a ramificação e um desenho que um júnior ou uma pessoa não técnica entenda.

**Status: concluída em 2026-10-17.** Prints em `docs/telas/fase-20/`.

- [x] **Linha do tempo:** substitui o desenho vertical. Os passos de um método descem um embaixo do outro, na ordem do código, ligados por uma linha reta ("depois"). O que um método chama, o corpo do `if` e o corpo do laço saem para a direita como galho, e o passo seguinte continua logo abaixo, sem ser empurrado para longe. O `try` vira bloco, com o `catch` como seção. Determinística e sem ELK.
  Feito: `timelineDrawing` e `timelineRoutes` (`core/graph/timeline-layout.ts`). Quem tinha o desenho vertical guardado passa a abrir a linha do tempo.
- [x] **Texto para quem não programa:** na linha do tempo, os comandos aparecem em português: "Se ...", "Para cada ... em ...", "Tenta", "Se der erro", "Para com erro ...", "Encerra e devolve ...", "Sai da repetição", "Pula para o próximo". O código original fica no texto de ajuda do passo, e o nome dos métodos não muda.
- [x] **Cabeçalho do galho:** "Se sim", "Se não", "Caso ..." e "Nos outros casos" ficam escritos em cima do galho, e não no meio da linha.
- [x] **Legenda da linha do tempo:** explica a linha reta ("depois") e a seta para a direita ("chama" ou "entra").
- [x] **Achado no caminho, método chamado em dois lugares:** era um nó só, e as linhas cruzavam a tela até ele (o `MarkSuccess` do job de alertas aparece no `if` e no fim do `try`). Na linha do tempo, a segunda chamada vira um passo repetido (↻, tracejado), no lugar onde acontece; clicar nele leva ao original, onde estão os passos.
- [x] Galho longo empurra para baixo o galho do passo seguinte (todos dividem a mesma coluna), e a seta dele desce bastante. Decisão do dono em 2026-10-17: os métodos chamados continuam abertos; quem quiser fecha pelo ▾.

## Fase 21: a linha do tempo vira a regra de todo desenho `[x]` (pedido do dono em 2026-10-17)

O dono deixou claro que a linha do tempo não é uma visão a mais: é o novo jeito de desenhar o fluxo, e vale para as três visões. Não existe quarta visão. Decisões do dono: horizontal e vertical seguem a regra com ligações curvas; a árvore segue a mesma regra com ligações retas em ângulo; o texto em português vale para todas.

**Status: concluída em 2026-10-17.** Prints em `docs/telas/fase-21/`.

- [x] **Horizontal com a regra nova:** os passos seguem para a direita, na ordem do código, e o que um passo chama (ou faz quando a condição vale) desce como galho. O passo seguinte continua logo ao lado, sem ser empurrado.
  Feito: `flowDrawing` (`core/graph/timeline-layout.ts`) mede tudo no sentido dos passos e no dos galhos, e serve aos dois sentidos. Num fluxo grande, a horizontal vira uma faixa comprida (o espelho da vertical); ela abre legível na entrada.
- [x] **Vertical:** a linha do tempo da Fase 20, com ligações curvas.
- [x] **Árvore:** a mesma regra da vertical, com ligações retas em ângulo.
- [x] **Português em todas as visões**, com os cabeçalhos dos galhos; o código fica no texto de ajuda e no painel do passo.
- [x] **Bloco do `try`** nas três visões.
- [x] **Exportação em SVG** com o mesmo desenho da tela, com o passo repetido e os cabeçalhos dos galhos (o bloco do `try` não vai para o SVG).
- [x] Limpeza: o ELK, o tronco da Fase 18 (`trunkSources`) e o desenho antigo da árvore deixam de ser usados e saem do código, num commit próprio. O que sobrou do arquivo da árvore (rótulos de ramo e o abrir e fechar do método) foi para `core/graph/branches.ts`.

## Fase 23: leitura do fluxo de relance `[x]` (pedido do dono em 2026-10-17)

O dono achou que as três visões ficaram boas, mas ainda bagunçadas para quem bate o olho: todo passo tem o mesmo peso visual e não há por onde começar. Pediu melhorias de cognição e UX para o fluxo se explicar sozinho, também para júnior e pessoa não técnica. Aprovou as sete abaixo. A fase é de desenho: o extrator e o dado guardado não mudam.

**Status: concluída em 2026-10-17.** Prints em `docs/telas/fase-23/`.

- [x] **Passos numerados:** 1, 2, 3 na linha principal; 2.1, 2.2 dentro de galhos, blocos e laços. A ordem de leitura fica explícita mesmo quando o galho vai longe.
- [x] **Resumo do fluxo:** no topo da visão geral, uma frase com a linha principal e, abaixo, a lista numerada dos passos (a mesma numeração do grafo), sem IA. Clicar num item leva ao passo.
- [x] **O que o passo faz no mundo:** etiqueta "banco", "mensagem", "cache", "arquivo" ou "fila" no passo, inferida pelo tipo e pelo nome (Repository, HttpClient, cache e afins), com a explicação na legenda.
- [x] **Profundidade:** os passos do método de entrada ficam fortes; quanto mais fundo na cadeia de chamadas, mais leve. Botão "Resumo / Completo": o resumo mostra só o código do método de entrada, com os métodos chamados fechados.
- [x] **Caminho normal em destaque:** a linha principal fica mais grossa; a chegada a um `throw` fica vermelha e tracejada, como desvio.
- [x] **Nome legível:** `GetPendingAlertsAsync` aparece como "Get pending alerts", com a classe e o arquivo embaixo; o nome do código fica no texto de ajuda.
- [x] **Laço como moldura:** o que se repete fica num fundo próprio, com "Repete para cada ..." no cabeçalho.
  Feito: `flowDrawing` passou a devolver o número, a profundidade e o resumo em árvore de cada passo; `core/graph/reading.ts` (nome legível, etiqueta e modo "Resumo") e `core/graph/summary.ts` (a frase). A etiqueta é inferida pelo nome: "FormatTelegramMessage" não ganha "mensagem", só a classe que envia.
- [x] **Ajuste pedido pelo dono:** o bloco aparece como `try`, e as seções como `catch (Exception)` e `finally`, com o nome do código; "Tenta" e "Se der erro" deixavam o bloco vago.
- [x] **Defeito achado no caminho:** o fundo do `try` cobria a moldura do laço que fica dentro dele (o bloco de fora entrava na lista depois). Agora o maior fica atrás.

## Fase 24: código aberto no GitHub `[x]` (pedido do dono em 2026-10-26)

O dono vai abrir o Rastro ao público e colocá-lo no portfólio, no mesmo molde do Mirante: repositório próprio e público no GitHub (`felipemarcianodev`), `main` protegida que só aceita pull request, workflow de PR, release pelo Azure Pipelines e um card no `meu-portfolio`. Como é um pacote (`dotnet tool`), o card não tem site no ar: leva ao GitHub e ao NuGet.

**Decisões do dono (2026-10-26):**
- **Código aberto, licença MIT, grátis.** Saem a licença paga, a ofuscação e o emissor de chave. A ADR-002 é revista e a venda (Fase 15) deixa de existir como estava.
- **Histórico novo:** o GitHub começa com um commit inicial, já sem nada privado. Os commits de hoje ficam no Azure DevOps, privados, só para consulta.
- **Prints só de repositórios públicos:** os prints atuais mostram código de repositórios privados e não vão para o GitHub. No histórico deste plano, esses repositórios aparecem como repositório A, B e C, e as classes deles, com nomes genéricos.

**O que a varredura de 2026-10-26 achou:** nenhum segredo no histórico (chave, `.env` ou mapa da ofuscação), mas cerca de 60 menções a nomes de repositórios privados e a caminhos da máquina, em testes, prints, documentos, skills e no `CLAUDE.md`.

**Ordem e aprovações:** os itens 1 a 5 são trabalho neste repositório, com os gates de sempre. Criar o repositório público (item 6) e publicar no NuGet (item 7) mostram o código e o pacote ao mundo: cada um espera a confirmação do dono na hora.

- [x] **1. ADR-004, código aberto:** licença MIT; revoga a licença por chave e a ofuscação da ADR-002 (o `dotnet tool`, o SQLite e o resto continuam); a Fase 15 vira página do projeto, sem venda; a Fase 16 (enterprise) é revista. `visao.md` e `README` atualizados.
- [x] **2. Sem licença paga no código:** saem `Rastro.Licensing`, `Rastro.Licensing.Issuer`, o comando `rastro licenca`, a checagem no `Program.cs`, o Obfuscar e o mapa no `empacotar.ps1`, e o `docs/pacote/TERMOS.txt` (no lugar, o `LICENSE` MIT). Testes da licença removidos; o resto continua verde. A chave privada em `~/.rastro-emissor/` deixa de ser usada (o dono decide se apaga).
- [x] **3. Nada privado no código e nos documentos:** testes, exemplos e documentos passam a usar nomes genéricos; skills e `CLAUDE.md` sem caminhos da máquina. A lista de termos proibidos fica fora do repositório (citar o nome de um cliente num arquivo público já o expõe), e um script local confere a árvore inteira antes da exportação.
  Feito: `scripts/verificar-publico.mjs` lê a lista em `~/.rastro-publico/termos.txt` (ou `RASTRO_TERMOS`) e confere todo arquivo de texto rastreado, inclusive caminho com barra escapada. Testes e exemplos usam uma loja fictícia (pedidos, reservas); no histórico deste plano, os repositórios privados viraram repositório A, B e C.
- [x] **4. Documentação pública:** `README` da raiz no molde do Mirante (o que é, como instalar e usar, IA opcional, MCP, arquitetura), `SECURITY.md` (como relatar falha) e o plano e as ADRs revisados para quem chega de fora.
- [x] **5. Prints de repositórios públicos:** levantar fluxos do `saga-poc-dotnet` e da API do Mirante (os dois já são públicos) e refazer o conjunto essencial (levantamentos, levantamento novo, o grafo nas três visões, o resumo, a validação e as configurações). O `docs/telas/` público leva só esses prints, com o índice recomeçado.
  Feito: levantamentos do `ConsultasComCache.ObterAsync` (Mirante) e do saga-poc-dotnet, num Rastro de teste com `RASTRO_HOME` próprio. As Configurações entram só pelo recorte do formulário, porque a lista mostra a pasta real da máquina. Achado no caminho: num `try` com vários `catch`, o número do primeiro passo cobria o cabeçalho da seção (corrigido).
- [x] **6. Repositório no GitHub (com aprovação do dono na hora):** `felipemarcianodev/rastro-ai`, público, com descrição e tópicos; commit inicial único a partir da árvore limpa; `main` protegida (só PR, merge squash); Dependabot (NuGet, npm, Actions); workflow de PR com build e testes do backend e do frontend, actions fixadas por SHA. O GitHub vira o `origin`; o repositório do Azure DevOps fica arquivado. O `CLAUDE.md` passa a pedir branch e PR em vez de push na `main`.
  Feito em 2026-10-26, com a aprovação do dono: <https://github.com/felipemarcianodev/rastro-ai>, commit inicial assinado com o e-mail `noreply` do GitHub (como no Mirante), `main` protegida também para o administrador (PR, checks `backend` e `frontend`, histórico linear, merge squash) e relato privado de falhas ligado. No repositório local, o Azure DevOps virou o remoto `azure`, e o histórico antigo ficou na branch `main-azure`. Falta o dono arquivar o repositório do Azure DevOps.
- [x] **7. Publicação no NuGet (com aprovação do dono na hora):** workflow de release no GitHub Actions que testa, empacota e publica o `rastro-ai` pela Publicação Confiável do nuget.org, sem chave guardada. Depende da conta no nuget.org (pendência da Fase 14).
  Mudança de 2026-10-30: o plano previa o Azure Pipelines, como o Mirante, mas o código agora mora no GitHub, e o nuget.org desencoraja chave de API em publicação automatizada e recomenda a Publicação Confiável, que hoje só funciona com o GitHub Actions. O `.github/workflows/release.yml` dispara com a tag `v<versão>` (igual ao `VERSION`), roda os testes do backend e do front (com npm audit), gera o pacote pelo `empacotar.ps1` e troca o token OIDC do GitHub por uma chave temporária (`NuGet/login`) para o `dotnet nuget push`. O nome `rastro-ai` estava livre no nuget.org, e o pacote 0.1.0 sai sem ofuscação, com licença MIT, README e o commit do GitHub. Publicado em 2026-10-30, com a aprovação do dono: tag `v0.1.0`, política de Publicação Confiável no perfil `felipe.marciano` (só o pacote `rastro-ai`) e secret `NUGET_USER` no GitHub. A primeira execução falhou no login porque a política ainda não existia; criada a política, o job foi reexecutado e publicou o pacote: <https://www.nuget.org/packages/rastro-ai>.
  Pedido do dono no mesmo dia: o job de publicação passou a usar o environment `release` do GitHub, que só aceita tag `v*` e espera a aprovação do dono; a política do nuget.org exige esse environment. Assim, nem uma tag criada por engano publica sem um clique.
- [x] **8. Card no portfólio:** no `meu-portfolio` (`projects.ts`), com problema, solução e resultado, tecnologias (.NET 10, Roslyn, MSBuild, Angular 20, Foblex Flow, SQLite, MCP), imagem do grafo, `githubUrl` e o link do NuGet no texto, sem `demoUrl`. Segue as regras de commit e release daquele repositório.
  Feito: o card entrou em 2026-10-26 só com o GitHub. Em 2026-10-30, com o pacote no ar, o modelo de projeto do portfólio ganhou o `packageUrl` opcional, e o card, um botão NuGet ao lado do GitHub (o texto longo não aparece no card, então só o botão leva ao pacote). Saiu na release v1.26.0 do portfólio, que só faz o deploy do site.

## Fase 22: modelos de ramificação `[ ]` (ideia do dono em 2026-10-17, a detalhar)

Próximo passo da Fase 21: o usuário escolhe como quer ver a ramificação, entre modelos prontos. Os modelos ainda serão definidos com o dono.

## Fase 15: página do projeto e identidade visual `[ ]` (revista pela ADR-004: o Rastro é aberto e gratuito, sem venda)

- [ ] Identidade visual do produto (cor e tema), escolhida pelo dono a partir de propostas aplicadas na tela.
- [ ] Landing page em português, inglês e espanhol.
- [-] ~~Preço único e baixo no começo; pagamento por serviço pronto (Lemon Squeezy, Paddle ou similar) que emite a licença sozinho e manda por e-mail.~~ Cancelado pela ADR-004.
- [ ] Textos do produto (tela, pacote, mensagens da CLI) nos três idiomas.
  Referência (dono, 2026-11-07): um projeto irmão já tem multi-idioma no frontend e no backend; ao detalhar esta fase, partir do caminho de lá. Vale fazer depois que os rótulos da tela estabilizarem (o plano de UX de 2026-11-07 ainda mudou vários).

## Fase 16: IA pelo endpoint da empresa `[ ]` (futuro)

O Rastro é gratuito e de código aberto (ADR-004); o antigo "plano enterprise" deixou de ser um plano pago. Fica só a funcionalidade, para quem trabalha numa empresa que só libera o endpoint de IA contratado por ela.

- [ ] IA com os tokens contratados pela empresa: endpoint próprio (Azure OpenAI, Bedrock ou gateway interno) no modo provedor.
- [-] ~~Licença por assentos e emissão em lote.~~ Cancelado pela ADR-004.

## Fase 25: fluxo único entre sistemas (C# para C#) `[x]` (pedido do dono em 2026-10-30)

**Status: concluída em 2026-10-30.** Prints em `docs/telas/fase-25/` (APIs fictícias da loja, as mesmas das fixtures).

Hoje cada sistema vira um levantamento separado: o `Survey` tem um repositório, uma solution e um commit; a chamada HTTP para outra API é uma folha (`External`); e a regra cruzada (`CrossFlow`) só olha o mesmo repositório. O dono quer um levantamento só, com um grafo só, que siga a chamada HTTP para dentro da outra API e mostre as bifurcações de cada sistema no mesmo desenho, com a numeração corrida (1, 2, 2.1...) sem recomeçar ao trocar de sistema.

A validação usa uma fixture com sistemas fictícios, no padrão da loja de teste: `api-pedidos` (que cancela o pedido e pede o estorno) e `api-pagamentos` (que estorna por cartão ou boleto).

**Decisões do dono (2026-10-30):**
- **Edição, prompt e validação continuam num trecho só.** As Fases 7 a 9 assumem um repositório (rascunho, prompt, build e testes). Num levantamento com vários trechos, a tela só deixa editar e validar dentro de um trecho; editar através de sistemas fica para uma fase futura.
- **Esta fase vem antes da Fase 26:** o fluxo entre APIs já entrega as bifurcações de regra, que ficam no backend, e o modelo de trechos precisa estar provado antes de entrar a tela.

**Modelo:**
- [x] `Survey` passa a ter **trechos** (`SurveySegment`): repositório, solution, ponto de entrada, commit e branch. O primeiro trecho é a entrada do fluxo; os outros nascem da costura.
- [x] **Id e posição com o trecho:** o id do nó (`m:<símbolo>`, `x:<símbolo>`) e a `SourceLocation` passam a levar o trecho. Dois repositórios com o mesmo namespace (biblioteca compartilhada, cópia de projeto) não podem dar o mesmo id nem o mesmo `arquivo:linha`.
  Feito: os nós de outro sistema têm o id prefixado (`<repositório>::<id>`, `SystemIds`) e o campo `System`; a `Location` continua relativa à raiz daquele repositório, e o `GET source` recebe `system`. O primeiro sistema mantém os ids de antes, então anotações e levantamentos antigos continuam valendo.
- [x] `FlowNode` ganha o sistema (nome do repositório cadastrado); `Project` continua sendo o assembly.
- [x] **Ligação HTTP na aresta, não no nó:** o `External` é um nó só para todas as chamadas ao mesmo método (`HttpClient.PostAsync`), por isso o verbo, a rota e o destino ficam na `FlowEdge`, junto da `Location` da chamada que já existe desde a Fase 13. Duas chamadas para APIs diferentes nunca se misturam.
- [x] `RastroSchema.Version` sobe; o levantamento antigo é lido como um trecho só.
- [x] `/stale` confere o commit de **cada** trecho e diz qual sistema mudou.

**Índice de rotas:**
- [x] Por repositório cadastrado, o extrator monta o índice `verbo + template de rota → método` a partir de `[Route]` e `[Http*]` dos controllers e dos `Map*` das minimal APIs.
- [x] O índice é guardado por commit, para a costura não precisar da solution do outro sistema aberta só para achar a rota.

**Costura:**
- [x] Na chamada HTTP (`HttpClient.*Async` e as extensões de `System.Net.Http.Json`, também dentro de client tipado), o extrator resolve o verbo e a rota: literal, constante, interpolação e concatenação.
  Mudança no caminho: em vez de ler a `BaseAddress` no `appsettings`, a parte variável no começo da URL é tratada como o endereço base e sai, e a rota casa pelo fim do template quando não casa inteira (`MatchesSuffix`, com pelo menos dois segmentos). Dá o mesmo resultado sem ler configuração por ambiente.
- [x] Refit (interface com atributos `[Get]`, `[Post]`): feito na Fase 29 (issue #31).
- [x] Rota resolvida e com par no índice de outro repositório: o percurso continua dentro dele, como um trecho novo, e o `MaxDepth` vale para o total.
- [x] Rota não resolvida vira `Unresolved` com o motivo novo `RouteNotResolved = 7`; rota resolvida sem ninguém que a atenda vira `NoMatchingEndpoint = 8`. Fica para a IA propor e o usuário confirmar, como hoje.
- [x] Rota que casa com mais de um destino (duas versões da mesma API cadastradas) também vira `Unresolved`, nunca uma escolha silenciosa.
- [x] Prova da ligação HTTP no `ProofValidator`: o método de destino existe no trecho de destino e o template da rota casa com o verbo e a rota chamados. O validador deixa de receber uma `Solution` só.
- [x] Ciclo entre sistemas (A chama B, que chama A) é cortado no primeiro retorno, como a recursão.

**Memória e tempo (o maior risco da fase):**
- [x] Hoje cada análise abre um `MSBuildWorkspace` (`SolutionLoader`). A costura abre **uma solution por vez**: percorre o trecho, guarda o grafo parcial, fecha o workspace e abre o próximo. Nada de três solutions carregadas ao mesmo tempo.
- [x] Medição registrada neste plano: pico de memória e tempo de um levantamento com dois e com três trechos, comparados ao de um trecho.
  Medido em 2026-10-30 com três repositórios .NET reais (cópias das APIs fictícias, cada um com a sua solution e o seu git), API nova a cada cenário, memória da API somada à dos processos filhos (o MSBuild carrega a solution num processo à parte):

  | Levantamento | Trechos | Nós | Pico de memória | Tempo |
  |---|---|---|---|---|
  | `PedidosController.Cancelar`, sem costura | 1 | 7 | 240 MB | 4,3 s |
  | Seguindo para `api-pagamentos` | 2 | 14 | 301 MB | 5,9 s |
  | Seguindo para `api-pagamentos` e `api-notificacoes` | 3 | 16 | 319 MB | 7,4 s |

  Cada trecho a mais custa cerca de 1,5 s (a carga da solution) e pouca memória, porque a solution anterior é fechada antes de abrir a próxima.

**API, MCP e tela:**
- [x] `POST api/surveys` aceita a lista de repositórios em que a costura pode entrar (só os cadastrados; a regra de pasta permitida continua valendo). Lista vazia significa sem costura.
- [x] MCP: `propose_edge` aceita a ligação HTTP com a prova nova, e uma ferramenta lista as ligações entre sistemas do levantamento.
- [x] A linha do tempo agrupa os passos por sistema (faixa com o nome e a linguagem), e a ligação HTTP tem desenho próprio, com verbo e rota.
- [x] Recolher e abrir um trecho inteiro, para o grafo com vários sistemas continuar legível.
- [x] O painel do passo mostra o sistema e o commit do trecho.
- [x] Edição e validação travadas no trecho (decisão do dono): a tela diz em qual trecho o rascunho vale e não oferece editar passo de outro sistema.
- [x] A regra cruzada (`CrossFlow`) passa a olhar os levantamentos que têm algum trecho em comum, e não só o mesmo repositório.
- [x] Export Mermaid com um `subgraph` por sistema; o C4 usa os trechos como os sistemas do C1.
- [x] A IA (modo provedor) completa a chamada HTTP sem destino com o repositório de destino (`system`), lendo as rotas dos repositórios da costura; regra e sugestão leem o código do repositório do passo.
- [x] Documentação para o cliente: `README.md`, `docs/pacote/README.md` e `visao.md`, pela regra nova do `CLAUDE.md` ("Mudança no ambiente do cliente").
- [x] **Defeitos achados no uso:** a moldura do sistema cobria só a primeira linha do trecho e deixava os galhos de fora; e, na visão consolidada, a entrada de outro sistema sumia como método de passagem, e a seta "VERBO rota" caía no meio da outra API. Os dois foram corrigidos.

**Aceite:**
- [x] Fixture `api-pedidos` + `api-pagamentos`: um levantamento a partir de `PedidosController.Cancelar` chega a `EstornosController.Criar` e mostra as duas bifurcações (prazo e forma de pagamento), com a numeração corrida.
- [x] Rota montada em tempo de execução vira `Unresolved` com o motivo, e uma proposta da IA com a prova certa fecha a ligação como inferida.
- [x] Mudar um commit só no `api-pagamentos` marca o levantamento como desatualizado, apontando esse trecho.
- [x] Medição de memória e tempo registrada, com uma solution aberta por vez.
- [x] Os testes de arquitetura continuam garantindo que `Rastro.Core` e `Rastro.Extractor` não referenciam IA.

## Fase 26: extrator Angular `[x]` (pedido do dono em 2026-10-30; depende da Fase 25)

**Status: concluída em 2026-10-30.** Prints em `docs/telas/fase-26/` (a loja fictícia em Angular e as duas APIs fictícias).

Faz o primeiro passo do fluxo ser o clique na tela. Contraria duas decisões registradas: "Só .NET no início" (`visao.md`) e a leitura do frontend em "Fora de escopo" (abaixo). Por isso começa por uma ADR.

- [x] **ADR-005, segunda linguagem no extrator:** revoga as duas decisões acima. Opção recomendada: um processo Node com o compilador do TypeScript, chamado pelo `ProcessRunner` (sem shell, com timeout), devolvendo o mesmo `FlowGraph`. Alternativa recusada: parser próprio em C#, que não resolve tipos nem injeção. A ADR decide como o `typescript` chega à máquina sem pesar o `dotnet tool`.
- [x] Extrator Angular opcional: ligado só quando o Node está no PATH. Sem Node, a tela não mostra a opção (nada de botão morto).
- [x] Ponto de entrada do front: `Componente.metodo` (exemplo: `DetalhePedidoComponent.cancelar`), ou o `(click)` do template que aponta para ele.
- [x] Percurso: método, service injetado e `HttpClient.get/post/put/delete`, com `if`, `switch`, `@if` e `*ngIf` do template como bifurcação, e `subscribe` e `pipe` como sequência.
- [x] Injeção resolvida pelo construtor e pelo `inject()`. Provider trocado em tempo de execução vira `Unresolved`.
- [x] A URL vem de `environment.*` + literal, e a costura da Fase 25 liga a chamada ao controller do backend.
- [x] **Aceite:** a fixture `loja-web` + `api-pedidos` + `api-pagamentos` dá, num levantamento só, o fluxo do clique em "Cancelar" até o gateway de pagamento, com as bifurcações dos três sistemas.
- [x] Feito: o script `extractor-ts/extract.mjs` (com `lib/`), testado com `node --test` (49 testes, fixture `loja-web`); no backend, `NodeRuntime`, `TypeScriptExtractor` (pelo `ProcessRunner`, com timeout) e o `CrossSystemAnalyzer` com o primeiro trecho Angular. O `typescript` vem do repositório analisado (ADR-005), e o pacote leva só o script. O catálogo aceita `tsconfig.json` e `tsconfig.*.json` e lê `.ts` e `.html`; sem Node, a API responde `ANGULAR_UNAVAILABLE` e o `/api/health` diz `angular: false`.
- [x] Tela: a moldura e o painel dizem a linguagem do trecho ("Angular" ou ".NET"); com o primeiro sistema Angular e outros depois, ele também ganha moldura. O formulário troca o exemplo do ponto de entrada quando o caminho é um `tsconfig` e avisa quando falta o Node.
- [x] CI: job `extrator-ts` no workflow de PR, e o `npm ci` do `extractor-ts` antes dos testes do backend no PR e na release (o teste de integração roda o Node de verdade).
- [x] Documentação para o cliente: `README.md`, `docs/pacote/README.md` e `visao.md` (a decisão "Só .NET no início" revista pela ADR-005).
- [x] Guardas onde o Angular ainda não entra: validação da mudança, prova de proposta que não é HTTP e as ferramentas do MCP que abrem a solution respondem que o Angular não é lido ali, em vez de tentar abrir um `tsconfig` no MSBuild.
- [ ] Leitor de template: `@else` não nega a condição do `@if`, e `@switch`, `ng-template` e diretivas próprias ficam fora; só vale o primeiro elemento que dispara o método.
- [ ] Interface com várias implementações no Angular não consulta os providers: vira não resolvido com os candidatos.

## Fase 27: visão consolidada em Mermaid, editável `[x]` (pedido do dono em 2026-10-30; não depende da Fase 25)

**Status: concluída em 2026-10-30.** Prints em `docs/telas/fase-27/` (levantamento do Mirante, repositório público).

O grafo da tela mostra cada método, bloco e chamada, e o export Mermaid da Fase 12 (`core/graph/export.ts`) só copia esse mesmo grafo em texto. O dono quer outra coisa: uma visão consolidada, de leitura de negócio, com poucos passos em frase ("Usuário abre o detalhe do pedido", "Pedido já enviado?", "API cria o estorno"), renderizada dentro do Rastro, com o texto do Mermaid editável e, principalmente, as cores.

O exemplo que o dono mandou vem de um sistema privado e não entra no repositório: testes, documentação e prints usam a loja fictícia (ADR-004). Só o código que monta a visão é público.

**Geração (determinística, sem IA):**
- [x] O grafo vira um `flowchart` consolidado: ficam a entrada, as bifurcações (com o texto de cada ramo), as chamadas externas e HTTP, os `throw` e os retornos antecipados, e os métodos que têm regra escrita. Métodos de passagem (que só repassam a chamada) somem e a ligação atravessa.
- [x] O texto do passo vem da regra do nó (`NodeRule`) quando existe e, senão, do nome legível da Fase 23 (`core/graph/reading.ts`).
- [x] **Id estável no Mermaid:** derivado do id do nó, não da posição na lista (o export atual usa `n0`, `n1`). Assim a cor e o texto editados continuam no passo certo quando o levantamento é refeito.
- [ ] Com a Fase 25, um `subgraph` por sistema; antes dela, o fluxo inteiro num bloco só. (Entra na Fase 25.)

**Renderização:**
- [x] A biblioteca `mermaid` entra como dependência do front, empacotada no build (nada de CDN: o diagrama nunca sai da máquina) e carregada só quando a visão é aberta, para não pesar nas outras telas.
- [x] Segurança: `securityLevel: 'strict'`, sem `click` nem HTML no rótulo. O texto vem do código analisado e da edição do usuário, então o SVG passa pela sanitização antes de entrar na página.
- [x] Erro de sintaxe na edição mostra a mensagem e a linha, e a prévia mantém o último desenho válido.

**Edição:**
- [x] Editor do texto ao lado da prévia, que se atualiza enquanto o usuário digita (com atraso curto).
- [x] **Cores:** clicar num passo da prévia abre a escolha de cor (fundo, borda e texto). A escolha vira `classDef` e `class` no próprio texto do Mermaid, que continua sendo a única fonte. As sugestões saem dos tokens das paletas do tema; o seletor livre aceita qualquer cor.
- [x] Estilo por tipo de passo (todas as bifurcações, todas as chamadas externas) num clique, além do estilo de um passo só.
- [x] Desfazer e refazer na edição.
- [x] A versão editada fica salva no levantamento, com o commit de onde foi gerada. "Gerar de novo" pede confirmação pelo diálogo do tema e mantém as cores e os textos dos passos que ainda existem (pelo id estável); passo que sumiu do código sai, e a tela diz quantos.

**Exportação:**
- [x] Copiar o Mermaid, baixar `.mmd`, SVG e PNG da visão consolidada, com as cores editadas.

**Aceite:**
- [ ] Na fixture da loja (as APIs fictícias nascem na Fase 25), a visão consolidada do cancelamento do pedido sai com as bifurcações e as chamadas externas, sem os métodos de passagem, e o mesmo grafo dá sempre o mesmo texto.
- [x] Mudar a cor de um passo e de um tipo de passo, salvar, refazer o levantamento e gerar de novo: as cores continuam.
- [x] Texto com `<script>` ou `click` num rótulo não executa nada (teste do front).
- [x] A visão só carrega a biblioteca `mermaid` quando aberta (conferido no build pelos chunks).
- [x] Feito: `core/graph/consolidated.ts` (geração, id por hash FNV-1a do id do nó, estilo por passo e por tipo, refazer sem perder a edição), `core/mermaid-render.ts` (Mermaid 11 em modo `strict`, carregado sob demanda) e a página `pages/diagram/` na rota `surveys/:id/visao`, com o link "Visão consolidada" na barra do fluxo. No backend, a tabela `survey_diagrams` (migration `VisaoConsolidada`) e as rotas `GET`, `PUT` e `DELETE api/surveys/{id}/diagram`.
- [x] **Edição que acompanha o levantamento novo:** refazer o levantamento cria outro levantamento, então o `GET` do diagrama, sem diagrama próprio, devolve o salvo mais recente de um levantamento anterior do mesmo repositório e ponto de entrada (`fromSurveyId`). A tela gera o texto do grafo antigo para saber o que o dono editou de fato, junta com o gerado do grafo atual e avisa quantos passos editados saíram.
- [x] **Defeito achado no uso:** um `return` dentro de um método de passagem encerrava o fluxo inteiro, e o resto do desenho ficava solto. Agora ele encerra só aquele método e segue para o passo seguinte de quem chamou.
- [x] A barra e o estado de página (voltar, título, dados, ações) subiram para o tema (`theme/_page.scss`), usados pelo fluxo e pela visão consolidada.
- [x] Levantamento de UX da tela nova ([`plano-ux-2026-10-30-visao-consolidada.md`](../frontend/plano-ux-2026-10-30-visao-consolidada.md)): os achados de risco baixo e médio entraram na fase (escolha do passo pelo teclado, painel de cor flutuante, zoom da prévia, erro que não some, um botão primário só).
- [ ] **Alto risco, espera aprovação do dono (D15):** trocar o texto de ajuda do link "Visão consolidada" ("O fluxo todo num diagrama Mermaid editável") por algo sem jargão, como "Um desenho único do fluxo, que você pode editar e exportar", e deixar "Mermaid" só nos botões de exportação.

## Fase 28: a visão consolidada entra no fluxo `[x]` (pedido do dono em 2026-10-30, no uso da 0.2.0)

**Status: concluída em 2026-10-30.** Prints em `docs/telas/fase-28/` (loja fictícia).

O dono usou a visão consolidada da Fase 27 e achou três problemas: o zoom é difícil (a prévia só rola, e o zoom muda a largura em passos de 25%); clicar num passo só abre a cor, sem o contexto que as outras visões dão no painel do passo; e ele esperava a visão como um desenho a mais do fluxo, como já são o horizontal, a linha do tempo e a árvore, e não como uma tela à parte.

**Desenho a mais do fluxo:**
- [x] O botão que troca o desenho passa por quatro: horizontal, linha do tempo, árvore e consolidado (Mermaid), e volta ao horizontal. A escolha fica guardada no navegador, como as outras.
- [x] No desenho consolidado, clicar num passo escolhe o mesmo passo do grafo e abre o painel do passo (código, regra, ligações, anotação), como nas outras visões. O passo escolhido no painel (ou pela busca) acende no desenho e, se estiver fora da vista, o desenho vai até ele.
- [x] O desenho usa a edição salva da visão (cores e textos do dono) e, sem edição, o gerado do fluxo. Um botão leva à tela de edição da Fase 27, que continua sendo onde se mudam o texto e as cores.
- [x] Na edição do fluxo (Fase 7) e na comparação de levantamentos (Fase 12) o desenho é o do grafo, que mostra o rascunho e as diferenças; o consolidado volta quando elas acabam.
- [x] O link "Visão consolidada" da barra passa a trocar o desenho do fluxo, no lugar de abrir a outra tela.

**Zoom e movimento, nas duas telas:**
- [x] Um palco comum para o SVG do Mermaid: arrastar o fundo move o desenho; a roda do mouse (e a pinça do touchpad) aproxima e afasta em volta do cursor; botões de aproximar, afastar, enquadrar e 100%, como os do grafo. O desenho abre enquadrado e não perde o zoom quando o texto muda.

**Contexto na tela de edição:**
- [x] Com um passo escolhido, o painel de cor ganha "Ver no fluxo", que abre o fluxo com aquele passo escolhido e o painel do passo aberto (parâmetro `passo` na rota do fluxo).

**Aceite:**
- [x] Testes do palco (arrastar move, roda dá zoom em volta do cursor, enquadrar cabe na vista), do desenho consolidado no fluxo (clique escolhe o nó certo do grafo, inclusive passo repetido; seleção de fora acende o passo) e da troca de desenho com quatro estados.
- [x] Verificação no navegador com clique de verdade, num repositório público.
- [x] Feito: `pages/diagram/diagram-stage.component.ts` (o palco, nas duas telas), `pages/survey/consolidated-view.component.ts` (o desenho no fluxo), `core/diagram-source.ts` (a edição salva, herdada ou o gerado, igual nas duas telas), `LayoutDirection.Consolidated` com a escolha guardada em `core/graph/layout.ts`, e `nodeOfStep` em `core/graph/consolidated.ts`. A coluna de botões do canto subiu para o tema (`.canvas-tools`), e o botão que liga e desliga ganhou o estado ligado no tema.
- [x] **Achados na verificação:** no consolidado, clicar num passo com o painel recolhido não mostrava contexto nenhum; agora o clique abre o painel. O "Ver somente este fluxo" vale também no consolidado: o desenho é o do recorte, com as cores do dono nos passos que ficam. Fluxo alto abria enquadrado inteiro em 25%, ilegível; agora abre na largura, a partir do topo, e o ⤢ continua enquadrando tudo.

## Fase 29: issues dos extratores `[x]` (abertas pelo dono em 2026-10-30)

- [x] **#30, monorepo Angular:** o TypeScript e o nome do projeto são procurados da pasta do `tsconfig` escolhido até a raiz do repositório, sem sair dela. Antes, o extrator só olhava a raiz, e o app numa subpasta (`frontend/`) falhava com "rode o npm install". Teste EXT-TS-026; ADR-005, README e README do pacote atualizados.
- [x] **#31, Refit como chamada HTTP entre sistemas:** a chamada a um método de interface com `[Get]`, `[Post]`, `[Put]`, `[Patch]`, `[Delete]`, `[Head]` ou `[Options]` do namespace `Refit` vira um nó `h:` com verbo e template do atributo, como o `HttpClient` (`{id}` e `{**caminho}` viram o buraco `{}`; query e endereço base saem). O atributo é reconhecido pelo símbolo (namespace `Refit`); sem a dll resolvida, vale o atributo sem símbolo quando o arquivo tem `using Refit` ou o nome qualificado. Sem as chamadas HTTP ligadas, vira nó externo, nunca "sem implementação". Testes: `EXT-REFIT-001` a `EXT-REFIT-006`, `INF-REFIT-001` a `INF-REFIT-003`.
- [x] **#32, seguir a abertura de modal:** `MatDialog.open(Componente)` e `Dialog.open(Componente)` do CDK (identificados pelo tipo resolvido, não pelo nome da variável) abrem o galho "abre o modal Componente", com os métodos que o template do modal (inline ou `templateUrl`) liga a eventos como passos "ação do usuário no modal" (arestas inferidas), e o `afterClosed()`/`closed` segue como continuação. Respeita `--depth` e não entra em laço se o modal abre a si mesmo. Testes: EXT-TS-090 a EXT-TS-097 (os IDs 030 a 033 já eram do percurso). Fica fora: serviço próprio que repassa para o `MatDialog`.

## Correção da etiqueta "banco" `[x]` (pedido do dono em 2026-11-04)

- [x] A regra marcava como banco qualquer nome com "Repository" no meio, e `RepositoryCatalog` e `RepositoryConfigFile`, que tratam de pastas e de configuração, ganhavam a etiqueta. Agora "Repository" só vale no fim do nome da classe (`OrderRepository`, `IRepository<T>`, `OrderRepositoryBase`). A etiqueta continua sendo uma leitura pelo nome: uma classe `GitRepository` ainda ganha "banco".

## Nomes em repositório público `[x]` (pedido do dono em 2026-11-04)

- [x] Hook `nomes-publicos.mjs`: `git commit` e `gh pr create` neste repositório são recusados se a mensagem, o título, o corpo ou as linhas adicionadas citarem uma pasta vizinha ou um termo da lista privada, se houver `Co-authored-by` ou se o e-mail do git não for o noreply do GitHub. Autorizado pelo dono, o nome entra numa lista fora do repositório. Testes `HOOK-NOMES-001` a `011`.
- [ ] O hook só protege sessões do Claude Code: um commit feito à mão ou em outra máquina sem o hook passa. Falta o mesmo cuidado no CI, com a lista de nomes em secret.
- [ ] Reescrever o histórico da `main` para tirar as linhas `Co-authored-by` já publicadas: autorizado pelo dono, à espera da execução, porque o controle de permissões recusou o comando.
- [ ] Demais achados do levantamento de governança de 2026-11-04: verificador público (raiz e lista vazia), título do PR no CI, testes de governança no CI, `deny` de comandos irreversíveis e regras contraditórias.

## Mapa do fluxo, regras e perguntas (Fases 30 a 34) (pedido do dono em 2026-11-04)

O dono usou o Rastro num fluxo real de ponta a ponta (tela Angular, duas APIs .NET e um CRM fora do código) e sentiu falta de um nível acima dos desenhos que existem. A linha do tempo, a árvore e o consolidado mostram o fluxo passo a passo; falta a visão de quem chega agora, no nível de um diagrama C2: por quais sistemas a funcionalidade passa, o que cada um faz em poucos blocos, o que decide o caminho e o que volta para o usuário. A partir dali, clicar num bloco leva ao detalhe só daquele trecho.

Na mesma conversa, o dono pediu que o Rastro responda às perguntas que um TL, um Staff ou um gerente fariam ("dá para cancelar depois do status X?", "o que fica pela metade se a outra API cair?"), primeiro com o que o código prova e, com IA ligada, em pergunta livre.

O protótipo aprovado usa dados fictícios e fica fora do repositório. Testes, documentação e prints usam a loja fictícia (ADR-004).

**Decisões do dono (2026-11-04):**
- **O mapa é mais um desenho do fluxo**, como decidido na Fase 28 para o consolidado: entra no botão que troca o desenho, não numa tela à parte.
- **Bloco de passo:** os métodos chamados direto pela entrada de cada trecho (profundidade 1), com o que eles chamam no mesmo sistema recolhido dentro do bloco.
- **Chamada repetida:** a mesma rota chamada de dois lugares vira duas pontes, uma para cada lugar.
- **Decisão no mapa:** só a que muda o desfecho em pelo menos um dos ramos (retorna, lança exceção ou chama outro sistema). Uma bifurcação que só registra log fica dentro do bloco.
- **Núcleo sem IA (ADR-001):** mapa e regras são determinísticos, no `Rastro.Core`. A IA só entra nas perguntas (Fase 33) e sempre com fonte.

## Fase 30: mapa do fluxo, núcleo e API `[x]`

**Status: concluída em 2026-11-04.** Só backend; a tela entra na Fase 31.

**Modelo (`Rastro.Core/Graph/FlowMap.cs`):**
- [x] `FlowMap`: faixas, blocos, ligações e caminhos, mais o aviso de corte quando o limite de caminhos é atingido (`PathsTruncated`).
- [x] `MapLane`: um sistema do levantamento (o repositório do primeiro trecho e os da costura) e a faixa "fora do código", que junta os nós externos e as chamadas HTTP sem destino resolvido. Ids fixos `:principal` e `:fora`, que não colidem com nome de repositório.
- [x] `MapBlock`: tipo (`MapBlockKind`: entrada, passo, decisão, fora do código), faixa, ordem, título (o rótulo do nó, ou a condição na decisão; o front aplica o nome legível da Fase 23), o nó que dá nome ao bloco, símbolo, local no código, os ids dos nós que o bloco recolhe e, na decisão, a condição e os desfechos.
- [x] `MapOutcome`: o texto do ramo (then, else, case), o primeiro bloco do ramo, se o ramo encerra o fluxo (`return` ou `throw`) e se encerra com falha (`throw`). O `if` sem `else` ganha o desfecho "else" vazio, para o caminho em que a condição é falsa existir.
- [x] `MapLink` no lugar da `MapBridge` planejada: uma lista só de ligações, com o tipo (`MapLinkKind`: sequência, desfecho, chamada), o texto do ramo e o `HttpCall` quando a chamada é HTTP. A tela desenha todas as setas a partir dela.
- [x] `MapPath`: blocos na ordem de execução, as escolhas feitas em cada decisão (`MapChoice`) e se termina em falha; no máximo 8, os sem falha primeiro.

**Montagem (`FlowMapBuilder.Build(FlowGraph)`), determinística:**
- [x] Faixa por `FlowNode.System` (nulo é o primeiro trecho), na ordem em que o fluxo entra em cada sistema; fora do código por último.
- [x] Bloco de entrada: o `EntryNodeId` e cada destino resolvido de uma aresta com `Http`.
- [x] Bloco de passo: cada método chamado pelo trecho; o que ele alcança no mesmo sistema vira `NodeIds` do bloco, e as chamadas para outro sistema ou para fora saem dele como ligações.
- [x] **Método transparente (descoberto ao montar):** com profundidade 1 pura, o controller que só repassa para um serviço virava um bloco único com o fluxo inteiro dentro. O método que orquestra outros (chama método ou decide) fica transparente, e os passos dele sobem para o mapa, quando é o único método que o pai chama (passagem) ou quando passa de um terço dos nós do trecho (mínimo de 12 nós).
- [x] Decisão promovida pela regra do desfecho: um ramo tem `return` ou `throw` no próprio nível ou alcança outro sistema ou fora do código. Chamada de log não conta, porque o extrator já não faz nó externo de `Microsoft.Extensions.Logging`.
- [x] Fora do código: um bloco por nó externo (`x:`) ou chamada HTTP sem destino (`h:`), com uma ligação de chamada para cada lugar que o chama.
- [x] Caminhos por enumeração das escolhas (odômetro): o fim de outro sistema volta para quem chamou e não encerra o caminho.
- [x] O mesmo grafo dá sempre o mesmo mapa (arestas por `Order` e por id; aresta removida no rascunho não entra). Método que chama a si mesmo não entra em laço.

**API:**
- [x] `GET api/surveys/{id}/map`: o mapa do levantamento; levantamento inexistente ou sem grafo devolve 404, como as outras rotas do grafo.

**Aceite:**
- [x] Testes do construtor (CORE-MAP-001 a 012) com o grafo da loja montado à mão (`api-pedidos` e `api-pagamentos`, como na Fase 25): faixas na ordem, serviço transparente, decisão que lança exceção com desfecho de falha, `if` que não muda o desfecho fora do mapa, chamada do estorno com verbo e rota, externo e HTTP sem destino na faixa de fora, `switch` do meio de pagamento com um desfecho por `case`, os três caminhos com o de falha por último, corte em 8 caminhos, mesmo mapa para o mesmo grafo, entrada inexistente e método recursivo.
- [x] Testes da rota (API-MAP-001 e 002).
- [x] Teste de arquitetura verde: nada de IA no núcleo.
- [ ] Conferir o mapa num levantamento real grande (com os desenhos da Fase 31), principalmente o limite de um terço que deixa um método transparente.

## Fase 31: o mapa como desenho do fluxo `[x]` (depende da Fase 30)

**Status: concluída em 2026-11-04**, com os prints e o levantamento de UX pendentes (abaixo).

- [x] O botão que troca o desenho passa a ter cinco estados: horizontal, linha do tempo, árvore, consolidado e mapa (`LayoutDirection.Map = 4`). Na edição e na comparação, o botão pula o consolidado e o mapa, que mostram o grafo inteiro e não o rascunho.
- [x] Faixas por sistema em colunas, blocos posicionados pela ordem do fluxo (`core/graph/flow-map.ts`, `placeRows`: a linha do bloco é a maior linha de quem chega a ele, mais 1; o bloco chamado de outra faixa fica na linha de quem chama; dois blocos nunca dividem faixa e linha) e ligações em SVG, com a chamada tracejada e "VERBO rota" no rótulo. Até 640px, uma coluna só, com o nome da faixa no bloco.
- [x] Seletor de caminho ("N. desfechos escolhidos", com a marca de falha) e "Todos"; o caminho acende blocos e ligações com a cor da trilha e apaga o resto. Clicar num desfecho, na ligação ou no painel, escolhe o caminho dele. Aviso quando há mais caminhos que os mostrados.
- [x] Clicar num bloco escolhe o nó dele no grafo (o painel do passo abre como nas outras visões) e abre o painel do bloco: os passos que ele recolhe com arquivo e linha, os desfechos, as chamadas que saem dele e anterior e seguinte no caminho escolhido (botões e setas do teclado; Esc limpa a seleção pelo atalho da página).
- [x] "Ver só este trecho": o recorte que existe aceita um nó, então ele recebe o nó que dá nome ao bloco, e a página volta ao desenho horizontal para mostrar o recorte (o mapa é sempre do grafo inteiro).
- [x] Testes: `flow-map.spec.ts` (posição, caminhos, rótulos) e `flow-map-view.component.spec.ts` (caminho, desfecho, bloco, anterior e seguinte, recorte, aviso de corte, erro, vazio, carregando); troca de desenho com cinco estados.
- [ ] Recorte com todos os `NodeIds` do bloco: pede o recorte por conjunto de nós.
- [ ] Prints em `docs/telas/fase-31/` e levantamento de UX da tela nova (precisa do Rastro rodando com a loja fictícia).

## Fase 32: regras do fluxo `[x]` (depende da Fase 30)

**Status: concluída em 2026-11-04**, no mesmo commit da Fase 33 (as duas dividem a rota do controller e o painel do mapa).

- [x] `FlowRuleExtractor` (núcleo, sem IA): cada decisão do mapa vira uma regra com a condição, o efeito (`RuleEffect`: bloqueia, quando um ramo encerra com `return` ou `throw`; efeito colateral, quando um ramo chama outro sistema ou fora do código; permite, quando só escolhe o caminho), o texto gerado ("Se X, encerra o fluxo com exceção.", "Quando meio é Cartao, chama ...") e a fonte (nó, bloco, faixa, arquivo e linha). A regra do nó (`NodeRule`, Fase 6) tem precedência sobre o texto gerado e vem marcada.
- [x] A mesma condição em sistemas diferentes (sem `this.`, espaços e maiúsculas) vira uma regra só, marcada como duplicada, com uma fonte por sistema. No mesmo sistema, dois `if` iguais continuam sendo duas regras.
- [x] `GET api/surveys/{id}/rules` e a aba "Regras" no painel do mapa, filtrável por efeito, com selo de letra e cor; clicar na fonte escolhe o bloco.
- [x] Testes CORE-RULE-001 a 006 e API-MAP-003; no front, filtro e fonte clicável.

## Fase 33: perguntas sobre o fluxo `[x]` (depende das Fases 30 e 32; IA opcional)

**Status: concluída em 2026-11-04.**

- [x] **Sem IA:** `FlowQuestions.Suggest` monta perguntas por papel (`QuestionRole`) a partir do mapa e das regras: quando o fluxo é recusado, que efeitos tem fora do código, o que acontece se cada chamada falhar (diz se o bloco tem `try/catch`), onde uma regra duplicada está implementada, por quais sistemas passa e quantos caminhos terminam em erro. `GET api/surveys/{id}/questions`.
- [x] **Com IA (provedor):** `POST api/surveys/{id}/ai/ask` (`QuestionAdvisor`). A IA recebe a pergunta, o mapa, as regras e até 8 trechos de código das entradas e decisões, marcados como dado. A resposta passa pela conferência do núcleo (`FlowQuestions.Verify`): fonte que não existe no grafo sai, e resposta sem fonte válida vira "sem resposta no código levantado". A IA nunca carimba "extraída" (só o Rastro faz isso).
- [x] **Decisão:** a pergunta livre usa o uso "Sugestões" da configuração, sem flag nova, para não criar migration nem mudar a tela de configurações. Se o dono quiser um uso próprio, vira item novo.
- [x] Ferramentas do MCP `get_flow_map` e `get_flow_rules` (no lugar dos nomes `rastro_mapa` e `rastro_regras` planejados, para seguir o padrão em inglês das outras ferramentas); as instruções do MCP pedem a resposta citando os nós.
- [x] Sem IA ligada (ou sem o uso "Sugestões"), a tela não mostra a pergunta livre (ADR-001).
- [x] Documentação do cliente: README, README do pacote e `SECURITY.md` dizem o que vai para o provedor numa pergunta e citam as ferramentas novas.
- [x] Testes CORE-ASK-001 a 005, AI-ASK-001 a 003 e MCP-MAP-001 (o mapa e as regras da loja fictícia extraída de verdade, com a chamada do estorno entre os dois sistemas); no front, filtro por papel, selo, lacuna, pergunta livre escondida sem IA, envio e erro por código.
- [ ] Atualizar o contador de tokens da barra logo depois de uma pergunta (hoje só no próximo refresh).

## Fase 34: parâmetros das pontes `[x]` (depende da Fase 30)

**Status: concluída em 2026-11-04.** A parte da tela entrou no commit das Fases 32 e 33 (mesmo painel).

- [x] `HttpCall` ganha `Fields` (campos na ordem de declaração, sem repetidos) e `MoreFields` (havia campos que o extrator não leu); os dois são omitidos no JSON quando vazios, e a igualdade compara `Fields` por valor. `RastroSchema.Version` vai de 2 para 3, e os JSON das versões 1 e 2 continuam sendo lidos.
- [x] C#: nos `*AsJsonAsync`, as propriedades públicas do tipo do corpo (tipo anônimo e herança incluídos); no `PostAsync` e afins, só `JsonContent.Create(x)`. Refit: `[Body]` vira as propriedades do tipo, `[Query]` e o parâmetro de rota entram pelo nome, e parâmetro sem atributo segue a regra do Refit (tipo complexo em POST, PUT e PATCH é corpo). `CancellationToken`, `[Header]` e afins ficam fora.
- [x] Angular: as chaves do objeto literal (propriedade, atalho, método); identificador com tipo declarado vira as propriedades do tipo; no `request`, a propriedade `body` das opções.
- [x] Vira `MoreFields`, nunca some em silêncio: espalhamento, chave calculada, corpo `object`, `dynamic`, `any`, primitivo, coleção, `FormData`, `StringContent` e tipo sem propriedades legíveis. GET, DELETE, `null` e objeto vazio não têm campos.
- [x] Os campos atravessam a costura e a proposta (a aresta é copiada com `with`), conferido nos testes da costura.
- [x] O painel do bloco mostra os campos de cada chamada que sai dele e "e outros campos" quando há `MoreFields`; o rótulo da ligação leva o texto no tooltip.
- [x] Testes EXT-FIELDS-001 a 010, CORE-HTTP-017 e EXT-FIELDS-TS-001 a 007, mais as asserções da costura.
- [ ] Ficam de fora: `SendAsync` (continua sem campos), objeto em `[Query]` (entra o nome do parâmetro), `[AliasAs]` e query string escrita na URL.

## Fase 35: mapa enxuto num fluxo real `[x]` (registrada e aprovada pelo dono em 2026-11-04, no uso da 0.4.0)

No primeiro uso da 0.4.0 num fluxo real (uma tela Angular e duas APIs, 344 passos), o mapa deixou de ser um diagrama C2: 145 blocos (75 num sistema só), 45 decisões, 8 caminhos com aviso de corte e 131 perguntas, 127 delas de Staff. O limite de um terço do trecho para deixar um método transparente não segura APIs com muita lógica interna.

- [x] **Sistemas além do segundo salto entram recolhidos:** o sistema de entrada e os que ele chama direto aparecem abertos; a partir daí, cada sistema chamado vira um bloco só (a entrada, com a rota e o "+N" do que esconde), que abre ao clicar e recolhe de novo pelo painel. `MapBlock` ganha `Segment` (a entrada do trecho) e `Depth` (saltos pelo caminho mais curto). A API e o MCP continuam com o mapa inteiro: quem recolhe é a tela (`visibleMap`, em `core/graph/flow-map.ts`). Selecionar um passo escondido (busca, regra, resposta) abre o que for preciso.
- [x] **Mesma rota, um trecho só:** a chamada repetida para a mesma entrada liga ao trecho já montado, sem abrir de novo, e o caminho passa só pela entrada. O mesmo bloco chamando o mesmo destino pela mesma rota é uma ligação só.
- [x] **Sai a lista de caminhos do topo do mapa:** o destaque fica no clique de um desfecho da decisão, com "Limpar o destaque" na barra, e o aviso de corte sai junto. Os caminhos continuam na API e no MCP.
- [x] **Achado na execução:** a API guarda só 8 caminhos, e num fluxo com muitas decisões a maioria dos desfechos não está em nenhum deles; sem a lista, o clique não acenderia nada. O desfecho fora dos caminhos acende o trecho da entrada até o fim daquele ramo (`outcomeTrail`).
- [x] **Perguntas de falha agrupadas:** uma pergunta "o que acontece se X falhar?" por sistema chamado, por tipo fora do código (`DbContext`, e não cada método) e uma para as chamadas HTTP sem destino, listando os lugares que chamam (até 10, e a contagem do resto).
- [x] Testes: `CORE-MAP-012` a `014`, `CORE-ASK-006` a `008`, `WEB-MAP-010` e `012` a `016`, `WEB-MAPV-002` a `005`, `008`, `013` e `017` a `019`. No repositório público, o fluxo mais pesado (`SurveyWorker.ProcessAsync`, 226 nós) ficou com 6 perguntas de Staff.
- [ ] Aceite no levantamento real que originou a fase: depende de rodar o pacote novo nele, porque o repositório público não tem fluxo com três sistemas. A tela com três saltos foi conferida no navegador com um mapa fictício (prints em `docs/telas/fase-35/`).
- [ ] Rótulo da chamada ("POST api/...") passa por cima dos blocos quando a rota é longa. Já acontecia antes desta fase.

**Ideias registradas no uso, sem fase ainda:**
- [ ] Cenários de teste a partir dos caminhos do mapa (Dado/Quando/Então), com os dados que levam a cada caminho.
- [ ] Caminhos sem teste: ligar os testes do repositório aos nós e marcar no mapa o caminho que nenhum teste percorre.
- [ ] Configuração por ambiente: quando um passo depende de um valor do `appsettings.*.json`, mostrar o valor em cada ambiente e avisar quando divergem.
- [ ] Caminho de uma requisição real: ler um log estruturado e acender no mapa o caminho percorrido pelo id de correlação.
- [ ] Comparação de levantamentos (Fase 12) no nível do mapa: blocos, decisões e pontes novos, removidos ou alterados entre duas branches.
- [ ] Extrator de metadados de CRM (fluxos e gatilhos do Salesforce), para "fora do código" deixar de ser parede. Fase grande, com ADR própria.
- [ ] Serviço próprio que repassa para o `MatDialog` (ficou fora da issue #32): o desenho começa no modal e perde as condições do botão que o abre.

## Visão do banco e análise de consulta (Fases 36 a 42) (pedido do dono em 2026-11-05) `[x]`

**Status: EXECUTADO em 2026-11-06.** As Fases 36 a 42 estão na `main` (a última pelo PR #61). O levantamento de UX do fim do plano e as pendências que ficaram estão em [Fim do plano do banco](#fim-do-plano-do-banco-pendências-consolidadas).

O dono pediu duas funcionalidades novas:
- **Feature 1, visão do banco:** tabelas (campos, tipos, nulos, PK, FK, índices), relacionamentos, views e procedures, com um mapa relacional das tabelas.
- **Feature 2, análise de consulta:** receber uma consulta SQL e apontar onde ela tem gargalo. Já existem ferramentas para isso; a ideia é o Rastro ser mais simples e, com a IA plugada, a IA sugerir a melhora.

**Princípios que valem para as seis fases:**
- **Núcleo sem IA (ADR-001):** esquema, mapa relacional e achados da consulta são determinísticos. A IA só propõe a reescrita e o índice, e a proposta passa por conferência do núcleo antes de aparecer.
- **Primeiro pelo código, depois pelo banco:** a fonte padrão é o que já está no repositório (modelo do EF Core, migrations, arquivos `.sql` e projeto de banco). Conectar num banco vivo é opcional, só de leitura, e muda o ambiente do cliente (ADR nova).
- **Ligação com os fluxos:** o diferencial do Rastro não é ser mais um visualizador de banco, é ligar tabela e consulta ao passo do fluxo que as usa.

**Decisões do dono (aprovadas em 2026-11-06, sobre o protótipo navegável da tela):**
- [x] SQL Server primeiro, com o leitor oficial de T-SQL da Microsoft (`Microsoft.SqlServer.TransactSql.ScriptDom`, licença MIT). PostgreSQL entra neste plano, depois do SQL Server (Fase 42).
- [x] Conexão com banco vivo entra, opcional e só de leitura (catálogo e plano estimado). Sem ela, tudo sai do código.
- [x] A visão do banco é uma tela própria por repositório, com duas abas: "Mapa do banco" e "Analisar consulta".

## Fase 36: ADR da visão do banco `[x]`

- [x] [ADR-006](../adr/adr-006-visao-do-banco.md): fontes do esquema (modelo do EF Core e migrations pelo Roslyn sem rodar o código do cliente, `.sql` e projeto de banco pelo leitor de SQL e, opcional, banco vivo), cada item com a fonte e a divergência marcada; SQL Server primeiro e PostgreSQL na Fase 42, com o modelo e o extrator de `.sql` sem amarrar ao dialeto; o que sai da máquina e o que é guardado.
- [x] Conexão viva: só leitura, nunca os dados das tabelas, comandos fixos ao catálogo, plano estimado sem executar e com a consulta conferida antes pelo leitor de SQL (uma instrução, sem `SET`, `EXEC` nem DDL), timeout, string de conexão cifrada por DataProtection no banco local, nunca na resposta, no log nem na IA. **Implementada na Fase 40**, a primeira que precisa dela.
- [x] `visao.md`, `SECURITY.md` e `CLAUDE.md` (segurança e lista do ambiente do cliente) atualizados. O README e o README do pacote mudam quando o código entrar (Fase 37 em diante).

## Fase 37: esquema pelo código (feature 1, núcleo e API) `[x]` (depende da Fase 36)

- [x] Modelo no `Rastro.Core` (`Database/DbSchema`): tabela, coluna (tipo, nulo, padrão, identidade), chave primária, chave estrangeira (colunas, tabela de destino, ação ao apagar), índice (único, colunas, inclusão), view (colunas e tabelas que ela lê) e procedure (parâmetros e tabelas que ela lê e grava), cada item com a fonte (`SchemaSource`: tipo, arquivo e linha). O dialeto é um campo (`SqlDialect`: SQL Server e PostgreSQL), e o tipo fica como o banco escreve.
- [x] Extrator do EF Core pelo Roslyn, só pela árvore de sintaxe, sem compilar nem rodar o código do cliente: `DbContext`, `DbSet`, atributos, `OnModelCreating`, `IEntityTypeConfiguration`, as convenções do EF (chave, chave estrangeira, nome da tabela, tipo por convenção do SQL Server, identidade) e o `UseSnakeCaseNamingConvention`.
- [x] **Migrations também são fonte:** o `Up` de cada migration, na ordem do id, aplicado num estado só (`CreateTable`, `AddColumn`, `AlterColumn`, `DropColumn`, `RenameColumn`, `CreateIndex`, `AddForeignKey` e o SQL de `migrationBuilder.Sql`). O snapshot e o `.Designer.cs` ficam de fora.
- [x] Extrator de `.sql` e de projeto de banco pelo leitor de T-SQL (`ScriptDom` 180.140.0, MIT, no `Rastro.Extractor` e dentro do pacote): `CREATE TABLE`, `ALTER TABLE ... ADD CONSTRAINT`, `CREATE INDEX`, `CREATE VIEW` e `CREATE PROCEDURE`. Atrás de `ISqlSchemaReader`, um leitor por dialeto: o PostgreSQL entra na Fase 42 como mais um.
- [x] Divergência entre fontes (`DbSchemaMerger`): tipo, nulo, chave primária e coluna que existe no modelo e não na migration (ou o contrário). A coluna divergente fica sem tipo (ou sem nulo), e a divergência mostra cada versão com a fonte.
- [x] `GET api/repositories/{nome}/schema` (pela única porta de disco, `RepositoryCatalog.SourceFiles`, sem `bin`, `obj` e `node_modules`) e a ferramenta MCP `get_db_schema` (o esquema inteiro ou uma tabela), com a instrução no `McpInstructions`. README e README do pacote atualizados.
- [x] Testes com a loja fictícia `Fixtures/LojaBanco` (os dados do protótipo: clientes, pedidos, itens com PK composta, pagamentos com FK sem índice, produtos vindo de `.sql`, tabela sem PK, views, procedure e o `status` com 20 no modelo e 30 na migration): `EXT-DB-001` a `013`, `CORE-DB-001` a `007`, `API-DB-001` e `002` e `MCP-DB-001`.
- [x] Índice que o EF cria por convenção em cada chave estrangeira: deduzido do modelo e marcado (`DbIndex.Convention`) na Fase 38. Só fica quando a tabela não tem migration nem `.sql`; com eles, a FK que eles criam sem índice vira achado.
- [ ] Argumento posicional nas migrations e configuração em método auxiliar (`ConfigurarPedido(modelBuilder)`) não são lidos; o EF gera argumentos com nome, então só código escrito à mão sofre.
- [ ] Divergência de chave estrangeira e de índice entre fontes (hoje só a primeira fonte fica, sem marcar).

## Fase 38: mapa relacional e tela do banco (feature 1, tela) `[x]` (depende da Fase 37)

- [x] Tela própria por repositório, `/repositorios/{nome}/banco` ("Mapa do banco"), com entrada pelo link "Ver o mapa do banco" no levantamento novo e pelo "Banco" na barra do levantamento, troca de repositório na barra e a promessa "Lido do código. Nenhum banco é consultado". A aba "Analisar consulta" do protótipo entra com a Fase 40, para não deixar aba morta.
- [x] Mapa relacional no desenho do Rastro (`core/database/db-map.ts`): tabelas como blocos com PK e FK marcadas (texto além da cor), em colunas pela FK (quem é apontado à esquerda), com a seta saindo da linha da coluna da FK até a chave de destino e a cardinalidade no meio (1 : N, 1 : 1). A tabela de ligação aparece no painel como N para N. Tipo divergente marcado no bloco. Zoom de 50% a 150%.
- [x] Lista com busca (por nome e por campo) de tabelas, views e procedures; painel da tabela com fontes, campos (tipo, nulo, chave, identidade, padrão), índices (com o selo "convenção do EF"), relações clicáveis (para onde aponta, quem aponta para ela, ação ao apagar, views e procedures que a usam), divergência entre fontes e achados sem IA. A view e a procedure escolhidas acendem as tabelas que leem e gravam.
- [x] Recorte por tabela: a tabela escolhida e as vizinhas até 1, 2 ou 3 saltos, com a contagem do que ficou fora.
- [x] Exportar o que está no mapa (o recorte, se houver) em Mermaid `erDiagram` (copiar e baixar `.mmd`), PNG e SVG.
- [x] **Melhorias propostas que entraram:** achado "chave estrangeira sem índice" (`SchemaFinding`, só quando a migration ou o `.sql` cria a FK sem um índice que comece pelas colunas dela; o índice da convenção do EF não dá falso positivo) e a marca "pessoal" pelo nome da coluna (`PersonalData`, palavra inteira: CPF, e-mail, telefone, nascimento, endereço, senha; "nome" fica de fora). Os dois também no texto do `get_db_schema`.
- [x] Testes: `EXT-DB-014` a `016`, `CORE-DB-008` e `009`, `MCP-DB-001` (achados e dado pessoal), `WEB-DB-001` a `008` e `WEB-DBV-001` a `008`. Backend 455/455 e frontend 290/290.
- [x] Prints em `docs/telas/fase-38/` (loja fictícia, API local com `RASTRO_HOME` temporário) e levantamento de UX em [`plano-ux-2026-11-06-tela-do-banco.md`](../frontend/plano-ux-2026-11-06-tela-do-banco.md): os achados de risco baixo e médio entraram na fase.
- [x] (UX, risco alto) Entrada "Banco" no cabeçalho do Rastro, ao lado das configurações, sem depender de escolher o repositório antes. Feito na repaginação de UX, Fase C (2026-11-06).
- [ ] Banco grande: com centenas de tabelas, o desenho fica largo (colunas de 8 tabelas). Avaliar enquadrar na tela e um minimapa quando aparecer um caso real.

## Fase 39: banco nos fluxos `[x]` (depende da Fase 37)

- [x] O passo diz qual tabela lê ou grava (`FlowNode.Db`, `DbAccess`: tabela ou procedure, operação e linha), pelo `DbSet` (ou `Set<T>`) e pelo método do EF da cadeia (consulta, inclusão, alteração, exclusão, `ExecuteUpdate` e `ExecuteDelete`), pelo `Add`, `Update` e `Remove` do `DbContext` e pela procedure com `EXEC` em `FromSql`, `ExecuteSql` e `SqlQuery` (execução). `DbAccessInspector` no `Rastro.Extractor`, sem IA. A tabela sai do esquema do repositório inteiro (`ExtractionOptions.Schema`, pelo `DbSchemaService` e pela porta única de disco), ligada à entidade por `DbTable.Entity`; sem esquema, fica o nome do `DbSet`. O passo com EF ganha a etiqueta "banco" mesmo que o nome não diga, e o painel do passo mostra "No banco" com o link para a tabela no mapa (`?tabela=`).
- [x] No painel da tabela e da procedure, "Fluxos que usam esta tabela" e "Fluxos que chamam esta procedure": a operação, o fluxo e o passo (link para `/surveys/{id}?passo=`), do levantamento mais novo de cada método, só o trecho do próprio repositório. Rota nova `GET api/repositories/{nome}/schema/usage` (`DbUsageReport`: usos e achados). Levantamento anterior à fase não tem a informação, e o painel diz isso.
- [x] Achados sem IA (categoria "Banco de dados", com `Finding.Target` para a tela do banco): consulta dentro de laço (N+1, direta ou por um método do fluxo que consulta; a coleção do `foreach` não conta), `ToList` antes do filtro (na cadeia ou na variável que guarda a lista), leitura sem `AsNoTracking` só em método que não grava e sem projeção, e procedure por SQL cru (avisa quando ela não está nos `.sql`). O prompt de refatoração ganhou a orientação e o critério de aceite de cada um.
- [x] Testes: `EXT-DBF-001` a `007` (fixture `LojaFluxo`, com um pedaço do EF Core nos mesmos nomes), `API-DB-003`, `WEB-DBF-001` e `002` e `WEB-DBV-009` a `011`. Backend 463/463 e frontend 295/295.
- [x] Prints em `docs/telas/fase-39/` (loja fictícia, dois levantamentos de verdade pela API local com `RASTRO_HOME` temporário) e levantamento de UX em [`plano-ux-2026-11-06-tela-do-banco.md`](../frontend/plano-ux-2026-11-06-tela-do-banco.md) (seção da Fase 39).
- [ ] Escrever a tabela no próprio bloco do mapa do fluxo e no nó do grafo. Hoje: a etiqueta "banco" com a dica e o rótulo de acessibilidade ("Lê pedidos") e o painel do passo.
- [ ] Dapper e ADO.NET: a tabela pelo texto do SQL (leitor de T-SQL), como a procedure.
- [ ] Alteração por rastreamento (entidade lida, alterada e gravada no `SaveChanges`) aparece como leitura; ligar a escrita à tabela pela entidade alterada.

## Fase 40: análise de consulta sem IA (feature 2, núcleo, API e tela) `[x]` (depende da Fase 37)

Dividida em dois PRs: 40a (análise pelo código) e 40b (banco vivo).

### Fase 40a: análise pelo código `[x]`

- [x] Entrada: a consulta colada na tela ou vinda de um passo do fluxo (o passo com SQL cru literal, `FromSql`, `FromSqlRaw`, `ExecuteSqlRaw` e `SqlQuery`, guarda o texto em `DbAccess.Sql`, com `{0}` e os buracos da interpolação trocados por `@p0`; o painel do passo ganha "Analisar a consulta") e o repositório, para cruzar com o esquema.
- [x] Achados determinísticos pelo leitor de T-SQL (`TSqlQueryAnalyzer` no `Rastro.Extractor`, atrás de `ISqlQueryAnalyzer`, um por dialeto; modelo `QueryAnalysis` no `Rastro.Core`), cada um com a gravidade, o trecho (posição e tamanho no texto), a linha e o motivo: `SELECT *` (com as colunas de dado pessoal), função ou conversão na coluna do filtro (com "e a coluna nem tem índice"), `LIKE '%...'` (com o índice que existe e não ajuda), `OR` entre colunas diferentes, filtro ou junção em coluna sem índice que comece por ela (cruzando com o esquema), junção sem condição (`CROSS JOIN`, vírgula sem ligação no `WHERE`, `ON` sem coluna das duas tabelas), `DISTINCT` numa consulta com junção, subconsulta correlacionada (na lista do `SELECT` e na comparação; `EXISTS` não conta), `ORDER BY` sem `TOP` nem `OFFSET`, `NOT IN` de subconsulta com coluna que aceita nulo e `UPDATE` ou `DELETE` sem `WHERE` (com junção no `FROM`, não conta). Tabela fora do esquema aparece marcada, sem os achados de índice e de nulo.
- [x] `POST api/repositories/{nome}/schema/analyze` (`{ sql }`, até 100 mil caracteres, erro `QUERY_INVALID`) e a ferramenta MCP `analyze_query` (só os achados sem IA; a proposta da IA é da Fase 41), com a instrução no `McpInstructions`. O texto da consulta não vai para o log.
- [x] Tela: abas "Mapa do banco" e "Analisar consulta" (`?aba=consulta`, com `consulta` e `origem` vindos do passo), a consulta com os trechos marcados (sublinhado na cor da gravidade), os achados por gravidade com o rótulo em texto, clique que destaca o trecho, "Tabelas da consulta" com o link para o mapa e "ver no mapa" no achado. Sem botão de IA.
- [x] Testes: `EXT-DBQ-001` a `015` (uma consulta da loja fictícia por achado, a do protótipo, a limpa, o erro de leitura e a tabela fora do esquema), `EXT-DBF-008`, `API-DBQ-001` e `002`, `MCP-DBQ-001`, `WEB-DBQ-001` a `004`, `010` a `018`, `020` a `022` e `030`. Backend 482/482 e frontend 312/312.
- [x] Prints em `docs/telas/fase-40/` (loja fictícia, API local com `RASTRO_HOME` temporário, clique real) e levantamento de UX em [`plano-ux-2026-11-06-tela-do-banco.md`](../frontend/plano-ux-2026-11-06-tela-do-banco.md) (seção da Fase 40a): os achados de risco baixo e médio entraram na fase.
- [ ] `ExecuteSql` e `SqlQuery` com SQL que não é `EXEC` não viram acesso do passo (não há tabela para ligar sem ler o texto); ler a tabela pelo leitor de T-SQL junto com Dapper e ADO.NET (pendência da Fase 39).
- [x] (UX, risco alto) Analisar sozinho quem chega pelo "Analisar a consulta" do passo (UX-DBQ-05). Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.
- [ ] Consulta montada em partes no código (concatenação, `StringBuilder`) não vai para o passo: só o literal.

### Fase 40b: banco vivo `[x]`

- [x] Conexão viva (ADR-006): cadastro da string de conexão por repositório na tela (diálogo "Banco vivo", campo de senha que nunca volta preenchido), cifrada pelo DataProtection com propósito próprio na tabela `live_connections` (migration `BancoVivo`), nunca devolvida na resposta, no log nem para a IA; a tela mostra só o servidor e o banco. Rotas `GET`, `PUT` e `DELETE api/repositories/{nome}/connection` e `POST .../connection/test`, com `AllowedHosts` e `Origin` valendo.
- [x] `Microsoft.Data.SqlClient` 6.1.1 no pacote (com o `System.Security.Cryptography.Pkcs` fixado na versão corrigida), comandos fixos ao catálogo, conexão sem pool, com tempo limite e o nome "Rastro (só leitura)". O catálogo entra como mais uma fonte do esquema (`SchemaSourceKind.LiveDatabase`); banco fora do ar vira nota e o esquema sai do código.
- [x] Plano estimado (`POST api/repositories/{nome}/schema/plan`): `TSqlPlanGuard` confere antes que é uma instrução só, `SELECT`, `INSERT`, `UPDATE`, `DELETE` ou `MERGE`, sem `SET`, `EXEC`, DDL, `GO`, `SELECT INTO`, `OUTPUT INTO` nem `OPENROWSET`, `OPENQUERY` e `OPENDATASOURCE`; as variáveis entram declaradas como texto; `SET SHOWPLAN_XML ON` e o `ShowPlanReader` tiram as operações mais caras (custo próprio), as varreduras, o índice que falta segundo o banco e os avisos. Códigos `CONNECTION_INVALID`, `CONNECTION_MISSING`, `PLAN_NOT_ALLOWED` e `LIVE_DATABASE_ERROR`, com o motivo em pt-BR e nunca a mensagem crua do driver.
- [x] Tela: selo "Banco vivo: servidor/banco, só leitura" e a promessa trocada, o diálogo com testar e remover (confirmação no próprio diálogo) e a recomendação de permissão mínima, e o cartão "Plano estimado pelo banco" na aba de consulta, pedido pelo botão.
- [x] **Correção da ADR-006 descoberta no navegador:** o SQL Server só mostra o plano a quem pode rodar a instrução, então o plano pede `SHOWPLAN` e o `SELECT` nas tabelas da consulta, além do `VIEW DEFINITION` do catálogo. ADR, README, README do pacote, `SECURITY.md` (sem o "em construção") e o texto da tela corrigidos; o erro 229 diz isso na tela.
- [x] Hook `ambiente-cliente.mjs` com o padrão do código da conexão (`Rastro.Infrastructure/Database/Live/`) e do `.csproj` das bibliotecas do pacote, e o teste dele (`ambiente-cliente.test.mjs`). Job novo `banco-vivo` no workflow de PR (Linux, que tem Docker com contêiner Linux).
- [x] Testes: `EXT-DBP-001` e `002` (a porta da consulta), `INF-DBL-001` e `002` (leitura do plano e tipos do catálogo), `API-DBL-001` a `005` (com o banco de mentira) e `INF-DBL-010` a `012` com SQL Server de verdade no Testcontainers (catálogo, plano da consulta do protótipo e o plano de um `DELETE` que não apaga nada; pulados com o motivo onde o Docker não roda contêiner Linux). Backend 504/504 e frontend 324/324.
- [x] Prints em `docs/telas/fase-40/` (SQL Server descartável em contêiner, usuário só de leitura, API local com `RASTRO_HOME` temporário) e levantamento de UX (seção da Fase 40b).
- [ ] Banco vivo pelo MCP (`get_db_schema` com o catálogo e o plano no `analyze_query`): hoje só pela tela e pela API, porque o MCP não registra o DataProtection.

## Fase 41: a IA sugere a melhora (feature 2, IA plugada) `[x]` (depende da Fase 40)

- [x] Provedor e agente (MCP `analyze_query`) recebem a consulta, os achados e só as tabelas que ela usa, marcados como dado; a IA devolve a consulta reescrita e os índices sugeridos, com o motivo de cada mudança. O recorte sai do núcleo, sem IA (`QueryContextText` no `Rastro.Core`: colunas, tipos, nulo, chaves e índices só das tabelas da consulta). Provedor: `QueryAdvisor` no `Rastro.Ai` (uso "Sugestões", sem flag nova), com a consulta, os achados e as tabelas entre `<consulta>`, `<achados>` e `<tabelas>` e a instrução de ignorar ordens dentro deles; rota `POST api/repositories/{nome}/schema/ai/suggestion`. Agente: o `analyze_query` passa a levar o esquema das tabelas da consulta, e a ferramenta nova `propose_query_rewrite` entrega a proposta; não há ferramenta para aplicar nem para confirmar.
- [x] Conferência do núcleo antes de mostrar (`TSqlProposalChecker` no `Rastro.Extractor`, atrás de `ISqlProposalChecker`, um por dialeto; modelo `QueryProposal` e `QueryProposalReview` no `Rastro.Core`; porta única `QueryProposalService` na infraestrutura, a mesma do provedor e do agente): a reescrita precisa ser lida pelo leitor de T-SQL, passar pela porta do banco vivo (`TSqlPlanGuard`: uma instrução, sem `SET`, `EXEC` nem DDL), fazer a mesma operação na mesma tabela, citar só tabelas e colunas que existem (ou que a original já citava; a parte da data em `DATEADD` e afins não conta como coluna), devolver as mesmas colunas, com os mesmos nomes e na mesma ordem (o `SELECT *` é expandido pelo esquema), e não limitar as linhas (`TOP`, `OFFSET`) que a original não limita. O índice só usa colunas que existem, não vai em view e não repete um índice nem a chave primária que já começa pelas mesmas colunas; o `CREATE INDEX` é escrito pelo Rastro. O que não passa volta recusado com o motivo, e a reescrita aceita ganha os achados sem IA dela.
- [x] Com banco vivo: o custo estimado do plano antes e depois (`LiveDatabaseService.ComparePlansAsync`, dois pedidos de `SHOWPLAN_XML`), só para a reescrita aceita, sem executar nada.
- [x] Tela: seção "Sugestão da IA" abaixo dos achados, só com a IA e o uso "Sugestões" ligados (ADR-001), com o que vai para o provedor escrito ao lado do botão. Antes e depois lado a lado, "Copiar a consulta reescrita", os achados antes e depois, o custo, as mudanças com o motivo e os índices aceitos (com o comando e "Copiar") e recusados (com o motivo). Nenhum botão de aplicar: quem copia é o usuário.
- [x] README, README do pacote, `SECURITY.md`, ADR-006, `visao.md` e as instruções do MCP: o que vai para o provedor numa análise (a consulta com os literais, os achados e só as tabelas que ela usa; nunca a string de conexão nem os dados das tabelas) e a conferência. O texto da consulta não vai para o log.
- [x] Testes: `EXT-DBA-001` a `012`, `API-DBA-001` a `003` (provedor falso e banco vivo de mentira), `MCP-DBA-001` e `002` e `WEB-DBA-001` a `009`. Backend 521/521 e frontend 333/333.
- [x] Prints em `docs/telas/fase-41/` (loja fictícia, API local com `RASTRO_HOME` temporário; erro com chave falsa de teste; reescrita aceita e recusada com a resposta da IA simulada e conferida pelo núcleo de verdade) e levantamento de UX em [`plano-ux-2026-11-06-tela-do-banco.md`](../frontend/plano-ux-2026-11-06-tela-do-banco.md) (seção da Fase 41): os achados de risco baixo e médio da tela entraram na fase.
- [x] (UX-DBA-06, risco médio, todas as telas de IA) Mostrar o motivo que o Rastro escreve no erro do provedor (chave inválida, limite de uso) em vez de "O provedor de IA não respondeu", e tirar "nó" das mensagens dos provedores. Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.
- [ ] Sugestão da IA pelo agente com o custo antes e depois: o MCP não tem banco vivo (pendência da Fase 40b).
- [ ] A conferência não prova que a reescrita devolve as mesmas linhas (só a mesma operação, a mesma tabela, as mesmas colunas e o mesmo limite); a tela diz "conferida pelo Rastro", e quem decide é o usuário.

## Fase 42: PostgreSQL `[x]` (depende das Fases 37 a 41)

Dividida em dois PRs: 42a (código: extrator, achados e conferência) e 42b (banco vivo).

### Fase 42a: PostgreSQL pelo código `[x]`

- [x] Leitor de SQL do PostgreSQL escolhido e registrado na [ADR-006](../adr/adr-006-visao-do-banco.md): **SqlParserCS 0.6.5** (MIT, código gerenciado, sem biblioteca nativa, no `Rastro.Extractor` e dentro do pacote). Descartados o `libpg_query` (`pgsqlparser`, `Npgquery`, `PgQuery`: nativo, uma DLL por sistema), a gramática do ANTLR (lenta, Java no build) e o leitor comercial. O leitor não dá a posição de cada nó: o trecho sai dos tokens (`PgSqlText.Locate`). Defeito do leitor contornado: no dialeto do PostgreSQL, o padrão do `LIKE` engolia o `AND` seguinte (`FixedPostgreSqlDialect`, `EXT-PGQ-018`).
- [x] Extrator de `.sql` do PostgreSQL (`PgSqlSchemaReader`): `CREATE TABLE` (com `serial`, identidade e as chaves na coluna ou na tabela), `ALTER TABLE ... ADD` (chave, coluna, a identidade à parte do `pg_dump`), `CREATE INDEX`, `CREATE VIEW` (e a materializada), `CREATE FUNCTION` e `CREATE PROCEDURE` pelos tokens (parâmetros com o modo e as tabelas que o corpo em PL/pgSQL lê e grava). Cada instrução é lida sozinha (a que falha vira nota), e a carga do `COPY ... FROM stdin` é ignorada. A chave sem nome escrito ganha o nome do PostgreSQL (`tabela_pkey`).
- [x] Tipos e nomes do Npgsql conferidos: o mapa de tipos por convenção (`text`, `character varying(n)`, `timestamp with time zone`, `uuid`, `jsonb`, `numeric`, `bytea`, vetores), `JsonDocument` e `string[]` como coluna, a identidade por `UseIdentityByDefaultColumn`, `UseIdentityAlwaysColumn`, `UseSerialColumn` e pela anotação `Npgsql:ValueGenerationStrategy` da migration, e os sinônimos (`int` e `integer`, `varchar` e `character varying`, `timestamptz`) comparados pelo nome do catálogo, sem divergência falsa. Com o `UseSnakeCaseNamingConvention`, a chave, a FK e o índice por convenção ganham o nome em minúsculas (`pk_pedidos`), nos dois dialetos.
- [x] O dialeto sai do repositório (`DbSchemaExtractor.DialectOf`): o provedor do EF, as anotações das migrations e, sem EF, as marcas dos `.sql` pelos tokens.
- [x] Achados da análise de consulta no PostgreSQL (`PgSqlQueryAnalyzer`): as regras da Fase 40, com `LIMIT` ou `FETCH` no lugar do `TOP`, o `UPDATE ... FROM` e o `DELETE ... USING` como junção e o `LEFT JOIN LATERAL` na subconsulta correlacionada, mais o `ILIKE` com curinga no começo (com a sugestão do índice trigrama) e a conversão com `::` na coluna do filtro. `$1` e `@nome` são parâmetros.
- [x] A conferência da proposta da IA no PostgreSQL (`PgSqlProposalChecker`) e a porta da consulta para o banco vivo (`PgSqlPlanGuard`: uma instrução só, sem `SELECT INTO`, sem escrita dentro de outra instrução e sem função de efeito colateral conhecida). O provedor recebe o texto do sistema no dialeto, e o `CREATE INDEX` sai com aspas duplas e o nome em até 63 caracteres. Ferramentas e instruções do MCP falam dos dois dialetos.
- [x] Tela: o rótulo da caixa e o erro de leitura no dialeto do repositório; os títulos "Função ou conversão na coluna do filtro" e "Curinga no começo do LIKE ou ILIKE".
- [x] Loja fictícia `Fixtures/LojaBancoPg` (a mesma loja no Npgsql, com `.sql` do PostgreSQL, função, procedure, trecho do `pg_dump` e arquivo quebrado). Testes: `EXT-PG-001` a `012`, `EXT-PGQ-001` a `018`, `EXT-PGA-001` a `006`, `EXT-PGP-001` e `002`, `API-PG-001` a `003`, `MCP-PG-001` e `WEB-PG-001`.
- [x] Prints em `docs/telas/fase-42/` (loja fictícia, API local com `RASTRO_HOME` temporário, clique real) e levantamento de UX em [`plano-ux-2026-11-06-tela-do-banco.md`](../frontend/plano-ux-2026-11-06-tela-do-banco.md) (seção da Fase 42a).
- [x] (UX-PG-05, risco médio) Traduzir as mensagens mais comuns dos leitores de SQL (hoje em inglês, nos dois dialetos). Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.
- [ ] Corpo de função em `BEGIN ATOMIC` (PostgreSQL 14) e tipo com precisão no meio (`timestamp(3) with time zone`) não são lidos por inteiro.
- [ ] Relatar ao SqlParserCS o defeito da precedência do `LIKE` e tirar o contorno quando a versão corrigida sair.

### Fase 42b: banco vivo do PostgreSQL `[x]`

- [x] Driver oficial `Npgsql` 10.0.3 (licença PostgreSQL, gerenciado) no pacote. `NpgsqlLiveDatabase`, ao lado do `SqlServerLiveDatabase`, atrás do mesmo `ILiveDatabase` (agora com o dialeto); o `LiveDatabaseService` escolhe o driver, a porta (`SqlPlanGuards`) e a leitura do plano pelo dialeto da conexão.
- [x] Dialeto da conexão sem perguntar (`LiveConnectionDialect`): as chaves que só um driver aceita e, na string que serve aos dois, o dialeto do código do repositório (`DbSchemaService.DialectAsync`). Guardado com a conexão (migration `BancoVivoDialeto`, coluna `dialect`; as conexões de antes ficam como SQL Server) e devolvido na tela (`LiveConnectionView.Dialect`). A URL `postgresql://` é recusada com o formato certo.
- [x] Catálogo pelo `pg_catalog`, com comandos fixos: tabelas (sem partição), colunas pelo `format_type`, nulo, padrão, identidade e `serial`, chave primária, índices com as colunas incluídas, chaves estrangeiras com a ação ao apagar, views (e a materializada) e as funções e procedures do usuário, sem as de extensão.
- [x] Plano estimado por `EXPLAIN (FORMAT JSON)` sem `ANALYZE` (`ExplainPlanReader`: custo próprio, porcentagem e o `Seq Scan` como varredura). Camadas: a porta do PostgreSQL, a conexão com `default_transaction_read_only` e `statement_timeout`, sem pool e com tempo limite, a transação `READ ONLY` que sempre volta atrás e o lote de um comando só. Com parâmetro, `PREPARE` e o plano genérico (`plan_cache_mode = force_generic_plan`, PostgreSQL 12 em diante); o `@nome` vira `$n` pelos tokens (`PgSqlPlanGuard.Positional`). Erros pelo SQLSTATE, em pt-BR, nunca a mensagem crua do servidor.
- [x] Tela: o diálogo com o dialeto da conexão, a permissão mínima do PostgreSQL e o modelo da string; o cartão do plano com a nota do `EXPLAIN` e os operadores do PostgreSQL em pt-BR. O erro do plano diz "O plano não veio do banco vivo" (antes, "não respondeu", também quando o banco respondeu recusando).
- [x] CI: o job `banco-vivo` roda também os testes do PostgreSQL no Testcontainers.
- [x] Testes: `INF-PGL-001` a `003` e `EXT-PGP-003` (sem banco), `API-PGL-001` e `002` (banco de mentira do dialeto), `INF-PGL-010` a `014` com PostgreSQL 17 de verdade no Testcontainers (catálogo, plano com parâmetro, `EXPLAIN` de `INSERT`, `UPDATE` e `DELETE` que não muda nenhuma linha, duas instruções e função que grava recusadas pelo banco, usuário só de leitura sem permissão de `DELETE`), `WEB-PGL-001` e `002`.
- [x] Prints em `docs/telas/fase-42/` (PostgreSQL descartável em contêiner com usuário só de leitura, API local com `RASTRO_HOME` temporário, clique real) e levantamento de UX (seção da Fase 42b).
- [ ] O PostgreSQL não aponta índice faltando: avaliar a sugestão de índice pelo plano (o `Seq Scan` com filtro) junto com os achados sem IA.
- [ ] Banco vivo pelo MCP continua pendente (Fase 40b), agora nos dois dialetos.
- [x] (UX-PGL-05, risco médio) A permissão mínima do diálogo em lista, um comando por linha, com "Copiar". Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.

**Melhorias propostas na análise do pedido (para o dono decidir):**
- [x] **O diferencial é a ligação com o código:** a ferramenta de banco mostra a tabela; o Rastro mostra quem a usa e por qual fluxo (Fase 39, feita logo depois da 38).
- [ ] **Impacto de mudança no banco:** antes de mudar uma coluna, listar os fluxos, views e procedures que dependem dela, usando o grafo que já existe.
- [ ] **Validação da mudança (Fase 9) olhando o banco:** o rascunho que mexe em consulta mostra os achados da Fase 40 antes e depois.
- [ ] **Comparar esquema entre branches**, como a comparação de levantamentos: tabela, coluna e índice novos ou removidos.
- [x] **Migration sem índice na FK nova:** achado automático quando uma migration cria FK sem índice (Fase 38, vale também para o `.sql`).
- [x] **Dados sensíveis:** marcar colunas com nome de dado pessoal (CPF, e-mail, telefone) no mapa, útil para LGPD, sem ler nenhum dado (Fase 38).
- [x] **Nunca ler dados das tabelas:** só catálogo e plano estimado, escrito na ADR-006 e no `SECURITY.md` (Fase 40b).

## Fim do plano do banco: pendências consolidadas

Levantamento de UX completo do fim do plano em [`plano-ux-2026-11-06-fim-plano-banco.md`](../frontend/plano-ux-2026-11-06-fim-plano-banco.md): 54 achados (33 de risco baixo, 18 de risco médio e 3 de risco alto), em cinco fases. A repaginação de UX (2026-11-06) já fez 16 dos 54 (entre eles o UX-DB-09, a entrada "Banco" no cabeçalho, e o campo antes das permissões no diálogo do banco vivo); o resto espera a aprovação do dono. Os itens abaixo são os `[ ]` das Fases 36 a 42, agrupados, e continuam registrados na própria fase.

**Esperam a aprovação do dono (UX):**
- [x] Entrada "Banco" no cabeçalho, sem escolher o repositório antes (UX-DB-09, Fase 38, risco alto). Feito na repaginação de UX, Fase C (2026-11-06).
- [x] Analisar sozinho quem chega pelo "Analisar a consulta" do passo (UX-DBQ-05, Fase 40a, risco alto). Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.
- [x] O motivo do erro do provedor em todas as telas de IA, sem "nó" nas mensagens (UX-DBA-06, Fase 41). Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.
- [x] As mensagens mais comuns dos leitores de SQL em pt-BR, nos dois dialetos (UX-PG-05, Fase 42a). Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.
- [x] A permissão mínima do diálogo "Banco vivo" em lista, um comando por linha, com "Copiar" (UX-PGL-05, Fase 42b). Feito nos [acréscimos de UX de 2026-11-07](../frontend/plano-ux-2026-11-07-acrescimos.md), Fase E.
- [ ] As Fases A a E do levantamento do fim do plano (a Fase E, item a item). Em 2026-11-07, 16 dos 54 achados já estavam feitos pela repaginação de UX (Fases A, B e C); restam 38, listados em [`plano-ux-2026-11-06-repaginacao.md`](../frontend/plano-ux-2026-11-06-repaginacao.md), seção "Planos de UX anteriores depois da repaginação".

**Leitura do código:**
- [ ] Argumento posicional nas migrations e configuração em método auxiliar (Fase 37).
- [ ] Divergência de chave estrangeira e de índice entre fontes (Fase 37).
- [ ] A tabela pelo texto do SQL em Dapper, ADO.NET e no `ExecuteSql` e `SqlQuery` que não são `EXEC` (Fases 39 e 40a).
- [ ] Alteração por rastreamento ligada à escrita da tabela (Fase 39).
- [ ] Consulta montada em partes no código (Fase 40a).
- [ ] `BEGIN ATOMIC` e tipo com precisão no meio no PostgreSQL; relatar o defeito do `LIKE` ao SqlParserCS (Fase 42a).

**Banco vivo, MCP e tela:**
- [ ] Banco vivo pelo MCP nos dois dialetos, e com ele o custo antes e depois na sugestão pelo agente (Fases 40b, 41 e 42b).
- [ ] Índice faltando no PostgreSQL, pelo plano (Fase 42b).
- [ ] A tabela no bloco do mapa do fluxo e no nó do grafo (Fase 39).
- [ ] Banco com centenas de tabelas: enquadrar e minimapa, quando aparecer um caso real (Fase 38).
- [ ] Limite registrado: a conferência da reescrita não prova que ela devolve as mesmas linhas (Fase 41).

**Melhorias propostas, sem decisão:** impacto de mudança no banco, validação da mudança olhando o banco e comparação de esquema entre branches (lista da Fase 42).

## Fase 43: correções do teste num sistema real `[x]` (pedido do dono em 2026-11-06)

O dono pediu para testar com o Rastro todas as consultas de uma tela de tarefas de um sistema dele (PostgreSQL com EF Core, 87 tabelas, 36 consultas). O teste mostrou 13 defeitos e lacunas do Rastro. Depois das correções, o mesmo teste roda de novo.

**Fase 43a, análise de consulta e mapa do banco:** `[x]`
- [x] "Coluna sem índice" aceita o índice composto cujas colunas iniciais estão todas no filtro com igualdade (`tenant_id = @t AND space_id = @s` com o índice `(tenant_id, space_id)`), e a mensagem deixa de afirmar como fato que o banco lê a tabela inteira.
- [x] O trecho marcado aponta a coluna no predicado (`WHERE`, `ON`), não a primeira menção dela na lista do `SELECT`.
- [x] O mapa lê índice com classe de operador e método (`USING gin (title gin_trgm_ops)`) no SQL de `migrationBuilder.Sql`; o achado de `LIKE` com curinga no começo não sugere criar o índice trigrama que já existe.
- [x] Propriedade de tipo complexo com `HasColumnType("jsonb")` (ou `json`) é coluna: sem a divergência falsa "existe na migration, não no modelo".
- [x] Regra nova: leitura sem `LIMIT` (`TOP`, `FETCH`) de tabela filtrada só por igualdade de uma coluna que não é chave (o tenant, por exemplo), de gravidade baixa. "ORDER BY sem LIMIT" deixa de disparar quando o filtro já é pela chave estrangeira de uma lista filha.
- [x] Mensagens: OR na mesma coluna sugere `IN`, não "colunas diferentes" com `UNION ALL`; o operador jsonb `->>` não é chamado de "conta"; a forma que o EF gera para `!Contains` não vira "impede índice em t.id"; `ILIKE` e `= ANY` sobre coluna array (`unnest`) são apontados como sem índice B-tree.
- [x] Subconsulta correlacionada que bate na chave primária da tabela de dentro cai para gravidade baixa.
- [x] As duas escalas de gravidade ficam no mesmo sentido: `QuerySeverity` passa a `Low = 0`, `Medium = 1`, `High = 2`, como o `FindingSeverity` (`Info = 0`). A v0.6.0, com a escala antiga, não chegou ao NuGet.
- [x] Testes `EXT-PGQ-019` a `030`, `EXT-DBQ-016` a `019` e `EXT-PG-040` a `043`, com a loja fictícia de vários inquilinos `Fixtures/LojaMultiTenantPg`, e `WEB-DBQ-005` e `031` no frontend. Decisões: com índice trigrama (GIN ou GiST) na coluna, o `ILIKE '%x%'` não é achado; OR na mesma coluna não é achado; a coluna de lista (`unnest`, `ANY(coluna)`) usa o achado de função na coluna, com texto próprio; a lista filha pela chave estrangeira fica fora da leitura sem limite e do `ORDER BY` sem limite, menos a chave de uma tabela apontada por três ou mais (o tenant, o usuário).

**Fase 43b, banco nos fluxos:** `[x]`
- [x] Repositório genérico (`EfRepository<T>` com `DbSet<T>`): o `T` é fechado pela chamada (`IRepository<TaskItem>`), a tabela sai pelo tipo e "DbSet" deixa de aparecer como tabela; o `Update` e o `Delete` do repositório genérico contam como alteração.
- [x] Chamada pela interface que um tipo reimplementa (`new` sobre o método da base genérica) resolve para a implementação certa pelas regras do C#, sem ficar "não resolvido" com dois candidatos.
- [x] Com o repositório genérico resolvido, o N+1 dentro de laço aparece também quando a consulta está no repositório.
- [x] "ToList antes do filtro" entre métodos: o repositório devolve a lista inteira e o chamador aplica `Where` em memória.
- [x] "Count depois de ToListAsync" não dispara quando o `Count` é a propriedade da lista carregada para `RemoveRange`; nesse caso, a dica é `ExecuteDeleteAsync`.
- [x] O padrão de `LIKE` montado no código (`$"%{x}%"`) aparece no passo do fluxo ligado à consulta.
- [x] Testes `EXT-DBF-009` a `017` com a fixture fictícia `Fixtures/TarefasRepo`. Achados novos: `LoadToDelete` (carrega a lista só para o `RemoveRange`; a dica é `ExecuteDeleteAsync`) e `LeadingWildcardLike` (o `LIKE` com `%` no começo montado no código). O `FindAsync` que carrega a entidade antes de gravá-la, no mesmo método, não conta como leitura: o `UpdateAsync` do repositório aparece só como alteração.
- [ ] `Entry(x).State = Modified` como alteração; repositório que devolve a lista por uma variável local ou por outro método que a repassa; levantamento antigo com alvo "DbSet" só muda quando é refeito.

## Fase 43c: o que o reteste mostrou `[x]` (pedido do dono em 2026-11-06)

O reteste no mesmo sistema, com as Fases 43a e 43b, deu 14 achados verdadeiros e nenhum falso nos fluxos, mas mostrou cinco lacunas.

**Banco nos fluxos:**
- [x] N+1 e "ToList antes do filtro" através de um serviço fino: o laço (ou o filtro em memória) chama um método que só repassa a chamada a outro, até o repositório. Hoje só vale a chamada direta.
- [x] A chamada à interface que redefine com `new` um membro da interface base genérica (`ITarefaRepository : IRepository<Tarefa>`, com o `GetAllAsync` redefinido) ainda fica sem resolver no sistema real; reproduzir a forma exata e resolver.
- [x] O `LIKE` com curinga no começo montado no código não é achado quando a coluna tem índice trigrama no esquema.

**Análise de consulta e mapa:**
- [x] "Coluna sem índice" não acusa a coluna a mais do filtro quando um índice da mesma tabela já atende o filtro pelas colunas iniciais (o `archived_at` depois de `(tenant_id, space_id)`).
- [x] A exceção da lista filha usa outro critério: a chave do tenant é a coluna de chave estrangeira cujo nome aparece em pelo menos metade das tabelas do esquema, e não a tabela apontada por três ou mais.
- [x] `NOT (t.coluna_booleana)` e `t.coluna_booleana` contam como igualdade para o índice.
- [x] `Dictionary<string, string>` com `HasColumnType("jsonb")` e `HasConversion` é coluna do modelo.
- [x] Testes: fluxos `EXT-DBF-018` a `029` (fixture de dois projetos `Fixtures/TarefasMulti`), consulta `EXT-PGQ-031` a `034`, `EXT-DBQ-020` a `022` e `EXT-PG-044` e `045`. A análise de consulta entra pelo PR #69.
- [x] Causa da chamada sem resolver: a interface derivada não redeclarava o membro; o símbolo chamado era o da interface base, e o Rastro procurava quem implementa a base (o repositório genérico e o derivado). Agora os candidatos são os tipos que implementam o tipo do receptor. Também corrigido no caminho: o corpo de método de expressão (`=> _repo.X()`) ficava de fora da leitura das chamadas.
- [ ] A cadeia do N+1 segue qualquer chamada até 4 saltos: um método no meio que só consulta num ramo também vira achado. `NOT (col = 1)` no T-SQL não conta como igualdade.

## Fase 43d: o que o segundo reteste mostrou `[x]` (pedido do dono em 2026-11-06)

No segundo reteste, os 7 fluxos deram 21 achados, todos verdadeiros, e a análise de consulta caiu para 27 falsos. Ficaram estas lacunas.

**Banco nos fluxos:**
- [x] "ToList antes do filtro" na forma real da lista: a lista vem de um repositório pelo serviço, é guardada numa variável (às vezes atribuída em ramos diferentes) e o `Where` em memória vem depois, inclusive por reatribuição (`itens = itens.Where(...)`).
- [x] Falso: "ToList antes do filtro" quando a consulta do repositório já filtra e limita no banco (`Where` com `Take`, `First`, paginação). O filtro em memória sobre poucas linhas não é achado.
- [x] N+1 de escrita: `ExecuteUpdate`, `ExecuteDelete`, `ExecuteSql` e SQL cru dentro de laço (direto ou pela cadeia de chamadas) também viram achado.

**Análise de consulta e mapa:**
- [x] Lista filha sem chave estrangeira declarada: a coluna `x_id` com a tabela `x` (ou o plural) no esquema conta como chave estrangeira implícita, menos a de partição.
- [x] Coluna sem índice: um achado por tabela, citando todas as colunas do filtro, em vez de um por coluna.
- [x] Propriedade com `HasColumnType("jsonb")` cuja cadeia de configuração termina em `.Metadata.SetValueComparer(...)` é coluna do modelo.
- [x] Testes: fluxos `EXT-DBF-030` a `037`; consulta `EXT-PGQ-035` e `036`, `EXT-DBQ-023` e `024` e `EXT-PG-046`. Decisões: o N+1 de escrita usa o achado de consulta dentro de laço, com mensagem própria; a gravação rastreada (`Update`, `Remove` com `SaveChanges`) não conta; a chave estrangeira implícita não exige índice. Causa do jsonb: a leitura da cadeia parava no `.Metadata`.

## Depois da Fase 43 (2026-11-06)

- [x] Terceiro teste no sistema real, com as Fases 43a a 43d: os fluxos deram 25 achados, todos verdadeiros; a análise de consulta caiu para 21 falsos, todos leitura sem limite em tabela pequena (só o banco vivo diz o tamanho).
- [x] Release 0.7.0 (PR #74), com o passo de UX: barras e achados da consulta em 360 px corrigidos (PR #73). Prints em `docs/telas/fase-43/`.
- [ ] Conferir se algum achado verdadeiro da análise de consulta se perdeu com o achado único por tabela (o teste caiu de 39 para 19 verdadeiros, sem lista item a item para comparar).
- [ ] A lista pelo espaço (filtro por chave estrangeira de uma tabela grande) fica silenciada pela regra da lista filha, e `IS NOT NULL` não conta como filtro para a leitura sem limite.
- [x] Dois testes do backend falharam uma vez no CI e passaram na nova rodada (`PortProbeTests` e `LiveDatabaseEndpointTests`). Causa: não havia disputa de porta; o `config.json` era gravado sem ser de uma vez e o recarregamento em segundo plano lia o arquivo pela metade, esvaziando a lista de repositórios (agora grava num arquivo ao lado e troca), e o teste do sondador de porta esperava só os 2 segundos do produto por um servidor recém-aberto, na suíte em paralelo (agora o teste dá 30 segundos).

## Fase 44: pendências do banco `[x]` (pedido do dono em 2026-11-07)

As três pendências que ficaram depois da Fase 43 e da Fase 40b.

- [x] **Banco vivo pelo MCP.** Hoje o banco vivo é só pela tela e pela API, e a sugestão da consulta feita pelo agente vem sem o custo estimado de antes e depois. Com banco vivo cadastrado, o MCP passa a pedir o plano estimado (ferramenta nova) e o `propose_query_rewrite` devolve o custo das duas consultas, como a tela. A string de conexão continua sem sair do Rastro: o agente só vê o plano e o custo. Atualiza a ADR-006, o `SECURITY.md`, o README e as instruções do MCP.
- [x] **Conferir se algum achado verdadeiro se perdeu** com o achado único por tabela (de 39 para 19 verdadeiros no terceiro reteste). Gerar de novo as consultas do sistema real e rodar a análise de antes (`3db48f0^`) e a de agora, comparando item a item, só de leitura no repositório do dono. O que se perdeu vira correção nesta fase.
- [x] **Leitura sem limite pelo tamanho da tabela.** Com banco vivo, o catálogo dá a estimativa de linhas de cada tabela (sem ler dados): a leitura sem limite só é achado em tabela grande, e a exceção da lista filha deixa de valer quando a lista do pai é grande (a lista pelo espaço). Sem banco vivo, o comportamento de hoje continua. `IS NOT NULL` e `IS NULL` não contam como filtro que limita a leitura.
- [x] Reteste no sistema real e documentação (ADR-006, `SECURITY.md`, README, README do pacote, `visao.md`).
- **Registro (2026-11-07):**
  - **MCP:** a ferramenta `get_query_plan` e o custo de antes e depois no `propose_query_rewrite` reaproveitam o serviço da tela (mesma porta do leitor de SQL). O MCP lê as chaves da DataProtection do banco local só para decifrar (nunca cria nem grava chave), sem referenciar o `Rastro.Ai`.
  - **Tamanho da tabela:** a estimativa sai de `pg_class.reltuples` e de `sys.partitions` (sem permissão nova), com os limites de 1.000 e 100.000 linhas (`TableSize`), e aparece no painel da tabela.
  - **Comparação item a item no sistema real:** 52 consultas, na versão de antes do achado único por tabela e na de agora. O agrupamento não perdeu nada; o que se perdeu foi a lista do espaço, calada pela chave estrangeira implícita. Daí a regra da entidade principal: sem estimativa, a tabela apontada por duas ou mais outras não tem a exceção da lista filha.
  - **`lower()` sem achado:** a comparação mostrou que o `lower()` dentro de `SELECT EXISTS (...)` nunca era analisado; agora é, nos dois dialetos.
  - **Reteste com o código novo:** voltaram a lista do espaço, a de arquivadas (`IS NOT NULL`), os dois `lower()` e um `OR` que ficava escondido no mesmo `EXISTS`; os épicos e as features do espaço passaram a ter achado de gravidade baixa (a tabela de épicos é apontada por 11 tabelas). Subtarefas, comentários e status do espaço continuam sem achado.
  - **Testes:** backend 730/730, frontend 561/561.

## Campos escondidos no cartão do mapa do banco `[x]` (pedido do dono em 2026-11-07)

Tabela com mais de 12 colunas mostrava "+N campos (todos no painel)", um texto cinza que não parecia clicável. Clicar nele abria o painel, como clicar em qualquer ponto do cartão, e um segundo clique fechava o painel. O dono quer ver a tabela inteira no próprio mapa, sem ter que abrir um gerenciador de banco.

- [x] A linha "+N campos" vira um botão próprio: abre o cartão no mapa com todos os campos e, aberto, mostra "Mostrar menos". O cartão continua mostrando os 12 primeiros por padrão.
- [x] O desenho se refaz com a altura nova (os cartões de baixo descem), de forma determinística: o mesmo esquema com os mesmos cartões abertos dá o mesmo desenho. A ligação de uma chave estrangeira que estava escondida no "+N" passa a sair da linha dela.
- [x] Trocar de repositório fecha os cartões abertos. O PNG e o SVG exportados saem como o mapa está na tela.
- [x] Testes do desenho e da tela, com o clique de verdade no navegador e os prints em `docs/telas/`.
- **Registro (2026-11-07):** a linha virou um botão ao lado do cartão (o cartão já é um botão e não pode ter outro dentro), por cima da última linha dele. Conferido no navegador com clique de verdade, num esquema fictício de 18 campos: abre, fecha e não abre o painel. Prints em `docs/telas/mapa-banco-campos/`. Testes `WEB-DB-009` e `WEB-DBV-017`.

## Repaginação da usabilidade `[x]` (pedido do dono em 2026-11-06)

O dono não achou a tela do banco: a entrada era um link de texto na barra do levantamento, e o cabeçalho não tem navegação. Ele pediu para repaginar a usabilidade. O levantamento está em [`plano-ux-2026-11-06-repaginacao.md`](../frontend/plano-ux-2026-11-06-repaginacao.md): a Fase A (entradas e rótulos) e a Fase B (comportamento) seguem o ciclo normal; a Fase C (cabeçalho com as áreas do produto, tela inicial por repositório, barra do levantamento em grupos e textos) espera a aprovação do dono item a item, com um protótipo antes.

## Janela própria ao digitar `rastro` `[x]` (pedido do dono em 2026-11-06; depois da repaginação)

O dono quer que o `rastro` abra como um app, numa janela própria, sem passar pelo navegador. Proposta: Photino.NET, que abre uma janela nativa a partir do próprio executável .NET, com o WebView do sistema (WebView2 no Windows, WebKit no Mac e no Linux). O pacote cresce poucos MB e continua sendo `dotnet tool`. A API segue em `127.0.0.1:7450`, então a tela continua abrindo no navegador, como hoje.
- [x] ADR comparando o Photino, o navegador em modo app (`--app`) e o Electron (recusado: Chromium e Node no pacote, cerca de 150 MB por sistema): [ADR-007](../adr/adr-007-janela-propria.md). Photino.NET 4.0.16 com o Photino.Native 4.0.22, Apache-2.0; as bibliotecas nativas viajam em `runtimes/<rid>/native` dentro do pacote, sem passo novo no `empacotar.ps1`.
- [x] `rastro` abre a janela; `rastro --sem-janela` mantém o comportamento de hoje, para quem usa só o MCP ou o navegador. A janela só abre no pacote rodando de verdade (não nos testes, não com `--urls` ou `dotnet run`, não sem a tela embutida). Fechar a janela encerra o Rastro e Ctrl+C fecha a janela. Sem WebView2, sem `libwebkit2gtk-4.1` ou sem tela, o Rastro avisa no console e segue no navegador (conferido antes, porque o Photino tentaria baixar o WebView2 sozinho e o GTK sem tela derruba o processo). O `Program` ficou sem `await` antes da janela, para ela rodar na thread principal no macOS; no Windows, numa thread STA.
- [x] Botão "Procurar…" ao lado de cada campo de caminho (cadastro do repositório na tela inicial e nas Configurações), que abre a caixa de "Escolher pasta" do sistema pela janela própria e devolve o caminho completo; o campo continua aceitando o caminho digitado (pedido do dono em 2026-11-06). Só aparece com a ponte do Photino; mensagens com formato fixo (`{"type":0,"requestId":"pasta-N"}` e a resposta com o caminho absoluto ou `null`), conferidas dos dois lados. Testes: `API-JAN-001` a `011` e `UI-JAN-001` a `008`. Conferido no pacote instalado, no Windows: a janela abre, o "Procurar…" preenche o campo, o Chrome abre o mesmo endereço ao mesmo tempo e fechar a janela encerra o processo.
- [x] Documentação do ambiente do cliente no mesmo PR (README, README do pacote, `visao.md`, `SECURITY.md`, `CLAUDE.md`).
- [ ] "Procurar…" no navegador, por uma rota local da API com a proteção de origem, se o dono quiser. A janela no macOS e no Linux só foi decidida pela documentação do Photino; falta conferir numa máquina de cada.

## Rastro multilíngue (Fases 45 a 53) (pedido do dono em 2026-11-15)

O Rastro passa a existir em três idiomas: inglês (`en-US`, o principal da documentação), português (`pt-BR`, o de hoje) e espanhol (`es`, neutro latino-americano). O chinês foi proposto e retirado pelo dono. O padrão segue o de outro projeto do dono, com `IStringLocalizer` e `.resx` no backend, ngx-translate no frontend e o idioma no cabeçalho `Accept-Language`, acrescido de teste de paridade no CI, idioma no `config.json`, plural com ICU e formatação pelo idioma ativo.

Decisões do dono (2026-11-15), registradas na ADR-009:
- **Primeira abertura:** no idioma do sistema operacional, se for um dos três; se não for, em inglês. A escolha nas Configurações vale depois.
- **Documentação:** o que quem usa lê vai para os três idiomas (README da raiz, README do pacote, `SECURITY.md` e o texto do NuGet), com o inglês na frente. O plano, as ADRs, os planos de UX, o `CLAUDE.md` e as skills ficam em português.
- **Espanhol:** neutro latino-americano, código `es`.
- **Prompt gerado para a IA:** no idioma da tela. Mesmo código, mesmo rascunho e mesmo idioma dão o mesmo prompt.
- **Revisão:** a tradução sai da IA a partir de um glossário único; o README convida correção por PR.

Regras da tradução:
- Dado estruturado (status, tipo de achado, gravidade, código de erro, motivo de recusa): o servidor manda código e parâmetros e a tela traduz pelo `Record`.
- Prosa gerada (prompt, documentação do fluxo, relatório da validação, perguntas, C4, saída do MCP): o servidor traduz pelo `.resx`, no idioma do pedido, de forma determinística.
- Texto gravado (regra escrita pela IA, nota do usuário, prosa já gerada): fica no idioma em que nasceu.
- Código do cliente (nomes, trechos, caminhos, mensagem do compilador ou do banco): nunca se traduz.

## Fase 45: ADR-009, glossário e governança `[x]`

- [x] ADR-009 com as decisões acima e as alternativas recusadas (`@angular/localize`, porque um build por idioma não cabe num `dotnet tool` com troca na hora; Transloco, sem ganho que pague destoar do padrão conhecido).
- [x] Glossário dos termos do produto nos três idiomas, usado em toda tradução depois.
- [x] `CLAUDE.md`: texto novo de tela entra nos três JSON no mesmo PR; a regra de português vale para o `pt-BR.json` e os documentos em português.
- [x] Hook `revisao-ptbr` sem cobrar os arquivos de outro idioma (`en-US.json`, `es.json`, `README.*.md`).
- [x] Skill `traduzir-texto`: do pt-BR para os outros dois idiomas, pelo glossário.
- **Registro (2026-11-15):**
  - **ADR e glossário:** [ADR-009](../adr/adr-009-multilingue.md) e [`docs/i18n/glossario.md`](../i18n/glossario.md). O levantamento passa a se chamar *trace* em inglês e *rastreo* em espanhol (combina com o nome Rastro); o espanhol trata por "tú". O glossário pode ser ajustado pelo dono a qualquer momento: as telas leem os termos dos JSON.
  - **Recurso do servidor:** o `.resx` neutro é o inglês (a reserva), com `pt-BR` e `es` ao lado.
  - **Hook:** a regra nasceu no repositório de origem da governança (branch `chore/revisao-ptbr-outro-idioma`, à espera do PR do dono lá) e foi replicada aqui. Arquivo com outro idioma no nome (`README.es.md`, `guia.en-US.md`) sai da varredura; `pt` e `pt-BR` continuam. Os outros repositórios irmãos com o hook não têm documento em outro idioma e ficam como estão.

## Fase 46: infraestrutura da tela e o seletor `[x]` (depende da Fase 45)

- [x] ngx-translate com o compilador de ICU; `pt-BR.json`, `en-US.json` e `es.json` servidos pela própria API.
- [x] Seletor de idioma nas Configurações, ao lado da paleta; idioma ativo aplicado ao `lang` da página, à formatação de data e número e ao `Accept-Language`.
- [x] Teste de paridade dos JSON (mesmas chaves e mesmos marcadores) no Karma.
- [x] Testes de tela existentes carregam o `pt-BR.json`; testes novos conferem o inglês.
- [x] Piloto: cabeçalho, Configurações (Aparência) e o diálogo de confirmação do tema.
- **Registro (2026-11-15):**
  - **Carregamento:** cada idioma é um pedaço próprio do pacote da tela (`import()` do JSON), e a tela só desenha depois que o idioma ativo chegou, sem chave aparecendo no lugar do texto. Nada sai da máquina.
  - **Idioma inicial:** o escolhido antes neste navegador (`rastro.language`); senão, o do sistema operacional; senão, inglês. A gravação no `config.json` entra na Fase 49, e a tela passa a ler de lá.
  - **Texto no TypeScript:** `LanguageService.t()`, que dentro de `computed` refaz o texto quando o idioma muda; o sinal do idioma só muda depois que os textos novos chegaram. As regras de uso estão em [`design-system.md`](../frontend/design-system.md#tradução-adr-009).
  - **Formatação:** os seis `'pt-BR'` fixos saíram; data e número seguem `currentLocale()`.
  - **Orçamento:** a carga inicial avisa a partir de 550 kB (estava em 500 kB); as duas bibliotecas somam cerca de 6 kB acima do limite antigo, e o `@messageformat/core`, que não é ESM, entrou na lista de CommonJS permitidos.
  - **Testes:** todo spec roda com o `pt-BR.json`, inclusive depois de `TestBed.resetTestingModule()` (nove specs reiniciam o TestBed); testes `WEB-I18N-001` a `009`. Na primeira rodada da Fase 45, três testes do frontend falharam rodando junto com a suíte do backend e passaram sozinhos (erros de tempo, não de texto).
  - **Navegador:** a extensão do Chrome não estava conectada; a conferência usou o Chrome sem janela pelo protocolo de depuração, com clique e teclado de verdade (o `elementFromPoint` no centro do seletor acerta o próprio seletor), a API numa pasta de dados temporária e em modo `Production` (o de desenvolvimento lê os user-secrets do dono). A troca vale na hora nos três idiomas e sobrevive à recarga. Prints em `docs/telas/fase-46/`.

## Fase 47: telas do levantamento e do grafo `[x]` (depende da Fase 46)

- [x] Lista de levantamentos, tela do levantamento, painel do passo, canvas, mapa do fluxo, regras e perguntas.
- [x] `models.ts`, `API_ERROR_MESSAGE` e títulos das rotas viram chaves; frases com plural e concordância passam para ICU.
- **Registro (2026-11-15):**
  - **Como foi feito:** um agente converteu primeiro os rótulos de enum e os códigos de erro do `models.ts` (15 registros de enum e o de erro viraram `*_KEY`, com 123 chaves por idioma), para os três agentes seguintes, em paralelo e com arquivos exclusivos, não quebrarem o build uns dos outros. Cada um gravou as chaves num arquivo de parte, juntado depois nos três JSON. Ao todo, cerca de 820 chaves por idioma.
  - **Função pura:** `tr()` (`core/i18n/locale.ts`) traduz sem injeção e, dentro de `computed`, acompanha a troca de idioma; `translatedRecord()` (`core/graph/translated.ts`) dá um `Record` que traduz na leitura. Os testes de função pura rodam com um tradutor estático em português.
  - **Plural no português:** `=1` no lugar de `one`, porque o `one` do pt inclui o zero ("0 passo"). Regra no `design-system.md` e na skill `traduzir-texto`.
  - **Português corrigido no caminho:** "Regra escrita por o provedor de IA" e "proposta de o provedor de IA" viraram "pelo provedor" e "do provedor", com escolha ICU (`select`) pela origem nos três idiomas; "achado(s)" virou plural de verdade.
  - **Título da aba:** a rota guarda a chave, e o título se refaz na troca de idioma.
  - **Fica sem tradução de propósito:** o texto do código analisado (nomes, condições e as mensagens entre aspas do código do cliente), o texto que vem da API e o que a IA escreveu (entram nas Fases 49 a 51), os nomes de arquivo exportado e os exemplos de identificador.
  - **Navegador:** a lista e a tela de um levantamento do próprio Rastro (`RepositoriesController.Add`) nos três idiomas, com a API numa pasta temporária: nenhuma chave aparece no lugar do texto, e o único português no inglês e no espanhol é o do código analisado. Prints em `docs/telas/fase-47/`.
  - **Glossário:** entraram buraco (*gap*, *hueco*), entre fluxos, desfecho e recolhido.
  - **Ficou para a Fase 48:** o aviso de IA (`ai-disclosure`), o rótulo e o "Passo:" do palco do diagrama, e a tela da visão consolidada passar a chave do título (`route.consolidated`).

## Fase 48: banco, diagrama e o resto da tela `[x]` (depende da Fase 46)

- [x] Tela do banco, diagrama Mermaid, C4, cadastro de repositório, aviso de IA e os `Record` de rótulo restantes.
- [x] Teste que varre os templates atrás de texto fixo fora do `translate`.
- **Registro (2026-11-15):**
  - **Como foi feito:** três agentes em paralelo (tela do banco, análise de consulta, Configurações e diagrama), com as chaves juntadas depois nos JSON. A tela inteira tem 1.324 chaves por idioma.
  - **Varredura:** `frontend/scripts/verificar-texto-fixo.mjs` lê os templates (`.html` e inline) e falha com texto visível escrito à mão; roda no workflow de PR, antes dos testes. As exceções de propósito (PK, FK, SVG, comandos `dotnet` e exemplos de SQL e de código) ficam em `texto-fixo-permitido.txt`.
  - **Português corrigido no caminho:** "1 itens encontrados" e "+1 campos" viraram plural de verdade.
  - **Exemplos que mudam com o idioma:** o nome e a pasta de exemplo do cadastro de repositório (*my-system*, *mi-sistema*).
  - **`index.html`:** `lang="en"` e a descrição em inglês, o idioma de reserva; o `lang` troca na hora pelo idioma ativo.
  - **Perdido para caber numa chave:** a ajuda dos comandos de build e testes e o aviso "editado no commit X" perderam o destaque monoespaçado (`&&`, `|` e os hashes viraram texto comum).
  - **Navegador:** Configurações, tela do banco e visão consolidada nos três idiomas: nenhuma chave aparece no lugar do texto. O português que sobra no banco são os avisos do leitor de esquema, gerados pelo servidor (Fase 50). O caminho da pasta na máquina foi trocado por um genérico antes do print. Prints em `docs/telas/fase-48/`.
  - **UX:** o levantamento de UX fica para a Fase 53, com todas as telas nos três idiomas; em português, as telas das Fases 47 e 48 continuam iguais.

## Fase 49: idioma no servidor e mensagens da API `[x]` (depende da Fase 46)

- [x] `Language` no `config.json`, com rota para ler e gravar sob a proteção de `Origin`.
- [x] `RequestLocalization` com as três culturas: `Accept-Language` primeiro, `config.json` depois, sistema operacional por último.
- [x] Erro do levantamento e motivo de recusa de proposta com código e parâmetros (migration); o texto antigo continua aparecendo.
- [x] Mensagens dos controllers em `.resx`; teste de paridade dos `.resx`; testes existentes fixam `pt-BR`.
- [x] Documentação do cliente no mesmo PR.
- **Registro (2026-11-15):**
  - **Idioma:** `Rastro:Language` no `config.json`, gravado pelo `RepositoryConfigFile` (mesmo lock e gravação atômica) e pela rota `GET/PUT api/settings/language` (`{ language, effective }`; `null` volta a seguir o sistema; valor fora do enum dá `LANGUAGE_INVALID`). O enum `UiLanguage` mora no `Rastro.Core`, com os mesmos valores do frontend. A tela pergunta o idioma gravado ao abrir e grava na troca; o `localStorage` virou só atalho da próxima abertura, e a falha ao gravar avisa sem desfazer a troca.
  - **Por requisição:** um provedor de cultura próprio (`Accept-Language`, depois o `config.json`, depois o sistema, reserva `en-US`), antes da proteção de origem.
  - **Recursos do servidor:** `LocalizedText` com `ResourceManager` e cultura explícita, `Resources/Messages.resx` em inglês com `pt-BR` e `es`; as culturas satélite saem no publish e, portanto, no pacote. O teste de paridade varre todo `Resources/Messages*.resx` do backend (chaves e marcadores `{n}`). Os controllers ainda não usam: a tela traduz pelo código, e os textos do núcleo entram na Fase 50.
  - **Falhas com código:** 59 códigos em quatro enums (`SurveyFailure`, `ValidationFailure`, `ProposalRefusal`, `DraftError`), gravados com os parâmetros ao lado do texto antigo (migration `FalhasEmCodigo`, seis colunas anuláveis). A tela traduz pelo código e cai no texto antigo quando não há código. O texto em português de cada código mora em `FailureText`, a fonte única para o log, o MCP e os testes antigos.
  - **Ficou de fora:** a mensagem de proposta aceita e a recusa de regra continuam em texto; o texto que o MCP devolve ao agente é da Fase 51.
  - **Navegador:** a troca de idioma com clique de verdade grava `"Language": "es"` no `config.json` da pasta temporária, e a API devolve `{"language":2,"effective":2}`. Prints em `docs/telas/fase-49/`.
  - **Documentação:** README, README do pacote (seção Idioma) e `SECURITY.md` (a rota nova).
  - **Testes:** backend 762/762 (`API-LANG-001` a `007`, `CORE-LANG-001` a `005`, `CORE-FAIL-001` a `008`, `API-FAIL-001` a `006`), frontend 590/590.

## Fase 50: textos que o núcleo gera `[x]` (depende da Fase 49)

- [x] Prompt da mudança e da refatoração, documentação do fluxo, relatório da validação, perguntas, C4, achados do extrator e do acesso ao banco, motivos do extrator TypeScript.
- [x] Cultura como parâmetro explícito no núcleo, sem referência à API nem à IA; teste de determinismo por idioma.
- [x] Erro do banco em inglês original quando o idioma é inglês.
- [x] Texto das regras do `FlowRuleExtractor` ("encerra o fluxo com exceção" e afins), que aparece dentro das respostas das perguntas (resolvido na Fase 51, com `Rastro.Core/Resources/Rules`).
- **Registro (2026-11-15):**
  - **Como foi feito:** três agentes em paralelo, cada um com o seu conjunto de recursos: prosa do núcleo (`Rastro.Core/Resources/Messages`, 254 chaves), achados do fluxo (`Rastro.Extractor/Resources/Messages` e `Rastro.Infrastructure/Resources/Messages`) e visão do banco (`Database` no Extractor, 142 chaves, e na Infrastructure, 47). O teste de paridade passou a varrer todo conjunto `Resources/<Nome>.resx`.
  - **Idioma de cada texto:** o que nasce de um pedido (prompt, documentação, perguntas, C4, análise de consulta, esquema, plano, banco vivo) sai no idioma do pedido, por `RequestLanguage.Current`, o único ponto que lê a cultura da thread. O que nasce fora de pedido (achados gravados pelo levantamento, relatório da validação, MCP, CLI) sai no idioma efetivo (`EffectiveLanguage.Of`: o `config.json`, senão o do sistema). O texto gravado fica no idioma em que nasceu.
  - **Determinismo:** cada construtor recebe o idioma como parâmetro; testes byte a byte nos três idiomas (`CORE-LANG-101` a `113`).
  - **Erro do banco:** em inglês, volta a mensagem original do banco; em espanhol, os mesmos casos do português são traduzidos. Na integração apareceu que o ScriptDom já devolve a mensagem traduzida pelo idioma do Windows ("Sintaxe incorreta próxima a" numa máquina em português), o que o tradutor do Rastro não reconhece: o leitor de T-SQL passou a rodar com a cultura invariante (`TSqlParsing`), sempre em inglês, e a tradução fica com o Rastro.
  - **Extrator Angular:** o script recebe `--lang` e traduz as próprias mensagens (`lib/mensagens.mjs`); sem o argumento, inglês.
  - **Pacote:** as culturas satélite (`pt-BR/` e `es/`, com os `*.resources.dll` do Core, do Extractor e da Infrastructure) saem no publish e no pacote, sem passo novo no `empacotar.ps1`.
  - **Ficou para a Fase 51:** o prompt de sistema dos provedores de IA (a análise que o alimenta ainda vai em português) e o texto próprio do MCP, que fixa o idioma ao subir.
  - **Navegador:** a tela do banco, que na Fase 48 ainda mostrava os avisos do leitor de esquema em português, sai inteira em inglês e em espanhol. Prints em `docs/telas/fase-50/`.
  - **Testes:** backend 848/848, frontend 590/590, extrator Angular 72/72. Os testes de banco vivo com Testcontainers rodam no CI.

## Fase 51: MCP, provedores de IA e CLI `[x]` (depende da Fase 50)

- [x] Instruções e descrições das ferramentas do MCP em inglês, pedindo a resposta no idioma do usuário; saída das ferramentas no idioma do `config.json`.
- [x] Os prompts dos provedores recebem o idioma; o validador de prova não muda.
- [x] CLI no idioma do `config.json` ou do sistema.
- **Registro (2026-11-15):**
  - **MCP:** `McpInstructions` e todas as descrições das ferramentas em inglês fixo, com o mesmo sentido de cada regra; o agente responde no idioma em que o usuário escreve, e os resultados vêm no idioma do Rastro. O texto que as ferramentas devolvem sai do `Rastro.Mcp/Resources/Messages` (177 chaves), no idioma do `config.json` relido a cada chamada (`IOptionsMonitor`): trocar o idioma na tela vale na resposta seguinte, sem reiniciar o MCP. As falhas com código da Fase 49 são traduzidas pelo código (`Rastro.Core/Resources/Failures`, 57 chaves; o `FailureText` em português continua igual para o log e a coluna antiga). A aceitação de proposta passou a viajar com os dados da aresta (`ProposalOutcome.Edge`, `ProofVerdict.File` e `Line`), para o MCP montar a frase no idioma.
  - **Provedores de IA:** os seis prompts (completar buraco, regras, refatoração, perguntas, consulta e C4) vão em inglês fixo para o modelo, com a ordem de responder no idioma do pedido; o contexto da consulta que alimenta o prompt vai no mesmo idioma. As mensagens de volta para a tela saem do `Rastro.Ai/Resources/Messages`. O cache da regra escrita pela IA inclui o idioma na chave (em português, a chave antiga, para o cache já gravado continuar valendo). O validador de prova e o formato JSON não mudaram, e o teste de arquitetura da ADR-001 segue verde.
  - **Regras do fluxo:** o texto gerado pelo `FlowRuleExtractor` sai no idioma do pedido (`Rastro.Core/Resources/Rules`).
  - **CLI:** ajuda e mensagens no idioma do `config.json` (ou do sistema), inclusive os avisos de porta e de janela do `rastro`. Os nomes de comando e de opção não mudaram; entraram os apelidos em inglês `--tests`, `--no-window` e `--port`.
  - **Ficou em português:** os motivos de `DesktopEnvironment.WhyUnavailable`, as exceções `AiProviderException` e `FindingNotFoundException` (a tela traduz pelo código) e os logs (regra de observabilidade).
  - **Documentação:** README e README do pacote (MCP em inglês com resposta no idioma de quem usa, CLI seguindo o `config.json`, apelidos da CLI).
  - **Testes:** backend 872/876 nesta máquina; as 4 falhas são do banco vivo no SQL Server, porque a imagem do SQL Server 2022 não sobe no Docker local ("The file archive sqlservr.sfp is invalid", defeito conhecido da imagem com núcleos Linux novos) e rodam no job de banco vivo do CI. Na integração, três testes ainda esperavam o prompt da IA em português e um teste novo usava regras falsas curtas demais (menos de 10 caracteres): corrigidos. Testes novos `MCP-LANG-001` a `006`, `CLI-LANG-001` a `005` e `AI-LANG-001` a `005`.

## Fase 52: documentação em três idiomas, inglês na frente `[x]` (depende da Fase 51)

- [x] `README.md` em inglês, com `README.pt-BR.md` e `README.es.md`; README do pacote e `<Description>` em inglês; `SECURITY.md` nos três.
- [x] Prints do README em inglês, de repositório público.
- [x] `scripts/verificar-traducoes.mjs` no workflow de PR (os três README com as mesmas seções); hook de ambiente do cliente aceitando os três.
- **Registro (2026-11-15):**
  - **Documentos:** `README.md`, `docs/pacote/README.md` e `SECURITY.md` em inglês, cada um com `.pt-BR.md` (o texto em português de antes) e `.es.md` ao lado, e a linha de idiomas logo abaixo do título. O README do pacote aponta para as outras versões por URL absoluta do GitHub, porque o NuGet não segue link relativo. A seção Idioma diz, nos três, que o espanhol foi traduzido com ajuda de IA e aceita correção por PR.
  - **Conferência:** `scripts/verificar-traducoes.mjs` exige as três versões de cada documento com os mesmos títulos, na mesma ordem e no mesmo nível; roda no job do frontend do workflow de PR. O hook de ambiente do cliente aceita as versões traduzidas como documentação.
  - **Prints:** o README em inglês e o em espanhol mostram um levantamento do próprio Rastro (`SettingsController.SetLanguage`) na tela do idioma (`docs/telas/readme/`); o em português mantém o print da Fase 24.
  - **Ficam em português:** ADR, visão, plano, planos de UX e telas; as versões em inglês e espanhol avisam isso entre parênteses.

## Fase 53: conferência visual e versão (depende das Fases 47 a 52)

- [x] Todas as telas nos três idiomas, nas três paletas, em 360 px e na largura cheia; `levantamento-ux` com foco em texto que estoura.
- [ ] Release `0.10.0` pela skill `gerar-release`, depois do merge dos PRs das Fases 48 a 53 e do pedido do dono.
- **Registro (2026-11-15):**
  - **Medição:** um script no navegador (Chrome sem janela, CDP) abriu a lista, o levantamento, a visão consolidada, o banco e as Configurações nos três idiomas, em 1440 e em 360 px, e mediu rolagem horizontal e texto cortado. Nenhuma tela rola na horizontal; o único corte que depende do idioma era o título do levantamento em pt e es, que ganhou `title`. As paletas ficaram de fora da medição: a tradução não muda cor.
  - **Levantamento de UX:** [`plano-ux-2026-11-15-multilingue.md`](../frontend/plano-ux-2026-11-15-multilingue.md), com 31 achados. Entraram nesta fase: a moldura do laço que repetia o verbo em inglês e espanhol (defeito de código), "Laguna" no lugar de "Hueco", os termos da CLI, "If true / If false", "Ready" no status, "Choose" e "Show only", e o selo "FK, no index". O resto fica nas Fases A (traduções e larguras), B (comportamento em 360 px e "nós/arestas" no servidor) e C (alto risco, com aprovação do dono item a item: minimapa em tela estreita, atalho de idioma no cabeçalho, rótulo bilíngue e legenda do mapa do banco).
  - **Prints:** a tela em espanhol, nas duas larguras, e o levantamento em 360 px nos três idiomas, em `docs/telas/fase-53/`.
  - **Testes:** frontend 591/591; CLI e paridade dos recursos 20/20.

### Fim do plano multilíngue: pendências consolidadas

O plano Rastro multilíngue está **EXECUTADO** (Fases 45 a 53), faltando só a versão. Pendências:
- [ ] Release `0.10.0` (depois dos merges).
- [ ] Fases A e B do [plano de UX multilíngue](../frontend/plano-ux-2026-11-15-multilingue.md); a Fase C espera a aprovação do dono.
- [ ] Replicar o ajuste do hook `revisao-ptbr` (arquivo com outro idioma no nome) nos outros repositórios irmãos que têm o hook, quando algum deles ganhar documento em outro idioma; o PR do repositório de origem da governança espera o dono.
- [ ] Testes do banco vivo no SQL Server rodam só no CI: a imagem do SQL Server 2022 não sobe no Docker da máquina do dono ("sqlservr.sfp is invalid").

## Visão de negócio, quadro de fluxos e draw.io (Fases 54 a 61) (pedido do dono em 2026-11-25)

Proposta em [`proposta-visao-negocio.md`](proposta-visao-negocio.md) e decisões na [ADR-010](../adr/adr-010-visao-de-negocio.md). Em resumo: derivação dos passos-chave no núcleo, sem IA; tela com o Foblex e layout automático próprio, em camadas (o elkjs fica como plano B); exportação feita na tela, como a da Fase 12; cores por tipo como tokens de cada paleta, com o verde liberado pelo dono.

Decisões do dono (2026-11-25): o `.drawio` vale também para o grafo e o Mapa por sistemas que já existem, e entra primeiro; o verde deixa de ser proibido, basta respeitar os temas; a biblioteca da tela se escolhe por pesquisa (feita: Foblex 19.4, que já traz pontos de dobra, ligação ortogonal, grade, zoom com gatilho na roda e pinça).

Cada fase sai num branch empilhado sobre o anterior (regra "Pilha de PRs" do `CLAUDE.md`).

Decisão do dono (2026-11-26), depois do merge das Fases 54 a 57: as Fases 58 a 61 saem num branch só (`feat/visao-negocio-fases-58-61`), com um commit por fase e um único PR no fim, em vez da pilha. Os quatro itens de risco alto do [plano de UX da visão de negócio](../frontend/plano-ux-2026-11-26-visao-de-negocio.md) seguem esperando a aprovação do dono e não entram sem ela. No fim, depois que o dono aprovar o PR das Fases 58 a 61, o levantamento de UX completo (skill `levantamento-ux`) roda num branch e PR próprios, e todos os pontos que ele achar são corrigidos ali (pedido do dono em 2026-11-26).

## Fase 54: exportar o grafo e o mapa para draw.io `[x]`

- [x] `frontend/src/app/core/graph/drawio.ts`: gerador de `mxfile` (uma página, `mxGraphModel`, `mxCell` com `vertex` e `edge`), com escape do atributo XML e do HTML do rótulo (escape duplo), ligação `edgeStyle=orthogonalEdgeStyle` com `labelBackgroundColor` e estilo por tipo de nó.
- [x] Grafo: as posições da tela (as mesmas caixas do SVG, inclusive as arrastadas); uma moldura tracejada por sistema quando o fluxo atravessa mais de um; ligação inferida tracejada, confirmada mais grossa, HTTP com o rótulo "VERBO rota".
- [x] Mapa por sistemas: as faixas viram retângulos tracejados com o título, os blocos ficam com a geometria do mapa e as ligações de desfecho levam o rótulo do ramo.
- [x] Rótulo de cada passo com a referência `repositório · arquivo:linha` (fonte monoespaçada, 9 px) e `tooltip` com o símbolo. O link para o host entra na Fase 56.
- [x] Item "draw.io (.drawio)" no menu Exportar do grafo e do mapa, com o mesmo aviso de arquivo salvo dos outros formatos; textos nos três idiomas.
- [x] Testes: XML válido (`DOMParser` sem `parsererror`), um `mxCell` por passo e por ligação, escape de `<`, `&` e aspas no rótulo, moldura por sistema, rótulo de ramo no mapa.
- [x] Prova manual: o arquivo de um levantamento do próprio Rastro abre no draw.io com as posições da tela; print em `docs/telas/fase-54/`.
- **Registro (2026-11-25):**
  - **Gerador:** `graphToDrawio` e `mapToDrawio` montam a página e `toDrawio` escreve o `mxfile`; o balão é um `UserObject` com rótulo em HTML, `tooltip` (símbolo e caminho completo) e, a partir da Fase 56, `link`. O passo de outro sistema cita o repositório dele, e a faixa de fora do código não leva repositório na referência.
  - **Portas da tela:** a primeira prova no draw.io mostrou linhas atravessando o grafo inteiro, porque o export ligava o passo repetido (↻) ao nó original e deixava o draw.io escolher as portas. As rotas do SVG viraram `edgeRoutes` (`export.ts`), usadas pelo SVG e pelo `.drawio`; o passo repetido ganhou balão próprio, e cada ligação leva `exitX/exitY/entryX/entryY` conforme a direção do desenho, como na tela.
  - **Menu:** "Baixar para o draw.io (.drawio)" no menu Exportar, para o grafo e para o mapa por sistemas (antes, o menu só funcionava com o grafo na tela); o título do menu e o do atalho do painel citam o draw.io.
  - **Prova:** levantamento de `SettingsController.SetLanguage` do próprio Rastro, com a API numa pasta de dados temporária (`RASTRO_HOME`), sem tocar no `~/.rastro`. O arquivo foi aberto no draw.io pelo modo embutido (`embed.diagrams.net`, que recebe o XML por `postMessage` e desenha no navegador): grafo com 32 balões e 31 ligações, mapa com 12 blocos, 11 ligações e a moldura da faixa. O download foi interceptado na página, então nenhum arquivo foi gravado na pasta do dono.
  - **Documentação:** README da raiz e README do pacote, nos três idiomas.
  - **Testes:** frontend 602/602 (11 novos em `drawio.spec.ts`), build sem aviso. O backend não mudou nesta fase; o workflow do PR roda a suíte dele.

## Fase 55: derivação dos passos-chave (núcleo, API e MCP) `[x]` (depende da Fase 54)

- [x] `Rastro.Core/Business`: `BusinessKind`, `LabelOrigin`, `LabelState` (valores explícitos), `CodeRef`, `BusinessStep`, `BusinessEdge`, `BusinessFlow`, `BusinessViewOptions` e `BusinessFlowBuilder.Derive`, com as regras R1 a R7, decisão que não muda o resultado fundida ao passo de cima, agrupamento dos nós (`SourceNodeIds`), rótulo do ramo, confiança inferida, corte de ciclo e limite de passos (seção 6 da proposta).
- [x] Escrita no banco por `FlowNode.Db` (o `NodeKind` não tem `Database`); recusa por `Return` de tipo de erro e `Throw` não capturado; no Angular, guarda antes do HTTP e `[disabled]` como "Bloqueado na tela".
- [x] `config.json`: `Rastro:BusinessView` (`NotificationPatterns`, `RejectionReturnTypes`, `MaxStepsPerFlow`), com os padrões da proposta.
- [x] Fixture `loja-web` (Angular), `api-pedidos` e `api-pagamentos` (.NET), fictícia, e o teste de integração que reproduz a tabela 6.7 (tipos, ordem e ligações).
- [x] `GET api/surveys/{id}/business` e a ferramenta MCP `get_business_view` (descrição em inglês, saída no idioma escolhido); textos padrão por regra nos três `.resx`.
- [x] Documentação do ambiente do cliente: README (três idiomas), README do pacote (três idiomas), instruções do MCP.
- **Registro (2026-11-26):**
  - **Derivação:** em três etapas. O grafo vira uma árvore de execução (sequência, bifurcação, escopo de método, saída) com os passos R3 a R7 marcados; de trás para frente, cada decisão compara o próximo passo-chave de cada ramo, inclusive o ramo implícito do `if` sem `else`, e só entra quando eles diferem (R2); por fim, um percurso para frente cria os passos, agrupa os nós de código e liga os passos com o rótulo do ramo. O símbolo .NET chega com namespace e parâmetros (`Ns.Tipo.Método(params)`) e é reduzido a `Tipo.Método` antes do padrão de notificação; a interface já chega resolvida para a implementação. A recusa .NET usa o texto literal do retorno (`BadRequest("Fora do prazo.")` dá "Recusa: Fora do prazo."), ou o tipo do retorno ou da exceção quando não há literal.
  - **Fim do caminho:** os callbacks `next` e `error` do `subscribe` do Angular chegam achatados em sequência no grafo, e "o último nó" caía no tratamento de erro. O Fim fica no primeiro método do próprio código chamado, no nível mais de fora, depois do último passo-chave; o método de framework (`ControllerBase.Ok`) cede lugar a quem o chamou.
  - **Fixtures:** novas e separadas das atuais (que servem a outros testes): `extractor-ts/test/fixtures/loja-web-negocio`, `Fixtures/NegocioPedidos` e `Fixtures/NegocioPagamentos`. O `AngularRepo.CreateAsync` ganhou o parâmetro da pasta da fixture. Diferenças em relação à tabela 6.7: a decisão do prazo fica no controller, e saem dois passos a mais pela própria regra (a gravação do cancelamento, R6, e o `[disabled]` do template como segunda recusa na tela). O texto das decisões ainda é a condição em código (`this.pedido.enviado?`); o texto de negócio é a Fase 59.
  - **API e MCP:** o `BusinessViewService` (infraestrutura) lê o levantamento e os trechos e aplica as opções lidas ao vivo; a rota e a ferramenta só o chamam. A ferramenta lista os passos com apelido curto (b1, b2), tipo, texto, selo de proposto, apelido do nó e referência, e as ligações. As listas do `config.json` trocam o padrão em vez de somar (o binder do .NET soma a uma lista pré-preenchida, por isso o padrão fica no núcleo). A regravação do `config.json` pelo Rastro preserva a seção nova (trabalha sobre a árvore do JSON).
  - **Medição em fluxos reais:** 16 levantamentos do banco local, de 17 a 483 nós, lidos só para medir. Até 120 nós, 0 a 2 ms; 281 nós, 165 ms; 483 nós, 500 a 800 ms. Os dois maiores passam do limite de 25 passos (32 e 45) depois de agrupar 43 e 59 decisões, porque decisões que levam a recusa ou notificação não se agrupam; a tela da Fase 57 precisa do aviso de fluxo resumido. Seis fluxos ficam só com início e fim (nenhuma decisão muda o resultado): é o estado vazio da seção 10.6.
  - [ ] Cache da visão por levantamento, se a tela da Fase 57 sentir o tempo dos fluxos grandes.
  - **Testes:** backend 936/936 (CORE-BIZ-001 a 033, INF-BIZ-001 a 006 e 101 a 103, API-BIZ-001 e 002, MCP-BIZ-001); extrator TypeScript 72/72; frontend sem mudança.

## Fase 56: referência de código e links para o host e o editor `[x]` (depende da Fase 55)

- [x] `Rastro.Core`: normalizador do remote (HTTPS com usuário, `git@host:`, `.git` no fim, SSH v3 do Azure DevOps) e montador do link por host (Azure DevOps, GitHub, GitLab, Bitbucket), pelo commit do levantamento e, como alternativa, pela branch; remote desconhecido não tem link.
- [x] O remote se lê pelo `ProcessRunner` (`git remote get-url origin`), sem shell, a partir do repositório cadastrado.
- [x] Link do editor: `vscode://file/...:L` e o modelo `Rastro:Editor:UrlTemplate` do `config.json`. A abertura pela janela Photino foi para a Fase 57 (ver o registro).
- [x] O `.drawio` da Fase 54 passa a levar `UserObject` com `link`.
- [x] Testes de URL por host, com caminho com espaço e acento; `SECURITY.md` e README (o que o Rastro lê do git e o que abre fora).
- **Registro (2026-11-26):**
  - **Modelo de link:** a regra de cada host fica só no backend (`CodeLinks`). A rota `GET api/surveys/{id}/links` devolve, por repositório do levantamento (o principal e os trechos, cada um com o commit em que foi lido), o host reconhecido e os modelos com `{path}` e `{line}` pelo commit, pela branch e para o editor; a tela só preenche (`link-template.ts`), do mesmo jeito que o `CodeLinks.Fill` do servidor. Assim o `.drawio` e a tela da Fase 57 usam o mesmo link, sem repetir a regra em TypeScript.
  - **Credencial:** usuário, senha e token da URL do remote saem na leitura (o `Uri` separa a parte de usuário, e o formato SCP não a carrega para o link); o remote nunca vai para o log. Os testes conferem com um remote que tem token, na rota e na saída do MCP.
  - **Formatos aceitos:** GitHub, GitLab (com subgrupos), Bitbucket e Azure DevOps (HTTPS com usuário, SSH v3 e o endereço antigo `*.visualstudio.com`), em HTTPS, SSH e SCP. Host próprio (GitLab ou Azure DevOps Server instalados na empresa) fica sem link para o host: só o do editor.
  - **Editor:** sem modelo, o do VS Code; a raiz da pasta entra com "/", cada segmento codificado (menos a letra da unidade), e o modelo configurado recebe o `{path}` já absoluto.
  - **MCP:** o `get_business_view` traz, em cada passo, o link pronto para o host, quando o remote é reconhecido.
  - **Ficou para a Fase 57:** abrir o link externo a partir da janela Photino. A página pediria ao Rastro que abrisse uma URL no sistema, o que é sensível (uma URL qualquer pode chamar outro programa) e precisa de lista fechada de hosts e esquemas; faz sentido junto com os botões "Abrir no host" e "Abrir no editor", que nascem na tela da 57.
  - **Testes:** backend 955/955 (CORE-LNK-001 a 010 e API-LNK-001); frontend 605/605 (link do host no `.drawio` do grafo e do mapa, e o preenchimento do modelo).

## Fase 57: tela da visão de negócio `[x]` (depende da Fase 56)

- [x] Botão "Visão de negócio" no seletor de desenho do levantamento, com o Foblex e o layout automático próprio em camadas (`business-layout.ts`, determinístico).
- [x] Balões por tipo (pílula, losango, retângulo, tracejado), com as cores como tokens de cada paleta, em par claro e escuro; texto de negócio, referência e selos "proposto" e "inferido"; ligação com rótulo sobre o fundo da tela.
- [x] Painel do passo: tipo, texto, código (repositório, arquivo, linha, commit, branch, "Abrir no host", "Abrir no editor", trecho), caminho da entrada, passos agrupados, nota e "Ver no grafo".
- [x] Estados de carregamento, de levantamento rodando e de fluxo sem passo-chave; aviso de fluxo resumido.
- [x] "Abrir no host" e "Abrir no editor" na janela Photino: o Rastro abre no navegador ou no editor padrão só URL que veio de um modelo de link do próprio levantamento (hosts reconhecidos e o esquema do editor), nunca uma URL qualquer pedida pela página (vindo da Fase 56).
- [x] `.drawio` da visão de negócio, com os estilos da seção 14.1 da proposta.
- [x] `design-system.md`: os tokens por tipo e o verde liberado (o `CLAUDE.md` já mudou no PR do plano), e a linha da visão de negócio na `visao.md`.
- [x] Prints e `levantamento-ux` das telas tocadas.
- **Registro (2026-11-26):**
  - **Tela:** `business-view.component`, no molde do mapa por sistemas, com o Foblex (ligação `segment`, portas invisíveis em cima e embaixo) e os balões posicionados pelo layout em camadas. O losango é um SVG atrás do texto (a borda de `clip-path` não aparece). As cores são tokens `--biz-<tipo>-fill`, `-stroke` e `-ink`, com par claro e escuro, valendo em todas as paletas; o verde do início vale (decisão do dono). Nesta fase os balões não se arrastam: só a tela se move (a Fase 58 traz mover e salvar).
  - **Janela:** a página pede à janela para abrir um link, e o Rastro só abre `https` de `dev.azure.com`, `github.com`, `gitlab.com` e `bitbucket.org` (host exato, sem usuário nem porta), o `vscode://file/` e o esquema do editor configurado; o resto é recusado e o log leva só o esquema e o host. No Windows, a URL abre pelo sistema (`UseShellExecute`), com o validador como proteção; no macOS e no Linux, `open` e `xdg-open` pelo `ProcessRunner`, sem shell. Não foi testada a abertura real nos três sistemas, só a decisão de abrir ou recusar.
  - **Derivação corrigida pelo navegador:** a visão nos levantamentos do próprio Rastro mostrou dois defeitos que as fixtures não pegavam. O fim caía num método qualquer (em `SetLanguage`, numa checagem do começo), e em `Create` saíam dois fins sem decisão entre eles. Agora há um fim só por fluxo, "Fim", preso ao método de entrada, e a decisão cujos ramos só terminam se funde. O `return Error(StatusCodes.Status400BadRequest, ...)` passou a contar como recusa (constante 4xx em qualquer argumento).
  - **Defeitos de tela achados no navegador e corrigidos:** o losango crescia para 470 px com o texto espremido em largura zero (o padding em porcentagem se media pela tela inteira); a referência cortava o nome do arquivo (agora em até duas linhas, com o balão de 88 px); nome de método quebrava no meio da palavra (agora quebra no ponto); o rótulo do ramo ficava no trecho comum de duas ligações (agora perto do destino) e saía em código (`then`, `else`; agora "Se sim" e "Se não", também no painel e no `.drawio`); o estado vazio virava uma faixa no alto (agora ocupa o desenho).
  - **Levantamento de UX:** [`plano-ux-2026-11-26-visao-de-negocio.md`](../frontend/plano-ux-2026-11-26-visao-de-negocio.md), com 23 achados. Entraram nesta fase os de risco baixo da Fase A (menu Exportar sem item que falha nesta visão, rótulo do balão sem o tipo repetido e com o estado, aviso do painel ao leitor de tela, foco visível como o do mapa, selos com cara de selo, cursor de arrastar e nota quando os links falham). Os de risco médio vão para a Fase 58; os de risco alto esperam o dono.
  - **Prints:** `docs/telas/fase-57/` (claro, escuro, painel da decisão, estado vazio e o `.drawio` no draw.io), com um levantamento do próprio Rastro, numa pasta de dados temporária. As larguras de 1280 e 360 não foram vistas: a janela do navegador não redimensionou.
  - **Testes:** backend 1019/1019; frontend 652/652.

## Fase 58: tela livre e posição salva `[x]` (depende da Fase 57)

- [x] Pan na área vazia e com a barra de espaço, zoom com Ctrl ou Cmd e a roda em volta do ponteiro (25% a 140%), roda sem tecla rola, botões de zoom e "Ajustar", pinça.
- [x] Mover balão com grade de 10 px, clique sem arrastar abre o painel, teclado (Tab, Enter, setas, Esc), pontos de dobra editáveis, "Reorganizar".
- [x] Posição salva com debounce de 500 ms: tabela de layout por escopo (levantamento sozinho ou quadro), migration e rota em lote; documentação da migration no mesmo PR.
- [x] Testes de tela com clique de verdade (regra do `CLAUDE.md`): mover e recarregar, zoom no ponteiro, Reorganizar.
- [x] Fase C do [plano de UX da visão de negócio](../frontend/plano-ux-2026-11-26-visao-de-negocio.md): Tab na ordem do fluxo mesmo depois de clicar num balão (o Foblex reordena os nós), setas pelas ligações, "100%" e atalhos de zoom, balão escolhido trazido para a área visível ao abrir o painel, foco sem `setTimeout`.
- **Registro (2026-11-26):**
  - **Banco:** migration `VisaoDeNegocioLayout`, com `business_layouts` (posição de cada passo) e `business_edge_layouts` (pontos de dobra), as duas por escopo (`LayoutScope`: levantamento ou quadro, para a Fase 60 reaproveitar). Sem FK, porque o escopo pode ser um quadro; o levantamento excluído leva junto as posições dele. O tamanho do balão não se guarda (sai do layout da tela).
  - **Rotas:** `GET`, `PUT` (em lote: troca só o que veio) e `DELETE` ("Reorganizar") em `api/surveys/{id}/business/layout`, com limites (500 passos, 500 ligações, 20 pontos por ligação, números finitos de -100000 a 100000, ids até 64 caracteres) e o código `BUSINESS_LAYOUT_INVALID`.
  - **Tela:** arrastar o balão com encaixe na grade de 10 px; clique sem arrastar (menos de 4 px) abre o painel; salvar com debounce de 500 ms, num `PUT` só, e aviso sem desfazer o movimento quando falha; pontos de dobra do Foblex salvos no mesmo lote; "Reorganizar" com o diálogo do tema; zoom com Ctrl ou Cmd e a roda em volta do ponteiro (25% a 140%), roda sem tecla rola, botão "100%" e atalhos `+`, `-` e `0`; Espaço e arrastar movem a tela mesmo sobre balão (por isso o Espaço deixou de escolher o balão: só o Enter escolhe); Tab na ordem do fluxo com tabindex itinerante, que não depende da ordem dos nós no DOM; setas movem o balão 10 px; Esc limpa a escolha; o balão escolhido vem para a área visível ao abrir o painel, sem `setTimeout`.
  - **Verificado no navegador, com clique de verdade:** arrastar o "Fim" moveu o balão e saiu uma única gravação; depois de recarregar, o balão continuou no lugar e o "Reorganizar" apareceu; o "Reorganizar" pediu confirmação no diálogo do tema (botão alcançável pelo mouse, conferido com `elementFromPoint`) e apagou posições e pontos de dobra; Ctrl e a roda aproximaram de 100% para 105% em volta do ponteiro, e a roda sem tecla só rolou. A captura de tela falhava enquanto a janela do Chrome ficava em segundo plano (o navegador desenha 2 quadros por segundo assim); não é defeito da tela, porque antes de arrastar já era igual.
  - **Para o levantamento de UX final:** os pontos de dobra candidatos (os círculos no meio das ligações) ficam sempre à vista e poluem o desenho.
  - **Testes:** backend 1037/1037; frontend 679/679.

## Fase 59: texto de negócio `[x]` (depende da Fase 57; pode andar junto com a 58)

- [x] Regra sem IA (símbolo humanizado, condição e detalhe), decisão com "?", até 120 caracteres.
- [x] `business_labels` e `business_kind_overrides` por levantamento, ligados ao hash do código, com o selo "o código mudou desde a confirmação".
- [x] IA pelo provedor (uso "Sugestões"), só em `Rastro.Ai`, com o glossário do quadro no prompt e a proibição de inventar o que não está no código; agente pelo MCP (`propose_business_label`, `propose_business_kind`). Nenhuma ferramenta confirma a própria proposta.
- [x] Edição no painel e no próprio balão (duplo clique), confirmação, troca de tipo e "Mostrar na visão de negócio" no grafo.
- [x] Rotas de rótulo, confirmação, tipo e sugestão; documentação do MCP e do que vai para o provedor de IA (`SECURITY.md`).
- **Registro (2026-11-26):**
  - **Texto por regra (núcleo, sem IA):** `BusinessLabelRule` humaniza a condição da decisão (identificadores em palavras, `this.` fora, operadores em palavras, `!` vira "não", `is { } v` vira "não é vazio"), com o idioma como parâmetro explícito; passou de 118 caracteres, fica a primeira parte e "…". `this.pedido.enviado` vira "Pedido enviado?". Limite: os nomes do código não se traduzem, então o texto sai misturado quando o nome está em inglês ("Request language não é vazio e não (ui languages is defined)?"). A primeira versão punha o "não" no meio do verbo inglês ("is não defined"); visto no navegador e corrigido: fora do inglês, a negação vem antes da expressão, entre parênteses.
  - **Gravado por levantamento:** migration `VisaoDeNegocioTexto`, com `business_labels` e `business_kind_overrides` (FK com cascata para o levantamento). O texto gravado vale no lugar do da regra; o `code_hash` (SHA-256 do trecho de 30 linhas em volta do passo, lido pelo `RepositoryCatalog`) acende o "o código mudou desde a confirmação". O tipo confirmado troca o tipo do passo, e um nó que não era passo-chave passa a ser ("Mostrar na visão de negócio"); a proposta de tipo do agente não muda o desenho até o usuário confirmar.
  - **Rotas:** texto (`PUT .../label`, vazio volta à regra), confirmar o texto, trocar o tipo (`null` volta ao detectado), confirmar e descartar a proposta de tipo, e `POST .../labels/suggest`. O passo na rota aceita o id curto do passo ou o id do nó codificado, sempre conferido contra os nós do próprio levantamento. Códigos novos: `BUSINESS_LABEL_INVALID`, `BUSINESS_KIND_INVALID`, `BUSINESS_STEP_NOT_FOUND` e `BUSINESS_PROPOSAL_NOT_FOUND`.
  - **IA e agente só propõem:** a sugestão (uso "Sugestões", só em `Rastro.Ai`) manda por passo o tipo, o texto da regra, até 30 linhas de código e o caminho da entrada, marcados como dado, e nunca o nome de arquivo, o caminho da máquina, o commit nem chave; a resposta vira proposta. O MCP ganhou `propose_business_label` e `propose_business_kind`, sem ferramenta de confirmar (um teste confere por reflexão). O que o usuário confirmou nunca é sobrescrito.
  - **Tela:** editar no painel e no balão (duplo clique ou F2), confirmar, origem e estado, selo do código que mudou, trocar o tipo (com "Detectado"), proposta de tipo do agente com "Confirmar" e "Descartar", "Sugerir textos" só com IA e o uso "Sugestões", e "Mostrar na visão de negócio" no menu do nó do grafo. O estilo do painel subiu para o tema (`_business.scss`), para o componente caber nos 6 kB.
  - **Verificado no navegador, com clique de verdade:** duplo clique no losango abriu o campo (com o foco, o texto e o limite de 120); Enter gravou como "Confirmado por você", tirou o selo "proposto" e mostrou o aviso; "Usar o texto da regra" voltou à regra; no grafo, o menu do nó comum trouxe "Mostrar na visão de negócio", e o clique incluiu o passo. Os dados de teste foram desfeitos no fim (pasta de dados temporária). A sugestão pela IA não foi vista no navegador (IA desligada nesta máquina): está coberta por testes com provedor de mentira.
  - **Para o levantamento de UX final:** o texto do passo comum e do início ainda é o nome do método (`UiLanguages.IsDefined`); a regra humaniza só a decisão.
  - **Testes:** backend 1080/1080; frontend 693/693.

## Fase 60: quadro de fluxos `[x]` (depende das Fases 58 e 59)

- [x] `boards` e `board_lanes`, rotas de quadro, rota `/boards/{id}` e item "Quadros" na barra de cima; criar pela lista de levantamentos (dois ou mais) e "Adicionar a um quadro" dentro do levantamento.
- [x] Faixas lado a lado, com título, entrada e repositórios; ordem arrastável; glossário e legenda.
- [x] Desatualização: faixa com "O código mudou" e "Levantar de novo"; ao refazer, o layout casa os passos por símbolo e local e avisa os que saíram.
- [x] MCP `list_boards` e `get_business_view` com `board_id`.
- [x] Prints e `levantamento-ux` das telas tocadas.
- **Registro (2026-11-26):**
  - **Banco:** migration `QuadroDeFluxos`, com `boards` e `board_lanes` (FK com cascata para o quadro e para o levantamento) e a coluna `lane_survey_id` nas duas tabelas de layout (vazia no escopo do levantamento), com as chaves refeitas. Um teste migra um banco com posições da Fase 58 gravadas e confere que nada se perde. Excluir o levantamento tira a faixa; excluir o quadro apaga as faixas e as posições dele.
  - **Rotas e serviço:** `api/boards` (listar, criar com 1 a 12 levantamentos prontos, ler, editar nome, glossário, ordem e títulos, adicionar faixa, trocar o levantamento da faixa, excluir), a posição por faixa (`api/boards/{id}/layout`, com "Reorganizar" por faixa) e a sugestão de textos do quadro, que manda o glossário à IA como dado. O "O código mudou" saiu do controller para o `SurveyStalenessService`, que o levantamento e o quadro usam. Trocar o levantamento de uma faixa ("Levantar de novo") leva as posições dos passos que continuam, casando pelo nó, e devolve os que saíram. Oito códigos de erro novos (`BOARD_*`).
  - **MCP:** `list_boards`, e o `get_business_view` aceita `boardId`.
  - **Tela:** "Quadros" no cabeçalho, lista de quadros, criar pela lista de levantamentos (caixas de seleção e "Criar quadro") ou dentro do levantamento ("Adicionar a um quadro"), tela do quadro com as faixas lado a lado (título editável, ponto de entrada, repositórios, "Abrir", "Tirar do quadro", ordem por arrastar a alça ou pelos botões ← e →), "O código mudou" com "Levantar de novo", glossário em texto simples (`Termo: significado` por linha) e legenda só com os tipos presentes. A superfície de desenho é o próprio `business-view.component`, num modo de faixa, sem código duplicado.
  - **Verificado no navegador, com clique de verdade:** marcar dois levantamentos na lista e criar o quadro; a tela do quadro com as duas faixas; "Excluir quadro" com o diálogo do tema (o quadro saiu e os levantamentos ficaram); a seta → trocou a ordem das faixas e a ordem ficou salva. Na primeira criação a página não foi para o quadro novo (o quadro foi criado e o diálogo fechou); na segunda, foi. Não reproduzi a falha e não achei a causa no código (a navegação está lá e nenhuma outra a cancela): fica registrado como não reproduzido.
  - **Corrigido junto:** a recusa com texto longo saía com uma vírgula solta ("Recusa: O comando precisa caber numa linha,"), porque o extrator encurta o rótulo do retorno antes de fechar as aspas; agora sai "Recusa: O comando precisa caber numa linha…".
  - **Para o levantamento de UX final:** depois de mover uma faixa pela seta, o foco sai do botão; as faixas têm largura fixa e sobra espaço à direita em 1920 px; a lista de quadros ficou sem print (a captura falhava com a janela em segundo plano).
  - **Testes:** backend 1107/1107; frontend 740/740.

## Fase 61: exportar a visão de negócio e o quadro `[x]` (depende da Fase 60)

- [x] `.drawio` do quadro: faixas tracejadas com título, passos com `UserObject` e `link`, pontos de dobra salvos, glossário e legenda em `shape=note`, losango com espaço para o texto.
- [x] Mermaid (`flowchart TD`, `subgraph` por faixa, `classDef` por tipo), SVG e PNG da superfície da tela, com as fontes embutidas.
- [x] Prova manual: o `.drawio` da fixture abre no draw.io com links e cores.
- [x] Fim do plano: pendências consolidadas abaixo. O levantamento de UX completo ficou para um branch e PR próprios, depois da aprovação deste PR (decisão do dono, ver o começo desta seção).
- **Registro (2026-11-26):**
  - **Geradores:** `business-export.ts` monta o `.drawio` do quadro (uma moldura por faixa, as faixas lado a lado sem sobrepor, as ligações de cada faixa, a nota com o glossário e a legenda dos tipos presentes), o Mermaid (`subgraph` por faixa, `classDef` por tipo com as cores do draw.io, losango e pílula) e o SVG (cores dos tokens `--biz-*` do tema, referência e caminho completo na dica); o PNG sai do SVG. As posições vêm da geometria da tela (com as arrastadas, inclusive o que ainda não foi salvo) e os pontos de dobra também vão para o `.drawio` da visão de um levantamento. Os links vêm do modelo de link de cada faixa; sem a rota de links, o arquivo sai sem link em vez de falhar. As fontes vão pelo nome (`Instrument Sans` e `JetBrains Mono`): o arquivo da fonte não é embutido.
  - **Menu:** na visão de negócio do levantamento, PNG, SVG e Mermaid voltaram a funcionar (antes ficavam desabilitados); a tela do quadro ganhou o menu Exportar, com teclado. Quadro sem faixa desenhada avisa em vez de baixar arquivo vazio.
  - **Verificado no navegador, com clique de verdade:** o menu do quadro com os cinco itens alcançáveis pelo mouse (`elementFromPoint`); o `.drawio` do quadro com dois fluxos do próprio Rastro abriu no draw.io (modo embutido, que desenha no navegador): duas molduras com o título da faixa, 13 balões, 3 losangos, 10 ligações, 12 links e a nota com o glossário de teste e a legenda. O download foi interceptado na página, sem gravar arquivo na pasta do dono.
  - **Teste com sistema real (pedido do dono):** um fluxo Angular de um dos repositórios privados que o dono liberou, levantado numa pasta de dados temporária (nada dele entra neste repositório). Ele achou dois problemas: o `return;` vazio de serviços de log e de autenticação virava "Bloqueado na tela" (corrigido: só a guarda do componente clicado bloqueia, de 16 para 12 passos) e a chamada HTTP não foi costurada, porque o serviço monta a URL num campo da classe (pendência do extrator, abaixo). O SVG e o PNG não foram vistos com a fonte real, e a quebra de texto do SVG usa largura estimada de caractere.
  - **Testes:** backend 1108/1108; frontend 766/766.

### Fim das Fases 54 a 61: pendências consolidadas

As Fases 54 a 61 estão **EXECUTADAS**. Pendências:
- [x] Levantamento de UX completo e correção de todos os pontos, em branch e PR próprios, depois da aprovação do PR das Fases 58 a 61 (pedido do dono). Feito em 2026-11-26: [`plano-ux-2026-11-26-fim-visao-de-negocio.md`](../frontend/plano-ux-2026-11-26-fim-visao-de-negocio.md), com as Fases A a C (risco baixo e médio) executadas no branch `feat/ux-visao-de-negocio`.
- [x] Os dez itens de risco alto da Fase D desse plano, aprovados pelo dono em 2026-11-26 e feitos no branch `feat/ux-fase-d`.
- [x] O menu do nó e o painel do nó no grafo seguem o modelo do editor configurado (`Rastro:Editor:UrlTemplate`), pela mesma rota de links da visão de negócio; sem configuração, continua o VS Code pela pasta cadastrada. O rótulo diz "VS Code" só quando o link é dele, e "editor" com outro editor configurado. Na janela própria, o link abre pela ponte, que só aceita o esquema do editor configurado e o do VS Code. Feito em 2026-11-27.
- [x] Visão de negócio em 360 px: o seletor de desenho transbordava e empurrava os botões vizinhos para fora. Agora ocupa a largura e quebra em linhas abaixo de 40rem. Os dois painéis (o de baixo e o lateral) se empilhavam em tela estreita; desde 2026-11-27 (aprovado pelo dono), com a visão de negócio aberta abaixo de 1000 px, o painel do nó começa recolhido, sem mudar a preferência gravada, e a aba "Painel" o abre. Em 360 px o desenho passou de 29 para 123 px de altura; a aba ainda cobre o fim da dica do rodapé.
- [x] A recusa da janela ao abrir um link agora volta para a tela: a página manda um `requestId`, e a janela responde `LinkOpened` com `opened` (a recusa pela política, a falta de programa para o esquema e a falha do sistema dão `false`). A resposta não leva a URL nem o motivo. A tela troca "Abrindo…" pelo aviso de erro.
- [x] Recusa pelo atalho do controller: `return Error(ErrorCodes.X, "mensagem")`, com o auxiliar devolvendo `BadRequest(...)`, conta como recusa. O return do fim de um método e a chamada ao framework dentro dele não viram nó, então o extrator C# passou a gravar o tipo de retorno do método (`FlowNode.ReturnType`, sem o `Task<>`), e a derivação reconhece o auxiliar pelo tipo (`BadRequestObjectResult` começa com `BadRequest`). Levantamento antigo, sem o tipo, segue sem a recusa até ser levantado de novo.
- [x] Extrator Angular: a rota se lê também de campo `readonly` da classe com valor inicial (`this.url`, ou `Classe.url` quando estático). Campo sem `readonly` continua como rota desconhecida (ADR-005 atualizada).
- [x] Cache da visão de negócio: a derivação fica num cache por processo (`BusinessFlowCache`, 32 fluxos), com a chave pelo conteúdo (grafo, trechos, opções do `config.json`, tipos gravados e idioma), porque o grafo muda depois da análise e o MCP grava no mesmo banco. O texto gravado se aplica depois, a cada leitura.
- [x] Extrator Angular: resolver a URL montada num campo da classe (`` private readonly url = `${environment.apiUrl}/...` ``), para a costura achar a API. Feito em 2026-11-26 (ver as pendências do levantamento de UX final, abaixo).
- [ ] Visão de negócio em sistema real: decisões de autenticação e de log (interceptadores) ainda aparecem quando mudam o caminho até outra chamada HTTP; agrupar o código de infraestrutura fora do fluxo de negócio.
- [ ] Texto por regra misturado quando o nome do código está em inglês ("Request language não é vazio e não (ui languages is defined)?"); a IA, o agente ou o usuário resolvem pelo texto proposto.
- [x] Cache da visão de negócio por levantamento (483 nós levavam de 500 a 800 ms). Feito em 2026-11-26.
- [ ] Abrir o link de verdade pela janela própria nos três sistemas (a decisão de abrir ou recusar e a resposta à tela têm teste; a abertura real não).
- [ ] Na criação do quadro pela lista, a página uma vez não foi para o quadro novo; não reproduzido.
- [x] Release com as Fases 54 a 61 pela skill `gerar-release`: versão 0.11.0, publicada no nuget.org em 2026-11-27 com a aprovação do dono. O passo de UX da release (todas as rotas em 1440 e 360 px, nas paletas Papel, Carta náutica e Planta técnica e no tema escuro) achou e corrigiu, antes da versão: o tema e a paleta só se aplicavam depois de abrir as Configurações (o serviço só era criado ali); o título da barra do levantamento chegava a 0 px em 1440 com os botões novos; o enquadramento da visão de negócio ia a 2%, abaixo do mínimo de 25%; e a lista de quadros vazia tinha dois botões primários.

## Draw.io dentro do Rastro e seletor de desenho no painel (Fases 62 a 68) `[x]` (pedido do dono em 2026-11-27; concluído na versão 0.12.0)

O pedido, em duas partes:
- trazer o draw.io para dentro do Rastro: além de exportar, ver o fluxo, mover, editar e criar no próprio draw.io, com tudo o que a tela já faz hoje;
- tirar da barra do levantamento o seletor "Grafo, Mapa por sistemas, Visão consolidada, Visão de negócio" e pôr, dentro do painel do desenho, botões que trocam o tipo de desenho pelo que ele realmente é (grafo vertical, grafo horizontal, árvore, por sistemas, visão de negócio, Mermaid, draw.io), cada um com a dica no `title`, como já é hoje.

### Decisões que o plano propõe (o dono decide na Fase 62)

1. **De onde o draw.io carrega.** O editor do draw.io (jgraph/drawio, licença Apache-2.0) é uma aplicação web inteira, que a página abre num `iframe` e com a qual conversa por mensagens (`postMessage`, modo `embed` com `proto=json`). As opções:
   - **A. Do site diagrams.net** (`embed.diagrams.net`): nada a mais no pacote, mas precisa de internet e põe um script de terceiro numa página que mostra o código do cliente. Vai contra a ADR-002 (o código não sai da máquina) e não funciona sem rede.
   - **B. Dentro do pacote do Rastro**, servido pela própria API (`127.0.0.1`): funciona sem rede e nada sai da máquina, mas o pacote cresce (o tamanho exato se mede na Fase 62).
   - **C. Baixado uma vez para `~/.rastro`**, na primeira vez que a pessoa abre o draw.io, com versão fixa e hash conferido: o pacote não cresce, mas o primeiro uso precisa de rede, e a origem do arquivo vira um ponto a proteger.
   - **Recomendação: B**, se o acréscimo couber no pacote (a medir); C como reserva. A nunca, pela ADR-002.
2. **O draw.io é mais um desenho, não o substituto dos atuais.** O grafo, o mapa, a visão de negócio e o Mermaid continuam no Foblex e no SVG próprios, que já têm teclado, leitor de tela, busca, trilha, recorte e o painel do nó. O draw.io é forte para mover e anotar, mas fraco em acessibilidade, então entra como um tipo de desenho a mais, e não como o padrão.
3. **O que a edição no draw.io pode mudar.** O código continua sendo a fonte da verdade (visão e ADR-001):
   - **mover, redimensionar e dobrar ligações** vale sempre e grava a posição no mesmo lugar que o desenho de origem já usa;
   - **texto e tipo de um passo** da visão de negócio vão pelas rotas da Fase 59, como texto do usuário;
   - **caixa, seta e texto livres**, sem ligação com um passo, viram anotações do desenho, guardadas à parte, que nunca entram no fluxo nem no prompt;
   - **criar passo, criar ligação, apagar ou mover passo entre ramos** só no modo "Editar fluxo", e viram o mesmo rascunho que a edição de hoje gera (Fases 7 a 9), com o mesmo prompt e a mesma validação. Nenhuma ligação desenhada no draw.io vira `extracted`.

### Fase 62: ADR-011 e prova de conceito `[x]`

- [ ] Prova de conceito fora do produto (pasta temporária): o draw.io servido por um servidor local, aberto num `iframe` em modo `embed`, recebendo o `.drawio` que o Rastro já gera e devolvendo as mudanças por `autosave`, no Chrome e na janela Photino (WebView2; WebKit no macOS e no Linux só se der para testar).
- [ ] Medir: o tamanho da aplicação do draw.io (aberta e compactada no `.nupkg`), o tempo para abrir e o que ela tenta buscar na rede com os parâmetros de modo isolado (`stealth=1`, `offline=1` e os de desligar plugins e nuvem). Meta: nenhuma requisição para fora de `127.0.0.1`.
- [ ] Conferir a licença (Apache-2.0: `NOTICE` e créditos no pacote e no README) e escolher a versão fixa.
- [ ] Desenhar o mapeamento de ida e volta: cada balão e cada ligação do `.drawio` levam o id do Rastro (atributos do `UserObject`), e o que volta do draw.io é comparado com o que foi: posição, dobra, texto, tipo, criado, apagado, anotação.
- [ ] ADR-011 com as três decisões acima e a resposta do dono sobre a hospedagem; `visao.md` com a linha da decisão.
- **Aceite:** ADR aceita pelo dono, números medidos registrados e a lista do que a edição pode mudar fechada.
- **Registro (2026-11-27):** [ADR-011](../adr/adr-011-drawio-dentro-do-rastro.md). O dono autorizou o download e a hospedagem dentro do pacote ("faz o necessário para funcionar"). Prova de conceito com o draw.io v32.6.10 servido localmente, num `iframe`, com toda requisição para fora de `127.0.0.1` bloqueada: abre em cerca de 1,5 s, carrega o XML, devolve o `autosave` com o `rastroId` e a posição nova depois de um arraste com o mouse, e não pede nada de fora nem com menus, busca de formas, tema escuro e espanhol. O conjunto que vai no pacote tem 47 MB aberto e 18 MB compactado (a aplicação inteira, 123 MB e 47 MB). A janela Photino e o WebKit ficam para a Fase 64.

### Fase 63: seletor de desenho dentro do painel `[x]` (pode andar em paralelo com a 62)

- [ ] Tirar da barra do levantamento o seletor segmentado (Grafo, Mapa por sistemas, Visão consolidada, Visão de negócio).
- [ ] Barra de desenho no canto do painel do desenho, junto com o zoom, com um botão por tipo e o ícone do que ele é, cada um com a dica no `title` e o nome no `aria-label`: grafo vertical (linha do tempo), grafo horizontal, árvore, por sistemas, visão de negócio, Mermaid e, a partir da Fase 64, draw.io. O botão ⇉ de hoje (troca de arranjo do grafo) some, porque os arranjos viram botões próprios.
- [ ] Mesmo comportamento de hoje: botão pressionado com `aria-pressed`, setas entre os botões, troca anunciada ao leitor de tela, escolha guardada por pessoa e link direto para um desenho (`?desenho=`).
- [ ] O menu Exportar e os itens desabilitados por desenho seguem o desenho escolhido; a visão consolidada (página de edição do Mermaid) continua alcançável pelo botão Mermaid.
- [ ] Textos nos três idiomas, prints em 1440 e 360 px, levantamento de UX das telas tocadas e conferência no navegador com clique de verdade.
- **Aceite:** a barra do levantamento sem o seletor; todo desenho de hoje alcançável por um botão do painel, com dica; testes de teclado e de `aria-pressed`.
- **Registro (2026-11-27):**
  - **Barra de desenhos:** componente `DrawingSwitcherComponent`, com seis botões na ordem grafo vertical, grafo horizontal, árvore, por sistemas, visão de negócio e Mermaid; cada um com ícone, dica no `title`, nome no `aria-label` e `aria-pressed` no ativo; tabindex itinerante, com as setas andando entre os botões. Rótulo e dica saem de `Record<LayoutDirection, string>`. Na edição e na comparação, os desenhos fora do grafo ficam desabilitados, com a dica do motivo (só o grafo mostra o rascunho e as diferenças).
  - **Onde fica:** no lugar do botão ⇉ de cada desenho, junto do zoom (em coluna no grafo e no Mermaid, em linha no mapa e na visão de negócio). A faixa do quadro de fluxos não tem a barra. O seletor segmentado saiu da barra do levantamento, e o ⇉ e o código dele (`NEXT_LAYOUT_DIRECTION`, `nextDrawing`) também.
  - **Comportamento:** a troca é anunciada ao leitor de tela; o foco volta ao botão do desenho novo (trocar para o mapa, a visão de negócio ou o Mermaid recria a barra, e o foco caía no `body`); a escolha fica guardada por pessoa; `?desenho=<slug>` abre num desenho (vale na abertura da página).
  - **Verificado no navegador, com clique de verdade:** os seis botões trocam o desenho e o foco fica no ativo; as setas e o Enter; `?desenho=mapa`; em 360 px e em 1440 por 600, nenhum botão cortado e nenhuma rolagem horizontal; console sem erro. Prints em `docs/telas/fase-63/`.
  - **Testes:** frontend 836/836 (o componente novo, a página sem o seletor, o `?desenho=` e o foco depois da troca); build sem aviso.

### Fase 64: o draw.io dentro do Rastro, para ver `[x]` (depende da 62)

- [ ] O draw.io na forma decidida na ADR-011, servido pela API em `127.0.0.1`, sem nenhuma requisição para fora (cabeçalho de segurança de conteúdo restringindo a origem).
- [ ] Componente do desenho draw.io: abre o `iframe`, confere a origem de cada mensagem, carrega o `.drawio` do desenho de origem (grafo, mapa por sistemas ou visão de negócio; o quadro de fluxos na Fase 68), com o tema claro ou escuro, o idioma da tela e os links para o código.
- [ ] Botão "draw.io" na barra de desenho da Fase 63, que abre o mesmo conteúdo do desenho escolhido antes.
- [ ] Clique num balão abre o painel do nó do Rastro (o id volta pela mensagem).
- [ ] Documentação do ambiente do cliente no mesmo PR: README e README do pacote nos três idiomas (o que vem no pacote, o tamanho), `SECURITY.md` (o que a página carrega, que nada sai da máquina), `visao.md`.
- **Aceite:** o fluxo do próprio Rastro aberto no draw.io dentro da janela e do navegador, sem rede (conferido com a rede desligada), com o painel do nó funcionando.
- **Registro (2026-11-27):**
  - **Pacote:** `scripts/preparar-drawio.ps1` baixa o `draw.war` da versão de `scripts/drawio/drawio.json`, confere o SHA-256, extrai só a lista escolhida para `backend/src/Rastro.Api/drawio/` (fora do git), junta a licença (`LICENSE-drawio.txt`) e o nosso `PostConfig.js`; o `empacotar.ps1` chama o script, e o csproj leva a pasta para a saída e para o pacote. O script recusa apagar a pasta se achar código-fonte nela: no Windows, a pasta `drawio` e uma pasta de código `Drawio` são a mesma, e na primeira versão ele apagou o `DrawioHosting.cs` (por isso o código fica em `Editor/`).
  - **API:** serve a pasta em `/drawio/` com cabeçalho de segurança de conteúdo próprio (só a mesma origem) e `nosniff`; `GET api/drawio` diz se o draw.io está na instalação e a versão. Sem a pasta, a rota diz que não está, e a tela não mostra o botão.
  - **PostConfig.js do Rastro:** o arquivo que o draw.io reserva para quem hospeda o próprio editor. Mantém o original e registra um plugin que avisa a tela o balão escolhido (`rastroId` e `rastroNode`, gravados agora em cada balão pelos geradores de `.drawio`). Como o `PostConfig.js` roda antes de o editor nascer, ele cria a fila de plugins pelo próprio `App.initPluginCallback` e soma um no `App.embedModePluginsCount`, como o draw.io faz com os plugins dele (a primeira versão chamava `Draw.loadPlugin` antes de ele existir).
  - **Tela:** botão draw.io por último na barra de desenhos, só quando a API diz que o draw.io está; ele abre no editor o `.drawio` do desenho que estava na tela (grafo, mapa por sistemas ou visão de negócio), com os links para o código; o editor fica num `iframe` de mesma origem, com a barra de desenhos numa faixa no alto (por cima, ela cobria a coluna de formas), no idioma e no tema da tela; aceita mensagem só da mesma origem e do próprio `iframe`; clique num balão abre o painel do nó; carregando e erro com "Tentar de novo"; `?desenho=drawio` abre o desenho de origem guardado e troca para o draw.io; no menu Exportar, só o `.drawio` (o XML atual do editor).
  - **Verificado no navegador, com clique de verdade e toda requisição para fora de `127.0.0.1` bloqueada:** o editor abre com a visão de negócio, o grafo e o mapa; clicar num balão abre o painel do nó; nenhum arquivo do draw.io faltando; nenhuma requisição para fora; console sem erro. Prints em `docs/telas/fase-64/`.
  - **Não verificado:** a janela Photino (WebView2) e o WebKit do macOS e do Linux; o pacote gerado de ponta a ponta (fica para a release).
  - **Testes:** backend 1138/1138 (API-DRW-001 a 003); frontend 848/848; build sem aviso.

### Fase 65: mover no draw.io `[x]` (depende da 64)

- [ ] Mover, redimensionar e dobrar no draw.io grava a posição pelo `autosave` (com intervalo, como o salvamento da Fase 58), no mesmo lugar que o desenho de origem usa: as tabelas de layout da visão de negócio e do quadro e, para o grafo e o mapa, um escopo novo na mesma tabela (migration, documentada no mesmo PR).
- [ ] Voltar ao desenho de origem mostra as posições movidas no draw.io, e vice-versa.
- [ ] "Reorganizar" apaga as posições daquele desenho, como hoje.
- **Backend (Fases 65 e 66):** migration `DrawioLayout`, com `drawio_layouts` (chave levantamento e origem, FK com cascata para o levantamento; `cells_json` com as posições dos balões com `rastroId` e `annotations_xml` com as células soltas). Rotas `GET`, `PUT` (204) e `DELETE` (204) em `api/surveys/{id}/drawio/{source}` (0 grafo, 1 mapa, 2 visão de negócio); limites e código `DRAWIO_LAYOUT_INVALID`.
- **Backend (Fase 68):** migration `QuadroDrawio`, com a coluna `drawio_annotations` (texto, nulo) em `boards`. Rotas `GET api/boards/{id}/drawio` (`200 { annotations }`, `404` sem o quadro) e `PUT` (`204`, `400 DRAWIO_LAYOUT_INVALID`), com o mesmo validador das anotações do levantamento.
- **Aceite:** mover no draw.io, recarregar e ver no lugar, no draw.io e no desenho de origem; conflito (duas abas) resolvido pela última gravação, com aviso.

### Fase 66: editar texto, tipo e anotar no draw.io `[x]` (depende da 65)

- [ ] Texto editado num balão da visão de negócio vai pela rota de texto da Fase 59 (texto do usuário, confirmado); o tipo, pela rota de tipo.
- [ ] Caixa, seta e texto livres viram anotações do desenho: tabela própria por levantamento e desenho (migration), mostradas só no draw.io e nas exportações, nunca no fluxo, no prompt nem na IA.
- [ ] Apagar no draw.io um balão que é passo do fluxo não apaga nada fora do modo de edição: o balão volta, com o aviso de que o fluxo vem do código.
- **Aceite:** texto e tipo editados no draw.io aparecem na visão de negócio e no MCP; anotações sobrevivem a recarregar e não aparecem no prompt.
- **Registro das Fases 65 e 66 (2026-11-27), feitas juntas:**
  - **Mudança no desenho da fase:** o grafo e o mapa não guardavam posição (só a visão de negócio), então, em vez de um escopo novo na tabela de layout, as posições e as anotações do draw.io ficam numa tabela própria, por levantamento e desenho de origem (`drawio_layouts`, ver o item do backend acima). Ao abrir, o Rastro gera o `.drawio` do código de novo e aplica por cima o que foi guardado: o balão que saiu do fluxo é ignorado, e o fluxo que mudou não fica com desenho velho. Não se guarda o XML inteiro.
  - **Mover:** o `autosave` grava, com intervalo de 800 ms, as posições dos balões com `rastroId` e as anotações; na origem visão de negócio, também a posição na própria visão (pela rota da Fase 58), convertida pela diferença entre o XML gerado e a geometria da tela. Leitura do guardado que falha abre o editor sem gravar, para não apagar o que já estava guardado. "Reorganizar" com o diálogo do tema volta ao desenho gerado. Avisos "Desenho salvo" e de erro.
  - **Texto:** na origem visão de negócio, o texto editado num balão vai pela rota de texto da Fase 59, como texto do usuário, confirmado; compara só o texto do passo, sem a linha da referência.
  - **Tipo:** trocar o tipo pelo draw.io não foi feito (a forma e a cor do balão no draw.io não dizem o tipo do Rastro sem ambiguidade); o tipo continua pelo painel do passo.
  - **Anotações:** formas e texto sem `rastroId` são guardados como células soltas, aplicados de novo ao abrir, e nunca entram no fluxo, no prompt nem na IA. Balão do fluxo apagado no editor não apaga nada: aviso de que ele volta quando o desenho abrir de novo.
  - **Verificado no navegador, com o draw.io de verdade, clique de verdade e toda requisição para fora bloqueada:** arrastar o balão de início gravou o desenho e a posição na visão de negócio; uma forma da coluna virou anotação guardada; ao reabrir, o balão estava 164 px à direita e a anotação voltou; a visão de negócio mostrou o balão no lugar novo; editar o texto de uma recusa no draw.io virou texto do usuário confirmado na visão de negócio; o `autosave` chega sem compressão; console sem erro. Prints em `docs/telas/fase-65/`.
  - **Não verificado:** a janela Photino e o WebKit; o "Reorganizar" volta ao XML gerado quando o desenho abriu, e não ao código atual (o desenho de origem já não está na tela).
  - **Testes:** backend 1161/1161 (API-DRWL-001 a 011); frontend 875/875; build sem aviso.

### Fase 67: criar e mudar o fluxo pelo draw.io `[x]` (depende da 66)

- [ ] No modo "Editar fluxo", o draw.io vale como a tela de edição de hoje: caixa nova é um método novo (com o diálogo de descrever o que ele faz), ligação nova é uma chamada nova, apagar e mover entre ramos também, e tudo vira o mesmo rascunho (Fases 7 a 9).
- [ ] O prompt e a validação da mudança saem do rascunho como hoje, determinísticos, sem IA.
- [ ] Ligação desenhada não vira `extracted` nem `confirmed`: entra no rascunho como mudança pedida.
- **Aceite:** a mesma mudança feita na tela de edição de hoje e no draw.io gera o mesmo rascunho e o mesmo prompt (teste de igualdade).
- **Registro (2026-11-27):**
  - **Como funciona:** no modo "Editar fluxo", o botão draw.io abre o grafo do rascunho, e cada autosave é comparado com o anterior por uma função pura (`drawioToDraft`), que chama as mesmas funções da tela de edição (`addStep`, `connect`, `removeEdge`, `reassign`, `removeStep`). Caixa sem `rastroId` vira passo novo (losango vira decisão), com o nome do texto da caixa; seta nova entre balões vira chamada nova; seta religada move o passo; balão apagado tira o passo do fluxo; seta apagada tira a ligação. O passo de entrada e passo de outro sistema não se editam, com o aviso da tela de hoje. O passo novo abre no painel, para descrever o que ele deve fazer. Nesse modo, nada vai para a tabela do draw.io (as anotações não se aplicam, para não virarem passos).
  - **Teste de igualdade:** passo novo e ligação, tirar passo e mover ligação, feitos pelas funções da tela e pelo draw.io (dois XML), dão o mesmo rascunho.
  - **Defeito achado no navegador e corrigido:** no draw.io de verdade, a caixa nasce vazia e ganha o texto num autosave seguinte, e a seta pode ser desenhada antes; como cada autosave se compara com o anterior, a caixa nunca contava como nova. Agora vale a caixa que ainda não virou passo e a seta do editor que ainda não foi ligada (teste do caso).
  - **Verificado no navegador, com o draw.io de verdade:** no modo de edição, uma caixa da coluna de formas com o texto "ValidarCadastro" virou passo novo (1 mudança, aviso e painel do passo aberto); apagar o balão "Is valid name" tirou o passo do fluxo, e o prompt cita a saída; nada saiu da máquina; console sem erro. Print em `docs/telas/fase-67/`.
  - **Limites:** desfazer no Rastro não desfaz o desenho dentro do draw.io, e o contrário também; mudar o rascunho pelo painel com o draw.io aberto não redesenha o editor (o desenho de origem não está na tela para gerar o XML de novo); o balão de entrada apagado no editor só volta ao reabrir.
  - **Testes:** frontend 889/889; build sem aviso; backend sem mudança.

### Fase 68: paridade, quadro de fluxos e fim do plano `[x]` (depende da 67)

- [x] Lista do que a tela faz hoje em cada desenho (painel do nó, busca, trilha, recorte, legenda, minimapa, teclado, exportações, links para o código, quadro de fluxos) e, para cada item, onde ele vale no draw.io ou por que não vale.
- [x] Lista de paridade (2026-11-27), o que a tela faz hoje e onde vale no draw.io:

  | O que a tela faz | No draw.io dentro do Rastro |
  |---|---|
  | Painel do passo ao clicar | vale: o clique num balão abre o painel do nó (Fase 64) |
  | Links para o código (host e editor) | vale: cada balão leva o link do host no `.drawio` (o draw.io abre o link pelo próprio menu) |
  | Mover balão e guardar a posição | vale: grafo, mapa e visão de negócio, com a visão de negócio recebendo a posição de volta (Fase 65) |
  | Texto do passo (visão de negócio) | vale: edição no balão vira texto do usuário (Fase 66) |
  | Tipo do passo | não vale: a forma do balão não diz o tipo do Rastro sem ambiguidade; o tipo segue pelo painel |
  | Anotar | vale, e só no draw.io: formas e texto livres, guardados e reaplicados (Fase 66) |
  | Editar o fluxo (rascunho, prompt e validação) | vale no modo "Editar fluxo": criar, ligar, mover e tirar passos (Fase 67); desfazer fica separado entre o Rastro e o draw.io |
  | Exportar | vale: o menu Exportar baixa o `.drawio` atual do editor; PNG, SVG e Mermaid ficam nos desenhos de origem |
  | Busca, trilha e recorte do grafo | não vale: são do Foblex; o draw.io tem a própria busca de formas, que não conhece o fluxo |
  | Legenda, minimapa e zoom | o draw.io tem zoom e esboço próprios; a legenda fica no desenho de origem e no quadro |
  | Teclado e leitor de tela | fraco no draw.io (a razão de ele não ser o padrão, ADR-011); os desenhos de origem seguem acessíveis |
  | Comparar levantamentos | não vale: a comparação só existe no grafo |
  | Quadro de fluxos | vale: as faixas como molduras, com mover e anotar (ver o item abaixo) |
- [x] Quadro de fluxos no draw.io: as faixas como molduras, com mover e anotar.
  - **Registro (2026-11-27):** botão "Abrir no draw.io" na tela do quadro (só com o draw.io na instalação), que mostra no editor o `.drawio` do quadro (uma moldura por faixa, os passos, o glossário e a legenda); "Voltar às faixas" volta à tela de hoje. Cada balão leva a faixa (`rastroLane`), e mover grava a posição pela rota de layout do quadro, por faixa; o texto editado vai pela rota de texto do levantamento da faixa; as anotações ficam numa coluna nova do quadro (migration `QuadroDrawio`, `GET` e `PUT api/boards/{id}/drawio`, com as mesmas regras das anotações do levantamento). Verificado no navegador com o draw.io de verdade e a rede de fora bloqueada: um quadro com dois fluxos do próprio Rastro abriu no editor; arrastar uma recusa gravou a posição na faixa certa; uma forma solta virou anotação guardada e voltou ao reabrir; nada saiu da máquina; console sem erro. Prints em `docs/telas/fase-68/`. O clique num balão do quadro só seleciona (a tela do quadro não tem ação de abrir o passo). Testes: backend 1171/1171; frontend 900/900.
- [x] Levantamento de UX completo, correções e release pela skill `gerar-release`. O passo de UX da release 0.12.0 (todas as rotas em 1440 e 360 px, nas paletas Papel, Carta náutica e Planta técnica e no tema escuro, com o draw.io e o quadro no draw.io; 96 telas, sem rolagem horizontal nem erro no console) achou um defeito, corrigido antes da versão: em tela estreita, o draw.io ficava espremido pelo painel do nó, que agora começa recolhido, como na visão de negócio.
  - **Registro da release (2026-11-28):** a correção entrou no PR #151 e a versão no #152; a tag `v0.12.0` disparou o workflow de release, que baixou o draw.io da versão fixa, conferiu o SHA-256 e montou o pacote. Backend, frontend e publicação passaram, e a `rastro-ai` 0.12.0 está listada no nuget.org. Fica sem teste real, como previsto nos riscos, a janela no WebKit do macOS e do Linux.

### Fora de escopo

- Nuvem do diagrams.net, Google Drive, OneDrive, colaboração em tempo real e plugins de terceiros: ficam desligados.
- Trocar o Foblex pelo draw.io nos desenhos atuais.
- Editar no draw.io o banco (mapa relacional) e o C4.

### Riscos

- Tamanho do pacote (hospedagem B) e tempo de abertura do draw.io.
- Acessibilidade do draw.io, que é a razão de ele não virar o padrão.
- Diferença entre WebView2 (Windows) e WebKit (macOS e Linux) para um `iframe` grande; o macOS e o Linux podem ficar sem teste real, como na abertura de link.
- Conflito entre a edição no draw.io e no desenho de origem abertos ao mesmo tempo.
- O draw.io muda o formato entre versões: versão fixa e atualização só com teste.

## Draw.io que não abria a partir do Mermaid `[x]` (pedido do dono em 2026-11-28)

Na 0.12.0, o dono clicava no draw.io e ele não abria: aparecia só o aviso "Disponível no grafo e na visão de negócio". O registro da janela confirmou que o draw.io nunca chegou a abrir nela, e o último desenho guardado era o Mermaid. O botão aparece ativo no Mermaid, mas a página recusava, porque o Mermaid não vira `.drawio`. No teste apareceu um segundo caso da mesma família: com a visão de negócio guardada como origem do draw.io, um fluxo sem decisão nem notificação tentava por 5 segundos e desistia com "A visão de negócio ainda não está desenhada. Espere ela aparecer e tente de novo.", e esperar não resolvia.

- [x] Clicar no draw.io a partir do Mermaid abre o draw.io com o grafo horizontal, que mostra o mesmo fluxo.
- [x] Visão de negócio vazia (só a entrada), pelo botão ou pela escolha guardada, abre o draw.io com o grafo. Mapa que não desenha cai no grafo depois das tentativas, em vez de desistir. A volta é sempre para o grafo, que nunca cai de novo nesse caminho.
- [x] Testes `WEB-DRIO-041` a `043`.
- [x] A janela continuava mostrando a tela antiga depois de o pacote ser atualizado. A API mandava o `index.html` sem `Cache-Control`, e o WebView2 reaproveitava do disco a página guardada, que apontava para o `main` da versão anterior; no Chrome, que nunca tinha guardado a página, a correção aparecia. O `index.html` da tela e o do draw.io passam a sair com `Cache-Control: no-cache` (a janela confere a versão a cada abertura, pelo ETag); os arquivos com hash no nome seguem como estão. Quem já tem a página guardada a recebe nova assim que o guardado vence ou o cache da janela é limpo. Testes `API-CACHE-001` e `002`.

## Excluir levantamento pela lista da tela inicial `[x]` (pedido do dono em 2026-11-28)

O dono quer limpar a lista: levantamento que falhou ou ficou antigo só se excluía abrindo cada um. A rota `DELETE api/surveys/{id}` já existe e a tela do levantamento já a usa; falta oferecer na lista, como a tela de quadros faz.

- [x] Botão "Excluir" em cada linha da lista, ao lado de "Abrir", com o nome do levantamento no rótulo para o leitor de tela. Não aparece em levantamento na fila ou em análise (a API recusa, com `SURVEY_RUNNING`).
- [x] Confirmação no diálogo do tema, com os mesmos textos da tela do levantamento. Confirmado, a linha sai da lista (e da seleção para o quadro) e aparece o aviso "Levantamento de ... excluído."; se a API recusar, o aviso de erro fica na lista e a linha continua.
- [x] Testes da tela.

## Draw.io com balões compactos e direção na própria barra `[x]` (pedido do dono em 2026-11-28)

No draw.io os balões do grafo saíam grandes demais: herdavam a largura da tela (de 232 a 252 px no mínimo e até 440 px num passo ou 640 px numa validação), feita para o texto caber numa linha só. E o desenho montava na direção do grafo de origem, então para vê-lo na vertical era preciso trocar o grafo e voltar ao draw.io.

- [x] Tamanho próprio do draw.io (`drawioNodeSize`): o texto quebra em linhas, a largura mira cerca de 160 px de texto (de 100 a 280 px) e a altura cresce com as linhas, contando a linha da referência do código. O balão nunca fica mais estreito que a palavra mais longa, porque o draw.io só quebra no espaço. O grafo é disposto de novo com esses tamanhos, para os balões ficarem juntos; as posições arrastadas na tela não vão para o draw.io, que guarda as dele.
- [x] Seletor "Vertical / Horizontal" na barra do draw.io, só quando a origem é o grafo, com vertical por padrão e a escolha lembrada no navegador. A troca remonta o desenho (o grafo volta à tela por um instante, porque é ele que gera o XML); com posições ou anotações guardadas, pede confirmação e as apaga antes, como o "Reorganizar".
- [x] Testes `WEB-DRIO-044` a `050`.
- [x] Passo de UX da release 0.13.0 (tela inicial e tela do levantamento, em 1440 e 360 px, com a loja fictícia e um `RASTRO_HOME` temporário). Achou dois defeitos, corrigidos antes da versão:
  - em 360 px a barra do draw.io não cabia numa linha: a barra de desenhos encolhia até virar uma coluna de botões, o "Reorganizar" saía cortado e o editor sobrava como uma tira no pé da tela. A barra passa a quebrar de linha, e a barra de desenhos não encolhe (`WEB-DRIO-051`);
  - depois de excluir um levantamento pela lista, o foco caía no `body`, porque o botão que abriu o diálogo sai com a linha. Ele passa a ir para o título da página (`WEB-LIST-DEL-004`).

## Draw.io em notação de processo, com layout em camadas `[x]` (pedido do dono em 2026-11-28)

Antes da release 0.13.0, o dono pediu que o desenho no draw.io tivesse a organização de um fluxograma profissional: linhas retas, sem curva e centradas nas formas, e as regras de processo do Bizagi (BPMN). O draw.io herdava a disposição da linha do tempo da tela (o passo seguinte do método na mesma coluna e os galhos ao lado), que no draw.io deixava galhos longe do passo de origem e ligações com volta longa.

- [x] Notação de processo no draw.io dentro do Rastro: a entrada é o evento de início, a condição é o gateway em losango com a pergunta fora dele, o `return` é o evento de fim e o `throw`, o fim com erro; o resto segue como tarefa. O texto fica do lado livre: na vertical, a pergunta à esquerda do losango; na horizontal, em cima; o fim, embaixo do círculo. O arquivo baixado pelo "Baixar para o draw.io" segue com os balões compactos.
- [x] Layout em camadas do ELK, que vem no draw.io e roda sem rede: ao abrir o desenho gerado sem nada guardado, o Rastro pede o layout na direção escolhida, com as ligações em ângulo reto, sem porta fixa (centradas) e sem canto arredondado. O resultado vira o desenho gerado (o "Reorganizar" volta a ele) e não é gravado como ajuste da pessoa; o desenho com posições guardadas abre como foi guardado. Contar o texto fora das formas no layout do ELK trocava as ligações por diagonais, por isso o espaço entre as formas é que cabe o texto.
- [x] Testes `WEB-DRIO-052` a `057`.
- [x] Passo de UX da release 0.13.0 para esta mudança (loja fictícia, `RASTRO_HOME` temporário, 1440 e 360 px, vertical e horizontal). Achou um defeito, corrigido antes da versão: um desenho com posições guardadas numa versão anterior aplicava o tamanho do balão antigo ao evento e ao gateway, e o círculo e o losango saíam esticados. A forma de tamanho fixo passa a manter o tamanho dela, centrada no lugar guardado (`WEB-DRMG-014`).

## Governança: lições da release 0.13.0 `[x]` (pedido do dono em 2026-11-28)

A entrega da 0.13.0 mostrou cinco pontos em que a governança não alcançou a IA. O dono pediu para melhorar.

- [x] O hook de nomes públicos não via o commit com `git add` no mesmo comando: o stage ainda está vazio quando ele roda, e o nome de um repositório do dono entrou num commit (só o `gh pr create` barrou). Ele passa a conferir também a árvore e os arquivos novos nesse caso (`HOOK-NOMES-012` a `014`).
- [x] Testes do frontend só por `npm run test:ci`: o `rtk` reescreveu `npx ng test --watch=false` sem os argumentos e o Karma não terminou. A skill `executar-plano-faseado` mandava justamente esse comando.
- [x] Conferir na janela própria, e não só no navegador, o que mexe no que a janela carrega ou guarda, e registrar onde fica o perfil do WebView2 para diagnóstico (`CLAUDE.md` e skill `gerar-release`).
- [x] Barra ou cabeçalho que ganha controle se confere em 360 px na própria fase, com o caminho do print por emulação de tela (`CLAUDE.md` e skill `executar-plano-faseado`).
- [x] Mudança no `.drawio` gerado se confere com um desenho guardado na versão anterior (`CLAUDE.md` e as duas skills), e o passo de UX da release ganha o roteiro de montagem da loja fictícia.

## Defeitos do draw.io achados na gravação dos vídeos `[ ]` (pedido do dono em 2026-11-29)

Gravando o episódio 15 da série (draw.io dentro do Rastro), com o pacote 0.13.0, um `RASTRO_HOME` temporário e as fixtures públicas `NegocioPedidos` e `NegocioPagamentos`, apareceram três defeitos. Nenhum foi corrigido ainda; cada um entra com teste e com a conferência em 1440 e 360 px.

- [ ] **Fluxo de mais de um sistema sai quebrado no draw.io.** No levantamento de `PedidosController.Cancelar` com a costura em `pagamentos`, as molduras dos sistemas ("pedidos" e "pagamentos") aparecem vazias e os passos ficam fora delas, abaixo das molduras. Acontece em 360 e em 1440 px. O fluxo de um sistema só (`EstornosController.Criar`) sai certo. Suspeita: o layout em camadas do ELK (Fase da notação de processo) posiciona os passos sem considerar o contêiner do sistema. Conferir também com desenho guardado na versão anterior (regra do `CLAUDE.md`).
- [ ] **Arrastar um balão no draw.io em tela estreita esconde o desenho.** Em 540 px, soltar um balão abre o painel do passo; o editor encolhe e o desenho sai da área visível, e não volta ao recolher o painel nem ao fechar o passo. Esperado: o arraste não abre o painel (só o clique sem arrastar), ou o editor mantém o enquadramento quando o painel abre e fecha.
- [ ] **Trocar a direção recarrega o editor inteiro.** O clique em "Horizontal" ou "Vertical" mostra por um instante o grafo de origem e depois "Abrindo o editor draw.io…" e "Carregando…", cerca de 1,5 s, e o desenho novo abre sem enquadrar (passos cortados na borda). Esperado: remontar o desenho dentro do editor já aberto, sem voltar ao grafo, e enquadrar o desenho inteiro ao terminar.

## Fase 69: N+1 na lambda do LINQ e no lazy loading `[x]` (pedido do dono em 2026-12-28)

Um comentário numa postagem perguntou se o Rastro pega o N+1 que nasce do lazy loading na hora de montar o DTO. Não pegava: só contava como laço o `for`, o `foreach`, o `while` e o `do`, e só via chamada que consulta, não a leitura de uma navegação.

- [x] A lambda de um LINQ em memória (`Enumerable`), do `List.ForEach` e do `Parallel` conta como laço, para consulta e para gravação. A lambda que o EF traduz para SQL (árvore de expressão) não conta, nem o que está dentro dela, e a que só monta um `IQueryable` também não.
- [x] Navegação lida de cada item de uma lista (`pedidos.Select(p => p.Cliente.Nome)`, `foreach`) vira achado quando há prova: lazy loading ligado (`UseLazyLoadingProxies` com navegação virtual, ou `ILazyLoader` na entidade), lista que sai de uma consulta do EF (também por variável, repositório e serviço fino) e nenhum `Include` ou `AutoInclude` para ela. Um achado por navegação em cada método.
- [x] Sem prova, sem achado: consulta reatribuída, `Include` montado em execução, lista recebida por parâmetro, `LazyLoadingEnabled = false` em algum ponto da solution, navegação de volta para a entidade de origem e método que também carrega a entidade da navegação (o EF pode já ter ligado as duas na memória).
- [x] Decisão: usa o achado de consulta dentro de laço (`QueryInLoop`), com mensagem própria nos três idiomas, como o N+1 de escrita. Tela, API e prompt de melhoria não mudam.
- [x] Testes `EXT-DBF-040` a `048`, com as fixtures fictícias `LojaLazy`, `LojaLazyLoader` e `LojaSemLazy`.
- [x] Leitura da navegação em outro método, que recebe o item: `pedidos.Select(ParaDto)`, `p.ParaDto()`, `mapper.Mapear(p)` e `new PedidoDto(p)`, em até três saltos. O achado fica em quem percorre a lista e diz quem lê a navegação.
- [x] Sintaxe de consulta (`from p in pedidos select ...`) e grupo de métodos (`ids.Select(repositorio.ObterAsync)`) contam como laço. O método passado pelo nome a um LINQ em memória também vira passo do fluxo, como já era com a lambda.
- [x] O `UseLazyLoadingProxies` vale para o `DbContext` em que aparece (`OnConfiguring`, `AddDbContext<T>`, `AddSqlServer<T>` ou `new DbContextOptionsBuilder<T>()`). Quando o código não diz de qual contexto é, vale para todos.
- [x] Caminho absoluto do Windows (`C:/...`) e `..` com barra invertida são recusados em qualquer sistema. No Linux eles passavam por nome de arquivo: não saíam do repositório, mas a resposta era "não encontrado" no lugar de "caminho inválido", e quatro casos de teste falhavam.
- [x] Testes `EXT-DBF-049` a `054`, com a fixture fictícia `LojaDoisContextos`.
- [ ] Projeção que o EF avalia no cliente: `db.Pedidos.Select(p => ParaDto(p))`, com `ParaDto` lendo a navegação.
- [ ] Contexto recebido por interface (`ILojaContext`): com dois `DbContext` e só um com proxies, a navegação virtual do outro ainda vira achado.
- [ ] Item recebido por construtor primário (`record PedidoDto(Pedido p)`) ou repassado por `: this(...)` e `: base(...)`.

## Correções para a 0.14.0 `[x]` (pedido do dono em 2026-12-28)

- [x] Botões do canvas em tela baixa: a coluna cobria o botão Legenda e, com o painel embaixo, os últimos botões (Buscar entre eles) ficavam fora da área. Com até 464 px de altura de canvas, os botões passam a três colunas curtas. A legenda abre ao lado da coluna, e a sobra invisível da coluna não rouba mais o clique de "Só o método de entrada". Fica de fora a edição em 390 px ou menos, em que o canvas tem menos de 180 px de altura.
- [x] Botões Aproximar e Afastar: só mudavam a escala guardada pelo Foblex, sem redesenhar. A tela não mudava de tamanho, e a ligação se soltava dos passos no arrasto seguinte. Valia também para a visão de negócio.
- [x] Cadastro de repositório no Windows: a troca do `config.json` era recusada quando a API estava relendo o arquivo, e o cadastro devolvia erro 500. A gravação agora espera a leitura, por até 1 segundo.
- [ ] Depois da 0.14.0: no desenho Mermaid, em tela baixa, a coluna de botões não cabe e os últimos ficam cortados (visto no passo de UX da release).

## Roslyn 5.12 e o SDK mínimo `[ ]` (decisão do dono em 2026-11-16)

O Dependabot propôs o Roslyn 5.12 (`Microsoft.CodeAnalysis.CSharp.Workspaces` e `Workspaces.MSBuild`). Ele exige o MSBuild 18.7.1, e o MSBuild vem do SDK do .NET instalado na máquina de quem usa (MSBuildLocator): o SDK 10.0.1xx traz o MSBuild 18.0, o 10.0.2xx traz o 18.3, e só a faixa 10.0.3xx em diante atende. O dono decidiu ficar no Roslyn 5.9 por ora, e o Dependabot deixou de propor versão nova do Roslyn.
- [ ] Na subida e no levantamento, conferir a versão do MSBuild que o MSBuildLocator achou e, abaixo do mínimo, avisar na tela, na CLI e no MCP qual SDK instalar (mensagem nos três idiomas).
- [ ] Subir o Roslyn para a versão nova, junto com o `Microsoft.Build.Framework` de compilação, e o SDK mínimo no README, no README do pacote e na ADR-002.
- [ ] Tirar a regra do Roslyn do `dependabot.yml`.

## Levantamento de UX do fim do plano `[x]`

- [x] **Fim do plano do banco, 2026-11-06** (Fases 36 a 42): [`plano-ux-2026-11-06-fim-plano-banco.md`](../frontend/plano-ux-2026-11-06-fim-plano-banco.md), com 54 achados em cinco fases (PROPOSTA, nada implementado). As pendências do plano do banco estão consolidadas em [Fim do plano do banco](#fim-do-plano-do-banco-pendências-consolidadas).

- [x] **Revisão geral de 2026-10-30** (pedido do dono, depois da Fase 28): [`plano-ux-2026-10-30-revisao-geral.md`](../frontend/plano-ux-2026-10-30-revisao-geral.md). O botão desalinhado era o "Mostrar chamadas do .NET" (8px abaixo dos vizinhos); as três alturas de controle viraram dois tokens; o texto do passo, o rótulo da moldura na abertura e o desenho consolidado foram acertados. Os itens de risco alto (fase A) esperam aprovação.

- [x] Frontend inteiro levantado em 2026-10-16 (3 agentes de leitura, padrão `ux-refactor-process`): plano em [`docs/frontend/plano-ux-2026-10-16.md`](../frontend/plano-ux-2026-10-16.md), com 46 achados em 4 fases. As Fases A a C (risco baixo e médio) podem ser executadas; a Fase D (texto, esconder, reorganizar) espera aprovação do dono item a item.

## Fora de escopo deste plano

- SaaS (o código do cliente nunca sai da máquina dele; ver ADR-002).
- Linguagens além de C# e TypeScript (Angular): a [ADR-005](../adr/adr-005-extrator-angular.md) abriu só o Angular.
- Frontends que não são Angular (React, Vue) e o template do Angular além do leitor leve da Fase 26 (`@switch`, `ng-template`, diretivas próprias).
- Chamada para SaaS de terceiros (gateway, CRM, e-mail): continua `External`, porque o código deles não está na máquina.
- Mensageria (fila e tópico) como fronteira entre sistemas: mesmo mecanismo da costura HTTP, com um índice de consumidores. Entra depois que a Fase 25 provar o modelo de trechos.
- Edição, prompt e validação através de vários sistemas (a Fase 25 trava os três num trecho só).

## Ordem e justificativa

0 → 1 → 2 → 3 é o caminho mínimo para saber se o projeto vale a pena (checkpoint go/no-go na Fase 3). O modo agente (4) vem antes do modo provedor (5) porque já entrega IA sem custo de API e cria o validador de prova que os dois usam. IA (4–6) vem antes da edição (7–9), porque editar um grafo com buracos gera prompts errados. As Fases 10 e 11 são independentes e podem trocar de ordem conforme a necessidade.
