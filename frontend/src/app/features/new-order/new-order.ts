import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, linkedSignal, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TuiButton, TuiHint, TuiIcon, TuiInput, TuiLabel, TuiLink, TuiLoader, TuiNotification, TuiNotificationService, TuiTextfield, TuiTitle } from '@taiga-ui/core';
import { TuiBadge, TuiButtonLoading, TuiChip, TuiSegmented, TuiSwitch } from '@taiga-ui/kit';
import { TuiCardLarge, TuiHeader } from '@taiga-ui/layout';
import { Router } from '@angular/router';
import { PrintItemRequest, PrintPreview } from '../../core/api/models';
import { PrintApi } from '../../core/api/print.api';
import { problemMessage } from '../../core/api/problem';
import { FormatsService } from '../../core/formats.service';
import { PageHeader } from '../../core/page-header';
import { formatMeters } from '../../shared/format';
import { t } from '../../core/i18n/i18n';
import { DraftList } from './draft-list';
import { LibraryPanel } from './library-panel';
import { DraftItem, OrderDraft } from './order-draft';
import { isCustom, printSizePrinter, printSizeRequest } from '../../shared/print-size';
import { RollPreview } from './roll-preview';
import { SheetCard } from './sheet-card';
import { UploadPanel } from './upload-panel';
import {PrintStatusService} from '../../core/print-status.service';

type Source = 'upload' | 'library';

@Component({
  selector: 'app-new-order',
  imports: [
    FormsModule,
    UploadPanel,
    LibraryPanel,
    DraftList,
    RollPreview,
    SheetCard,
    TuiButton,
    TuiButtonLoading,
    TuiHint,
    TuiIcon,
    TuiInput,
    TuiLabel,
    TuiLink,
    TuiLoader,
    TuiNotification,
    TuiTextfield,
    TuiTitle,
    TuiBadge,
    TuiChip,
    TuiSegmented,
    TuiSwitch,
    TuiCardLarge,
    TuiHeader,
  ],
  templateUrl: './new-order.html',
  styleUrl: './new-order.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewOrder {
  protected readonly draft = inject(OrderDraft);
  protected readonly formats = inject(FormatsService);
  private readonly printApi = inject(PrintApi);
  private readonly printStatus = inject(PrintStatusService);
  private readonly router = inject(Router);
  private readonly toasts = inject(TuiNotificationService);

  protected readonly t = t;
  protected readonly formatMeters = formatMeters;

  protected readonly source = signal<Source>('upload');
  protected readonly sources: { value: Source; label: () => string; icon: string }[] = [
    { value: 'upload', label: () => t().newOrder.upload, icon: '@tui.cloud-upload' },
    { value: 'library', label: () => t().newOrder.library, icon: '@tui.folder-open' },
  ];

  /** Перфорация настроена на сервере. */
  protected readonly punchAvailable = computed(
    () => this.printStatus.status.hasValue() && this.printStatus.status.value().punchAvailable,
  );

  /** В задании есть что перфорировать: лист, который печатается в A4. */
  protected readonly hasA4 = computed(() =>
    this.draft.entries().some((entry) =>
      entry.printSize ? !isCustom(entry.printSize) && entry.printSize.format === 'A4' : entry.drawing.format === 'A4',
    ),
  );

  protected readonly punch = signal(false);

  /** Печатать всё чёрно-белым. По умолчанию цветные листы идут в цвете. */
  protected readonly monochrome = signal(false);
  protected readonly colorModes: { value: boolean; label: () => string; icon: string }[] = [
    { value: false, label: () => t().newOrder.colorAuto, icon: '@tui.palette' },
    { value: true, label: () => t().newOrder.colorMono, icon: '@tui.contrast' },
  ];

  private readonly requestItems = computed<PrintItemRequest[]>(() =>
    this.draft.entries().map((entry) => ({
      drawingId: entry.drawing.id,
      copies: entry.copies,
      ...printSizeRequest(entry.printSize),
    })),
  );

  /** Куда уйдёт лист - с учётом размера печати, выбранного вручную. */
  protected printerOf(item: DraftItem): 'plotter' | 'office' | undefined {
    return item.printSize
      ? printSizePrinter(item.printSize, this.formats.byName())
      : this.formats.printerOf(item.drawing.format);
  }

  /** Листы нестандартного размера, для которых ещё не выбран размер печати: без него раскладки нет. */
  protected readonly unsized = computed(() =>
    this.draft.entries().filter((entry) => !entry.drawing.isStandard && !entry.printSize),
  );

  /** Раскладка от сервиса печати: пересчитывается при любом изменении черновика. */
  protected readonly preview = httpResource<PrintPreview>(() => {
    const items = this.requestItems();
    if (this.unsized().length > 0) return undefined;
    return items.length > 0 ? { url: '/api/print/preview', method: 'POST', body: { items } } : undefined;
  });

  /** Последняя удачная раскладка - чтобы схема не пропадала, пока считается новая. */
  protected readonly shownPreview = linkedSignal<
    { value: PrintPreview | undefined; empty: boolean },
    PrintPreview | undefined
  >({
    source: () => ({
      value: this.preview.hasValue() ? this.preview.value() : undefined,
      empty: this.draft.isEmpty() || this.unsized().length > 0,
    }),
    computation: (source, previous) => (source.empty ? undefined : (source.value ?? previous?.value)),
  });

  protected readonly previewError = computed(() => {
    const error = this.preview.error();
    return error ? problemMessage(error, t().newOrder.previewFailed) : null;
  });

  /** Чертежи, которые удалили из хранилища, пока они лежали в черновике. */
  protected readonly missingIds = computed<string[]>(() => {
    const error = this.preview.error();
    return error instanceof HttpErrorResponse && Array.isArray(error.error?.missingDrawingIds)
      ? error.error.missingDrawingIds
      : [];
  });

  protected readonly selectedId = signal<string | null>(null);

  /** Выбранный чертёж или первый в черновике. */
  protected readonly selected = computed(() => {
    const entries = this.draft.entries();
    return entries.find((entry) => entry.drawing.id === this.selectedId()) ?? entries[0] ?? null;
  });

  protected readonly totals = computed(() => {
    const preview = this.shownPreview();
    if (!preview) return null;
    return {
      sheets: preview.sheets.length,
      rollMm: preview.totalRollLengthMm,
      officeCopies: preview.officeJobs.reduce((sum, job) => sum + job.copies, 0),
    };
  });

  protected readonly title = signal('');

  /** То же название, что подставит сервер, если поле оставить пустым. */
  protected readonly defaultTitle = computed(() => {
    const groups = this.draft.groups();
    if (groups.length === 0) return t().newOrder.title;
    const first = groups[0].fileName.replace(/\.pdf$/i, '');
    return groups.length === 1 ? first : t().newOrder.defaultTitle(first, groups.length - 1);
  });

  protected readonly submitting = signal(false);
  protected readonly submitError = signal<string | null>(null);

  protected readonly canSubmit = computed(
    () => this.unsized().length === 0 && this.preview.hasValue() && !this.preview.isLoading() && !this.submitting(),
  );

  constructor() {
    inject(PageHeader).set(() => t().newOrder.crumb, () => t().newOrder.pageTitle);
    this.formats.load();

    // Ушли со страницы, ничего не отправив: черновик очищается, загруженные в него файлы удаляются.
    // Закрытие или перезагрузка вкладки - то же самое.
    const onPageHide = () => this.draft.discardOnUnload();
    window.addEventListener('pagehide', onPageHide);
    inject(DestroyRef).onDestroy(() => {
      window.removeEventListener('pagehide', onPageHide);
      this.draft.clear();
    });
  }

  protected removeMissing(): void {
    for (const id of this.missingIds()) {
      this.draft.remove(id);
    }
  }

  protected async submit(): Promise<void> {
    this.submitting.set(true);
    this.submitError.set(null);

    try {
      const order = await this.printApi.createOrder(
        this.requestItems(),
        this.title().trim() || null,
        this.punch() && this.hasA4(),
        this.monochrome(),
      );
      this.draft.sent();
      this.title.set('');
      this.punch.set(false);
      this.monochrome.set(false);
      this.toasts.open(t().newOrder.sent, { appearance: 'positive' }).subscribe();
      await this.router.navigate(['/orders', order.id]);
    } catch (error) {
      this.submitError.set(problemMessage(error, t().newOrder.sendFailed));
    } finally {
      this.submitting.set(false);
    }
  }
}
