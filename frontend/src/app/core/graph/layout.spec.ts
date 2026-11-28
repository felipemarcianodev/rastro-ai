import { NodeKind } from '../models';
import { DRAWIO_MAX_WIDTH, DRAWIO_MIN_WIDTH, DrawioAxis, MAX_NODE_WIDTH, drawioNodeSize, nodeSize, readDrawioAxis, saveDrawioAxis } from './layout';

// Balões do draw.io (pedido do dono em 2026-11-28): bem mais estreitos que os da tela, com o texto em várias linhas.
describe('drawioNodeSize', () => {
  // WEB-DRIO-044
  it('nomeCurto_ficaNaLarguraMinima_eMaisEstreitoQueNaTela', () => {
    const node = { id: 'a', kind: NodeKind.Method, label: 'Search' };

    expect(drawioNodeSize(node).width).toBe(DRAWIO_MIN_WIDTH);
    expect(drawioNodeSize(node).width).toBeLessThan(nodeSize(node).width);
  });

  // WEB-DRIO-045
  it('textoLongo_quebraEmLinhas_semPassarDoTeto_nemFicarMaisEstreitoQueAPalavraMaisLonga', () => {
    const guard = { id: 'g', kind: NodeKind.Decision, label: 'Se string.IsNullOrWhiteSpace(query) || query.Length < 2' };
    const oneLine = drawioNodeSize({ id: 's', kind: NodeKind.Decision, label: 'Se ok' });
    const size = drawioNodeSize(guard);

    expect(size.width).toBeLessThanOrEqual(DRAWIO_MAX_WIDTH);
    expect(size.width).toBeLessThan(nodeSize(guard).width);
    // "string.IsNullOrWhiteSpace(query)" não quebra no draw.io: o balão cabe a palavra inteira.
    expect(size.width).toBeGreaterThanOrEqual('string.IsNullOrWhiteSpace(query)'.length * 6.6);
    expect(size.height).toBeGreaterThan(oneLine.height);
  });

  // WEB-DRIO-046
  it('referenciaDoCodigo_cresceNaAltura_semAlargarAlemDaPalavraMaisLonga', () => {
    const node = { id: 'a', kind: NodeKind.Method, label: 'Search' };
    const plain = drawioNodeSize(node);
    const withRef = drawioNodeSize(node, 'planuz · SearchController.cs:15');

    expect(withRef.height).toBeGreaterThan(plain.height);
    expect(withRef.width).toBeLessThan(160);
  });
});

describe('direção do draw.io', () => {
  afterEach(() => localStorage.removeItem('rastro.drawioAxis'));

  // WEB-DRIO-047
  it('semEscolha_ouValorDesconhecido_valeVertical_eAEscolhaFicaGuardada', () => {
    localStorage.removeItem('rastro.drawioAxis');
    expect(readDrawioAxis()).toBe(DrawioAxis.Vertical);
    localStorage.setItem('rastro.drawioAxis', 'lixo');
    expect(readDrawioAxis()).toBe(DrawioAxis.Vertical);

    saveDrawioAxis(DrawioAxis.Horizontal);
    expect(readDrawioAxis()).toBe(DrawioAxis.Horizontal);
  });
});

describe('nodeSize', () => {
  it('nome curto fica na largura base do tipo', () => {
    expect(nodeSize({ id: 'a', kind: NodeKind.Method, label: 'Job.Run' }).width).toBe(252);
  });

  it('nome longo alarga o nó para o dono do método caber', () => {
    const node = { id: 'b', kind: NodeKind.Method, label: 'AprovacaoPedidoAppService.RegistrarPagamentoAsync' };

    expect(nodeSize(node).width).toBeGreaterThan(400);
  });

  it('não passa do teto, por maior que seja o nome', () => {
    const node = { id: 'c', kind: NodeKind.Method, label: 'X'.repeat(200) };

    expect(nodeSize(node).width).toBe(MAX_NODE_WIDTH);
    expect(nodeSize(node).height).toBe(56);
  });
});
