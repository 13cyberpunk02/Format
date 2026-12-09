import { Component, computed, inject, input } from '@angular/core';
import { FormatsService } from '../../core/formats.service';
import { formatScale, isCustom, printScale, printSizeName } from '../../shared/print-size';
import { DraftItem } from './order-draft';
import { t } from '../../core/i18n/i18n';

const BOX_WIDTH = 360;
const BOX_HEIGHT = 260;

@Component({
  selector: 'app-sheet-card',
  template: `
    @let drawing = item().drawing;
    <div class="overflow-hidden rounded-card border border-line bg-surf-2">
      <div class="flex items-center justify-between gap-3 border-b border-line-3 px-4 py-3.5">
        <span class="truncate text-[13px] text-ink-2">{{ drawing.fileName }}</span>
        <span class="shrink-0 text-xs text-acc-t">{{ t().sheetCard.recognized }}</span>
      </div>

      <div class="flex justify-center bg-well p-5">
        <div
          class="paper-grid relative rounded-md shadow-paper"
          [style.width.px]="size().width"
          [style.height.px]="size().height"
        >
          <div class="absolute inset-2 border border-paper-line"></div>
          <div
            class="absolute right-2 bottom-2 flex w-[44%] flex-col justify-between border-t border-l border-paper-line bg-paper px-2 py-1.5 font-mono text-[9.5px] leading-snug text-paper-ink"
          >
            <span class="truncate">{{ drawing.fileName }}</span>
            <span>{{ t().draft.sheetOf(drawing.pageNumber, drawing.pageCount) }}</span>
          </div>
          <div class="absolute top-2 left-2 rounded-full bg-acc px-2.5 py-1 font-mono text-[10.5px] text-on-acc">
            {{ drawing.widthMm }} × {{ drawing.heightMm }} {{ t().units.mm }}
          </div>
        </div>
      </div>

      <div class="flex flex-col gap-2 border-t border-line-3 px-4 py-3.5 text-[13px] text-ink-5">
        <div class="flex justify-between gap-3"><span>{{ t().sheetCard.format }}</span><span class="text-ink">{{ drawing.format }}</span></div>
        <div class="flex justify-between gap-3">
          <span>{{ t().sheetCard.printSize }}</span>
          <span class="text-ink">{{ printSize() ?? t().sheetCard.asSheet }}</span>
        </div>
        <div class="flex justify-between gap-3">
          <span>{{ t().sheetCard.printer }}</span>
          <span class="text-ink">{{ printer() === 'office' ? t().sheetCard.office : t().sheetCard.plotter }}</span>
        </div>
        <div class="flex justify-between gap-3"><span>{{ t().sheetCard.copies }}</span><span class="text-ink">{{ item().copies }}</span></div>
      </div>
    </div>
  `,
})
export class SheetCard {
  protected readonly t = t;
  readonly item = input.required<DraftItem>();
  readonly printer = input<'plotter' | 'office' | undefined>();

  private readonly formats = inject(FormatsService);

  /** «A3 · 50 %» или «600×900 мм · 73 %»; null - печать в размере листа. */
  protected readonly printSize = computed(() => {
    const { printSize, drawing } = this.item();
    if (!printSize) return null;
    const scale = printScale(printSize, drawing.widthMm, drawing.heightMm, this.formats.byName());
    const name = isCustom(printSize) ? `${printSizeName(printSize)} ${t().units.mm}` : printSizeName(printSize);
    return scale === null ? name : `${name} · ${formatScale(scale)}`;
  });

  /** Лист в его настоящих пропорциях и ориентации, вписанный в 360×260. */
  protected readonly size = computed(() => {
    const { widthMm, heightMm } = this.item().drawing;
    const scale = Math.min(BOX_WIDTH / widthMm, BOX_HEIGHT / heightMm);
    return { width: Math.round(widthMm * scale), height: Math.round(heightMm * scale) };
  });
}
