import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { TuiButton, TuiLoader, TuiNotification, TuiTitle } from '@taiga-ui/core';
import { TuiBadge, TuiChip } from '@taiga-ui/kit';
import type { PDFDocumentProxy, PDFPageProxy, RenderTask } from 'pdfjs-dist';
import { problemMessage } from '../../core/api/problem';
import { t } from '../../core/i18n/i18n';
import { FormatsService } from '../../core/formats.service';
import { formatDelta, nearestFormat, overflowMm } from '../format-match';
import { POINTS_PER_MM, isPasswordError, isRenderCancelled, openPdf } from '../pdf/pdf-loader';
import { DrawingViewer, ViewRequest } from './drawing-viewer.service';

/** Больше этого холст не делаем: A0 в крупном масштабе иначе займёт сотни мегабайт памяти. */
const MAX_CANVAS_PIXELS = 24_000_000;
const MAX_ZOOM = 16;
const ZOOM_STEP = 1.35;
/** Поля вокруг листа внутри области просмотра, px. */
const STAGE_PADDING = 32;
/** В одном пункте PDF - 96/72 экранного пикселя: при таком масштабе лист показан в натуральную величину. */
const CSS_PX_PER_POINT = 96 / 72;

/**
 * Просмотр чертежа: лист, его фактический размер и сравнение с ближайшим форматом.
 * Нужен в первую очередь для листов с нестандартным размером - чтобы понять, что это за лист и как его печатать.
 */
@Component({
  selector: 'app-drawing-viewer',
  templateUrl: './drawing-viewer.html',
  styleUrl: './drawing-viewer.css',
  imports: [TuiButton, TuiLoader, TuiNotification, TuiTitle, TuiBadge, TuiChip],
})
export class DrawingViewerDialog {
  protected readonly t = t;
  private readonly viewer = inject(DrawingViewer);
  private readonly formats = inject(FormatsService);

  private readonly dialog = viewChild<ElementRef<HTMLDialogElement>>('dialog');
  private readonly stage = viewChild<ElementRef<HTMLElement>>('stage');
  private readonly sheet = viewChild<ElementRef<HTMLElement>>('sheet');

  protected readonly request = this.viewer.request;
  protected readonly status = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly error = signal('');
  protected readonly pageNumber = signal(1);
  protected readonly pageCount = signal(0);
  /** Размер открытого листа так, как его видит человек (с учётом поворота страницы), мм. */
  protected readonly sizeMm = signal<{ width: number; height: number } | null>(null);
  /** Увеличение относительно «вписать в окно». */
  protected readonly zoom = signal(1);
  /** Масштаб на экране относительно натуральной величины листа, %. */
  protected readonly percent = signal<number | null>(null);
  protected readonly dragging = signal(false);

  protected readonly canZoomIn = computed(() => this.status() === 'ready' && this.zoom() < MAX_ZOOM);
  protected readonly canZoomOut = computed(() => this.status() === 'ready' && this.zoom() > 1);

  /** Номера листов, которые сервер не принял, - для быстрого перехода. */
  protected readonly rejectedPages = computed(() =>
    [...(this.request()?.rejections?.keys() ?? [])].sort((a, b) => a - b),
  );

  /** Что известно о листе: принят ли он, на какой формат похож и насколько отличается. */
  protected readonly info = computed(() => {
    const size = this.sizeMm();
    const request = this.request();
    if (!size || !request) return null;

    const catalog = this.formats.all();
    const rejection = request.rejections?.get(this.pageNumber()) ?? null;
    const accepted = request.format ? (this.formats.byName().get(request.format) ?? null) : null;

    // Принятый лист сравниваем с его форматом, остальные - с самым похожим из каталога
    const match = nearestFormat(size.width, size.height, accepted ? [accepted] : catalog);

    return {
      size: `${Math.round(size.width)} × ${Math.round(size.height)} ${t().units.mm}`,
      rejection,
      accepted,
      // Принят под своим размером («913×1200»): печать только в выбранном размере
      nonstandard: !rejection && !!request.format && !accepted,
      match,
      deltaShort: match ? formatDelta(match.deltaShort) : '',
      deltaLong: match ? formatDelta(match.deltaLong) : '',
      differs: !!match && (Math.round(match.deltaShort) !== 0 || Math.round(match.deltaLong) !== 0),
      // Офисный принтер не напечатает больше листа формата - об этом нужно предупредить
      overflow: accepted?.printer === 'office' ? overflowMm(size.width, size.height, accepted) : 0,
    };
  });

  private document: PDFDocumentProxy | null = null;
  private page: PDFPageProxy | null = null;
  private renderTask: RenderTask | null = null;
  /** Номер текущего открытия: результаты запросов от предыдущих открытий отбрасываются. */
  private generation = 0;
  private renderTimer: ReturnType<typeof setTimeout> | undefined;
  private drag: { x: number; y: number; left: number; top: number } | null = null;

  constructor() {
    effect(() => {
      const request = this.viewer.request();
      untracked(() => (request ? this.start(request) : this.stop()));
    });

    const destroyRef = inject(DestroyRef);

    afterNextRender(() => {
      // Окно браузера изменили - лист нужно вписать заново
      const observer = new ResizeObserver(() => this.scheduleRender());
      observer.observe(this.stage()!.nativeElement);
      destroyRef.onDestroy(() => observer.disconnect());
    });

    destroyRef.onDestroy(() => this.release());
  }

  protected close(): void {
    this.viewer.close();
  }

  protected onBackdropClick(event: MouseEvent): void {
    if (event.target === this.dialog()?.nativeElement) {
      this.close();
    }
  }

  protected goTo(pageNumber: number): void {
    if (pageNumber < 1 || pageNumber > this.pageCount() || pageNumber === this.pageNumber()) return;
    void this.showPage(pageNumber, this.generation);
  }

  protected zoomIn(): void {
    this.setZoom(this.zoom() * ZOOM_STEP);
  }

  protected zoomOut(): void {
    this.setZoom(this.zoom() / ZOOM_STEP);
  }

  protected fit(): void {
    this.setZoom(1);
  }

  /** Ctrl + колесо - масштаб, как в привычных программах просмотра. Без Ctrl колесо прокручивает лист. */
  protected onWheel(event: WheelEvent): void {
    if (!event.ctrlKey) return;
    event.preventDefault();
    this.setZoom(this.zoom() * (event.deltaY < 0 ? ZOOM_STEP : 1 / ZOOM_STEP));
  }

  protected onKeydown(event: KeyboardEvent): void {
    switch (event.key) {
      case 'ArrowLeft':
        this.goTo(this.pageNumber() - 1);
        break;
      case 'ArrowRight':
        this.goTo(this.pageNumber() + 1);
        break;
      case '+':
      case '=':
        this.zoomIn();
        break;
      case '-':
        this.zoomOut();
        break;
      case '0':
        this.fit();
        break;
      default:
        return;
    }
    event.preventDefault();
  }

  protected onPointerDown(event: PointerEvent): void {
    if (event.button !== 0) return;
    const stage = this.stage()!.nativeElement;
    this.drag = { x: event.clientX, y: event.clientY, left: stage.scrollLeft, top: stage.scrollTop };
    stage.setPointerCapture(event.pointerId);
    this.dragging.set(true);
  }

  protected onPointerMove(event: PointerEvent): void {
    if (!this.drag) return;
    const stage = this.stage()!.nativeElement;
    stage.scrollLeft = this.drag.left - (event.clientX - this.drag.x);
    stage.scrollTop = this.drag.top - (event.clientY - this.drag.y);
  }

  protected onPointerUp(): void {
    this.drag = null;
    this.dragging.set(false);
  }

  private start(request: ViewRequest): void {
    this.release();
    const generation = this.generation;

    this.formats.load();
    this.status.set('loading');
    this.error.set('');
    this.pageNumber.set(request.pageNumber ?? 1);
    this.pageCount.set(0);
    this.sizeMm.set(null);
    this.percent.set(null);
    this.zoom.set(1);

    const dialog = this.dialog()?.nativeElement;
    if (dialog && !dialog.open) dialog.showModal();

    void this.load(request, generation);
  }

  private stop(): void {
    this.release();
    const dialog = this.dialog()?.nativeElement;
    if (dialog?.open) dialog.close();
  }

  /** Освободить всё, что связано с открытым документом. */
  private release(): void {
    this.generation++;
    clearTimeout(this.renderTimer);
    this.renderTask?.cancel();
    this.renderTask = null;
    this.page = null;
    void this.document?.loadingTask.destroy();
    this.document = null;
    this.sheet()?.nativeElement.replaceChildren();
  }

  private async load(request: ViewRequest, generation: number): Promise<void> {
    try {
      const blob = await request.load();
      if (generation !== this.generation) return;

      const document = await openPdf(blob);
      if (generation !== this.generation) {
        void document.loadingTask.destroy();
        return;
      }

      this.document = document;
      this.pageCount.set(document.numPages);

      const first = Math.min(Math.max(request.pageNumber ?? 1, 1), document.numPages);
      await this.showPage(first, generation);
    } catch (error) {
      if (generation !== this.generation) return;
      this.fail(error);
    }
  }

  private async showPage(pageNumber: number, generation: number): Promise<void> {
    if (!this.document) return;

    try {
      const page = await this.document.getPage(pageNumber);
      if (generation !== this.generation) return;

      this.page = page;
      this.pageNumber.set(pageNumber);

      const natural = page.getViewport({ scale: 1 });
      this.sizeMm.set({ width: natural.width / POINTS_PER_MM, height: natural.height / POINTS_PER_MM });

      this.zoom.set(1);
      this.status.set('ready');
      await this.render();
    } catch (error) {
      if (generation !== this.generation) return;
      this.fail(error);
    }
  }

  private fail(error: unknown): void {
    this.status.set('error');
    this.error.set(
      isPasswordError(error)
        ? t().viewer.password
        : error instanceof HttpErrorResponse && error.status === 404
          ? t().viewer.deleted
          : problemMessage(error, t().viewer.failed),
    );
  }

  private setZoom(value: number): void {
    if (this.status() !== 'ready') return;

    const next = Math.min(MAX_ZOOM, Math.max(1, value));
    const previous = this.zoom();
    if (Math.abs(next - previous) < 0.001) return;

    this.zoom.set(next);

    // Точка в центре окна должна остаться в центре и после смены масштаба
    const stage = this.stage()!.nativeElement;
    const ratio = next / previous;
    const centerX = stage.scrollLeft + stage.clientWidth / 2;
    const centerY = stage.scrollTop + stage.clientHeight / 2;

    this.resizeShown();
    stage.scrollLeft = centerX * ratio - stage.clientWidth / 2;
    stage.scrollTop = centerY * ratio - stage.clientHeight / 2;

    this.scheduleRender();
  }

  private scheduleRender(): void {
    clearTimeout(this.renderTimer);
    this.renderTimer = setTimeout(() => void this.render(), 90);
  }

  /** Сколько экранных пикселей приходится на пункт PDF при текущем масштабе. */
  private displayScale(page: PDFPageProxy): number {
    const stage = this.stage()!.nativeElement;
    const natural = page.getViewport({ scale: 1 });
    const availableWidth = Math.max(stage.clientWidth - STAGE_PADDING, 100);
    const availableHeight = Math.max(stage.clientHeight - STAGE_PADDING, 100);
    const fitScale = Math.min(availableWidth / natural.width, availableHeight / natural.height);

    return fitScale * this.zoom();
  }

  /** Сразу растянуть уже нарисованный лист до нового размера - чёткая картинка придёт следом. */
  private resizeShown(): void {
    const shown = this.sheet()!.nativeElement.firstElementChild as HTMLCanvasElement | null;
    if (!shown || !this.page) return;

    const natural = this.page.getViewport({ scale: 1 });
    const scale = this.displayScale(this.page);
    shown.style.width = `${natural.width * scale}px`;
    shown.style.height = `${natural.height * scale}px`;
  }

  private async render(): Promise<void> {
    const page = this.page;
    if (!page || this.status() !== 'ready') return;

    this.renderTask?.cancel();

    const natural = page.getViewport({ scale: 1 });
    const scale = this.displayScale(page);
    const cssWidth = natural.width * scale;
    const cssHeight = natural.height * scale;

    // Плотность пикселей: как у экрана, но не больше, чем позволяет предел размера холста
    const density = Math.min(
      window.devicePixelRatio || 1,
      Math.sqrt(MAX_CANVAS_PIXELS / (cssWidth * cssHeight)),
    );
    const viewport = page.getViewport({ scale: scale * density });

    // Рисуем на новом холсте и подменяем готовым - без мерцания и без конфликта с прерванной отрисовкой
    const canvas = document.createElement('canvas');
    canvas.width = Math.floor(viewport.width);
    canvas.height = Math.floor(viewport.height);
    canvas.style.width = `${cssWidth}px`;
    canvas.style.height = `${cssHeight}px`;
    canvas.className = 'page';

    const task = page.render({ canvas, viewport });
    this.renderTask = task;
    this.resizeShown();

    try {
      await task.promise;
      if (this.renderTask !== task) return;

      this.sheet()!.nativeElement.replaceChildren(canvas);
      this.percent.set(Math.round((scale / CSS_PX_PER_POINT) * 100));
    } catch (error) {
      if (isRenderCancelled(error) || this.renderTask !== task) return;
      this.fail(error);
    }
  }
}
