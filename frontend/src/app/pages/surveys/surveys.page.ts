import { Component, DestroyRef, ElementRef, Injector, OnInit, afterNextRender, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LanguageService } from '../../core/i18n/i18n';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { DB_TAB_QUERY_PARAM, HOME_FROM_DB_PARAM, HOME_FROM_DB_VALUE } from '../../core/database/query-analysis';
import { DialogDirective } from '../../core/dialog.directive';
import { EditorLinks } from '../../core/editor-links';
import { surveyFailureText } from '../../core/failure-text';
import { shortCommit, shortDate } from '../../core/format';
import { LastRepositoryService } from '../../core/last-repository.service';
import {
  BoardDetail,
  CreateSurveyRequest,
  RepositoryItem,
  SURVEY_STATUS_LABEL_KEY,
  SURVEY_STATUS_SLUG,
  SurveyStatus,
  SurveySummary,
  isFinished,
} from '../../core/models';
import { RastroApi, apiErrorMessage } from '../../core/rastro-api.service';
import { BoardCreateDialogComponent } from '../boards/board-create-dialog.component';
import { ConfirmDialogComponent } from '../survey/confirm-dialog.component';
import { RegisterRepositoryComponent } from '../settings/register-repository.component';

const POLL_MS = 2500;
// Por quanto tempo o aviso "Levantamento de ... excluído." fica na tela.
const DELETED_NOTICE_MS = 5000;
// Caminho de projeto TypeScript escolhido no lugar de uma solution (tsconfig.json, tsconfig.app.json).
const TSCONFIG_SUFFIX = '.json';
// Ponto de entrada que parece de componente Angular: "DetalhePedidoComponent.cancelar".
const COMPONENT_ENTRY = /Component\.\w/;
// Quantos levantamentos se escolhem na lista para criar um quadro.
const MIN_BOARD_PICK = 2;
const MIN_DEPTH = 1;
const MAX_DEPTH = 40;
// Linhas do esqueleto da lista enquanto os levantamentos carregam.
const SKELETON_ROWS = [0, 1, 2];
// Parâmetro da URL que pré-seleciona o repositório (usado pelas Configurações).
export const REPOSITORY_QUERY_PARAM = 'repositorio';

// Nome do parâmetro da rota do banco que escolhe a aba (o valor da aba de consulta é DB_TAB_QUERY_PARAM).
const DB_TAB_PARAM = 'aba';

interface RepoCard {
  name: string;
  count: string;
  stack: string | null;
}

const DEFAULT_MAX_DEPTH = 15;

// Chaves de tradução (surveys.form.*): o template as traduz.
const CROSS_HELP = 'surveys.form.crossHelp';

type Field = 'repository' | 'solution' | 'entry' | 'depth';

// Explicação de cada campo (botão "i"): o resumo vai no texto de apoio; o texto, no quadro que abre.
// Os dois guardam chaves de tradução, que o template traduz.
interface FieldInfo {
  summary: string;
  text: string[];
}

const FIELD_INFO: Record<Field, FieldInfo> = {
  repository: { summary: 'surveys.form.repository.summary', text: ['surveys.form.repository.text1'] },
  solution: {
    summary: 'surveys.form.solution.summary',
    text: ['surveys.form.solution.text1', 'surveys.form.solution.text2', 'surveys.form.solution.text3'],
  },
  entry: { summary: 'surveys.form.entry.summary', text: ['surveys.form.entry.text1', 'surveys.form.entry.text2', 'surveys.form.entry.text3'] },
  depth: { summary: 'surveys.form.depth.summary', text: ['surveys.form.depth.text1', 'surveys.form.depth.text2'] },
};

// Filtro da lista por estado (chips). Andamento junta "na fila" e "analisando".
export enum SurveyFilter {
  All = 0,
  Completed = 1,
  InProgress = 2,
  Failed = 3,
}

const FILTER_LABEL_KEY: Record<SurveyFilter, string> = {
  [SurveyFilter.All]: 'surveys.filter.all',
  [SurveyFilter.Completed]: 'surveys.filter.completed',
  [SurveyFilter.InProgress]: 'surveys.filter.inProgress',
  [SurveyFilter.Failed]: 'surveys.filter.failed',
};

const FILTER_MATCH: Record<SurveyFilter, (status: SurveyStatus) => boolean> = {
  [SurveyFilter.All]: () => true,
  [SurveyFilter.Completed]: (status) => status === SurveyStatus.Completed,
  [SurveyFilter.InProgress]: (status) => !isFinished(status),
  [SurveyFilter.Failed]: (status) => status === SurveyStatus.Failed,
};

// Busca sem acento e sem caixa: "aprovacao" acha "AprovacaoPedido".
export function matchesSearch(survey: SurveySummary, query: string): boolean {
  const normalize = (text: string) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
  const terms = normalize(query).split(/\s+/).filter(Boolean);
  const haystack = normalize(`${survey.entryPoint} ${survey.repository} ${survey.solutionPath} ${survey.branch ?? ''}`);
  return terms.every((term) => haystack.includes(term));
}

@Component({
  selector: 'app-surveys-page',
  imports: [FormsModule, RouterLink, TranslatePipe, DialogDirective, RegisterRepositoryComponent, BoardCreateDialogComponent, ConfirmDialogComponent],
  templateUrl: './surveys.page.html',
  styleUrl: './surveys.page.scss',
})
export class SurveysPage implements OnInit {
  private readonly api = inject(RastroApi);
  private readonly i18n = inject(LanguageService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly editor = inject(EditorLinks);
  private readonly lastRepository = inject(LastRepositoryService);
  private pollTimer?: ReturnType<typeof setTimeout>;
  // Pedido de um levantamento que falhou (estado da navegação), para preencher o formulário.
  private retry: CreateSurveyRequest | null = null;

  protected readonly surveys = signal<SurveySummary[] | null>(null);
  protected readonly listError = signal<string | null>(null);
  // Aviso de exclusão vindo da página do levantamento (estado da navegação): guarda o ponto de entrada.
  protected readonly deletedNotice = signal<string | null>(null);
  // Exclusão pela própria lista: o levantamento a confirmar, o pedido em andamento e o erro da API.
  protected readonly removing = signal<SurveySummary | null>(null);
  protected readonly deleting = signal(false);
  protected readonly deleteError = signal<string | null>(null);
  private deletedTimer?: ReturnType<typeof setTimeout>;
  protected readonly repositories = signal<RepositoryItem[]>([]);
  protected readonly reposState = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly reposError = signal<string | null>(null);
  protected readonly solutions = signal<string[]>([]);
  protected readonly loadingSolutions = signal(false);

  protected repository = '';
  protected solutionPath = '';
  protected entryPoint = '';
  protected maxDepth = DEFAULT_MAX_DEPTH;
  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly fieldErrors = signal<Partial<Record<Field, string>>>({});
  protected readonly fieldInfo = FIELD_INFO;
  protected readonly openInfo = signal<Field | null>(null);

  protected readonly statusKey = SURVEY_STATUS_LABEL_KEY;
  protected readonly statusSlug = SURVEY_STATUS_SLUG;
  protected readonly SurveyStatus = SurveyStatus;
  protected readonly shortDate = shortDate;
  protected readonly failureText = surveyFailureText;
  protected readonly shortCommit = shortCommit;

  protected readonly skeletonRows = SKELETON_ROWS;

  protected readonly hasRepositories = computed(() => this.repositories().length > 0);
  // Primeiro uso: a lista de repositórios já chegou e está vazia.
  protected readonly firstUse = computed(() => this.reposState() === 'ready' && !this.hasRepositories());
  // UX-G-N02: sem repositório e sem levantamento guardado, a tela mostra só o bloco de boas-vindas.
  protected readonly welcome = computed(() => this.firstUse() && !this.surveys()?.length && !this.listError());
  protected readonly crossHelp = CROSS_HELP;
  // UX-G-L14: o aviso do cadastro aparece no formulário que abre em seguida (guarda o nome do repositório).
  protected readonly registeredNotice = signal<string | null>(null);

  // Painel "Novo levantamento": abre pelo botão do topo ou pelo "Levantar fluxo" de um cartão.
  protected readonly formOpen = signal(false);
  protected readonly queryTabParams = { [DB_TAB_PARAM]: DB_TAB_QUERY_PARAM };

  // Um cartão por repositório: quantos levantamentos tem e, quando há um, a solution do mais recente.
  protected readonly repoCards = computed<RepoCard[]>(() => {
    const surveys = this.surveys() ?? [];
    return this.repositories().map((repo) => {
      const own = surveys.filter((s) => s.repository === repo.name);
      const latest = own.reduce<SurveySummary | null>((a, b) => (a === null || b.createdAt > a.createdAt ? b : a), null);
      return {
        name: repo.name,
        count: this.i18n.t('surveys.repoCount', { count: own.length }),
        stack: latest?.solutionPath ?? null,
      };
    });
  });

  protected dbRoute(repository: string): string[] {
    return ['/repositorios', repository, 'banco'];
  }

  protected openForm(repository?: string): void {
    if (repository && repository !== this.repository) this.selectRepository(repository);
    else if (repository) this.lastRepository.remember(repository);
    this.formOpen.set(true);
  }

  // UX-G-L04: clique no fundo não descarta o que foi digitado (ponto de entrada ou profundidade alterada).
  // Esc e "Fechar" continuam fechando.
  protected dismissForm(): void {
    if (this.entryPoint.trim() || Number(this.maxDepth) !== DEFAULT_MAX_DEPTH) return;
    this.closeForm();
  }

  protected closeForm(): void {
    if (!this.submitting() && !this.registerOpen()) {
      this.formOpen.set(false);
      this.registeredNotice.set(null);
    }
  }

  // Diálogo "Cadastrar repositório": o formulário é o mesmo das Configurações (UX-G-L16).
  protected readonly registerOpen = signal(false);
  protected readonly registering = signal(false);

  protected openRegister(): void {
    this.registerOpen.set(true);
  }

  protected closeRegister(): void {
    if (!this.registering()) this.registerOpen.set(false);
  }

  protected onRegistered(created: RepositoryItem): void {
    const list = [...this.repositories(), created].sort((a, b) => a.name.localeCompare(b.name));
    this.repositories.set(list);
    this.editor.set(list);
    this.reposState.set('ready');
    this.registerOpen.set(false);
    this.registeredNotice.set(created.name);
    this.selectRepository(created.name);
    this.formOpen.set(true);
  }

  // Fluxo Angular (Fase 26): o caminho escolhido é um tsconfig, e o ponto de entrada vira Componente.metodo.
  protected isTsconfig(): boolean {
    return this.solutionPath.endsWith(TSCONFIG_SUFFIX);
  }

  // null até a API responder; sem resposta, nenhum aviso (não dá para afirmar que falta o Node).
  protected readonly nodeAvailable = signal<boolean | null>(null);

  // Aviso discreto, só onde ele ajuda: sem Node, num repositório sem nenhuma solution (provável
  // projeto só Angular) ou quando o ponto de entrada digitado parece de componente. Mostrar a
  // todo repositório .NET seria ruído.
  protected nodeNotice(): boolean {
    return (
      this.nodeAvailable() === false &&
      !!this.repository &&
      !this.loadingSolutions() &&
      (this.solutions().length === 0 || COMPONENT_ENTRY.test(this.entryPoint))
    );
  }

  // Costura entre sistemas (Fase 25): desligada por padrão. Os outros repositórios vêm primeiro e
  // o próprio por último (a chamada HTTP de um serviço para ele mesmo).
  protected readonly crossChosen = signal<ReadonlySet<string>>(new Set());
  protected readonly crossSelf = signal(false);
  protected readonly crossOthers = computed(() => this.repositories().filter((r) => r.name !== this.repositorySignal()));
  private readonly repositorySignal = signal('');

  protected readonly query = signal('');
  protected readonly filter = signal(SurveyFilter.All);
  protected readonly filters = [SurveyFilter.All, SurveyFilter.Completed, SurveyFilter.InProgress, SurveyFilter.Failed];
  protected readonly filterLabelKey = FILTER_LABEL_KEY;
  protected readonly filterCounts = computed(() => {
    const surveys = this.surveys() ?? [];
    return new Map(this.filters.map((f) => [f, surveys.filter((s) => FILTER_MATCH[f](s.status)).length]));
  });
  protected readonly visible = computed(() =>
    (this.surveys() ?? []).filter((s) => FILTER_MATCH[this.filter()](s.status) && matchesSearch(s, this.query())),
  );
  // Leitor de tela: avisa quando um levantamento termina (o polling troca a lista em silêncio).
  protected readonly announcement = signal('');
  private lastStatus = new Map<string, SurveyStatus>();

  protected clearFilters(): void {
    this.query.set('');
    this.filter.set(SurveyFilter.All);
  }

  // Quadro de fluxos (Fase 60): os levantamentos prontos escolhidos na lista, na ordem em que foram marcados.
  protected readonly picked = signal<string[]>([]);
  protected readonly boardDialogOpen = signal(false);
  protected readonly Completed = SurveyStatus.Completed;
  protected readonly minBoardPick = MIN_BOARD_PICK;
  // Levantamentos prontos: só eles podem ir para um quadro (a dica de juntar aparece com dois ou mais).
  protected readonly completedCount = computed(() => (this.surveys() ?? []).filter((s) => s.status === SurveyStatus.Completed).length);

  protected isPicked(id: string): boolean {
    return this.picked().includes(id);
  }

  protected pick(id: string, on: boolean): void {
    this.picked.update((list) => (on ? (list.includes(id) ? list : [...list, id]) : list.filter((x) => x !== id)));
  }

  protected clearPick(): void {
    this.picked.set([]);
  }

  // O quadro que foi criado mas não abriu (a navegação foi cancelada ou falhou): o aviso leva o link para ele.
  protected readonly boardOpenFailed = signal<BoardDetail | null>(null);

  // Navega primeiro: a seleção só se limpa se a tela do quadro abriu. Se não abriu, o diálogo fecha (o quadro já existe
  // e outro envio criaria um repetido), a seleção fica e o aviso leva o link "Abrir o quadro".
  protected onBoardCreated(board: BoardDetail): void {
    this.router.navigate(['/boards', board.id]).then(
      (opened) => this.afterBoardCreated(board, opened),
      () => this.afterBoardCreated(board, false),
    );
  }

  private afterBoardCreated(board: BoardDetail, opened: boolean): void {
    this.boardDialogOpen.set(false);
    if (opened) this.picked.set([]);
    this.boardOpenFailed.set(opened ? null : board);
  }

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.pollTimer);
      clearTimeout(this.deletedTimer);
    });
  }

  private showDeleted(entryPoint: string): void {
    clearTimeout(this.deletedTimer);
    this.deletedNotice.set(entryPoint);
    this.deletedTimer = setTimeout(() => this.deletedNotice.set(null), DELETED_NOTICE_MS);
  }

  // Na fila ou em análise a API recusa a exclusão (SURVEY_RUNNING): o botão só aparece no que já terminou.
  protected canDelete(survey: SurveySummary): boolean {
    return survey.status === SurveyStatus.Completed || survey.status === SurveyStatus.Failed;
  }

  protected askDelete(survey: SurveySummary): void {
    this.deleteError.set(null);
    this.removing.set(survey);
  }

  protected confirmDelete(): void {
    const survey = this.removing();
    if (!survey) return;
    this.deleting.set(true);
    this.api.deleteSurvey(survey.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.removing.set(null);
        this.surveys.update((list) => (list ?? []).filter((s) => s.id !== survey.id));
        this.picked.update((list) => list.filter((id) => id !== survey.id));
        this.showDeleted(survey.entryPoint);
        // O botão que abriu o diálogo saiu com a linha: sem isto o foco caía no body. Vai para o título da página.
        afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#list-title')?.focus({ preventScroll: true }), { injector: this.injector });
      },
      error: (error) => {
        this.deleting.set(false);
        this.removing.set(null);
        this.deleteError.set(this.i18n.t('survey.deleteFailed', { message: apiErrorMessage(error) }));
      },
    });
  }

  ngOnInit(): void {
    const deleted = (history.state as { deleted?: string } | null)?.deleted;
    if (deleted) this.showDeleted(deleted);
    this.retry = (history.state as { retry?: CreateSurveyRequest } | null)?.retry ?? null;
    if (this.retry) {
      this.entryPoint = this.retry.entryPoint;
      this.maxDepth = this.retry.maxDepth ?? this.maxDepth;
      this.formOpen.set(true);
    }
    this.loadSurveys();
    this.loadRepositories();
    this.api.health().subscribe({
      next: (health) => this.nodeAvailable.set(health?.angular ?? null),
      // Sem o status, a tela só não avisa sobre o Node; o resto do formulário não depende dele.
      error: () => this.nodeAvailable.set(null),
    });
  }

  // Estados do campo: carregando, erro com "Tentar de novo" junto dele, vazio (falta configurar).
  // Repositório cujo mapa do banco abriu o formulário ("Levantar o fluxo deste repositório"), para o "Voltar ao banco".
  protected readonly backToDb = signal<string | null>(null);

  protected loadRepositories(): void {
    this.reposState.set('loading');
    this.reposError.set(null);
    this.api.repositories().subscribe({
      next: (repos) => {
        this.repositories.set(repos);
        this.reposState.set('ready');
        const retry = this.retry;
        this.retry = null;
        const preselected = this.route.snapshot.queryParamMap.get(REPOSITORY_QUERY_PARAM);
        if (retry && repos.some((r) => r.name === retry.repository)) {
          this.selectRepository(retry.repository, retry.solutionPath);
          const cross = retry.crossRepositories ?? [];
          this.crossChosen.set(new Set(cross.filter((n) => n !== retry.repository)));
          this.crossSelf.set(cross.includes(retry.repository));
          this.formOpen.set(true);
          // Depois do render: o foco vai ao ponto de entrada, com o texto selecionado para trocar.
          setTimeout(() => this.host.nativeElement.querySelector<HTMLInputElement>('#entry')?.select());
        } else if (preselected && repos.some((r) => r.name === preselected)) {
          this.selectRepository(preselected);
          this.formOpen.set(true);
          // Veio do painel do banco (UX-G-B25): o formulário oferece a volta ao mapa.
          if (this.route.snapshot.queryParamMap.get(HOME_FROM_DB_PARAM) === HOME_FROM_DB_VALUE) this.backToDb.set(preselected);
        } else if (repos.length === 1) this.selectRepository(repos[0].name);
      },
      error: (error) => {
        this.reposError.set(apiErrorMessage(error));
        this.reposState.set('error');
      },
    });
  }

  protected toggleCross(name: string, on: boolean): void {
    const next = new Set(this.crossChosen());
    if (on) next.add(name);
    else next.delete(name);
    this.crossChosen.set(next);
  }

  protected selectRepository(name: string, preferredSolution = ''): void {
    this.repository = name;
    this.repositorySignal.set(name);
    // O repositório escolhido deixa de ser "outro": sai da lista de costura.
    this.toggleCross(name, false);
    this.solutionPath = '';
    this.solutions.set([]);
    if (!name) return;
    this.lastRepository.remember(name);

    this.loadingSolutions.set(true);
    this.api.solutions(name).subscribe({
      next: (solutions) => {
        this.solutions.set(solutions);
        this.solutionPath = solutions.includes(preferredSolution) ? preferredSolution : (solutions[0] ?? '');
        this.loadingSolutions.set(false);
      },
      error: (error) => {
        this.formError.set(apiErrorMessage(error));
        this.loadingSolutions.set(false);
      },
    });
  }

  protected toggleInfo(field: Field): void {
    this.openInfo.set(this.openInfo() === field ? null : field);
  }

  // Esc no "i" ou no texto de ajuda fecha só a ajuda; sem ajuda aberta, o Esc segue para o diálogo.
  protected closeInfo(event: Event): void {
    if (!this.openInfo()) return;
    event.stopPropagation();
    this.openInfo.set(null);
  }

  protected retryList(): void {
    this.listError.set(null);
    this.loadSurveys();
  }

  protected submit(): void {
    this.formError.set(null);
    const errors = this.validate();
    this.fieldErrors.set(errors);
    const first = (['repository', 'solution', 'entry', 'depth'] as Field[]).find((f) => errors[f]);
    if (first) {
      this.host.nativeElement.querySelector<HTMLElement>(`#${first}`)?.focus();
      return;
    }

    this.submitting.set(true);
    const cross = this.crossRepositories();
    this.api
      .createSurvey({
        repository: this.repository,
        solutionPath: this.solutionPath,
        entryPoint: this.entryPoint.trim(),
        maxDepth: this.maxDepth,
        ...(cross.length > 0 ? { crossRepositories: cross } : {}),
      })
      .subscribe({
        next: (created) => this.router.navigate(['/surveys', created.id]),
        error: (error) => {
          this.formError.set(apiErrorMessage(error));
          this.submitting.set(false);
        },
      });
  }

  // Os outros marcados, na ordem do cadastro, e o próprio repositório por último.
  private crossRepositories(): string[] {
    const others = this.crossOthers().map((r) => r.name).filter((name) => this.crossChosen().has(name));
    return this.crossSelf() ? [...others, this.repository] : others;
  }

  private validate(): Partial<Record<Field, string>> {
    const errors: Partial<Record<Field, string>> = {};
    if (!this.repository) errors.repository = this.i18n.t('surveys.errors.repository');
    if (!this.solutionPath) errors.solution = this.i18n.t('surveys.errors.solution');
    if (!this.entryPoint.trim()) errors.entry = this.i18n.t('surveys.errors.entry');
    const depth = Number(this.maxDepth);
    if (!Number.isInteger(depth) || depth < MIN_DEPTH || depth > MAX_DEPTH)
      errors.depth = this.i18n.t('surveys.errors.depth', { min: MIN_DEPTH, max: MAX_DEPTH });
    return errors;
  }

  private loadSurveys(): void {
    clearTimeout(this.pollTimer);
    this.api.surveys().subscribe({
      next: (surveys) => {
        const finished = surveys.filter((s) => {
          const before = this.lastStatus.get(s.id);
          return before !== undefined && !isFinished(before) && isFinished(s.status);
        });
        if (finished.length > 0)
          this.announcement.set(finished.map((s) => this.i18n.t('surveys.finished', { entryPoint: s.entryPoint, status: this.i18n.t(this.statusKey[s.status]) })).join('. '));
        this.lastStatus = new Map(surveys.map((s) => [s.id, s.status]));
        this.surveys.set(surveys);
        this.listError.set(null);
        if (surveys.some((s) => !isFinished(s.status))) this.pollTimer = setTimeout(() => this.loadSurveys(), POLL_MS);
      },
      error: (error) => this.listError.set(apiErrorMessage(error)),
    });
  }
}
