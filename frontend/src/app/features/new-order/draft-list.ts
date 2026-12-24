import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TuiButton, TuiHint, TuiIcon, TuiTitle } from '@taiga-ui/core';
import { TuiBadge, TuiChip } from '@taiga-ui/kit';
import { FormatsService } from '../../core/formats.service';
import { Drawing } from '../../core/api/models';
import { t } from '../../core/i18n/i18n';
import { overflowMm } from '../../shared/format-match';
import { PrintSize, drawingFormatLabel, printSizePrinter, samePrintSize } from '../../shared/print-size';
import { CopiesStepper } from '../../shared/ui/copies-stepper';
import { DrawingViewer } from '../../shared/ui/drawing-viewer.service';
import { PrintSizePicker } from '../../shared/ui/print-size-picker';
import { SheetThumb } from '../../shared/ui/sheet-thumb';
import { DraftGroup, DraftItem, OrderDraft } from './order-draft';

@Component({
  selector: 'app-draft-list',
  imports: [NgTemplateOutlet, CopiesStepper, SheetThumb, PrintSizePicker, TuiButton, TuiHint, TuiIcon, TuiTitle, TuiBadge, TuiChip],
  templateUrl: './draft-list.html',
  styleUrl: './draft-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DraftList {
  protected readonly draft = inject(OrderDraft);
  protected readonly formats = inject(FormatsService);
  protected readonly viewer = inject(DrawingViewer);
  protected readonly t = t;
  protected readonly formatLabel = drawingFormatLabel;

  /** Свёрнутые комплекты. По умолчанию все развёрнуты. */
  protected readonly collapsed = signal<ReadonlySet<string>>(new Set());

  constructor() {
    this.formats.load();
  }

  protected toggle(uploadId: string): void {
    this.collapsed.update((set) => {
      const next = new Set(set);
      if (next.has(uploadId)) next.delete(uploadId);
      else next.add(uploadId);
      return next;
    });
  }

  /** Общее число копий комплекта или null, если у листов оно разное. */
  protected groupCopies(group: DraftGroup): number | null {
    const first = group.items[0].copies;
    return group.items.every((item) => item.copies === first) ? first : null;
  }

  /** В комплекте нет нестандартных листов - «как лист» можно выбрать всем сразу. */
  protected groupAllStandard(group: DraftGroup): boolean {
    return group.items.every((item) => item.drawing.isStandard);
  }

  /** Общий размер печати комплекта; mixed - у листов он разный. */
  protected groupPrintSize(group: DraftGroup): { value: PrintSize | null; mixed: boolean } {
    const first = group.items[0].printSize ?? null;
    const same = group.items.every((item) => samePrintSize(item.printSize ?? null, first));
    return { value: same ? first : null, mixed: !same };
  }

  /**
   * На сколько миллиметров лист A4/A3 больше своего формата: лишнее офисный принтер не напечатает.
   * С размером печати, выбранным вручную, чертёж вписывается целиком - ничего не теряется.
   */
  protected overflow(item: DraftItem): number {
    if (item.printSize) return 0;
    const drawing: Drawing = item.drawing;
    const format = this.formats.byName().get(drawing.format);
    return format?.printer === 'office' ? overflowMm(drawing.widthMm, drawing.heightMm, format) : 0;
  }

  protected deviceLabel(item: DraftItem): string {
    const printer = item.printSize
      ? printSizePrinter(item.printSize, this.formats.byName())
      : this.formats.printerOf(item.drawing.format);
    return printer === 'office' ? t().printer.office : printer === 'plotter' ? t().printer.plotter : '';
  }
}
