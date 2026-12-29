import { FCanvasComponent } from '@foblex/flow';

// Zoom pedido por botão: muda a escala a partir do centro do desenho e redesenha. O setScale do Foblex só guarda a
// escala: sem o redraw, a tela não aproxima e as ligações se soltam dos passos no arrasto seguinte.
export function applyZoom(canvas: FCanvasComponent | undefined, host: HTMLElement, scale: number): void {
  if (!canvas) return;
  const area = host.querySelector('f-flow') ?? host;
  canvas.setScale(scale, { x: area.clientWidth / 2, y: area.clientHeight / 2 });
  canvas.redraw();
}
