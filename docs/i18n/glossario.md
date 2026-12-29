# Glossário de tradução

Termos do Rastro nos três idiomas ([ADR-009](../adr/adr-009-multilingue.md)). Toda tradução de tela, mensagem e documentação parte daqui. Termo novo do produto entra aqui antes de entrar nos arquivos de tradução.

## Regras de estilo

| | Inglês (`en-US`) | Espanhol (`es`) |
|---|---|---|
| Tratamento | "you", direto | "tú", neutro latino-americano (sem "vosotros", sem voseo) |
| Botão | verbo no imperativo, só a primeira letra maiúscula ("Run validation") | verbo no infinitivo ("Ejecutar validación") |
| Título de tela | só a primeira letra maiúscula ("Flow map") | só a primeira letra maiúscula ("Mapa del flujo") |
| Número e data | pelo idioma ativo, nunca formato fixo | pelo idioma ativo, nunca formato fixo |
| Reticências | "Browse…" (caractere único) | "Examinar…" (caractere único) |

Nunca se traduz: Rastro AI, nomes de produto (.NET, Angular, Roslyn, MCP, Claude, OpenAI, Gemini, SQL Server, PostgreSQL, Structurizr, Mermaid), identificadores, `extracted`, `inferred`, `confirmed` quando aparecem como valor técnico.

## Fluxo e levantamento

| Português | Inglês | Espanhol |
|---|---|---|
| levantamento | trace | rastreo |
| levantar (o fluxo) | trace (the flow) | rastrear (el flujo) |
| fluxo | flow | flujo |
| funcionalidade | feature | funcionalidad |
| ponto de entrada | entry point | punto de entrada |
| passo | step | paso |
| bifurcação | branch | bifurcación |
| ligação (aresta) | link | enlace |
| ponte (entre sistemas) | bridge | puente |
| entre sistemas | cross-system | entre sistemas |
| mapa do fluxo | flow map | mapa del flujo |
| regras do fluxo | flow rules | reglas del flujo |
| perguntas sobre o fluxo | flow questions | preguntas sobre el flujo |
| visão consolidada | consolidated view | vista consolidada |
| repositório | repository | repositorio |
| desatualizado (hash do commit mudou) | out of date | desactualizado |
| buraco (não resolvido no grafo) | gap | hueco |
| completar os buracos | fill gaps | completar huecos |
| entre fluxos (regra cruzada) | cross-flow | entre flujos |
| desfecho (fim de um caminho) | outcome | desenlace |
| recolhido / expandido | collapsed / expanded | contraído / expandido |
| visão de negócio | business view | vista de negocio |
| passo-chave | key step | paso clave |
| notificação | notification | notificación |
| recusa | rejection | rechazo |
| chamada entre sistemas | cross-system call | llamada entre sistemas |
| proposto (texto ainda não confirmado) | proposed | propuesto |
| balão (passo-chave desenhado) | bubble | globo |
| ponto de dobra (da ligação) | bend point | punto de quiebre |
| reorganizar (volta à organização automática) | rearrange | reorganizar |
| texto de negócio (do passo-chave) | business text | texto de negocio |
| texto da regra (gerado sem IA) | rule text | texto de la regla |
| detectado (tipo que a regra achou) | detected | detectado |
| sugerir textos (a IA propõe os textos que faltam) | suggest texts | sugerir textos |
| o código mudou desde a confirmação | code changed since confirmation | el código cambió desde la confirmación |
| mostrar na visão de negócio (nó vira passo-chave) | show in the business view | mostrar en la vista de negocio |
| quadro (vários fluxos lado a lado) | board | tablero |
| faixa (o fluxo de um levantamento no quadro) | lane | carril |
| glossário do quadro (termos da empresa, um por linha) | board glossary | glosario del tablero |
| legenda (cores e formas dos tipos de passo) | legend | leyenda |

## Tipos de passo

| Português | Inglês | Espanhol |
|---|---|---|
| Entrada | Entry | Entrada |
| Método | Method | Método |
| Decisão | Decision | Decisión |
| Laço | Loop | Bucle |
| lazy loading (EF Core; não se traduz) | lazy loading | lazy loading |
| Tratamento de erro | Error handling | Manejo de errores |
| Retorno antecipado | Early return | Retorno anticipado |
| Exceção | Exception | Excepción |
| Chamada externa | External call | Llamada externa |
| Não resolvido | Unresolved | No resuelto |
| Desvio do laço | Loop jump | Salto del bucle |

## Origem e confiança

| Português | Inglês | Espanhol |
|---|---|---|
| Extraída do código | Extracted from code | Extraída del código |
| Inferida (a conferir) | Inferred (to review) | Inferida (por revisar) |
| Confirmada por você | Confirmed by you | Confirmada por ti |
| proposta | proposal | propuesta |
| validador de prova | evidence check | verificación de evidencia |
| confirmar / descartar | confirm / dismiss | confirmar / descartar |
| agente (MCP) | agent (MCP) | agente (MCP) |
| provedor de IA | AI provider | proveedor de IA |
| modo agente / modo provedor | agent mode / provider mode | modo agente / modo proveedor |

## Mudança e validação

| Português | Inglês | Espanhol |
|---|---|---|
| rascunho (da mudança) | draft | borrador |
| prompt da mudança | change prompt | prompt del cambio |
| validação | validation | validación |
| nota (da validação) | score | puntuación |
| documentação do fluxo | flow documentation | documentación del flujo |
| sugestão de melhoria | improvement suggestion | sugerencia de mejora |
| complexidade ciclomática | cyclomatic complexity | complejidad ciclomática |
| achado | finding | hallazgo |
| gravidade (alta, média, baixa) | severity (high, medium, low) | gravedad (alta, media, baja) |

## Banco

| Português | Inglês | Espanhol |
|---|---|---|
| banco (de dados) | database | base de datos |
| banco vivo | live database | base de datos en vivo |
| esquema | schema | esquema |
| mapa relacional | relational map | mapa relacional |
| tabela, coluna, chave, índice | table, column, key, index | tabla, columna, clave, índice |
| chave estrangeira | foreign key | clave foránea |
| análise de consulta | query analysis | análisis de consulta |
| plano estimado | estimated plan | plan estimado |
| leitura sem limite | unbounded read | lectura sin límite |
| string de conexão | connection string | cadena de conexión |
| lê / inclui em / altera / exclui de | reads / inserts into / updates / deletes from | lee / inserta en / actualiza / elimina de |

## Tela e configuração

| Português | Inglês | Espanhol |
|---|---|---|
| Configurações | Settings | Configuración |
| Idioma | Language | Idioma |
| Paleta | Palette | Paleta |
| Papel | Paper | Papel |
| Carta náutica | Nautical chart | Carta náutica |
| Planta técnica | Blueprint | Plano técnico |
| Procurar… | Browse… | Examinar… |
| Cancelar / Salvar / Excluir | Cancel / Save / Delete | Cancelar / Guardar / Eliminar |
| comando de build / de testes | build command / test command | comando de compilación / de pruebas |
