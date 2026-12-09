import { Service, inject, signal } from '@angular/core';
import { DrawingsApi } from '../../core/api/drawings.api';
import { Drawing } from '../../core/api/models';
import { t } from '../../core/i18n/i18n';

/** Что показать в просмотре чертежа. */
export interface ViewRequest {
  /** Имя файла - в заголовок окна. */
  fileName: string;
  /** Откуда взять PDF: файл с диска пользователя или запрос к хранилищу. */
  load: () => Promise<Blob>;
  /** Какой лист открыть первым (с единицы). */
  pageNumber?: number;
  /**
   * Формат, который определил сервер. Задаётся только для чертежей из хранилища:
   * там в файле один лист, и формат известен точно.
   */
  format?: string;
  /** Почему листы не приняты к печати: номер листа → причина от сервера. */
  rejections?: ReadonlyMap<number, string>;
}

/** Открывает просмотр чертежа из любого места приложения. Само окно одно - в оболочке. */
@Service()
export class DrawingViewer {
  private readonly api = inject(DrawingsApi);
  private readonly current = signal<ViewRequest | null>(null);

  readonly request = this.current.asReadonly();

  show(request: ViewRequest): void {
    this.current.set(request);
  }

  /** Чертёж из хранилища: в его файле один лист, формат уже определён сервером. */
  showDrawing(drawing: Drawing): void {
    this.show({
      fileName:
        drawing.pageCount > 1 ? t().order.fileWithSheet(drawing.fileName, drawing.pageNumber) : drawing.fileName,
      load: () => this.api.file(drawing.id),
      format: drawing.format,
    });
  }

  close(): void {
    this.current.set(null);
  }
}
