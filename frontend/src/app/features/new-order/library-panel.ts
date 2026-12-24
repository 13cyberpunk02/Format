import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TuiButton, TuiCell, TuiDropdown, TuiHint, TuiInput, TuiLink, TuiLoader, TuiNotification, TuiTextfield, TuiTitle } from '@taiga-ui/core';
import { TuiBadge, TuiChevron, TuiDataListWrapper, TuiPagination, TuiSelect } from '@taiga-ui/kit';
import { TuiCardLarge } from '@taiga-ui/layout';
import { DrawingsApi } from '../../core/api/drawings.api';
import { Drawing, Paged } from '../../core/api/models';
import { problemMessage } from '../../core/api/problem';
import { FormatsService } from '../../core/formats.service';
import { DrawingViewer } from '../../shared/ui/drawing-viewer.service';
import { SheetThumb } from '../../shared/ui/sheet-thumb';
import { OrderDraft } from './order-draft';
import { t } from '../../core/i18n/i18n';
import { drawingFormatLabel } from '../../shared/print-size';

const PAGE_SIZE = 20;

@Component({
  selector: 'app-library-panel',
  imports: [
    FormsModule,
    SheetThumb,
    TuiButton,
    TuiCell,
    TuiDropdown,
    TuiHint,
    TuiInput,
    TuiLink,
    TuiLoader,
    TuiNotification,
    TuiTextfield,
    TuiTitle,
    TuiBadge,
    TuiChevron,
    TuiDataListWrapper,
    TuiPagination,
    TuiSelect,
    TuiCardLarge,
  ],
  templateUrl: './library-panel.html',
  styleUrl: './library-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LibraryPanel {
  protected readonly t = t;
  protected readonly formatLabel = drawingFormatLabel;
  private readonly api = inject(DrawingsApi);
  protected readonly draft = inject(OrderDraft);
  protected readonly formats = inject(FormatsService);
  protected readonly viewer = inject(DrawingViewer);

  protected readonly page = signal(1);
  protected readonly search = signal('');
  protected readonly format = signal('');
  protected readonly addingUpload = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  private readonly params = computed(() => {
    const params: Record<string, string | number> = { page: this.page(), pageSize: PAGE_SIZE };
    if (this.search()) params['search'] = this.search();
    if (this.format()) params['format'] = this.format();
    return params;
  });

  protected readonly drawings = httpResource<Paged<Drawing>>(() => ({
    url: '/api/drawings',
    params: this.params(),
  }));

  /** Форматы, которые можно напечатать - для фильтра */
  protected readonly formatNames = computed(() =>
    this.formats
      .all()
      .filter((item) => item.isPrintable)
      .map((item) => item.name),
  );

  protected readonly totalPages = computed(() =>
    this.drawings.hasValue() ? Math.max(1, Math.ceil(this.drawings.value().total / PAGE_SIZE)) : 1,
  );

  constructor() {
    this.formats.load();
  }

  protected applySearch(value: string): void {
    this.search.set(value.trim());
    this.page.set(1);
  }

  protected applyFormat(value: string): void {
    this.format.set(value);
    this.page.set(1);
  }

  /** Добавить все листы комплекта, из которого этот чертёж. */
  protected async addWholeUpload(drawing: Drawing): Promise<void> {
    this.addingUpload.set(drawing.uploadId);
    this.error.set(null);
    try {
      this.draft.add(await this.api.uploadPages(drawing.uploadId));
    } catch (error) {
      this.error.set(problemMessage(error, t().library.setFailed));
    } finally {
      this.addingUpload.set(null);
    }
  }
}
