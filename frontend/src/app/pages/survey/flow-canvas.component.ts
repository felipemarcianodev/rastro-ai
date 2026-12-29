import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { LanguageService } from '../../core/i18n/i18n';
import { DB_SURVEY_ORIGIN_PARAM } from '../../core/database/query-analysis';
import {
  EFMarkerType,
  F_CONNECTION_BUILDERS,
  FCanvasChangeEvent,
  FCanvasComponent,
  FCreateConnectionEvent,
  FFlowModule,
  FReassignConnectionEvent,
  FSelectionChangeEvent,
  FTriggerEvent,
  isOnFlowBackground,
  middleButtonEventTrigger,
  primaryButtonEventTrigger,
} from '@foblex/flow';
import { applyZoom } from './canvas-zoom';
import { DrawingSwitcherComponent } from './drawing-switcher.component';
import { Latest } from '../../core/graph/latest';
import { StepMove, stepFrom } from '../../core/graph/keyboard';
import { COLLAPSED_PREFIX, collapsedOwner } from '../../core/graph/collapse';
import { codeReference, graphToDrawio } from '../../core/graph/drawio';
import { HostLinkOf } from '../../core/graph/link-template';
import { SvgColors, httpLabel, toMermaid, toSvg } from '../../core/graph/export';
import {
  LAYOUT_DIRECTION_SLUG,
  readLayoutDirection,
  saveLayoutDirection,
  LayoutDirection,
  NodeBox,
  DRAWIO_AXIS_DIRECTION,
  DrawioAxis,
  drawioNodeSize,
  drawioProcessSize,
  isOutsideCanvas,
} from '../../core/graph/layout';
import { FOLD_ACTION, FOLD_GLYPH, FoldState, foldStates } from '../../core/graph/branches';
import { NodeText, findGuards, outcomeText, withGuards } from '../../core/graph/guards';
import { plainLabel } from '../../core/graph/plain';
import {
  BLOCK_KIND_SLUG,
  FlowAxis,
  FlowBlock,
  Port,
  SystemInfo,
  TimelineHead,
  TimelineRepeat,
  flowDrawing,
  timelineRoutes,
} from '../../core/graph/timeline-layout';
import { dbBadgeText } from './flow-db-tables';
import { NODE_EFFECT_HINT, NODE_EFFECT_LABEL, NODE_EFFECT_SLUG, NodeEffect, effectOf, effectText, entryCodeOnly, splitLabel } from '../../core/graph/reading';
import { FlowSummary, flowSummary, readingLabel } from '../../core/graph/summary';
import { TREE_CONNECTION, TreeConnectionBuilder } from '../../core/graph/tree-connection';
import { Trail } from '../../core/graph/trail';
import { EDGE_ORIGIN_MARK, EDGE_ORIGIN_MARK_LABEL, EDGE_ORIGIN_MARK_SLUG, EDGE_ORIGIN_ORDER } from '../../core/graph/origin';
import {
  FINDING_SEVERITY_SLUG,
  FindingSeverity,
  CHANGE_KIND_LABEL_KEY,
  CHANGE_KIND_SLUG,
  EDGE_CONFIDENCE_SLUG,
  EdgeConfidence,
  FlowEdge,
  FlowGraph,
  FlowNode,
  NODE_KIND_GLYPH,
  NODE_KIND_LABEL_KEY,
  NODE_KIND_SLUG,
  NodeKind,
  ProposalOrigin,
} from '../../core/models';

const MIN_READABLE_SCALE = 0.6;
const READABLE_SCALE = 0.85;
const FIT_PADDING = 80;
// Até quanto o ponteiro pode andar entre apertar e soltar para ainda contar como clique.
const CLICK_TOLERANCE_PX = 5;
const POSITIONS_KEY = 'rastro.positions.';
// Abaixo desta escala os rótulos das ligações viram ruído: somem.
const FAR_SCALE = 0.45;
// Passo do teclado (Alt+setas) ao mover um nó.
const KEY_STEP = 24;
const UNDO_RESET_MS = 8000;
// Aviso "Passo movido. Desfazer" (UX-G-F06) e a pilha de posições que ele desfaz.
const UNDO_MOVE_MS = 6000;
const MOVE_HISTORY_LIMIT = 50;
// Layout que passou disto deixa o "Desenhando o grafo…" visível nas próximas vezes (UX-G-F08).
export const SLOW_LAYOUT_MS = 500;
const SLOW_LAYOUT_PAINT_MS = 40;
const SHORTCUTS_KEY = 'rastro.shortcutsHintSeen';

const WALK_END_KEY: Record<StepMove, string> = {
  [StepMove.Forward]: 'flowCanvas.walkEnd.forward',
  [StepMove.Back]: 'flowCanvas.walkEnd.back',
  [StepMove.Next]: 'flowCanvas.walkEnd.siblings',
  [StepMove.Previous]: 'flowCanvas.walkEnd.siblings',
};
// A pior gravidade, em minúscula, no meio da frase do selo de achados.
const WORST_SEVERITY_KEY: Record<FindingSeverity, string> = {
  [FindingSeverity.Info]: 'flowCanvas.worst.info',
  [FindingSeverity.Warning]: 'flowCanvas.worst.warning',
  [FindingSeverity.Critical]: 'flowCanvas.worst.critical',
};
// Espera a pessoa parar de digitar antes de mover a câmera até o resultado.
const MATCH_CENTER_DELAY_MS = 250;
const LEGEND_KEY = 'rastro.legendOpen';
const BRIEF_KEY = 'rastro.brief';
// Largura da etiqueta "banco", "mensagem" (Fase 23) no passo.
const EFFECT_PX = 76;
// Com o nome da tabela na etiqueta ("lê pedidos +2"), ela ganha espaço e corta com reticências.
const DB_EFFECT_PX = 112;
// Profundidade na cadeia de chamadas -> classe do passo: quanto mais fundo, mais leve (Fase 23).
const DEPTH_CLASS = ['', ' is-depth-1', ' is-depth-2'];

type Point = { x: number; y: number };

interface PlacedNode {
  node: FlowNode;
  box: NodeBox;
  // Rótulo em duas partes: o dono (que pode encolher com reticências) e o nome do método,
  // que nunca é cortado.
  owner: string;
  name: string;
  // Validação num passo só (Fase 19): o desfecho (throw, return, break) na ponta do passo.
  outcome?: { label: string; slug: string };
  // Linha do tempo (Fase 20): o passo aparece de novo aqui; este é o id do original.
  repeatOf?: string;
  // Fase 23: número de leitura (1, 2, 2.1), profundidade na cadeia de chamadas e o que o passo
  // faz no mundo.
  number?: string;
  depth: number;
  effect?: NodeEffect;
}

interface IndexedEdge {
  edge: FlowEdge;
  // Posição no array original (é o que a trilha usa).
  index: number;
}

@Component({
  selector: 'app-flow-canvas',
  imports: [FFlowModule, RouterLink, TranslatePipe, DrawingSwitcherComponent],
  templateUrl: './flow-canvas.component.html',
  styleUrl: './flow-canvas.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: F_CONNECTION_BUILDERS, useValue: { [TREE_CONNECTION]: new TreeConnectionBuilder() } }],
  host: { '(document:keydown.space)': 'onSpace($event, true)', '(document:keyup.space)': 'onSpace($event, false)', '(window:blur)': 'panning.set(false)', '(keydown)': 'onUndoKey($event)' },
})
export class FlowCanvasComponent {
  readonly graph = input.required<FlowGraph>();
  // Repositório do levantamento: nomeia o primeiro sistema no Mermaid exportado (Fase 25).
  readonly repository = input<string | undefined>(undefined);
  readonly surveyId = input<string>('');

  protected dbOriginQuery(): Record<string, string> | null {
    return this.surveyId() ? { [DB_SURVEY_ORIGIN_PARAM]: this.surveyId() } : null;
  }
  // Sistemas do levantamento (Fase 26): dão a linguagem de cada moldura.
  readonly systems = input<readonly SystemInfo[]>([]);
  readonly selectedId = input<string | null>(null);
  readonly trail = input<Trail | null>(null);
  readonly selectNode = output<string | null>();
  // "Próximo não resolvido": seleção que não é escolha de destino de caminho.
  readonly jumpTo = output<string>();
  // Árvore (Fase 18): abrir ou fechar o detalhe de um método (o recolher da página).
  readonly toggleFold = output<string>();
  readonly frameworkCount = input(0);
  readonly showFramework = input(false);
  readonly toggleFramework = output<void>();
  // Modo de edição (Fase 7): portas aparecem, ligar arrastando e mover a ponta de uma ligação.
  readonly editing = input(false);
  readonly createEdge = output<{ from: string; to: string }>();
  readonly reassignEdge = output<{ edge: FlowEdge; from?: string; to?: string }>();
  // Menu de contexto do passo (botão direito, tecla de menu ou Shift+F10), em coordenadas da janela.
  readonly nodeMenu = output<{ nodeId: string; x: number; y: number }>();
  // Passo em foco ("ver somente este fluxo"): ao trocar, o recorte é enquadrado de novo.
  readonly focusId = input<string | null>(null);
  // Chave das posições arrastadas pelo usuário (levantamento e recorte): cada visão guarda a sua.
  readonly layoutKey = input<string | null>(null);
  // Busca no grafo: passos que batem e o atual (Enter na busca).
  readonly matchIds = input<Set<string> | null>(null);
  readonly currentMatch = input<string | null>(null);
  readonly openSearch = output<void>();
  // Passos com anotação do usuário ganham a marca ✎.
  readonly noteIds = input<ReadonlyMap<string, string>>(new Map());
  // Comparando dois levantamentos: o que entrou e o que saiu ganham cor própria.
  readonly comparing = input(false);
  // Resumo do fluxo (Fase 23), montado junto com o desenho, para a visão geral.
  readonly summaryChange = output<FlowSummary>();
  // Troca de desenho pelo botão: a página troca o canvas pelo desenho consolidado (Fase 28).
  readonly directionChange = output<LayoutDirection>();
  private readonly moved = signal<Record<string, Point>>({});
  private autoBoxes = new Map<string, NodeBox>();
  protected readonly hasMoved = computed(() => Object.keys(this.moved()).length > 0);
  // "Reorganizar" pode ser desfeito por alguns segundos.
  protected readonly undoReset = signal<Record<string, Point> | null>(null);
  private undoTimer?: ReturnType<typeof setTimeout>;
  // Desfazer o arraste (UX-G-F06): posições antes de cada movimento, e as desfeitas para refazer.
  private moveHistory: Record<string, Point>[] = [];
  private moveRedo: Record<string, Point>[] = [];
  private snapshotTaken = false;
  protected readonly moveToast = signal(false);
  private moveToastTimer?: ReturnType<typeof setTimeout>;
  // Primeira visita: uma linha com os atalhos no rodapé (UX-G-F14).
  protected readonly shortcutsHint = signal(!readShortcutsSeen());
  // Layout lento (UX-G-F08): duração do último desenho e o aviso enquanto o próximo é calculado.
  readonly lastLayoutMs = signal(0);
  protected readonly drawingBusy = signal(false);
  protected readonly scale = signal(1);
  // Aviso ao leitor de tela quando a seta não tem para onde ir.
  protected readonly walkMessage = signal('');
  protected readonly legendOpen = signal(readLegendOpen());
  protected readonly direction = signal(canvasDirection(readLayoutDirection()));
  // Fase 21: a linha do tempo é a regra das três visões. A horizontal segue para a direita, com
  // os galhos descendo; a vertical e a árvore descem, com os galhos à direita. A árvore difere da
  // vertical só pela ligação: reta em ângulo, em vez de curva.
  protected readonly horizontal = computed(() => this.direction() === LayoutDirection.Horizontal);
  protected readonly tree = computed(() => this.direction() === LayoutDirection.Tree);
  private readonly axis = computed(() => (this.horizontal() ? FlowAxis.Right : FlowAxis.Down));
  protected readonly connectionType = computed(() => (this.tree() ? TREE_CONNECTION : 'bezier'));
  // Os comandos aparecem em português (Fases 20 e 21); o código fica no title e no painel do passo.
  // Fase 23: o método aparece pelo nome legível ("Get pending alerts"); a classe vai para baixo.
  private readonly text: NodeText = readingLabel;
  // Modo "Resumo" (Fase 23): só o código do método de entrada, com os métodos chamados fechados.
  protected readonly brief = signal(readBrief());
  protected readonly effectLabel = NODE_EFFECT_LABEL;
  protected readonly NodeEffect = NodeEffect;
  // Texto da etiqueta no bloco: com banco visto no código, o nome da tabela.
  protected effectBadge(node: FlowNode, effect: NodeEffect): string {
    return effect === NodeEffect.Database ? dbBadgeText(node, NODE_EFFECT_LABEL[effect]) : NODE_EFFECT_LABEL[effect];
  }
  protected readonly effectHint = NODE_EFFECT_HINT;
  protected readonly effectText = effectText;
  // A etiqueta de banco avisa que o passo leva à tabela (o painel tem o link para o mapa do banco).
  protected effectTitle(node: FlowNode, effect: NodeEffect): string {
    const text = effectText(node, effect);
    return effect === NodeEffect.Database ? this.i18n.t('flowCanvas.dbTitle', { text }) : text;
  }
  protected readonly effectSlug = NODE_EFFECT_SLUG;
  protected readonly blockSlug = BLOCK_KIND_SLUG;
  private readonly effects = computed(
    () => new Map(this.graph().nodes.flatMap((node) => (effectOf(node) === undefined ? [] : [[node.id, effectOf(node)!] as const]))),
  );
  private readonly outcomeOf: NodeText = (node) => lowerFirst(plainLabel(node) ?? outcomeText(node));
  private readonly downward = computed(() => !this.horizontal());
  // Na edição e na comparação os desenhos fora do canvas ficam desligados: só o canvas mostra o rascunho e as diferenças.
  protected readonly drawingsRestricted = computed(() => this.editing() || this.comparing());
  // Cada direção guarda o seu arranjo feito à mão.
  private readonly positionsKey = computed(() => {
    const key = this.layoutKey();
    const direction = this.direction();
    return key && direction !== LayoutDirection.Horizontal ? `${key}|${LAYOUT_DIRECTION_SLUG[direction]}` : key;
  });
  private lastDirection = this.direction();
  private lastBrief = readBrief();
  protected readonly far = computed(() => this.scale() < FAR_SCALE);
  private readonly layouts = new Latest();
  // Passo a centralizar quando o próximo layout chegar (recolher e expandir mudam as posições).
  private pendingCenter: string | null = null;
  private matchTimer?: ReturnType<typeof setTimeout>;

  // Marca no nó com achados de qualidade: quantos e a pior severidade.
  protected readonly findingBadges = computed(() => {
    const badges = new Map<string, { count: number; slug: string; title: string }>();
    const worst = new Map<string, FindingSeverity>();
    const counts = new Map<string, number>();
    for (const finding of this.graph().findings ?? []) {
      counts.set(finding.nodeId, (counts.get(finding.nodeId) ?? 0) + 1);
      worst.set(finding.nodeId, Math.max(worst.get(finding.nodeId) ?? 0, finding.severity));
    }
    for (const [id, count] of counts) {
      const severity = worst.get(id)!;
      badges.set(id, { count, slug: FINDING_SEVERITY_SLUG[severity], title: this.i18n.t('flowCanvas.findingTitle', { count, severity: this.i18n.t(WORST_SEVERITY_KEY[severity]) }) });
    }
    return badges;
  });
  private lastFocus: string | null = null;

  private readonly canvas = viewChild(FCanvasComponent);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly i18n = inject(LanguageService);
  private pickedInCanvas: string | null = null;
  // Seleção múltipla: arrastar no fundo desenha o laço; Ctrl+clique marca e desmarca (padrão do
  // Foblex). Os passos marcados se movem juntos. Mover a visão: Espaço+arrastar ou botão do meio.
  protected readonly panning = signal(false);
  protected readonly groupSize = signal(0);
  protected readonly selectionTrigger = (event: FTriggerEvent) => isSelectionGesture(event, this.panning());
  protected readonly canvasMoveTrigger = (event: FTriggerEvent) => isPanGesture(event, this.panning());
  private pointerStart: { x: number; y: number } | null = null;

  protected readonly placed = signal<PlacedNode[]>([]);
  protected readonly laidOut = signal(false);
  protected readonly markerEnd = EFMarkerType.END_ALL_STATES;
  protected readonly Port = Port;
  protected readonly glyph = NODE_KIND_GLYPH;
  protected readonly changeKey = CHANGE_KIND_LABEL_KEY;
  protected readonly EdgeConfidence = EdgeConfidence;
  protected readonly httpLabel = httpLabel;
  protected readonly collapsedPrefix = COLLAPSED_PREFIX;
  protected readonly NodeKind = NodeKind;
  private fitted = false;

  // Validação num passo só (Fase 19), fora do modo de edição (lá é preciso ligar no throw).
  // O desfecho fica separado quando tem marca própria: mudança, achado, anotação ou regra.
  protected readonly guards = computed(() => {
    if (this.editing()) return new Map<string, FlowNode>();
    const findings = new Set((this.graph().findings ?? []).map((f) => f.nodeId));
    const notes = this.noteIds();
    return findGuards(
      this.graph(),
      (node) => node.change !== undefined || !!node.rule || findings.has(node.id) || notes.has(node.id) || !!collapsedOwner(node.id),
    );
  });
  // Desfecho engolido -> a validação que o mostra.
  private readonly guardOf = computed(() => new Map([...this.guards()].map(([decision, outcome]) => [outcome.id, decision])));
  // O grafo como é desenhado (layout e exportação).
  private readonly display = computed(() => withGuards(this.graph(), this.guards(), this.text, this.outcomeOf));
  // O que vai para o desenho: tudo, ou só o código da entrada no modo "Resumo".
  private readonly drawn = computed(() => (this.brief() ? entryCodeOnly(this.display()) : this.display()));
  private readonly depths = signal<Map<string, number>>(new Map());
  // Cabeçalhos dos galhos ("Se sim", "Se não", "Caso ...").
  private readonly heads = signal<TimelineHead[]>([]);
  protected readonly shownHeads = computed(() => (this.hasMoved() ? [] : this.heads()));
  // Por onde cada ligação passa: "depois" (do passo anterior) ou "chama" (pela lateral).
  private readonly repeats = signal<Map<string, TimelineRepeat>>(new Map());
  private readonly repeatOf = computed(() => new Map([...this.repeats().values()].map((r) => [r.id, r.of])));
  private readonly routes = computed(() => timelineRoutes(this.graph(), this.repeats()));
  // Blocos do "try". Somem quando algum passo foi arrastado à mão: o fundo não acompanha o
  // arraste e ficaria fora do lugar.
  private readonly blocks = signal<FlowBlock[]>([]);
  protected readonly shownBlocks = computed(() => (this.hasMoved() ? [] : this.blocks()));

  // Passo que está na tela por este id: o desfecho engolido aparece na validação.
  private shown(id: string): string {
    return this.guardOf().get(id) ?? id;
  }

  // Só as ligações que entraram no desenho: sem as do desfecho engolido pela validação e, no modo
  // "Resumo", sem as que saem de um método fechado (o grafo desenhado guarda os mesmos objetos).
  protected readonly edges = computed<IndexedEdge[]>(() => {
    const drawn = new Set(this.drawn().edges);
    return this.graph()
      .edges.map((edge, index) => ({ edge, index }))
      .filter(({ edge }) => edge.from !== edge.to && drawn.has(edge));
  });

  protected readonly foldGlyph = FOLD_GLYPH;
  protected readonly foldAction = FOLD_ACTION;
  // Abrir e fechar o detalhe do método vale nos três desenhos.
  // No modo "Resumo" os métodos já estão fechados: o ▾/▸ some.
  protected readonly folds = computed(() => (this.brief() ? new Map<string, FoldState>() : foldStates(this.graph(), COLLAPSED_PREFIX)));

  // Clique no ▾/▸ do passo: não escolhe o passo nem começa arraste.
  protected onFold(event: Event, nodeId: string): void {
    event.stopPropagation();
    this.toggleFold.emit(nodeId);
  }

  // Teclado no passo: + abre e − fecha o detalhe do método.
  protected onFoldKey(event: KeyboardEvent, nodeId: string): void {
    const state = this.folds().get(nodeId);
    if (state === undefined) return;
    const wants = event.key === '+' ? FoldState.Closed : event.key === '-' ? FoldState.Open : null;
    if (wants === null || wants !== state) return;
    event.preventDefault();
    this.toggleFold.emit(nodeId);
  }

  // O rótulo do ramo vira cabeçalho do galho ou da seção do bloco: nenhuma etiqueta na ligação.
  protected readonly quietLabels = computed(() => new Set(this.graph().edges.flatMap((edge, index) => (edge.label ? [index] : []))));

  // Portas realmente usadas pelas ligações: fora da edição só elas são desenhadas (UX-G-F08).
  private readonly usedPorts = computed(() => {
    const ports = new Set<string>();
    for (const item of this.edges()) {
      ports.add(this.sourceId(item));
      ports.add(this.targetId(item));
    }
    return ports;
  });

  protected hasPort(port: string, nodeId: string): boolean {
    return this.editing() || this.usedPorts().has(port + nodeId);
  }

  // Origem da ligação (UX-G-F02): só nas inferidas e confirmadas, que são as que vieram de alguém.
  protected readonly originMark = EDGE_ORIGIN_MARK;
  protected readonly originSlug = EDGE_ORIGIN_MARK_SLUG;
  protected readonly originLabel = EDGE_ORIGIN_MARK_LABEL;
  protected readonly originOrder = EDGE_ORIGIN_ORDER;
  protected readonly originsPresent = computed(() => {
    const found = new Set<ProposalOrigin>();
    for (const edge of this.graph().edges) if (edge.origin !== undefined && edge.confidence !== EdgeConfidence.Extracted) found.add(edge.origin);
    return found;
  });

  protected readonly holes = computed(() => this.graph().nodes.filter((n) => n.kind === NodeKind.Unresolved));

  constructor() {
    // Novo layout a cada mudança do grafo. Depois do primeiro, o canvas fica de pé e só os nós
    // mudam de lugar (editar não pode fazer a visão pular nem piscar).
    effect(() => {
      const graph = this.drawn();
      const guards = this.guards();
      const effects = this.effects();
      const text = this.text;
      const outcomeOf = this.outcomeOf;
      const originals = new Map(this.graph().nodes.map((n) => [n.id, n]));
      // Sem rastrear: o layout grava "placed" ao terminar, e ler o sinal aqui fazia o efeito
      // rodar de novo sem fim (a tela travava).
      if (untracked(() => this.placed().length) === 0) this.laidOut.set(false);
      const key = this.positionsKey();
      const direction = this.direction();
      const brief = this.brief();
      const axis = this.axis();
      const systems = this.systems();
      const compute = () => {
        const started = performance.now();
        const result = flowDrawing(graph, axis, (node) => (effects.has(node.id) ? (node.db?.length ? DB_EFFECT_PX : EFFECT_PX) : 0), systems);
        this.lastLayoutMs.set(Math.round(performance.now() - started));
        return result;
      };
      // Se o último desenho passou de SLOW_LAYOUT_MS, o aviso aparece antes e só sai quando este termina.
      const slow = untracked(() => this.lastLayoutMs()) > SLOW_LAYOUT_MS && untracked(() => this.placed().length) > 0;
      if (slow) this.drawingBusy.set(true);
      const work = slow ? new Promise<ReturnType<typeof compute>>((resolve) => setTimeout(() => resolve(compute()), SLOW_LAYOUT_PAINT_MS)) : Promise.resolve(compute());
      this.layouts.run(work, (drawing) => {
        const boxes = drawing.boxes;
        this.drawingBusy.set(false);
        this.autoBoxes = boxes;
        this.blocks.set(drawing.blocks);
        this.heads.set(drawing.heads);
        const repeats = drawing.repeats;
        this.repeats.set(repeats);
        this.depths.set(drawing.depths);
        this.summaryChange.emit(flowSummary(drawing.outline, graph, originals, effects));
        const moved = readPositions(key);
        this.moved.set(moved);
        this.moveHistory = [];
        this.moveRedo = [];
        this.moveToast.set(false);
        this.placed.set(
          graph.nodes
            .filter((n) => boxes.has(n.id))
            .map((shown): PlacedNode => {
              // A tela mostra o nó original; o do desenho só traz o texto completo para a largura.
              const node = originals.get(shown.id) ?? shown;
              const outcome = guards.get(node.id);
              const label = text(node);
              return {
                node,
                box: withPosition(boxes.get(node.id)!, moved[node.id]),
                ...(label === node.label ? splitLabel(node) : { owner: '', name: label }),
                outcome: outcome && { label: outcomeOf(outcome), slug: NODE_KIND_SLUG[outcome.kind] },
                number: drawing.numbers.get(node.id),
                depth: drawing.depths.get(node.id) ?? 0,
                effect: effects.get(node.id),
              };
            })
            .concat(
              [...repeats.values()]
                .filter((repeat) => boxes.has(repeat.id) && originals.has(repeat.of))
                .map((repeat) => {
                  const original = originals.get(repeat.of)!;
                  const label = text(original);
                  return {
                    node: { ...original, id: repeat.id },
                    box: withPosition(boxes.get(repeat.id)!, moved[repeat.id]),
                    ...(label === original.label ? splitLabel(original) : { owner: '', name: label }),
                    repeatOf: repeat.of,
                    number: drawing.numbers.get(repeat.id),
                    depth: drawing.depths.get(repeat.id) ?? 0,
                    effect: effects.get(repeat.of),
                  };
                }),
            ),
        );
        this.laidOut.set(true);
        if (this.pendingCenter) {
          const id = this.pendingCenter;
          this.pendingCenter = null;
          setTimeout(() => this.canvas()?.centerGroupOrNode(id, true), 50);
        }
        if (this.focusId() !== this.lastFocus || direction !== this.lastDirection || brief !== this.lastBrief) {
          this.lastFocus = this.focusId();
          this.lastDirection = direction;
          this.lastBrief = brief;
          // Espera o Foblex desenhar os nós novos antes de enquadrar.
          setTimeout(() => this.frame(), 50);
        }
      });
    });

    effect(() => {
      const id = this.currentMatch();
      if (!id || !this.laidOut()) return;
      clearTimeout(this.matchTimer);
      this.matchTimer = setTimeout(() => this.canvas()?.centerGroupOrNode(this.shown(id), true), MATCH_CENTER_DELAY_MS);
    });

    // Escolha feita fora do canvas (lista do painel, caminho, botão de buracos): traz o nó
    // para o centro. Clique no próprio canvas não mexe na visão.
    effect(() => {
      const id = this.selectedId();
      if (id && id !== this.pickedInCanvas && this.laidOut()) this.canvas()?.centerGroupOrNode(this.shown(id), true);
    });
  }

  // Classes calculadas uma vez por mudança de grafo, seleção ou trilha (não a cada ciclo do template).
  protected readonly nodeClasses = computed(() => {
    const trail = this.trail();
    const guards = this.guards();
    const picked = this.selectedId();
    const selected = picked && this.shown(picked);
    const found = this.matchIds();
    const matches = found && new Set([...found].map((id) => this.shown(id)));
    const now = this.currentMatch();
    const current = now && this.shown(now);
    const map = new Map<string, string>();
    for (const node of this.graph().nodes) {
      const classes = ['flow-node', `kind-${NODE_KIND_SLUG[node.kind]}`];
      if (guards.has(node.id)) classes.push('is-guard');
      if (matches?.has(node.id)) classes.push(node.id === current ? 'is-match is-match-current' : 'is-match');
      if (collapsedOwner(node.id)) classes.push('is-collapsed');
      if (node.change !== undefined) classes.push(`change-${CHANGE_KIND_SLUG[node.change]}`);
      if (node.id === selected) classes.push('is-selected');
      // O "+N passos" nunca apaga: é a porta para o que foi recolhido.
      if (trail && !collapsedOwner(node.id) && !matches?.has(node.id)) classes.push(trail.nodeIds.has(node.id) ? 'is-on-trail' : 'is-dim');
      map.set(node.id, classes.join(' '));
    }
    return map;
  });

  protected readonly edgeClasses = computed(() => {
    const trail = this.trail();
    const routes = this.routes();
    const depths = this.depths();
    const kinds = new Map(this.graph().nodes.map((n) => [n.id, n.kind]));
    return new Map(
      this.edges().map((item) => {
        const classes = [`edge-${EDGE_CONFIDENCE_SLUG[item.edge.confidence]}`];
        // Fase 23: a linha do código da entrada fica mais grossa; a chegada a um throw, vermelha.
        const route = routes.get(item.index);
        const target = route?.target.slice(route.target.indexOf(':') + 1);
        if (route && !route.source.startsWith(Port.Side) && target && depths.get(target) === 0) classes.push('edge-main');
        if (kinds.get(item.edge.to) === NodeKind.Throw) classes.push('edge-exit');
        if (item.edge.http) classes.push('is-http');
        if (item.edge.change !== undefined) classes.push(`edge-change-${CHANGE_KIND_SLUG[item.edge.change]}`);
        if (trail) classes.push(trail.edgeIndexes.has(item.index) ? 'edge-trail' : 'edge-dim');
        return [item.index, classes.join(' ')] as const;
      }),
    );
  });

  // Minimapa: não resolvidos e a trilha do passo escolhido, para achar o caminho de longe.
  protected readonly minimapClasses = computed(() => {
    const trail = this.trail();
    const matches = this.matchIds();
    const map = new Map<string, string>();
    for (const node of this.graph().nodes) {
      if (matches?.has(node.id)) map.set(node.id, 'is-match');
      else if (trail?.nodeIds.has(node.id)) map.set(node.id, 'is-on-trail');
      else if (node.kind === NodeKind.Unresolved) map.set(node.id, 'is-unresolved');
    }
    return map;
  });

  protected onCanvasChange(event: FCanvasChangeEvent): void {
    this.scale.set(event.scale);
  }

  // Uma parada de Tab no grafo (roving tabindex): o passo escolhido, ou a entrada.
  protected readonly tabStop = computed(() => {
    const picked = this.selectedId();
    const selected = picked && this.shown(picked);
    return selected && this.graph().nodes.some((n) => n.id === selected) ? selected : this.graph().entryNodeId;
  });

  // Setas andam pelo grafo seguindo as ligações; na vertical as direções giram junto.
  protected walk(event: Event, nodeId: string, key: 'left' | 'right' | 'up' | 'down'): void {
    const moves: Record<'left' | 'right' | 'up' | 'down', StepMove> = this.downward()
      ? { down: StepMove.Forward, up: StepMove.Back, right: StepMove.Next, left: StepMove.Previous }
      : { right: StepMove.Forward, left: StepMove.Back, down: StepMove.Next, up: StepMove.Previous };
    const move = moves[key];
    const step = stepFrom(this.graph(), nodeId, move, this.trail()?.path ?? []);
    // O desfecho engolido pela validação não está na tela: a seta não sai do lugar por ele.
    const target = step && this.shown(step) !== nodeId ? this.shown(step) : null;
    event.preventDefault();
    if (!target) {
      this.walkMessage.set(this.i18n.t(WALK_END_KEY[move]));
      return;
    }
    this.walkMessage.set('');
    this.pickedInCanvas = null;
    // Andar com as setas não é escolher: não vira o destino de "Caminhos a partir daqui".
    this.jumpTo.emit(target);
    setTimeout(() => this.host.nativeElement.querySelector<HTMLElement>(`.flow-node[data-node-id="${CSS.escape(target)}"]`)?.focus({ preventScroll: true }));
  }

  // Alt+setas move o passo focado (quem não usa mouse também reorganiza).
  protected moveByKey(event: Event, item: PlacedNode, dx: number, dy: number): void {
    event.preventDefault();
    this.onNodeMoved(item.node.id, { x: item.box.x + dx * KEY_STEP, y: item.box.y + dy * KEY_STEP });
  }

  protected nodeAria(node: FlowNode): string {
    const kind = this.i18n.t(NODE_KIND_LABEL_KEY[node.kind]);
    if (collapsedOwner(node.id)) return this.i18n.t('flowCanvas.aria.collapsed', { label: node.label });
    if (this.repeatOf().has(node.id)) return this.i18n.t('flowCanvas.aria.repeat', { kind, label: node.label });
    const outcome = this.guards().get(node.id);
    const parts = [outcome ? this.i18n.t('flowCanvas.aria.nodeThen', { kind, label: node.label, outcome: outcome.label }) : this.i18n.t('flowCanvas.aria.node', { kind, label: node.label })];
    const effect = this.effects().get(node.id);
    if (effect !== undefined) parts.push(effectText(node, effect));
    if (node.change !== undefined) parts.push(this.i18n.t(CHANGE_KIND_LABEL_KEY[node.change]));
    const badge = this.findingBadges().get(node.id);
    if (badge) parts.push(badge.title);
    if (this.noteIds().has(node.id)) parts.push(this.i18n.t('flowCanvas.aria.note'));
    if (this.matchIds()?.has(node.id)) parts.push(this.i18n.t('flowCanvas.aria.match'));
    const fold = this.folds().get(node.id);
    if (fold !== undefined) parts.push(this.i18n.t(fold === FoldState.Open ? 'flowCanvas.aria.foldOpen' : 'flowCanvas.aria.foldClosed'));
    return parts.join('. ');
  }

  // Legenda mostra os modos ligados agora (comparação, busca, recolhidos, anotações).
  protected readonly hasHttp = computed(() => this.graph().edges.some((e) => !!e.http));
  protected readonly hasCollapsed = computed(() => this.graph().nodes.some((n) => !!collapsedOwner(n.id)));

  protected meta(node: FlowNode): string {
    if (collapsedOwner(node.id)) return this.i18n.t('flowCanvas.meta.expand');
    if (this.repeatOf().has(node.id)) return this.i18n.t('flowCanvas.meta.repeat');
    if (node.location) {
      const file = node.location.file.split(/[\\/]/).pop() ?? node.location.file;
      const where = `${file}:${node.location.line}`;
      // O método aparece pelo nome legível: a classe vem aqui, quando o arquivo não a diz.
      const owner = node.kind === NodeKind.Method || node.kind === NodeKind.Entry ? splitLabel(node).owner.replace(/\.$/, '') : '';
      const ownerClass = owner.split('.').pop() ?? '';
      return ownerClass && `${ownerClass}.cs` !== file ? `${ownerClass}, ${where}` : where;
    }
    return this.i18n.t(NODE_KIND_LABEL_KEY[node.kind]);
  }

  // O Foblex consome o clique do mouse (arraste do canvas): a seleção de nó chega por este evento.
  // Seleção vazia é ignorada: o Foblex também a dispara quando o usuário só arrasta o fundo para
  // mover a visão, e isso não pode apagar a trilha. Limpar fica com o clique de verdade no fundo.
  // Com vários passos marcados o painel fica no que já estava: o grupo serve para mover junto.
  protected onSelection(event: FSelectionChangeEvent): void {
    this.groupSize.set(event.nodeIds.length);
    const id = pickedFromSelection(event.nodeIds);
    if (!id) return;
    // Passo repetido da linha do tempo: escolhe o original e leva a visão até ele.
    const original = this.repeatOf().get(id);
    this.pickedInCanvas = original ? null : id;
    this.selectNode.emit(original ?? id);
  }

  // Classes do passo repetido: as do original, mais a marca de repetido.
  protected classesOf(item: PlacedNode): string {
    const classes = (this.nodeClasses().get(item.repeatOf ?? item.node.id) ?? '') + DEPTH_CLASS[Math.min(item.depth, DEPTH_CLASS.length - 1)];
    return item.repeatOf ? classes.replace(' is-selected', '') + ' is-repeat' : classes;
  }

  // Resumo do fluxo (Fase 23): a frase e a lista numerada, com o texto que a tela mostra.
  protected toggleBrief(): void {
    const next = !this.brief();
    this.brief.set(next);
    try {
      localStorage.setItem(BRIEF_KEY, String(next));
    } catch {
      // Armazenamento bloqueado: a escolha vale só nesta visita.
    }
  }

  // Ligar arrastando de uma porta de saída até a porta de entrada de outro passo.
  protected onCreateConnection(event: FCreateConnectionEvent): void {
    if (!event.targetId) return;
    this.createEdge.emit({ from: event.sourceId.slice('out:'.length), to: event.targetId.slice('in:'.length) });
  }

  // Mover a ponta de uma ligação: o passo passa a ser chamado de outro lugar (ou a chamar outro).
  protected onReassignConnection(event: FReassignConnectionEvent): void {
    const item = this.edges().find((e) => `e${e.index}` === event.connectionId);
    if (!item) return;
    if (event.endpoint === 'source' && event.nextSourceId) this.reassignEdge.emit({ edge: item.edge, from: event.nextSourceId.slice('out:'.length) });
    if (event.endpoint === 'target' && event.nextTargetId) this.reassignEdge.emit({ edge: item.edge, to: event.nextTargetId.slice('in:'.length) });
  }

  // Focar um passo fora da tela (Tab, devolver o foco) faz o navegador rolar o f-flow, que tem
  // overflow escondido: a imagem descola do que o Foblex calcula. O grafo só se move pelo Foblex.
  protected keepUnscrolled(event: Event): void {
    const element = event.target as HTMLElement;
    if (element.scrollLeft !== 0 || element.scrollTop !== 0) element.scrollTo(0, 0);
  }

  protected onPointerDown(event: PointerEvent): void {
    this.pointerStart = { x: event.clientX, y: event.clientY };
  }

  // Clique sem arraste no fundo (fora de nó e de controle) limpa a seleção.
  protected onPointerUp(event: PointerEvent): void {
    const start = this.pointerStart;
    this.pointerStart = null;
    if (!start || Math.hypot(event.clientX - start.x, event.clientY - start.y) > CLICK_TOLERANCE_PX) return;
    if ((event.target as Element | null)?.closest('.flow-node, button, .f-minimap')) return;
    if (this.selectedId()) this.selectNode.emit(null);
  }

  // Espaço segurado vira a "mão": arrastar move a visão em vez de desenhar o laço. Em campo de
  // texto e no próprio passo (Espaço escolhe) a tecla segue o comportamento normal.
  protected onSpace(event: Event, down: boolean): void {
    if (!down) {
      this.panning.set(false);
      return;
    }
    const target = event.target;
    if (target instanceof Element && target.closest('input, textarea, select, button, .flow-node, [contenteditable]')) return;
    event.preventDefault();
    this.panning.set(true);
  }

  // Percorre os não resolvidos em ordem, a partir do selecionado (também pela contagem da barra).
  nextHole(): void {
    const holes = this.holes();
    if (holes.length === 0) return;
    const current = holes.findIndex((h) => h.id === this.selectedId());
    this.pickedInCanvas = null;
    this.jumpTo.emit(holes[(current + 1) % holes.length].id);
  }

  // Abre com o grafo inteiro quando ele cabe legível; se não, legível e centrado na entrada.
  // A escala de encaixe é calculada aqui (o getScale() logo após o fitToScreen ainda devolve a antiga).
  protected onFullRendered(): void {
    if (this.fitted) return;
    this.fitted = true;
    this.frame();
  }

  private frame(): void {
    const canvas = this.canvas();
    if (!canvas) return;
    if (this.fitScale() >= MIN_READABLE_SCALE) {
      canvas.fitToScreen({ x: FIT_PADDING, y: FIT_PADDING }, false, false, 1);
      this.syncScale();
      return;
    }
    canvas.setScale(READABLE_SCALE);
    const focus = this.focusId();
    if (focus) canvas.centerGroupOrNode(focus, false, false);
    else this.placeEntryAtStart(canvas, READABLE_SCALE);
    this.syncScale();
  }

  // Grafo grande abre legível com a entrada no canto onde a leitura começa (esquerda na
  // horizontal, topo na vertical), não no meio da tela.
  private placeEntryAtStart(canvas: FCanvasComponent, scale: number): void {
    const entry = this.placed().find((p) => p.node.id === this.graph().entryNodeId)?.box;
    if (!entry) {
      canvas.centerGroupOrNode(this.graph().entryNodeId, false, false);
      return;
    }
    // A moldura do sistema (e o rótulo dela) começa antes da entrada: sem contar com ela, o rótulo
    // abria cortado na borda e atrás da coluna de botões.
    const frames = this.blocks().filter((b) => b.x <= entry.x && b.y <= entry.y && b.x + b.width >= entry.x + entry.width && b.y + b.height >= entry.y + entry.height);
    const left = Math.min(entry.x, ...frames.map((b) => b.x));
    const top = Math.min(entry.y, ...frames.map((b) => b.y));
    canvas._setPosition({ x: FIT_PADDING - left * scale, y: FIT_PADDING - top * scale });
    canvas.redraw();
  }

  private fitScale(): number {
    const boxes = this.placed().map((p) => p.box);
    if (boxes.length === 0) return 1;
    const width = Math.max(...boxes.map((b) => b.x + b.width)) - Math.min(...boxes.map((b) => b.x));
    const height = Math.max(...boxes.map((b) => b.y + b.height)) - Math.min(...boxes.map((b) => b.y));
    const host = this.host.nativeElement;
    return Math.min((host.clientWidth - 2 * FIT_PADDING) / width, (host.clientHeight - 2 * FIT_PADDING) / height, 1);
  }

  // O usuário arrasta o passo: as ligações acompanham (o Foblex redesenha) e a posição fica guardada.
  protected onNodeMoved(id: string, point: Point): void {
    this.rememberPositions();
    const moved = { ...this.moved(), [id]: { x: Math.round(point.x), y: Math.round(point.y) } };
    this.moved.set(moved);
    this.placed.update((items) => items.map((item) => (item.node.id === id ? { ...item, box: withPosition(item.box, moved[id]) } : item)));
    writePositions(this.positionsKey(), moved);
  }

  // Guarda as posições de antes do movimento. Vários passos movidos juntos (grupo) caem na mesma
  // tarefa e valem um desfazer só.
  private rememberPositions(): void {
    if (this.snapshotTaken) return;
    this.snapshotTaken = true;
    setTimeout(() => (this.snapshotTaken = false));
    this.moveHistory.push(this.moved());
    if (this.moveHistory.length > MOVE_HISTORY_LIMIT) this.moveHistory.shift();
    this.moveRedo = [];
    this.moveToast.set(true);
    clearTimeout(this.moveToastTimer);
    this.moveToastTimer = setTimeout(() => this.moveToast.set(false), UNDO_MOVE_MS);
  }

  protected undoMove(): void {
    const previous = this.moveHistory.pop();
    if (!previous) return;
    this.moveRedo.push(this.moved());
    this.applyPositions(previous);
    this.moveToast.set(false);
  }

  protected redoMove(): void {
    const next = this.moveRedo.pop();
    if (!next) return;
    this.moveHistory.push(this.moved());
    this.applyPositions(next);
  }

  // Ctrl+Z e Ctrl+Shift+Z com o foco no grafo. Na edição o Ctrl+Z é do rascunho (a página trata).
  protected onUndoKey(event: KeyboardEvent): void {
    if (this.editing() || !(event.ctrlKey || event.metaKey) || event.altKey || event.key.toLowerCase() !== 'z') return;
    if (event.target instanceof Element && event.target.closest('input, textarea, select, [contenteditable]')) return;
    event.preventDefault();
    if (event.shiftKey) this.redoMove();
    else this.undoMove();
  }

  protected closeShortcutsHint(): void {
    this.shortcutsHint.set(false);
    try {
      localStorage.setItem(SHORTCUTS_KEY, 'true');
    } catch {
      // Armazenamento bloqueado: a linha volta na próxima visita.
    }
  }

  protected resetLayout(): void {
    this.undoReset.set(this.moved());
    clearTimeout(this.undoTimer);
    this.undoTimer = setTimeout(() => this.undoReset.set(null), UNDO_RESET_MS);
    this.applyPositions({});
  }

  protected undoResetLayout(): void {
    const previous = this.undoReset();
    clearTimeout(this.undoTimer);
    this.undoReset.set(null);
    if (previous) this.applyPositions(previous);
  }

  private applyPositions(positions: Record<string, Point>): void {
    this.moved.set(positions);
    writePositions(this.positionsKey(), positions);
    this.placed.update((items) =>
      items.map((item) => {
        const auto = this.autoBoxes.get(item.node.id) ?? item.box;
        return { ...item, box: withPosition(auto, positions[item.node.id]) };
      }),
    );
  }

  // Teclado (tecla de menu, Shift+F10) dispara contextmenu sem posição do ponteiro: o menu abre no nó.
  protected openMenu(event: MouseEvent, nodeId: string): void {
    event.preventDefault();
    let { clientX: x, clientY: y } = event;
    if (x === 0 && y === 0 && event.currentTarget instanceof Element) {
      const rect = event.currentTarget.getBoundingClientRect();
      x = rect.left + 16;
      y = rect.bottom;
    }
    this.pickedInCanvas = nodeId;
    this.nodeMenu.emit({ nodeId, x, y });
  }

  // Exportar o recorte: o que está na tela, com as posições atuais e as cores da paleta.
  exportSvg(): { svg: string; width: number; height: number } | null {
    const boxes = new Map(this.placed().map((p) => [p.node.id, p.box]));
    const style = getComputedStyle(this.host.nativeElement);
    const color = (name: string) => style.getPropertyValue(name).trim();
    const colors: SvgColors = {
      paper: color('--paper'),
      surface: color('--surface'),
      ink: color('--ink'),
      inkSoft: color('--ink-soft'),
      line: color('--line-strong'),
      edge: color('--edge'),
      inferred: color('--inferred'),
      confirmed: color('--confirmed'),
      unresolved: color('--unresolved'),
      http: color('--kind-decision'),
    };
    const svg = toSvg(this.display(), boxes, colors, this.direction(), { repeats: this.repeats(), heads: this.shownHeads() });
    if (!svg) return null;
    const size = /width="([\d.]+)" height="([\d.]+)"/.exec(svg);
    return { svg, width: Number(size?.[1] ?? 0), height: Number(size?.[2] ?? 0) };
  }

  exportMermaid(): string {
    return toMermaid(this.display(), this.direction(), this.repository());
  }

  // draw.io (Fase 54): o mesmo desenho da tela, refeito com o tamanho de balão do draw.io (drawioNodeSize), que quebra
  // o texto em linhas e fica bem mais estreito. As posições arrastadas na tela não vão: o draw.io guarda as dele.
  // "axis": a direção escolhida na barra do draw.io; sem ela (o "Baixar para o draw.io"), vale a do grafo da tela.
  exportDrawio(name: string, linkOf?: HostLinkOf, axis?: DrawioAxis): string | null {
    if (this.placed().length === 0) return null;
    const repository = this.repository() ?? '';
    // Dentro do Rastro (com a direção escolhida), a notação de processo; no arquivo baixado, os balões compactos.
    const process = axis !== undefined;
    const sizeOf = (node: FlowNode) => (process ? drawioProcessSize : drawioNodeSize)(node, codeReference(node.system ?? repository, node.location));
    const flowAxis = axis === undefined ? this.axis() : axis === DrawioAxis.Vertical ? FlowAxis.Down : FlowAxis.Right;
    const direction = axis === undefined ? this.direction() : DRAWIO_AXIS_DIRECTION[axis];
    const drawing = flowDrawing(this.drawn(), flowAxis, () => 0, this.systems(), sizeOf);
    if (drawing.boxes.size === 0) return null;
    return graphToDrawio(this.display(), drawing.boxes, repository, name, { repeats: drawing.repeats, direction, linkOf, process });
  }

  centerAfterLayout(id: string): void {
    this.pendingCenter = id;
  }

  // O passo seguinte recebe a linha do anterior ("depois"); o primeiro passo de um galho recebe a
  // seta pela lateral de quem o abre ("chama" ou "entra"). Ver timelineRoutes.
  protected sourceId(item: IndexedEdge): string {
    return this.routes().get(item.index)?.source ?? Port.Side + item.edge.from;
  }

  protected targetId(item: IndexedEdge): string {
    return this.routes().get(item.index)?.target ?? Port.In + item.edge.to;
  }

  // Botão da barra de desenhos (Fase 63): o arranjo do grafo troca aqui; os outros desenhos a página faz.
  protected pickDirection(next: LayoutDirection): void {
    saveLayoutDirection(next);
    // O consolidado e o mapa são desenhados pela página, no lugar do canvas.
    if (!isOutsideCanvas(next)) this.direction.set(next);
    this.directionChange.emit(next);
  }

  protected toggleLegend(): void {
    const next = !this.legendOpen();
    this.legendOpen.set(next);
    try {
      localStorage.setItem(LEGEND_KEY, String(next));
    } catch {
      // Armazenamento bloqueado: a escolha vale só nesta visita.
    }
  }

  protected zoomIn(): void {
    const canvas = this.canvas();
    if (canvas) applyZoom(canvas, this.host.nativeElement, Math.min(canvas.getScale() * 1.2, 2));
    this.syncScale();
  }

  protected zoomOut(): void {
    const canvas = this.canvas();
    if (canvas) applyZoom(canvas, this.host.nativeElement, Math.max(canvas.getScale() / 1.2, 0.1));
    this.syncScale();
  }

  protected fit(): void {
    this.canvas()?.fitToScreen({ x: 80, y: 80 }, true, false, 1);
    this.syncScale();
  }

  // Zoom feito por código não dispara fCanvasChange: lê a escala depois que o Foblex aplica.
  private syncScale(): void {
    setTimeout(() => {
      const canvas = this.canvas();
      if (canvas) this.scale.set(canvas.getScale());
    }, 50);
  }
}

// Laço de seleção: Shift+arrastar no fundo do grafo. Arrastar sem Shift move a visão, como
// antes da seleção múltipla: o dono sentiu falta de arrastar até um ponto para dar zoom.
export function isSelectionGesture(event: FTriggerEvent, panning: boolean): boolean {
  return !panning && primaryButtonEventTrigger(event) && withShift(event) && isOnFlowBackground(event);
}

// Mover a visão: botão principal sem Shift, botão do meio, ou o principal com o Espaço segurado.
export function isPanGesture(event: FTriggerEvent, panning: boolean): boolean {
  return middleButtonEventTrigger(event) || (primaryButtonEventTrigger(event) && (panning || !withShift(event)));
}

function withShift(event: FTriggerEvent): boolean {
  return 'shiftKey' in event && event.shiftKey === true;
}

// Um passo marcado vira o escolhido do painel; nenhum ou vários não mexem nele.
export function pickedFromSelection(nodeIds: readonly string[]): string | null {
  return nodeIds.length === 1 ? nodeIds[0] : null;
}

// Mora em core/graph/reading (a visão consolidada também usa); reexportada para quem já importa daqui.
export { splitLabel };

// "Para com erro X" na ponta da validação vira "para com erro X" (segue a condição).
function lowerFirst(text: string): string {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

function withPosition(box: NodeBox, point: Point | undefined): NodeBox {
  return point ? { ...box, x: point.x, y: point.y } : box;
}

// Posições ficam só neste navegador (conveniência de leitura, não dado do levantamento).
function readPositions(key: string | null): Record<string, Point> {
  if (!key) return {};
  try {
    return JSON.parse(localStorage.getItem(POSITIONS_KEY + key) ?? '{}') as Record<string, Point>;
  } catch {
    return {};
  }
}

function writePositions(key: string | null, positions: Record<string, Point>): void {
  if (!key) return;
  try {
    if (Object.keys(positions).length === 0) localStorage.removeItem(POSITIONS_KEY + key);
    else localStorage.setItem(POSITIONS_KEY + key, JSON.stringify(positions));
  } catch {
    // Armazenamento bloqueado: as posições valem só nesta visita.
  }
}

function readLegendOpen(): boolean {
  try {
    // UX-G-N06: na primeira visita a legenda fica fechada; só abre depois que a pessoa a abre.
    return localStorage.getItem(LEGEND_KEY) === 'true';
  } catch {
    return false;
  }
}

function readShortcutsSeen(): boolean {
  try {
    return localStorage.getItem(SHORTCUTS_KEY) === 'true';
  } catch {
    return false;
  }
}

function readBrief(): boolean {
  try {
    return localStorage.getItem(BRIEF_KEY) === 'true';
  } catch {
    return false;
  }
}

// O canvas desenha três direções; o consolidado (Fase 28) e o mapa (Fase 31) são outros componentes
// e, quando o canvas aparece com um deles guardado (edição, comparação), começa no horizontal.
function canvasDirection(direction: LayoutDirection): LayoutDirection {
  return isOutsideCanvas(direction) ? LayoutDirection.Horizontal : direction;
}
