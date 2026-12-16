import { Service, computed, effect, inject, signal } from '@angular/core';
import { DrawingsApi } from '../../core/api/drawings.api';
import { Drawing } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { PrintSize } from '../../shared/print-size';
import { MAX_COPIES, MIN_COPIES } from '../../shared/ui/copies-stepper';

export interface DraftItem {
  drawing: Drawing;
  copies: number;
  /** Размер печати, выбранный вручную. null или нет поля (черновик старой версии) - авто, размер листа. */
  printSize?: PrintSize | null;
}

/** Листы одного загруженного файла - в интерфейсе показываются вместе. */
export interface DraftGroup {
  uploadId: string;
  fileName: string;
  pageCount: number;
  items: DraftItem[];
}

const STORAGE_KEY = 'format-order-draft';
const UPLOADS_KEY = 'format-order-draft-uploads';

@Service()
export class OrderDraft {
  private readonly api = inject(DrawingsApi);
  private readonly auth = inject(AuthService);

  private readonly items = signal<DraftItem[]>(loadDraft());

  /**
   * Файлы, загруженные в этот черновик и ещё не отправленные в печать.
   * Неотправленные удаляются с сервера: при удалении из черновика, при уходе со страницы и при закрытии вкладки.
   */
  private readonly uploads = signal<string[]>(load(UPLOADS_KEY));

  readonly entries = this.items.asReadonly();
  readonly isEmpty = computed(() => this.items().length === 0);
  readonly drawingIds = computed(() => new Set(this.items().map((item) => item.drawing.id)));

  readonly groups = computed(() => {
    const groups = new Map<string, DraftGroup>();
    for (const item of this.items()) {
      const { uploadId, fileName, pageCount } = item.drawing;
      let group = groups.get(uploadId);
      if (!group) {
        group = { uploadId, fileName, pageCount, items: [] };
        groups.set(uploadId, group);
      }
      group.items.push(item);
    }
    return [...groups.values()];
  });

  constructor() {
    effect(() => save(STORAGE_KEY, this.items()));
    effect(() => save(UPLOADS_KEY, this.uploads()));
  }

  /** Добавить листы только что загруженного файла: файл удалится с сервера, если его не отправят. */
  addUploaded(uploadId: string, drawings: readonly Drawing[]): void {
    this.uploads.update((ids) => (ids.includes(uploadId) ? ids : [...ids, uploadId]));
    this.add(drawings);
  }

  /** Добавить чертежи по 1 копии. Уже добавленные пропускаются. */
  add(drawings: readonly Drawing[]): void {
    this.items.update((items) => {
      const known = new Set(items.map((item) => item.drawing.id));
      const added = drawings
        .filter((drawing) => !known.has(drawing.id))
        .map((drawing) => ({ drawing, copies: MIN_COPIES }));
      return added.length > 0 ? [...items, ...added] : items;
    });
  }

  setCopies(drawingId: string, copies: number): void {
    this.items.update((items) =>
      items.map((item) => (item.drawing.id === drawingId ? { ...item, copies: clamp(copies) } : item)),
    );
  }

  setCopiesForUpload(uploadId: string, copies: number): void {
    this.items.update((items) =>
      items.map((item) => (item.drawing.uploadId === uploadId ? { ...item, copies: clamp(copies) } : item)),
    );
  }

  setPrintSize(drawingId: string, printSize: PrintSize | null): void {
    this.items.update((items) =>
      items.map((item) => (item.drawing.id === drawingId ? { ...item, printSize } : item)),
    );
  }

  setPrintSizeForUpload(uploadId: string, printSize: PrintSize | null): void {
    this.items.update((items) =>
      items.map((item) => (item.drawing.uploadId === uploadId ? { ...item, printSize } : item)),
    );
  }

  remove(drawingId: string): void {
    this.items.update((items) => items.filter((item) => item.drawing.id !== drawingId));
    this.deleteUnused();
  }

  removeUpload(uploadId: string): void {
    this.items.update((items) => items.filter((item) => item.drawing.uploadId !== uploadId));
    this.deleteUnused();
  }

  /** Очистить черновик. Загруженные в него и не отправленные файлы удаляются с сервера. */
  clear(): void {
    this.items.set([]);
    this.deleteUnused();
  }

  /** Задание отправлено: его файлы остаются на сервере, черновик пустеет. */
  sent(): void {
    this.items.set([]);
    this.uploads.set([]);
  }

  /** Вкладку закрывают или перезагружают: удаляем неотправленные загрузки, пока ещё можно. */
  discardOnUnload(): void {
    this.api.deleteUploadsOnUnload(this.uploads(), this.auth.accessToken());
    this.items.set([]);
    this.uploads.set([]);
    // эффекты могут не успеть до выгрузки страницы
    save(STORAGE_KEY, []);
    save(UPLOADS_KEY, []);
  }

  /** Загрузки, от которых в черновике не осталось ни одного листа, удаляются с сервера. */
  private deleteUnused(): void {
    const used = new Set(this.items().map((item) => item.drawing.uploadId));
    const unused = this.uploads().filter((id) => !used.has(id));
    if (unused.length === 0) return;

    this.uploads.update((ids) => ids.filter((id) => used.has(id)));
    for (const uploadId of unused) {
      // не вышло - файл останется в «Из загруженных», его можно удалить позже
      this.api.deleteUpload(uploadId).catch(() => undefined);
    }
  }
}

function clamp(copies: number): number {
  return Math.min(MAX_COPIES, Math.max(MIN_COPIES, Math.round(copies)));
}

function loadDraft(): DraftItem[] {
  return load<DraftItem>(STORAGE_KEY);
}

function load<T>(key: string): T[] {
  try {
    const saved = sessionStorage.getItem(key);
    return saved ? (JSON.parse(saved) as T[]) : [];
  } catch {
    return [];
  }
}

function save(key: string, value: unknown[]): void {
  try {
    sessionStorage.setItem(key, JSON.stringify(value));
  } catch {
    // хранилище недоступно или переполнено - черновик просто не переживёт перезагрузку
  }
}
