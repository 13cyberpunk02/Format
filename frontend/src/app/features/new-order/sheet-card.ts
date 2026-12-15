import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TuiTitle } from '@taiga-ui/core';
import { TuiBadge } from '@taiga-ui/kit';
import { TuiCardLarge, TuiHeader } from '@taiga-ui/layout';
import { FormatsService } from '../../core/formats.service';
import { formatScale, isCustom, printScale, printSizeName } from '../../shared/print-size';
import { DraftItem } from './order-draft';
import { t } from '../../core/i18n/i18n';

const BOX_WIDTH = 360;
const BOX_HEIGHT = 260;

@Component({
  selector: 'app-sheet-card',
  imports: [TuiBadge, TuiCardLarge, TuiHeader, TuiTitle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './sheet-card.css',
  template: `
    @let drawing = item().drawing;
    <section tuiCardLarge appearance="floating" class="card">
      <header tuiHeader="h6">
        <hgroup tuiTitle>
          <h2 class="truncate">{{ drawing.fileName }}</h2>
          <p tuiSubtitle>{{ t().draft.sheetOf(drawing.pageNumber, drawing.pageCount) }}</p>
        </hgroup>
        <aside tuiAccessories>
          <span tuiBadge size="s" appearance="positive" iconStart="@tui.check">{{ t().sheetCard.recognized }}</span>
        </aside>
      </header>

      <div class="stage">
        <div class="paper paper-grid" [style.width.px]="size().width" [style.height.px]="size().height">
          <div class="frame"></div>
          <div class="stamp">
            <span class="truncate">{{ drawing.fileName }}</span>
            <span>{{ t().draft.sheetOf(drawing.pageNumber, drawing.pageCount) }}</span>
          </div>
          <span tuiBadge size="s" appearance="primary" class="dims nums">
            {{ drawing.widthMm }} × {{ drawing.heightMm }} {{ t().units.mm }}
          </span>
        </div>
      </div>

      <dl class="facts">
        <dt>{{ t().sheetCard.format }}</dt>
        <dd>{{ drawing.format }}</dd>
        <dt>{{ t().sheetCard.printSize }}</dt>
        <dd>{{ printSize() ?? t().sheetCard.asSheet }}</dd>
        <dt>{{ t().sheetCard.printer }}</dt>
        <dd>{{ printer() === 'office' ? t().sheetCard.office : t().sheetCard.plotter }}</dd>
        <dt>{{ t().sheetCard.copies }}</dt>
        <dd class="nums">{{ item().copies }}</dd>
      </dl>
    </section>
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
